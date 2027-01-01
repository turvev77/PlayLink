using System;
using System.IO;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    float nextDetails,nextWires;
    uint serialDetails;
    static void Scale(BinaryWriter w,Transform t){
        w.Write(Safe(t.localScale.x,1000));w.Write(Safe(t.localScale.y,1000));
    }
    static void Resize(Transform t,Vector2 s){
        if(s.x==0 || s.y==0)return;
        var v=new Vector3(s.x,s.y,t.localScale.z);
        if(t.localScale!=v)t.localScale=v;
    }
    static void Unit(BinaryWriter w,float value){w.Write((byte)Mathf.RoundToInt(Mathf.Clamp01(Safe(value,1))*255));}
    void PublishDetails(){
        PublishEffects();
        if(Now>=nextWires){nextWires=Now+(count>1000?.2f:.1f);PublishCables();}
        if(Now<nextDetails)return;
        nextDetails=Now+sendLoad*(count>120?.34f:.19f);
        WriteDetails(null);
    }
    void WriteDetails(Peer target){
        if(++serialDetails==0)++serialDetails;
        using(var ms=new MemoryStream())
        using(var w=new BinaryWriter(ms)){
            foreach(var item in world.Values){
                if(!item.root)continue;
                for(int i=0;i<item.parts.Length;i++){
                    var b=item.parts[i];if(!b.rb)continue;
                    if(target==null && count>500 && b.lastDetails!=null && b.detailDue>Now &&
                        !b.machine && !b.destruct && !b.tank && b.joints.Length==0 && Resting(b) &&
                        b.phys && !b.phys.OnFire && (serialDetails+(uint)item.id)%3!=0)continue;
                    var l=b.limb;var p=b.phys;var machine=b.machine;
                    int start=(int)ms.Position;
                    w.Write(item.id);w.Write((byte)i);Scale(w,item.root.transform);Scale(w,b.rb.transform);WriteLayer(w,p);
                    w.Write(Safe(b.rb.gravityScale,1000));Unit(w,p?p.BurnProgress:0);Unit(w,p?p.BurnIntensity:0);
                    w.Write(Safe(b.rb.mass,1000000));w.Write(Safe(b.rb.drag,1000000));w.Write(Safe(b.rb.angularDrag,1000000));
                    w.Write(Safe(p?p.Wetness:0,10000));w.Write(Safe(p?p.BuoyancyModifier:0,10000));
                    w.Write((byte)((p&&p.IsWeightless?1:0)|(p&&p.SimulateTemperature?2:0)|(p&&p.ConductOverride?4:0)|(p&&p.Selectable?8:0)|(b.destruct&&b.destruct.Indestructible?16:0)|(p&&p.AmbientTemperatureTransfer?32:0)|(b.rb.bodyType==RigidbodyType2D.Static && b.rb.GetComponent<FreezeBehaviour>()?64:0)));
                    w.Write(Safe(machine?machine.Health:0,1000000));
                    var map=p?p.LocalFirePropagationMap:null;
                    int points=map && map.Points!=null && map.Points.Length<=255?map.Points.Length:0;
                    w.Write((byte)((points>0?128:0)|(machine && machine.Destroyed?1:0)|(b.destruct && b.destruct.broken?2:0)|(l?4:0)|(b.rb.bodyType==RigidbodyType2D.Static?8:b.rb.bodyType==RigidbodyType2D.Kinematic?16:0)|(b.tank?32:0)|(b.joints.Length>0?64:0)));
                    if(points>0){
                        w.Write((byte)points);
                        for(int k=0;k<points;k++)Unit(w,map.Points[k].FireIntensity);
                    }
                    if(b.tank){w.Write(Safe(b.tank.MeasuredPressure,1e6f));WriteMix(w,b.tank);}
                    if(b.joints.Length>0){w.Write((byte)b.joints.Length);w.Write(Connected(b));}
                    if(l){
                        var skin=l.SkinMaterialHandler;var blood=l.CirculationBehaviour;var person=l.Person;
                        w.Write(Safe(l.InternalTemperature,1000000));Unit(w,l.Numbness);
                        w.Write((byte)((l.Broken?1:0)|(l.IsDismembered?2:0)|(blood && blood.IsPump?4:0)|(person && person.BrainDamaged?8:0)));
                        Unit(w,skin?skin.RottenProgress:0);Unit(w,skin?skin.AcidProgress:0);
                        w.Write(Safe(blood?blood.BleedingRate:0,10000));w.Write(Safe(blood?blood.BloodFlow:0,10000));
                        w.Write(Safe(blood?blood.InternalBleedingIntensity:0,10000));
                        Unit(w,person?person.Consciousness:0);Unit(w,person?person.OxygenLevel:0);
                        Unit(w,person?person.PainLevel:0);Unit(w,person?person.ShockLevel:0);
                        WriteLife(w,l);
                        if(skin && skin.damagePoints!=null)PublishWounds(item.id,i,b,skin,target);
                    }
                    if(ms.Length>1100){
                        var tail=new byte[(int)ms.Length-start];
                        Buffer.BlockCopy(ms.GetBuffer(),start,tail,0,tail.Length);
                        ms.SetLength(start);
                        if(start>0)SendPacked(Op.Detail,serialDetails,ms,target);
                        ms.SetLength(0);w.Write(tail);start=0;
                    }
                    if(target!=null){
                        if(ms.Length>975){SendPacked(Op.Detail,serialDetails,ms,target);ms.SetLength(0);}
                        continue;
                    }
                    int length=(int)ms.Position-start;
                    var record=ms.GetBuffer();
                    bool same=Wire.SameBytes(b.lastDetails,record,start,length);
                    if(b.detailDue>Now && same){
                        ms.SetLength(start);continue;
                    }
                    if(b.lastDetails==null || b.lastDetails.Length!=length)b.lastDetails=new byte[length];
                    Buffer.BlockCopy(record,start,b.lastDetails,0,length);
                    b.detailDue=Now+(same?RefreshPart(b,item.id,i):.36f);
                    if(ms.Length>975){SendDetails(ms);ms.SetLength(0);}
                }
            }
            if(ms.Length>0)SendPacked(Op.Detail,serialDetails,ms,target);
            FlushWounds(target);
        }
    }
    void SendDetails(MemoryStream ms){SendPacked(Op.Detail,serialDetails,ms);}
    void SendPacked(Op kind,uint serial,MemoryStream ms,Peer target=null){
        int n=(int)ms.Length;
        var packed=n>=200?Wire.Compress(ms.GetBuffer(),n):null;
        Op op=kind;
        Action<BinaryWriter> payload=w=>{w.Write(serial);w.Write(ms.GetBuffer(),0,n);};
        if(packed!=null && packed.Length+12<n){
            op=Op.Packed;payload=w=>{w.Write((byte)kind);w.Write(serial);w.Write((ushort)n);w.Write(packed);};
        }
        if(target!=null)Send(target,op,payload);else All(op,payload,true);
    }
    void ReceivePacked(BinaryReader r){
        Op kind=(Op)r.ReadByte();uint seq=r.ReadUInt32();
        if(kind!=Op.Detail && kind!=Op.Effect && kind!=Op.Wounds)return;
        var data=Wire.Expand(r,r.ReadUInt16());
        using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
            w.Write(seq);w.Write(data);stream.Position=0;
            using(var read=new BinaryReader(stream))Replica(kind,read);
        }
    }
    void ReceiveDetails(BinaryReader r){
        uint seq=r.ReadUInt32();
        while(r.BaseStream.Position<r.BaseStream.Length){
            int id=r.ReadInt32(),i=r.ReadByte();var root=ReadPos(r);var scale=ReadPos(r);
            int layer=r.ReadInt32(),order=r.ReadInt16(),collision=r.ReadByte();
            float gravity=Wire.Number(r,1000),burn=r.ReadByte()/255f,intensity=r.ReadByte()/255f;
            float mass=Wire.Number(r,1000000),dragValue=Wire.Number(r,1000000),angular=Wire.Number(r,1000000),wet=Wire.Number(r),buoy=Wire.Number(r);
            int attr=r.ReadByte();float mhp=Wire.Number(r,1000000);
            int flags=r.ReadByte();Item item;Part b=null;
            if(world.TryGetValue(id,out item) && item.root && i<item.parts.Length && item.parts[i].rb && Wire.Newer(item.parts[i].detail,seq)){
                b=item.parts[i];b.detail=seq;Resize(item.root.transform,root);Resize(b.rb.transform,scale);
                b.rb.gravityScale=gravity;ReadLayer(b.phys,layer,order,collision,false);
                if(b.phys){
                    b.phys.BurnProgress=burn;b.phys.BurnIntensity=intensity;b.phys.Wetness=wet;b.phys.BuoyancyModifier=buoy;
                    b.phys.IsWeightless=(attr&1)!=0;b.phys.SimulateTemperature=(attr&2)!=0;
                    b.phys.ConductOverride=(attr&4)!=0;b.phys.Selectable=(attr&8)!=0;b.phys.AmbientTemperatureTransfer=(attr&32)!=0;
                }
                if(b.destruct)b.destruct.Indestructible=(attr&16)!=0;
                b.rb.mass=Mathf.Max(.0001f,mass);b.rb.drag=dragValue;b.rb.angularDrag=angular;
                if(b.machine){
                    bool damaged=(flags&1)!=0;
                    if(item.fx.created==Time.frameCount)pendingMachines.Add(new MachineState{part=b,seq=seq,frame=Time.frameCount,damaged=damaged,health=mhp});
                    else SetMachine(b,damaged,mhp);
                }
                if(b.destruct)b.destruct.broken=(flags&2)!=0;
                b.userFrozen=(attr&64)!=0;
                b.originalType=(flags&8)!=0?RigidbodyType2D.Static:(flags&16)!=0?RigidbodyType2D.Kinematic:RigidbodyType2D.Dynamic;
                b.rb.bodyType=RigidbodyType2D.Kinematic;b.rb.simulated=true;
            }
            ReadPhysics(r,b,flags);
            if((flags&4)==0)continue;
            float temp=Wire.Number(r,1000000),numb=r.ReadByte()/255f;int state=r.ReadByte();
            float rot=r.ReadByte()/255f,acid=r.ReadByte()/255f,bleed=Wire.Number(r),flow=Wire.Number(r),internalLoss=Wire.Number(r);
            float consciousness=r.ReadByte()/255f,oxygen=r.ReadByte()/255f,pain=r.ReadByte()/255f,shock=r.ReadByte()/255f;
            ReadLife(r,b!=null?b.limb:null);
            if(b==null || !b.limb)continue;
            var l=b.limb;l.InternalTemperature=temp;l.Numbness=numb;l.Broken=(state&1)!=0;l.IsDismembered=(state&2)!=0;
            var skin=l.SkinMaterialHandler;if(skin){skin.RottenProgress=rot;skin.AcidProgress=acid;}
            var blood=l.CirculationBehaviour;
            if(blood){blood.BleedingRate=bleed;blood.BloodFlow=flow;blood.InternalBleedingIntensity=internalLoss;blood.IsPump=(state&4)!=0;}
            var person=l.Person;
            if(person){person.Consciousness=consciousness;person.OxygenLevel=oxygen;person.PainLevel=pain;person.ShockLevel=shock;person.BrainDamaged=(state&8)!=0;}
        }
    }
    struct MachineState {
        public Part part;public uint seq;public int frame;public bool damaged;public float health;
    }
    readonly System.Collections.Generic.List<MachineState> pendingMachines=new System.Collections.Generic.List<MachineState>();
    void StartMachines(){
        int keep=0;
        for(int i=0;i<pendingMachines.Count;i++){
            var entry=pendingMachines[i];
            if(!entry.part.machine || entry.part.detail!=entry.seq)continue;
            if(entry.frame==Time.frameCount){pendingMachines[keep++]=entry;continue;}
            if(Guest)SetMachine(entry.part,entry.damaged,entry.health);
        }
        if(keep<pendingMachines.Count)pendingMachines.RemoveRange(keep,pendingMachines.Count-keep);
    }
    static void SetMachine(Part b,bool damaged,float health){
        if(b.machine.Destroyed!=damaged){
            if(damaged)broken.Invoke(b.machine,new object[]{false});else b.machine.Repair();
        }
        b.machine.Health=health;
    }
    static readonly System.Reflection.MethodInfo broken=HarmonyLib.AccessTools.Method(typeof(DamagableMachineryBehaviour),"SetAsBroken");
    readonly MemoryStream woundBatch=new MemoryStream();
