using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace PlayLink {
public sealed partial class Link {
    readonly Dictionary<uint,byte[][]> pendingFrames=new Dictionary<uint,byte[][]>();
    readonly Dictionary<uint,byte[]> repair=new Dictionary<uint,byte[]>();
    int recoveredTicks,skippedTicks;
    void DiscardFrame(uint n){
        if(pendingFrames.Remove(n))skippedTicks++;
        repair.Remove(n);
    }
    uint lastApplied;
    void CollectFrame(BinaryReader r){
        uint n=r.ReadUInt32();int j=r.ReadByte(),total=r.ReadByte();
        if(total==0 || j>total || total>64 || !Wire.Newer(lastApplied,n))return;
        byte[][] slots;
        if(!pendingFrames.TryGetValue(n,out slots)){
            if(pendingFrames.Count>=4)DiscardFrame(pendingFrames.Keys.OrderBy(x=>unchecked(x-lastApplied)).First());
            pendingFrames[n]=slots=new byte[total][];
        }
        if(slots.Length!=total)return;
        var partData=r.ReadBytes((int)(r.BaseStream.Length-r.BaseStream.Position));
        if(j==total)repair[n]=partData;else slots[j]=partData;
        if(slots.Any(x=>x==null)){
            byte[] extra;
            if(!repair.TryGetValue(n,out extra) || !Wire.Recover(slots,extra))return;
            recoveredTicks++;
        }
        foreach(var buf in slots)using(var part=new BinaryReader(new MemoryStream(buf)))Pose(n,part);
        lastApplied=n;pendingFrames.Remove(n);repair.Remove(n);
        foreach(var k in pendingFrames.Keys.Where(x=>!Wire.Newer(n,x)).ToArray())DiscardFrame(k);
    }
    float clockNext,turnInput;
    bool applyingClock,lastPause,lastSlow;
    static bool PauseInput(){return ClockInput(false);}
    static bool SlowInput(){return ClockInput(true);}
    static bool ClockInput(bool slow){
        if(!self || !self.Guest || self.applyingClock)return true;
        var p=self.peers[0];
        if(p.ready && p.edit && !self.open)self.Send(p,Op.Clock,w=>w.Write(slow));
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
}
}
