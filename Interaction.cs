using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    readonly Dictionary<uint,byte[][]> pendingFrames=new Dictionary<uint,byte[][]>();
    readonly Dictionary<uint,byte[][]> repair=new Dictionary<uint,byte[][]>();
    int recoveredTicks,skippedTicks,lossCount;
    float lossWindow;
    void DiscardFrame(uint n){
        if(pendingFrames.Remove(n)){
            skippedTicks++;
            if(Now-lossWindow>2){lossWindow=Now;lossCount=0;}
            if(++lossCount>=3 && Guest)peers[0].warningUntil=Now+3;
        }
        repair.Remove(n);
    }
    readonly Wire.Playback playback=new Wire.Playback();
    float playbackScale;
    uint lastApplied;
    void CollectFrame(BinaryReader r){
        uint n=r.ReadUInt32();int j=r.ReadUInt16(),total=r.ReadUInt16();
        if(total==0 || j>=total+Wire.Groups(total) || total>288 || !Wire.Newer(lastApplied,n))return;
        float sent=Wire.Number(r,1e8f),period=Wire.Number(r,1),scale=Wire.Number(r,10);
        if(scale<0 || sent<0 || period<.01f || period>.5f)return;
        byte[][] slots;
        if(!pendingFrames.TryGetValue(n,out slots)){
            if(pendingFrames.Count>=4)DiscardFrame(pendingFrames.Keys.OrderBy(x=>unchecked(x-lastApplied)).First());
            pendingFrames[n]=slots=new byte[total][];
        }
        if(slots.Length!=total)return;
        var partData=r.ReadBytes((int)(r.BaseStream.Length-r.BaseStream.Position));
        if(j>=total){
            byte[][] parity;
            if(!repair.TryGetValue(n,out parity))repair[n]=parity=new byte[Wire.Groups(total)][];
            parity[j-total]=partData;
        }else slots[j]=partData;
        if(slots.Any(x=>x==null)){
            byte[][] extra;
            if(!repair.TryGetValue(n,out extra) || !Wire.Restore(slots,extra))return;
            recoveredTicks++;
        }
        playbackScale=scale;
        playback.Accept(sent,Now,period,peers[0].jitter,drag && scene && !scene.Paused);
        foreach(var buf in slots)using(var part=new BinaryReader(new MemoryStream(buf))){
            if(buf.Length<1)throw new InvalidDataException();
            if(buf[0]!=0){Pose(n,part);continue;}
            part.ReadByte();var plain=Wire.Expand(part,part.ReadUInt16());
            using(var decoded=new BinaryReader(new MemoryStream(plain)))Pose(n,decoded);
        }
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
    float lastAmbient,localAmbient;
    MapConfig adjustedMap;
    void RestoreAmbient(){
        var map=adjustedMap;adjustedMap=null;
        if(!map || map!=MapConfig.Instance || map.Settings==null)return;
        map.Settings.Ambient_temperature=localAmbient;
        map.ApplySettings(map.Settings);
    }
    void SendClockIfChanged(){
        if(clockNext<=Now || lastPause!=scene.Paused || lastSlow!=scene.SlowMotion || lastAmbient!=PhysicalBehaviour.AmbientTemperature)BroadcastClock();
    }
    void BroadcastClock(){
        lastPause=scene.Paused;lastSlow=scene.SlowMotion;clockNext=Now+1;
        lastAmbient=PhysicalBehaviour.AmbientTemperature;
        All(Op.Time,w=>{w.Write(lastPause);w.Write(lastSlow);w.Write(Safe(lastAmbient,1000000));});
    }
    void ReadClock(BinaryReader r){
        bool pause=r.ReadBoolean(),slow=r.ReadBoolean();
        float temperature=Wire.Number(r,1000000);
        var map=MapConfig.Instance;
        if(map && map.Settings!=null && (map.Settings.Ambient_temperature!=temperature || PhysicalBehaviour.AmbientTemperature!=temperature)){
            if(adjustedMap!=map){adjustedMap=map;localAmbient=map.Settings.Ambient_temperature;}
            map.Settings.Ambient_temperature=temperature;
            map.ApplySettings(map.Settings);
        }
        applyingClock=true;
        try{
            if(scene.Paused!=pause)scene.TogglePaused();
            if(scene.SlowMotion!=slow)scene.ToggleSlowmotion();
        }finally{applyingClock=false;}
    }
    float rotationRamp;
    void Release(Peer p){
        if(p.grip)p.grip.enabled=false;
        if(p.hand)Destroy(p.hand.gameObject);
        p.hand=null;p.grip=null;p.held=null;p.turn=0;p.holdingAngle=false;
    }
    static bool Movable(Rigidbody2D body){
        return body && body.simulated && body.bodyType==RigidbodyType2D.Dynamic &&
            !body.GetComponent<FreezeBehaviour>() && body.constraints!=RigidbodyConstraints2D.FreezeAll;
    }
    static bool CanTurn(Rigidbody2D body){
        return Movable(body) && (body.constraints & RigidbodyConstraints2D.FreezeRotation)==0;
    }
    void ToggleFreeze(Part part){
        var body=part.rb;var frozen=body.GetComponent<FreezeBehaviour>();
        if(!frozen && body.bodyType!=RigidbodyType2D.Dynamic)return;
        foreach(var player in peers)if(player.held==body)Release(player);
        if(frozen){
            Destroy(frozen);
            body.gameObject.BroadcastMessage("OnUserUnfreeze",SendMessageOptions.DontRequireReceiver);
        }else{
            body.gameObject.AddComponent<FreezeBehaviour>();
            body.gameObject.BroadcastMessage("OnUserFreeze",SendMessageOptions.DontRequireReceiver);
        }
        part.detailDue=part.resend=0;
    }
    void BeginGrab(Peer p,Vector2 pos){
        var h=p.hand=new GameObject("PPGO Drag").AddComponent<Rigidbody2D>();
        h.position=pos;h.transform.position=pos;h.gravityScale=0;h.freezeRotation=true;
        h.mass=Mathf.Max(.0001f,p.held.mass*10);h.drag=150;h.angularDrag=150;
        var j=p.grip=h.gameObject.AddComponent<HingeJoint2D>();
        j.autoConfigureConnectedAnchor=false;j.anchor=Vector2.zero;j.useMotor=false;
        j.connectedBody=p.held;j.connectedAnchor=p.held.transform.InverseTransformPoint(pos);
    }
    void FixedUpdate(){
        if(!host || !scene || scene.Paused)return;
        foreach(var p in peers){
            if(!p.hand || !p.grip || !p.held || !p.edit || Now-p.lastPointer>.65f)continue;
            if(!Movable(p.held)){Release(p);continue;}
            if((p.pointer-p.hand.position).sqrMagnitude<1)p.hand.velocity*=.9f;
            if(!CanTurn(p.held)){p.grip.useMotor=false;continue;}
            if(p.turn!=0)p.holdingAngle=true;
            if(p.holdingAngle){
                var motor=p.grip.motor;motor.maxMotorTorque=1000;motor.motorSpeed=p.turn;
                p.grip.motor=motor;p.grip.useMotor=true;
            }
        }
    }
    void MoveGrabs(){
        foreach(var p in peers){
            if(!Movable(p.held) || !p.hand || !p.grip || !p.edit || Now-p.lastPointer>.65f){Release(p);continue;}
            var rb=p.held;
            if(scene.Paused && peers.TakeWhile(other=>other!=p).Any(other=>other.held==rb)){Release(p);continue;}
            if(!scene.Paused){
                p.hand.AddForce((p.pointer-p.hand.position)*(Time.deltaTime*60*1950*p.hand.mass));
                continue;
            }
            Vector2 pivot=rb.transform.TransformPoint(p.grip.connectedAnchor);
            p.hand.position=p.pointer;p.hand.velocity=Vector2.zero;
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
            // Paused transforms bypass the physics solver. Never translate a fixed anchor
            // indirectly, or pull a connected assembly apart by moving only one side.
            if(group.Any(body=>!Movable(body) || (body.constraints & RigidbodyConstraints2D.FreezePosition)!=0 ||
                (angle!=0 && !CanTurn(body)))){Release(p);continue;}
            var q=Quaternion.Euler(0,0,angle);
            var poses=group.Select(b=>new {body=b,pos=p.pointer+(Vector2)(q*(b.position-pivot)),rot=b.rotation+angle}).ToArray();
            foreach(var pose in poses){pose.body.position=pose.pos;pose.body.rotation=pose.rot;}
        }
    }
}
}
