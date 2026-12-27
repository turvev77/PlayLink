using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace PlayLink {
public sealed partial class Link {
    readonly Dictionary<uint,byte[][]> pendingFrames=new Dictionary<uint,byte[][]>();
    uint lastApplied;
    void CollectFrame(BinaryReader r){
        uint n=r.ReadUInt32();int j=r.ReadByte(),total=r.ReadByte();
        if(j>=total || total>64 || !Wire.Newer(lastApplied,n))return;
        byte[][] slots;
        if(!pendingFrames.TryGetValue(n,out slots)){
            if(pendingFrames.Count>=4)pendingFrames.Remove(pendingFrames.Keys.OrderBy(x=>unchecked(x-lastApplied)).First());
            pendingFrames[n]=slots=new byte[total][];
        }
        if(slots.Length!=total)return;
        slots[j]=r.ReadBytes((int)(r.BaseStream.Length-r.BaseStream.Position));
        if(slots.Any(x=>x==null))return;
        foreach(var buf in slots)using(var part=new BinaryReader(new MemoryStream(buf)))Pose(n,part);
        lastApplied=n;
        foreach(var k in pendingFrames.Keys.Where(x=>!Wire.Newer(n,x)).ToArray())pendingFrames.Remove(k);
    }
    float clockNext,turnInput;
    bool applyingClock,lastPause,lastSlow;
    static bool PauseInput(){return ClockInput(false);}
    static bool SlowInput(){return ClockInput(true);}
    static bool ClockInput(bool slow){
        if(!self || !self.Guest || self.applyingClock)return true;
        var p=self.peers[0];
        if(p.ready && !self.open && self.menuItem==null)self.Send(p,Op.Clock,w=>w.Write(slow));
        return false;
    }
    void SendClockIfChanged(){
        if(clockNext<=Now || lastPause!=scene.Paused || lastSlow!=scene.SlowMotion)BroadcastClock();
    }
    void BroadcastClock(){
        lastPause=scene.Paused;lastSlow=scene.SlowMotion;clockNext=Now+1;
        All(Op.Time,w=>{w.Write(lastPause);w.Write(lastSlow);});
    }
    void ReadClock(BinaryReader r){
        bool pause=r.ReadBoolean(),slow=r.ReadBoolean();
        applyingClock=true;
        try{
            if(scene.Paused!=pause)scene.TogglePaused();
            if(scene.SlowMotion!=slow)scene.ToggleSlowmotion();
        }finally{applyingClock=false;}
    }
    void Release(Peer p){
        if(p.spring){p.spring.enabled=false;Destroy(p.spring);}
        p.spring=null;p.held=null;p.turn=0;
    }
    void BeginGrab(Peer p,Vector2 pos){
        var s=p.spring=p.held.gameObject.AddComponent<TargetJoint2D>();
        s.autoConfigureTarget=false;s.anchor=p.held.transform.InverseTransformPoint(pos);
        s.target=pos;s.maxForce=Mathf.Clamp(p.held.mass*500,50,1e8f);
        s.frequency=6;s.dampingRatio=.85f;
    }
    void MoveGrabs(){
        foreach(var p in peers){
            if(!p.held || !p.spring || !p.edit || Now-p.lastPointer>.65f){Release(p);continue;}
            var rb=p.held;
            p.spring.target=CursorAt(p);
            if(!scene.Paused && rb.bodyType==RigidbodyType2D.Dynamic){
                if(p.turn!=0)rb.angularVelocity=p.turn;
                continue;
            }
            Vector2 pivot=rb.transform.TransformPoint(p.spring.anchor);
            float angle=p.turn*Time.unscaledDeltaTime;
            if(angle==0 && p.pointer==pivot)continue;
            var group=new HashSet<Rigidbody2D>{rb};
            var joints=world.Values.SelectMany(x=>x.parts).Where(b=>b.rb).SelectMany(b=>b.rb.GetComponents<Joint2D>())
                .Where(j=>j && j.enabled && j.connectedBody && j.attachedRigidbody).ToArray();
            int before;
            do{
                before=group.Count;
                foreach(var j in joints){
                    if(group.Contains(j.attachedRigidbody))group.Add(j.connectedBody);
                    if(group.Contains(j.connectedBody))group.Add(j.attachedRigidbody);
                }
            }while(group.Count!=before);
            var q=Quaternion.Euler(0,0,angle);
            var poses=group.Select(b=>new {body=b,pos=p.pointer+(Vector2)(q*(b.position-pivot)),rot=b.rotation+angle}).ToArray();
            foreach(var pose in poses){pose.body.position=pose.pos;pose.body.rotation=pose.rot;}
        }
    }
    Item menuItem;
    int menuIndex;
    bool menuEdit,menuDelete;
    Rect menuRect;
    Vector2 menuOrigin;
    string degrees="";
    static Vector2 MouseGui(){return new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y);}
    void ReadContext(BinaryReader r){
        int id=r.ReadInt32(),index=r.ReadByte();
        bool edit=r.ReadBoolean(),del=r.ReadBoolean();
        Item obj;
        if(open || drag || !world.TryGetValue(id,out obj) || index>=obj.parts.Length)return;
        menuItem=obj;menuIndex=index;menuEdit=edit;menuDelete=del;
        degrees=obj.parts[index].networkTemp.ToString("0.##",CultureInfo.InvariantCulture);
        menuRect=new Rect(Mathf.Clamp(menuOrigin.x,0,Screen.width-300),Mathf.Clamp(menuOrigin.y,0,Screen.height-340),300,340);
    }
    void ContextGUI(){
        if(menuItem==null || !Guest)return;
        var obj=menuItem;var b=obj.parts[menuIndex];
        if(!obj.root || !b.rb || !world.ContainsKey(obj.id)){menuItem=null;return;}
        GUI.BeginGroup(menuRect);
        Box(0,0,300,340,new Color(.057f,.081f,.12f,.99f));Box(0,0,300,3,mint);
        TextAt(12,6,230,obj.asset,17,true);
        if(Btn(248,6,40,"×",false))menuItem=null;
        TextAt(12,44,275,"Температура   "+b.networkTemp.ToString("0.##")+" °C",15,false);
        bool old=GUI.enabled;GUI.enabled=menuEdit;
        degrees=GUI.TextField(new Rect(12,82,132,34),degrees,12);
        float value;Act? action=null;
        bool ok=float.TryParse(degrees.Replace(',','.'),NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out value) && value>=-273.15f && value<=1000000;
        GUI.enabled=menuEdit && ok;
        if(Btn(154,81,134,"Задать °C",true))action=Act.Heat;
        GUI.enabled=menuEdit;
        if(Btn(12,124,132,"Активировать",false))action=Act.Use;
        if(Btn(154,124,134,"Фиксация",false))action=Act.Freeze;
        if(Btn(12,166,132,"Поджечь",false))action=Act.Ignite;
        if(Btn(154,166,134,"Потушить",false))action=Act.Extinguish;
        if(Btn(12,208,132,"+15°",false))action=Act.RotateL;
        if(Btn(154,208,134,"−15°",false))action=Act.RotateR;
        if(Btn(12,250,132,"Невесомость",false))action=Act.Weight;
        GUI.enabled=menuEdit && b.machine;
        if(Btn(154,250,134,"Починить",false))action=Act.Repair;
        GUI.enabled=menuEdit && menuDelete;
        if(Btn(12,292,276,menuEdit?"Удалить объект":"Только просмотр",false))action=Act.Delete;
        GUI.enabled=old;GUI.EndGroup();
        if(action.HasValue){
            Send(peers[0],Op.Action,w=>{w.Write((byte)action.Value);WritePos(w,b.rb.transform.position);w.Write(obj.id);w.Write(action.Value==Act.Heat?value:0f);});
            menuItem=null;
        }
    }
}
}
