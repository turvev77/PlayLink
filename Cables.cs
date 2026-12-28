using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using HarmonyLib;
namespace PlayLink {
public sealed partial class Link {
    static readonly Type[] tools={typeof(CableWireTool),typeof(RigidWireTool),typeof(CopperWireTool),typeof(EnergyWireTool),
        typeof(BloodWireTool),typeof(ChainWireTool),typeof(FixedCableTool),typeof(SpringWireTool),typeof(StrongSpringWireTool),
        typeof(UseWireTool),typeof(RedUseWireTool),typeof(BlueUseWireTool),typeof(DestructibleUseWireTool),
        typeof(DestructibleRedUseWireTool),typeof(DestructibleBlueUseWireTool),typeof(DestructibleSpringWireTool)};
    readonly Dictionary<int,WireBehaviour> cables=new Dictionary<int,WireBehaviour>();
    readonly Dictionary<AnchoredJoint2D,int> kinds=new Dictionary<AnchoredJoint2D,int>();
    bool building;
    ToolControllerBehaviour controller;
    ToolBehaviour CurrentTool(){
        if(!controller)controller=FindObjectOfType<ToolControllerBehaviour>();
        return controller?controller.CurrentTool:null;
    }
    void ClearCables(){
        traces.Clear();if(!host)foreach(var c in cables.Values)if(c)Destroy(c);
        cables.Clear();kinds.Clear();
    }
    // A reset can remove a newly created joint before Unity calls Start.
    // The vanilla destructor assumes Initialise already allocated its tracker.
    readonly HashSet<WireBehaviour> startingWires=new HashSet<WireBehaviour>();
    static bool BeforeWireDestroy(WireBehaviour __instance,object ___InvisibilityTracker){
        if(!self || !self.startingWires.Remove(__instance) || ___InvisibilityTracker!=null)return true;
        IUndoableAction action;
        if(UndoControllerBehaviour.FindRelevantAction(__instance,out action))UndoControllerBehaviour.DeregisterAction(action);
        if(__instance.untypedJoint)Destroy(__instance.untypedJoint);
        return false;
    }
    void PatchVanilla(){
        Patch(typeof(WireBehaviour),"OnDestroy","BeforeWireDestroy",Type.EmptyTypes);
        foreach(var m in tools.Select(t=>t.GetMethod("OnJointCreate",System.Reflection.BindingFlags.DeclaredOnly|System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic)).Where(m=>m!=null).Distinct())
            hooks.Patch(m,new HarmonyMethod(typeof(Link),"JointInput"));
        foreach(var name in new[]{"OnSelect","OnHold","OnFixedHold","OnDeselect"})
            Patch(typeof(DragTool),name,"LocalOnly",Type.EmptyTypes);
        Patch(typeof(ToolControllerBehaviour),"HandleIndirectInteraction","LocalOnly",Type.EmptyTypes);
        Patch(typeof(SelectionController),"UserDeleteSelection","DeleteSelection",Type.EmptyTypes);
        foreach(var name in new[]{"ActivateAction","FreezeAction","WeightlessAction","IgniteAction","DeleteAction"})
            Patch(typeof(ContextMenuBehaviour),name,"MenuAction",Type.EmptyTypes);
        foreach(var t in new[]{typeof(DistanceJointWireBehaviour),typeof(SpringCableBehaviour),typeof(FixedJointWireBehaviour)})
            Patch(t,"OnUserDelete","WireDelete",Type.EmptyTypes);
    }
    static bool DeleteSelection(){
        if(LocalOnly())return true;
        var p=self.peers[0];var sent=new HashSet<int>();
        foreach(var selected in SelectionController.Main.SelectedObjects.ToArray()){
            int id,index;
            if(!selected || !selected.rigidbody || !self.Address(selected.rigidbody,out id,out index) || !sent.Add(id))continue;
            if(!p.edit || !p.delete){self.Log("Хост отключил удаление");return false;}
            self.Send(p,Op.Action,w=>{w.Write((byte)Act.Delete);WritePos(w,selected.transform.position);w.Write(id);w.Write(0f);w.Write((byte)index);});
        }
        return false;
    }
    static bool MenuAction(System.Reflection.MethodBase __originalMethod,ContextMenuBehaviour __instance){
        if(LocalOnly())return true;
        var p=self.peers[0];
        if(!p.edit || (__originalMethod.Name=="DeleteAction" && !p.delete)){self.Log("Хост запретил это действие");__instance.Hide();return false;}
        if(__originalMethod.Name=="DeleteAction"){DeleteSelection();__instance.Hide();return false;}
        foreach(var selected in SelectionController.Main.SelectedObjects.ToArray()){
            if(!selected || !selected.rigidbody)continue;
            int id,index;
            if(!self.Address(selected.rigidbody,out id,out index))continue;
            Act a;
            switch(__originalMethod.Name){
                case "ActivateAction":a=Act.Use;break;
                case "WeightlessAction":a=Act.Weight;break;
                case "FreezeAction":a=Act.Freeze;break;
                case "IgniteAction":a=selected.OnFire?Act.Extinguish:Act.Ignite;break;
                default:a=Act.Delete;break;
            }
            self.Send(p,Op.Action,w=>{w.Write((byte)a);WritePos(w,selected.transform.position);w.Write(id);w.Write(0f);w.Write((byte)index);});
        }
        __instance.Hide();return false;
    }
    static bool WireDelete(WireBehaviour __instance){
        if(LocalOnly())return true;
        foreach(var pair in self.cables)if(pair.Value==__instance){
            if(!self.peers[0].edit || !self.peers[0].delete){self.Log("Хост отключил удаление");return false;}
            self.Send(self.peers[0],Op.Cable,w=>{w.Write(pair.Key);w.Write(false);});return false;
        }
        return true;
    }
    bool Address(Rigidbody2D body,out int id,out int i){
        id=i=0;if(!body)return true;
        foreach(var item in world.Values)for(int j=0;j<item.parts.Length;j++)
            if(item.parts[j].rb==body){id=item.id;i=j;return true;}
        return false;
    }
    static bool JointInput(ToolBehaviour __instance,AnchoredJoint2D __0){
        if(!self || !self.Active || self.building)return true;
        int kind=Array.IndexOf(tools,__instance.GetType());
        if(kind<0)return true;
        if(self.host){self.kinds[__0]=kind;return true;}
        var data=self.EncodeJoint(0,kind,__0,null);
        __0.enabled=false;Destroy(__0);
        if(!self.peers[0].edit)self.Log("Хост отключил изменение сцены");
        else if(data!=null)self.Send(self.peers[0],Op.Cable,w=>w.Write(data));
        return false;
    }
    byte[] EncodeJoint(int key,int kind,AnchoredJoint2D joint,WireBehaviour wire){
        int a,b,i,j;
        if(!Address(joint.attachedRigidbody,out a,out i)||!Address(joint.connectedBody,out b,out j)||a==0)return null;
        using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
            w.Write(key);w.Write(true);w.Write((byte)kind);
            w.Write(a);w.Write((byte)i);WritePos(w,joint.anchor);
            w.Write(b);w.Write((byte)j);WritePos(w,joint.connectedAnchor);
            var d=joint as DistanceJoint2D;var s=joint as SpringJoint2D;
            w.Write(d?d.distance:s?s.distance:0);w.Write(joint.enableCollision);
            if(wire){
                w.Write(wire.WireWidth);Color32 c=wire.WireColor;
                w.Write(c.r);w.Write(c.g);w.Write(c.b);w.Write(c.a);
            }
            return stream.ToArray();
        }
    }
    int Kind(WireBehaviour c){
        int k;if(kinds.TryGetValue(c.untypedJoint,out k))return k;
        var u=c as UseWireBehaviour;
        if(u)return (u.CanBreak?12:9)+Math.Min(2,(int)u.Channel);
        if(c is CopperWireBehaviour)return 2;
        if(c is EnergyWireBehaviour)return 3;
        if(c is BloodWireBehaviour)return 4;
        if(c is ChainBehaviour)return 5;
        if(c is FixedCableBehaviour)return 6;
        if(c is SpringCableBehaviour)return 7;
        if(c is RigidWireBehaviour)return 1;
        return c is CableBehaviour?0:-1;
    }
    void PublishCables(){
        foreach(var j in kinds.Keys.Where(x=>!x).ToArray())kinds.Remove(j);
        cables.Clear();
        foreach(var c in FindObjectsOfType<WireBehaviour>()){
            if(cables.Count>=512)break;
            if(!c.untypedJoint)continue;
            int kind=Kind(c),key=c.GetInstanceID();if(kind<0)continue;
            var data=EncodeJoint(key,kind,c.untypedJoint,c);if(data==null)continue;
            cables[key]=c;
            foreach(var p in peers)if(p.ready){
                byte[] old;
                if(p.sentWires.TryGetValue(key,out old)&&data.SequenceEqual(old))continue;
                if(Send(p,Op.Cable,w=>w.Write(data)))p.sentWires[key]=data;
            }
        }
        foreach(var p in peers)foreach(var key in p.sentWires.Keys.Where(x=>!cables.ContainsKey(x)).ToArray()){
            if(Send(p,Op.Cable,w=>{w.Write(key);w.Write(false);}))p.sentWires.Remove(key);
        }
    }
    Rigidbody2D ResolveBody(int id,int i){
        Item item;
        if(!world.TryGetValue(id,out item)||i>=item.parts.Length || !item.parts[i].phys)return null;
        return item.parts[i].rb;
    }
    void ReceiveCables(BinaryReader r,Peer sender=null){
        int key=r.ReadInt32();WireBehaviour prior;cables.TryGetValue(key,out prior);
        if(!r.ReadBoolean()){
            if(prior && (sender==null || sender.delete)){Destroy(prior);cables.Remove(key);}
            return;
        }
        int k=r.ReadByte();if(k>=tools.Length || (sender!=null && (key!=0 || cables.Count>=512)))return;
        var a=ResolveBody(r.ReadInt32(),r.ReadByte());var anchor=ReadPos(r);
        int target=r.ReadInt32();var b=ResolveBody(target,r.ReadByte());var end=ReadPos(r);
        float len=Wire.Number(r,20000);bool collision=r.ReadBoolean();
        if(!a || (target!=0&&!b) || a==b || len<0)return;
        if(prior && (!prior.untypedJoint || prior.untypedJoint.attachedRigidbody!=a || prior.untypedJoint.connectedBody!=b || Kind(prior)!=k)){
            Destroy(prior);cables.Remove(key);prior=null;
        }
        if(sender!=null){
            if(!a.GetComponent<PhysicalBehaviour>().Selectable || (b&&!b.GetComponent<PhysicalBehaviour>().Selectable))return;
            if(!b && (k==4 || k==2 || k==3 || (k>=9 && k<=14)))return;
            var pointA=(Vector2)a.transform.TransformPoint(anchor);var pointB=b?(Vector2)b.transform.TransformPoint(end):end;
            if(!Valid(pointA)||!Valid(pointB)|| (a.ClosestPoint(pointA)-pointA).sqrMagnitude>1 || (b && (b.ClosestPoint(pointB)-pointB).sqrMagnitude>1))return;
            len=Vector2.Distance(pointA,pointB);if(len>20000)return;
        }
        var c=prior?prior:BuildWire(k,a,b,anchor,end,len,collision);
        if(!c)return;
        if(sender!=null){cables[c.GetInstanceID()]=c;return;}
        cables[key]=c;
        float width=Wire.Number(r,1000);var color=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());
        c.WireWidth=Mathf.Clamp(width,.001f,100);c.WireColor=color;
        if(c.lineRenderer){c.SetThickness(c.WireWidth);c.SetColor(color);}
        var joint=c.untypedJoint;
        joint.anchor=anchor;joint.connectedAnchor=end;
        if(joint is DistanceJoint2D)((DistanceJoint2D)joint).distance=len;
        if(joint is SpringJoint2D)((SpringJoint2D)joint).distance=len;
    }
    WireBehaviour BuildWire(int k,Rigidbody2D a,Rigidbody2D b,Vector2 start,Vector2 end,float length,bool collision){
        var go=a.gameObject;var type=tools[k];
        var tool=(ToolBehaviour)gameObject.AddComponent(type);
        AnchoredJoint2D joint=null;WireBehaviour c=null;
        try{
            building=true;
            if(tool is FixedWireTool)joint=go.AddComponent<FixedJoint2D>();
            else if(tool is SpringJointWireTool)joint=go.AddComponent<SpringJoint2D>();
            else joint=go.AddComponent<DistanceJoint2D>();
            joint.autoConfigureConnectedAnchor=false;joint.connectedBody=b;
            joint.anchor=start;joint.connectedAnchor=end;joint.enableCollision=collision;
            var d=joint as DistanceJoint2D;var s=joint as SpringJoint2D;
            if(d){d.autoConfigureDistance=false;d.distance=length;d.maxDistanceOnly=true;}
            if(s){s.autoConfigureDistance=false;s.distance=length;}
            var before=go.GetComponents<WireBehaviour>();
            object[] args=tool is FixedWireTool?new object[]{joint,b?(Vector2)b.transform.TransformPoint(end):end}:new object[]{joint};
            AccessTools.Method(type,"OnJointCreate").Invoke(tool,args);
            c=go.GetComponents<WireBehaviour>().Except(before).FirstOrDefault();
            if(c){c.untypedJoint=joint;kinds[joint]=k;startingWires.Add(c);}
            return c;
        }catch(Exception e){Trace("wire "+type.Name+" "+e);return null;}
        finally{building=false;Destroy(tool);if(!c && joint)Destroy(joint);}
    }
}
}