class WoundSet{
        public uint serial;public int mask;
        public Vector4[] points;public float[] times;
    }
    void FlushWounds(Peer target=null){
        if(woundBatch.Length==0)return;
        SendPacked(Op.Wounds,serialDetails,woundBatch,target);woundBatch.SetLength(0);
    }
    void PublishWounds(int id,int i,Part b,SkinMaterialHandler skin,Peer target){
        int n=Math.Max(0,Math.Min(128,Math.Min(skin.currentDamagePointCount,skin.damagePoints.Length)));
        if(n==0 && (target!=null || !b.hadWounds))return;
        if(target==null){
            b.hadWounds=n>0;
            bool changed=b.lastPoints==null || b.lastPoints.Length!=n;
            if(changed){b.lastPoints=new Vector4[n];b.lastTimes=new float[n];}
            for(int j=0;j<n;j++){
                float stamp=skin.damagePointTimeStamps!=null && j<skin.damagePointTimeStamps.Length?skin.damagePointTimeStamps[j]:0;
                if(b.lastPoints[j]!=skin.damagePoints[j] || b.lastTimes[j]!=stamp)changed=true;
                b.lastPoints[j]=skin.damagePoints[j];b.lastTimes[j]=stamp;
            }
            if(!changed && Now<b.woundDue)return;
            b.woundDue=Now+(changed?.5f:RefreshInterval(id,i));
        }
        if(n==0){All(Op.Wounds,x=>{x.Write(serialDetails);x.Write(id);x.Write((byte)i);x.Write((byte)0);x.Write((byte)0);});return;}
        for(int start=0;start<n;start+=52){
            int end=Math.Min(n,start+52);
            if(woundBatch.Length+7+(end-start)*20>1100)FlushWounds(target);
            using(var w=new BinaryWriter(woundBatch,System.Text.Encoding.UTF8,true)){
                w.Write(id);w.Write((byte)i);w.Write((byte)n);w.Write((byte)start);
                for(int j=start;j<end;j++){
                    var v=skin.damagePoints[j];for(int k=0;k<4;k++)w.Write(Safe(v[k],1000000));
                    w.Write(skin.damagePointTimeStamps!=null && j<skin.damagePointTimeStamps.Length?Safe(Time.time-skin.damagePointTimeStamps[j],1000000):0);
                }
            }
        }
    }
    void ReceiveWounds(BinaryReader r){
        uint seq=r.ReadUInt32();
        while(r.BaseStream.Position<r.BaseStream.Length){
            int id=r.ReadInt32(),i=r.ReadByte(),n=r.ReadByte(),start=r.ReadByte();
            if(n>128 || start%52!=0 || (n==0?start!=0:start>=n))throw new InvalidDataException();
            long end=r.BaseStream.Position+Math.Min(52,n-start)*20;
            if(end>r.BaseStream.Length)throw new InvalidDataException();
            ApplyWound(r,seq,id,i,n,start);r.BaseStream.Position=end;
        }
    }
    void ApplyWound(BinaryReader r,uint seq,int id,int i,int n,int start){
        Item item;if(!world.TryGetValue(id,out item)||i>=item.parts.Length)return;
        var b=item.parts[i];if(!b.limb || !Wire.Newer(b.wounds,seq))return;
        var s=b.limb.SkinMaterialHandler;if(!s || s.damagePoints==null || n>s.damagePoints.Length)return;
        var pending=b.pendingSkin;
        if(pending==null || Wire.Newer(pending.serial,seq))
            b.pendingSkin=pending=new WoundSet{serial=seq,points=new Vector4[n],times=new float[n]};
        if(pending.serial!=seq || pending.points.Length!=n)return;
        for(int j=start;j<Math.Min(start+52,n);j++){
            Vector4 v=Vector4.zero;for(int k=0;k<4;k++)v[k]=Stat(r);
            pending.points[j]=v;pending.times[j]=Time.time-Stat(r);
        }
        pending.mask|=1<<(start/52);
        if(n>0 && pending.mask!=(1<<((n+51)/52))-1)return;
        b.wounds=seq;b.pendingSkin=null;
        Array.Copy(pending.points,s.damagePoints,n);
        if(s.damagePointTimeStamps!=null)Array.Copy(pending.times,s.damagePointTimeStamps,Math.Min(n,s.damagePointTimeStamps.Length));
        s.currentDamagePointCount=n;s.Sync();
    }
}
}
