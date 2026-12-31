using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using HarmonyLib;
namespace PPGO {
public sealed partial class Link {
    Peer author;
    class Sketch {
        public float until;public int[] ids;public bool wire;public Vector2 a,b;
    }
    readonly Dictionary<ulong,Sketch> sketches=new Dictionary<ulong,Sketch>();
    float nextPreview;
    Clipboard offered;
    void PatchBuilding(){
        Patch(typeof(ObjectStateConverter),"Convert","ClipboardInput",new[]{typeof(IEnumerable<ObjectState>),typeof(Vector3),typeof(bool)});
        Patch(typeof(UndoControllerBehaviour),"Undo","UndoInput",Type.EmptyTypes);
        Patch(typeof(UndoControllerBehaviour),"RegisterAction","RecordAction",new[]{typeof(IUndoableAction)});
    }
    static bool ClipboardInput(IEnumerable<ObjectState> __0,Vector3 __1,bool __2,ref GameObject[] __result){
        if(LocalOnly() || !ClipboardControllerBehaviour.Main)return true;
        var copy=ClipboardControllerBehaviour.Main.ObjectStateInClipboard;
        if(copy==null || !ReferenceEquals(copy.States,__0))return true;
        __result=new GameObject[0];
        if(self.peers[0].ready && !self.typing && !self.open)self.UploadLayout(new Contraption(copy.States),__2,__1,false);
        return false;
    }
    static bool RecordAction(IUndoableAction __0){
        if(!self || !self.Active)return true;
        if(self.Guest && (self.building || __0 is PasteLoadAction))return false;
        if(self.author==null)return true;
        if(!self.building)self.RememberUndo(__0);
        return false;
    }
    void RememberUndo(IUndoableAction action){
        if(author==null)return;
        if(author.undo.Count>=100)author.undo.RemoveAt(0);
        author.undo.Add(action);
    }
    static bool UndoInput(){
        if(LocalOnly())return true;
        if(!self.typing && self.peers[0].ready)self.Send(self.peers[0],Op.Undo);
        return false;
    }
    void PersonalUndo(Peer p){
        while(p.undo.Count>0){
            int i=p.undo.Count-1;var a=p.undo[i];p.undo.RemoveAt(i);
            if(!a.IsValid())continue;
            a.Undo();scanAt=0;nextWires=0;return;
        }
        Send(p,Op.Feedback,w=>w.Write("Нет действий для отмены"));
    }
    int[] SelectedIds(int limit){
        var selected=new HashSet<int>();
        if(SelectionController.Main!=null)foreach(var x in SelectionController.Main.SelectedObjects){
            int id,slot;
            if(x && Address(x.rigidbody,out id,out slot) && id!=0)selected.Add(id);
            if(selected.Count>=limit)break;
        }
        return selected.ToArray();
    }
    void PublishPreview(){
        if(Now<nextPreview || peers.Count==0)return;
        nextPreview=Now+.08f;
        var ids=SelectedIds(24);var tool=CurrentTool();LineRenderer line=null;
        if(tool is FixedWireTool || tool is DistanceWireTool || tool is SpringJointWireTool)
            {
                var field=AccessTools.Field(tool.GetType(),"lineRenderer");
                if(field!=null)line=field.GetValue(tool) as LineRenderer;
            }
        bool wire=line && line.enabled && line.gameObject.activeInHierarchy && line.positionCount>=2 && Input.GetMouseButton(0);
        if(!wire && ids.Length==0)return;
        var v=new Sketch{ids=ids,wire=wire};
        if(wire){
            v.a=line.GetPosition(0);v.b=line.GetPosition(line.positionCount-1);
            if(!line.useWorldSpace){v.a=line.transform.TransformPoint(v.a);v.b=line.transform.TransformPoint(v.b);}
            if(!Valid(v.a)||!Valid(v.b))return;
        }
        foreach(var p in peers)if(p.ready)SendPreview(p,v,0);
    }
    void SendPreview(Peer p,Sketch v,ulong source){
        Send(p,Op.Preview,w=>{w.Write(source);w.Write((byte)v.ids.Length);foreach(int id in v.ids)w.Write(id);
            w.Write(v.wire);if(v.wire){WritePos(w,v.a);WritePos(w,v.b);}},true);
    }
    void ReadPreview(Peer p,BinaryReader r){
        if(Now<p.previewDue && host)return;p.previewDue=Now+.04f;
        ulong source=r.ReadUInt64();if(host)source=p.id;
        int n=r.ReadByte();if(n>24 || (!sketches.ContainsKey(source)&&sketches.Count>=8))return;
        var v=new Sketch{until=Now+.32f,ids=new int[n]};
        for(int i=0;i<n;i++)v.ids[i]=r.ReadInt32();
        if(v.wire=r.ReadBoolean()){v.a=ReadPos(r);v.b=ReadPos(r);}
        sketches[source]=v;
        if(host)foreach(var other in peers)if(other!=p && other.ready)SendPreview(other,v,source);
    }
    Vector2 ScreenPoint(Vector2 pos){
        Vector3 screen=scene.camera.WorldToScreenPoint(pos);return new Vector2(screen.x,Screen.height-screen.y);
    }
    void Stroke(Vector2 a,Vector2 b){
        var matrix=GUI.matrix;var delta=b-a;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,a);
        GUI.DrawTexture(new Rect(a.x,a.y,delta.magnitude,2),Texture2D.whiteTexture);GUI.matrix=matrix;
    }
    void DrawBuilding(){
        if(Event.current.type!=EventType.Repaint)return;
        var old=GUI.color;GUI.color=new Color(.18f,.92f,1,.75f);
        foreach(var v in sketches.Values)if(v.until>Now){
            if(v.wire)Stroke(ScreenPoint(v.a),ScreenPoint(v.b));
            foreach(int id in v.ids){
                Item item;if(!world.TryGetValue(id,out item)||!item.root)continue;
                var bounds=new Bounds(item.root.transform.position,Vector3.zero);
                foreach(var part in item.parts)if(part.rb){
                    var c=part.rb.GetComponent<Collider2D>();if(c)bounds.Encapsulate(c.bounds);
                }
                var a=ScreenPoint(bounds.min);var b=ScreenPoint(bounds.max);
                var c1=new Vector2(a.x,b.y);var c2=new Vector2(b.x,a.y);
                Stroke(a,c1);Stroke(c1,b);Stroke(b,c2);Stroke(c2,a);
            }
        }
        GUI.color=old;
    }
    void ShareSelection(){
        var ids=SelectedIds(Wire.MaxObjects);
        if(ids.Length==0){Log("Сначала выделите постройку");return;}
        foreach(var p in peers)if(p.ready)SendSelection(p,ids);
        CloseNetwork();
    }
    void SendSelection(Peer p,int[] ids){
        for(int i=0;i<ids.Length;i+=240){
            int end=Math.Min(ids.Length,i+240);
            if(!Send(p,Op.Share,w=>{w.Write((ushort)i);w.Write((ushort)ids.Length);
                for(int j=i;j<end;j++)w.Write(ids[j]);}))break;
        }
    }
    void ReadSelection(Peer p,BinaryReader r){
        int offset=r.ReadUInt16(),total=r.ReadUInt16();
        if(total<1 || total>Wire.MaxObjects || offset>=total)return;
        if(offset==0){
            if(Now<p.nextShare)return;
            p.nextShare=Now+3;p.share=new List<int>();p.shareTotal=total;
        }
        if(p.share==null || p.shareTotal!=total || p.share.Count!=offset)return;
        int n=Math.Min(total-offset,240);
        if(r.BaseStream.Length-r.BaseStream.Position!=n*4){p.share=null;return;}
        for(int i=0;i<n;i++)p.share.Add(r.ReadInt32());
        if(p.share.Count!=total)return;
        var ids=p.share.ToArray();p.share=null;
        if(ids.Distinct().Count()!=total || ids.Any(id=>!world.ContainsKey(id)||!world[id].root))return;
        var pieces=ids.SelectMany(id=>world[id].parts).Where(b=>b.phys).Select(b=>b.phys).ToArray();
        if(pieces.Length==0)return;
        try{
            // The selection-based constructor ignores its argument for States and changes the live outline.
            var center=pieces[0].transform.position;
            var states=ObjectStateConverter.Convert(ids.Select(id=>world[id].root).ToArray(),center);
            if(states.Length!=ids.Length)return;
            offered=new Clipboard(states,ContraptionOutlineSerialiser.GenerateOutline(pieces,center));
            Log("Получена постройка · Esc → multiplayer → saves → copy shared build");
            if(host)foreach(var other in peers)if(other!=p && other.ready)SendSelection(other,ids);
        }catch(Exception e){Logger.LogWarning(e.Message);}
    }
    void AcceptSelection(){
        if(offered==null)return;
        ClipboardControllerBehaviour.Main.ObjectStateInClipboard=offered;SpawnableOutlineBehaviour.Instance.SetOutline(offered.Outline);offered=null;CloseNetwork();
        Log("Постройка в буфере обмена");
    }
}
}
