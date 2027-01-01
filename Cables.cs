using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using HarmonyLib;
namespace PPGO {
public sealed partial class Link {
    static readonly Type[] tools={typeof(CableWireTool),typeof(RigidWireTool),typeof(CopperWireTool),typeof(EnergyWireTool),
        typeof(BloodWireTool),typeof(ChainWireTool),typeof(FixedCableTool),typeof(SpringWireTool),typeof(StrongSpringWireTool),
        typeof(UseWireTool),typeof(RedUseWireTool),typeof(BlueUseWireTool),typeof(DestructibleUseWireTool),
        typeof(DestructibleRedUseWireTool),typeof(DestructibleBlueUseWireTool),typeof(DestructibleSpringWireTool),
        typeof(HeatPipeTool),typeof(RopeTool),typeof(WoodStrutTool),typeof(SteelBindingTool),typeof(WoodenBindingTool),typeof(BandageWireTool)};
    readonly Dictionary<int,WireBehaviour> cables=new Dictionary<int,WireBehaviour>();
    readonly Dictionary<AnchoredJoint2D,int> kinds=new Dictionary<AnchoredJoint2D,int>();
    bool building;
    ToolControllerBehaviour controller;
    ToolBehaviour CurrentTool(){
        if(!controller)controller=FindObjectOfType<ToolControllerBehaviour>();
        return controller?controller.CurrentTool:null;
    }
    void ClearCables(){
        if(!host)foreach(var link in links.Values)if(link)Destroy(link);
        links.Clear();traces.Clear();if(!host)foreach(var c in cables.Values)if(c)Destroy(c);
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
        foreach(var type in new[]{typeof(ActivationLinkTool),typeof(PhaseLinkTool)})
            Patch(type,"OnLinkCreate","LinkInput",new[]{typeof(Vector2),typeof(Vector2),typeof(PhysicalBehaviour),typeof(PhysicalBehaviour)});
        Patch(typeof(LinkDeviceBehaviour),"OnUserDelete","LinkDelete",Type.EmptyTypes);
        Patch(typeof(WireBehaviour),"OnDestroy","BeforeWireDestroy",Type.EmptyTypes);
        foreach(var m in tools.Select(t=>t.GetMethod("OnJointCreate",System.Reflection.BindingFlags.DeclaredOnly|System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic)).Where(m=>m!=null).Distinct())
            hooks.Patch(m,new HarmonyMethod(typeof(Link),m.GetParameters().Length==2?"FixedInput":"JointInput"));
        foreach(var name in new[]{"OnSelect","OnHold","OnFixedHold","OnDeselect"})
            Patch(typeof(DragTool),name,"LocalOnly",Type.EmptyTypes);
        Patch(typeof(ToolControllerBehaviour),"HandleIndirectInteraction","LocalOnly",Type.EmptyTypes);
        Patch(typeof(SelectionController),"UserDeleteSelection","DeleteSelection",Type.EmptyTypes);
        hooks.Patch(HarmonyLib.AccessTools.Method(typeof(SerialisedLayerBehaviour),"SetOrder",new[]{typeof(OptionalInt),typeof(OptionalInt)}),null,new HarmonyLib.HarmonyMethod(typeof(Link),"EditedLayer"));
        foreach(var name in new[]{"NoCollideAction","ActivateAction","FreezeAction","WeightlessAction","IgniteAction","DeleteAction"})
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
                case "NoCollideAction":a=Act.Collision;break;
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
        BodyAddress found;
        if(!addresses.TryGetValue(body,out found))return false;
        id=found.id;i=found.slot;return true;
    }
    static bool FixedInput(ToolBehaviour __instance,AnchoredJoint2D __0,Vector2 __1){
        return JointRequest(__instance,__0,__0.connectedBody?(Vector2)__0.connectedBody.transform.InverseTransformPoint(__1):__1);
    }
    static bool JointInput(ToolBehaviour __instance,AnchoredJoint2D __0){
        return JointRequest(__instance,__0,__0.connectedAnchor);
    }
    static bool JointRequest(ToolBehaviour __instance,AnchoredJoint2D __0,Vector2 visual){
        if(!self || !self.Active || self.building)return true;
        int kind=Array.IndexOf(tools,__instance.GetType());
        if(kind<0)return true;
        if(self.host){self.kinds[__0]=kind;return true;}
        var data=self.EncodeJoint(0,kind,__0,null,visual);
        __0.enabled=false;Destroy(__0);
        if(!self.peers[0].edit)self.Log("Хост отключил изменение сцены");
        else if(data!=null)self.Send(self.peers[0],Op.Cable,w=>w.Write(data));
        return false;
    }
    byte[] EncodeJoint(int key,int kind,AnchoredJoint2D joint,WireBehaviour wire,Vector2 visual=default(Vector2)){
        int a,b,i,j;
        if(!Address(joint.attachedRigidbody,out a,out i)||!Address(joint.connectedBody,out b,out j)||a==0)return null;
        using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
            w.Write(key);w.Write(true);w.Write((byte)kind);
            w.Write(a);w.Write((byte)i);WritePos(w,joint.anchor);
            w.Write(b);w.Write((byte)j);WritePos(w,joint.connectedAnchor);
            var d=joint as DistanceJoint2D;var s=joint as SpringJoint2D;
            w.Write(d?d.distance:s?s.distance:0);w.Write(joint.enableCollision);
            var fixedWire=wire as FixedJointWireBehaviour;
            WritePos(w,fixedWire?fixedWire.localRenderEndpoint:visual);
            if(wire){
                w.Write(wire.WireWidth);Color32 c=wire.WireColor;
                w.Write(c.r);w.Write(c.g);w.Write(c.b);w.Write(c.a);w.Write(wire.Invisible);
                w.Write(d && d.maxDistanceOnly);
                w.Write(s?Safe(s.frequency,1e6f):0);w.Write(s?Mathf.Clamp01(s.dampingRatio):0);
            }
            return stream.ToArray();
        }
    }
    int Kind(WireBehaviour c){
        int k;if(kinds.TryGetValue(c.untypedJoint,out k))return k;
        var u=c as UseWireBehaviour;
        if(u)return (u.CanBreak?12:9)+Math.Min(2,(int)u.Channel);
        if(c is HeatPipeBehaviour)return 16;
        if(c is RopeBehaviour)return 17;
        if(c is WoodStrutBehaviour)return 18;
        if(c is WoodenBindingBehaviour)return 20;
        if(c is SteelBindingBehaviour)return 19;
        if(c is AppliedBandageBehaviour)return 21;
        if(c is CopperWireBehaviour)return 2;
        if(c is EnergyWireBehaviour)return 3;
        if(c is BloodWireBehaviour)return 4;
        if(c is ChainBehaviour)return 5;
        if(c is FixedCableBehaviour)return 6;
        if(c is SpringCableBehaviour)return c.WireMaterialName=="DestructibleSpringCable"?15:((SpringCableBehaviour)c).SpringStrength>2?8:7;
        if(c is RigidWireBehaviour)return 1;
        return c is CableBehaviour?0:-1;
    }
    readonly Dictionary<int,LinkDeviceBehaviour> links=new Dictionary<int,LinkDeviceBehaviour>();
    static bool LinkDelete(LinkDeviceBehaviour __instance){
        if(LocalOnly())return true;
        foreach(var entry in self.links)if(entry.Value==__instance){
            var p=self.peers[0];if(p.edit && p.delete)self.Send(p,Op.Cable,w=>{w.Write(entry.Key);w.Write(false);});
            return false;
        }
        return true;
    }
    static bool LinkInput(LinkDeviceTool __instance,Vector2 __0,Vector2 __1,PhysicalBehaviour __2,PhysicalBehaviour __3){
        if(LocalOnly())return true;
        var p=self.peers[0];if(!p.edit)return false;
        var bytes=self.EncodeLink(0,__instance is ActivationLinkTool,__2,__3,__0,__1);
        if(bytes!=null)self.Send(p,Op.Cable,w=>w.Write(bytes));return false;
    }
    byte[] EncodeLink(int key,bool signal,PhysicalBehaviour first,PhysicalBehaviour other,Vector2 start,Vector2 end){
        int a,b,i,j;
        if(!first || !other || !Address(first.rigidbody,out a,out i) || !Address(other.rigidbody,out b,out j))return null;
        using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
            w.Write(key);w.Write(true);w.Write((byte)(signal?22:23));
            w.Write(a);w.Write((byte)i);WritePos(w,start);w.Write(b);w.Write((byte)j);WritePos(w,end);
            return stream.ToArray();
        }
    }
    void PublishLinks(){
        links.Clear();
        foreach(var link in FindObjectsOfType<LinkDeviceBehaviour>()){
            if(links.Count>=MaxLinks)break;
            if(!(link is ActivationLinkBehaviour || link is PhaseLinkBehaviour))continue;
            int key=link.GetInstanceID();
            var data=EncodeLink(key,link is ActivationLinkBehaviour,link.GetComponent<PhysicalBehaviour>(),link.Other,link.LocalOffset,link.OtherLocalOffset);
            if(data==null)continue;
            links[key]=link;
            foreach(var p in peers)if(p.ready){
                byte[] old;
                if(p.sentWires.TryGetValue(key,out old)&&data.SequenceEqual(old))continue;
                if(Send(p,Op.Cable,w=>w.Write(data)))p.sentWires[key]=data;
            }
        }
    }
    void PublishCables(){Bulk(PublishCableRecords);}
    readonly HashSet<int> wiredItems=new HashSet<int>();
    void RememberWired(Rigidbody2D rb){
        BodyAddress addr;
        if(rb && addresses.TryGetValue(rb,out addr))wiredItems.Add(addr.id);
    }
    void PublishCableRecords(){
        wiredItems.Clear();
        foreach(var j in kinds.Keys.Where(x=>!x).ToArray())kinds.Remove(j);
        cables.Clear();
        foreach(var c in FindObjectsOfType<WireBehaviour>()){
            if(cables.Count>=MaxCables)break;
            if(!c.untypedJoint)continue;
            int kind=Kind(c),key=c.GetInstanceID();if(kind<0)continue;
            var data=EncodeJoint(key,kind,c.untypedJoint,c);if(data==null)continue;
            cables[key]=c;
            RememberWired(c.untypedJoint.attachedRigidbody);RememberWired(c.untypedJoint.connectedBody);
            foreach(var p in peers)if(p.ready){
                byte[] old;
                if(p.sentWires.TryGetValue(key,out old)&&data.SequenceEqual(old))continue;
                if(Send(p,Op.Cable,w=>w.Write(data)))p.sentWires[key]=data;
            }
        }
        PublishLinks();
        foreach(var p in peers)foreach(var key in p.sentWires.Keys.Where(x=>!cables.ContainsKey(x) && !links.ContainsKey(x)).ToArray()){
            if(Send(p,Op.Cable,w=>{w.Write(key);w.Write(false);}))p.sentWires.Remove(key);
        }
    }
    Rigidbody2D ResolveBody(int id,int i){
        Item item;
        if(!world.TryGetValue(id,out item)||i>=item.parts.Length || !item.parts[i].phys)return null;
        return item.parts[i].rb;
    }
    bool wiresDirty;
    void UpdateConnected(){
        if(!wiresDirty)return;
        if(leadIds.Count!=0)ClearLead();
        wiresDirty=false;wiredItems.Clear();
        foreach(var c in cables.Values)if(c && c.untypedJoint){
            RememberWired(c.untypedJoint.attachedRigidbody);RememberWired(c.untypedJoint.connectedBody);
        }
    }
    void ReceiveCables(BinaryReader r,Peer sender=null){
        if(sender==null)wiresDirty=true;
        int key=r.ReadInt32();WireBehaviour prior;cables.TryGetValue(key,out prior);
        if(!r.ReadBoolean()){
            LinkDeviceBehaviour link;
            if(links.TryGetValue(key,out link) && (sender==null || sender.delete)){if(link)Destroy(link);links.Remove(key);}
            if(sender==null || sender.delete){if(prior)Destroy(prior);cables.Remove(key);}
            return;
        }
        int k=r.ReadByte();if(k>23 || (sender!=null && (key!=0 || (k<22 && cables.Count>=MaxCables))))return;
        var a=ResolveBody(r.ReadInt32(),r.ReadByte());var anchor=ReadPos(r);
        int target=r.ReadInt32();var b=ResolveBody(target,r.ReadByte());var end=ReadPos(r);
        if(k>=22){
            if(!a || !b || a==b || (sender!=null && (key!=0 || links.Count>=MaxLinks)))return;
            var first=a.GetComponent<PhysicalBehaviour>();var second=b.GetComponent<PhysicalBehaviour>();
            if(sender!=null && (!first.Selectable || !second.Selectable ||
                (a.ClosestPoint(a.transform.TransformPoint(anchor))-(Vector2)a.transform.TransformPoint(anchor)).sqrMagnitude>1 ||
                (b.ClosestPoint(b.transform.TransformPoint(end))-(Vector2)b.transform.TransformPoint(end)).sqrMagnitude>1))return;
            LinkDeviceBehaviour link;
            if(sender==null && links.TryGetValue(key,out link) && link)Destroy(link);
            link=k==22?(LinkDeviceBehaviour)a.gameObject.AddComponent<ActivationLinkBehaviour>():a.gameObject.AddComponent<PhaseLinkBehaviour>();
            link.Other=second;link.LocalOffset=anchor;link.OtherLocalOffset=end;
            link.Invisible=ToolWheelBehaviour.Instance.ToolVisibility==(Visibility)1;
            links[sender==null?key:link.GetInstanceID()]=link;if(sender!=null)RememberUndo(new ObjectCreationAction(link));return;
        }
        float len=Wire.Number(r,20000);bool collision=r.ReadBoolean();var visual=ReadPos(r);bool fixedWire=k==6 || k==19 || k==20;
        if(!a || (target!=0&&!b) || (a==b && k!=21) || len<0)return;
        if(prior && (!prior.untypedJoint || prior.untypedJoint.attachedRigidbody!=a || prior.untypedJoint.connectedBody!=b || Kind(prior)!=k)){
            Destroy(prior);cables.Remove(key);prior=null;
        }
        if(sender!=null){
            if(!a.GetComponent<PhysicalBehaviour>().Selectable || (b&&!b.GetComponent<PhysicalBehaviour>().Selectable))return;
            if(!b && (k==16 || k==4 || k==2 || k==3 || (k>=9 && k<=14)))return;
            var endpoint=fixedWire?visual:end;
            var pointA=(Vector2)a.transform.TransformPoint(anchor);var pointB=b?(Vector2)b.transform.TransformPoint(endpoint):endpoint;
            // Guest clicks on the background are world positions. Vanilla fixed wires
            // render them in the source body's space, independently of the physics anchor.
            if(fixedWire){
                end=b?(Vector2)b.transform.InverseTransformPoint(pointA):pointA;
                if(!b){
                    visual=a.transform.InverseTransformPoint(pointB);
                    if(!Valid(visual))return;
                }
            }
            if(!Valid(pointA)||!Valid(pointB)|| (a.ClosestPoint(pointA)-pointA).sqrMagnitude>1 || (b && (b.ClosestPoint(pointB)-pointB).sqrMagnitude>1))return;
            len=Vector2.Distance(pointA,pointB);if(len>20000)return;
        }
        var c=prior?prior:BuildWire(k,a,b,anchor,end,len,collision);
        if(!c)return;
        if(c is FixedJointWireBehaviour)((FixedJointWireBehaviour)c).localRenderEndpoint=visual;
        if(sender!=null){cables[c.GetInstanceID()]=c;RememberUndo(new ObjectCreationAction(c));return;}
        cables[key]=c;
        float width=Wire.Number(r,1000);var color=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());
        c.Invisible=r.ReadBoolean();c.WireWidth=Mathf.Clamp(width,.001f,100);c.WireColor=color;
        if(c.lineRenderer){c.SetThickness(c.WireWidth);c.SetColor(color);}
        var joint=c.untypedJoint;
        joint.enableCollision=collision;joint.anchor=anchor;joint.connectedAnchor=end;
        bool slack=r.ReadBoolean();float freq=Wire.Number(r,1e6f),damping=Wire.Number(r,1);
        var distance=joint as DistanceJoint2D;var spring=joint as SpringJoint2D;
        if(distance){distance.distance=len;distance.maxDistanceOnly=slack;}
        if(spring){if(c is SpringCableBehaviour)((SpringCableBehaviour)c).SpringStrength=Mathf.Max(0,freq);spring.distance=len;spring.frequency=Mathf.Max(0,freq);spring.dampingRatio=Mathf.Clamp01(damping);}
    }
    WireBehaviour BuildWire(int k,Rigidbody2D a,Rigidbody2D b,Vector2 start,Vector2 end,float length,bool collision){
        var go=a.gameObject;var type=tools[k];
        var owner=gameObject.activeInHierarchy?gameObject:scene.gameObject;
        var tool=(ToolBehaviour)owner.AddComponent(type);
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
