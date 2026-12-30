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
        if(Now>=nextWires){nextWires=Now+.1f;PublishCables();}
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
                    var l=b.limb;var p=b.phys;var machine=b.machine;
                    int start=(int)ms.Position;
                    w.Write(item.id);w.Write((byte)i);Scale(w,item.root.transform);Scale(w,b.rb.transform);
                    w.Write(Safe(b.rb.gravityScale,1000));Unit(w,p?p.BurnProgress:0);
                    w.Write(Safe(b.rb.mass,1000000));w.Write(Safe(b.rb.drag,1000000));w.Write(Safe(b.rb.angularDrag,1000000));
                    w.Write(Safe(p?p.Wetness:0,10000));w.Write(Safe(p?p.BuoyancyModifier:0,10000));
                    w.Write((byte)((p&&p.IsWeightless?1:0)|(p&&p.SimulateTemperature?2:0)|(p&&p.ConductOverride?4:0)|(p&&p.Selectable?8:0)|(b.destruct&&b.destruct.Indestructible?16:0)|(p&&p.AmbientTemperatureTransfer?32:0)));
                    w.Write(Safe(machine?machine.Health:0,1000000));
                    w.Write((byte)((machine && machine.Destroyed?1:0)|(b.destruct && b.destruct.broken?2:0)|(l?4:0)|(b.rb.bodyType==RigidbodyType2D.Static?8:0)));
                    if(l){
                        var skin=l.SkinMaterialHandler;var blood=l.CirculationBehaviour;var person=l.Person;
                        w.Write(Safe(l.InternalTemperature,1000000));Unit(w,l.Numbness);
                        w.Write((byte)((l.Broken?1:0)|(l.IsDismembered?2:0)|(blood && blood.IsPump?4:0)|(person && person.BrainDamaged?8:0)));
                        Unit(w,skin?skin.RottenProgress:0);Unit(w,skin?skin.AcidProgress:0);
                        w.Write(Safe(blood?blood.BleedingRate:0,10000));w.Write(Safe(blood?blood.BloodFlow:0,10000));
                        w.Write(Safe(blood?blood.InternalBleedingIntensity:0,10000));
                        Unit(w,person?person.Consciousness:0);Unit(w,person?person.OxygenLevel:0);
                        Unit(w,person?person.PainLevel:0);Unit(w,person?person.ShockLevel:0);
                        if(target==null && skin && skin.damagePoints!=null)PublishWounds(item.id,i,b,skin);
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
                    b.detailDue=Now+(same?RefreshInterval(item.id,i):.36f);
                    if(ms.Length>975){SendDetails(ms);ms.SetLength(0);}
                }
            }
            if(ms.Length>0)SendPacked(Op.Detail,serialDetails,ms,target);
            if(target==null)FlushWounds();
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
            float gravity=Wire.Number(r,1000),burn=r.ReadByte()/255f;
            float mass=Wire.Number(r,1000000),dragValue=Wire.Number(r,1000000),angular=Wire.Number(r,1000000),wet=Wire.Number(r),buoy=Wire.Number(r);
            int attr=r.ReadByte();float mhp=Wire.Number(r,1000000);
            int flags=r.ReadByte();Item item;Part b=null;
            if(world.TryGetValue(id,out item) && item.root && i<item.parts.Length && item.parts[i].rb && Wire.Newer(item.parts[i].detail,seq)){
                b=item.parts[i];b.detail=seq;Resize(item.root.transform,root);Resize(b.rb.transform,scale);
                b.rb.gravityScale=gravity;
                if(b.phys){
                    b.phys.BurnProgress=burn;b.phys.Wetness=wet;b.phys.BuoyancyModifier=buoy;
                    b.phys.IsWeightless=(attr&1)!=0;b.phys.SimulateTemperature=(attr&2)!=0;
                    b.phys.ConductOverride=(attr&4)!=0;b.phys.Selectable=(attr&8)!=0;b.phys.AmbientTemperatureTransfer=(attr&32)!=0;
                }
                if(b.destruct)b.destruct.Indestructible=(attr&16)!=0;
                b.rb.mass=Mathf.Max(.0001f,mass);b.rb.drag=dragValue;b.rb.angularDrag=angular;
                if(b.machine){
                    bool damaged=(flags&1)!=0;
                    if(item.fx.created==Time.frameCount)StartCoroutine(AfterMachineStart(b,seq,damaged,mhp));
                    else SetMachine(b,damaged,mhp);
                }
                if(b.destruct)b.destruct.broken=(flags&2)!=0;
                b.rb.bodyType=RigidbodyType2D.Kinematic;b.rb.simulated=true;
            }
            if((flags&4)==0)continue;
            float temp=Wire.Number(r,1000000),numb=r.ReadByte()/255f;int state=r.ReadByte();
            float rot=r.ReadByte()/255f,acid=r.ReadByte()/255f,bleed=Wire.Number(r),flow=Wire.Number(r),internalLoss=Wire.Number(r);
            float consciousness=r.ReadByte()/255f,oxygen=r.ReadByte()/255f,pain=r.ReadByte()/255f,shock=r.ReadByte()/255f;
            if(b==null || !b.limb)continue;
            var l=b.limb;l.InternalTemperature=temp;l.Numbness=numb;l.Broken=(state&1)!=0;l.IsDismembered=(state&2)!=0;
            var skin=l.SkinMaterialHandler;if(skin){skin.RottenProgress=rot;skin.AcidProgress=acid;}
            var blood=l.CirculationBehaviour;
            if(blood){blood.BleedingRate=bleed;blood.BloodFlow=flow;blood.InternalBleedingIntensity=internalLoss;blood.IsPump=(state&4)!=0;}
            var person=l.Person;
            if(person){person.Consciousness=consciousness;person.OxygenLevel=oxygen;person.PainLevel=pain;person.ShockLevel=shock;person.BrainDamaged=(state&8)!=0;}
        }
    }
    System.Collections.IEnumerator AfterMachineStart(Part b,uint seq,bool damaged,float health){
        yield return null;
        if(Guest && b.machine && b.detail==seq)SetMachine(b,damaged,health);
    }
    static void SetMachine(Part b,bool damaged,float health){
        if(b.machine.Destroyed!=damaged){
            if(damaged)broken.Invoke(b.machine,new object[]{false});else b.machine.Repair();
        }
        b.machine.Health=health;
    }
    static readonly System.Reflection.MethodInfo broken=HarmonyLib.AccessTools.Method(typeof(DamagableMachineryBehaviour),"SetAsBroken");
    readonly MemoryStream woundBatch=new MemoryStream();
    void FlushWounds(){
        if(woundBatch.Length==0)return;
        SendPacked(Op.Wounds,serialDetails,woundBatch);woundBatch.SetLength(0);
    }
    void PublishWounds(int id,int i,Part b,SkinMaterialHandler skin){
        int n=Math.Max(0,Math.Min(52,Math.Min(skin.currentDamagePointCount,skin.damagePoints.Length)));
        if(n<=0 && !b.hadWounds)return;
        bool clear=n<=0;b.hadWounds=!clear;
        bool changed=b.lastPoints==null || b.lastPoints.Length!=n;
        if(changed){b.lastPoints=new Vector4[n];b.lastTimes=new float[n];}
        for(int j=0;j<n;j++){
            float stamp=skin.damagePointTimeStamps!=null && j<skin.damagePointTimeStamps.Length?skin.damagePointTimeStamps[j]:0;
            if(b.lastPoints[j]!=skin.damagePoints[j] || b.lastTimes[j]!=stamp)changed=true;
            b.lastPoints[j]=skin.damagePoints[j];b.lastTimes[j]=stamp;
        }
        if(!changed && Now<b.woundDue)return;
        b.woundDue=Now+RefreshInterval(id,i);
        if(woundBatch.Length+6+n*20>1100)FlushWounds();
        if(clear){All(Op.Wounds,x=>{x.Write(serialDetails);x.Write(id);x.Write((byte)i);x.Write((byte)0);});return;}
        using(var w=new BinaryWriter(woundBatch,System.Text.Encoding.UTF8,true)){
            w.Write(id);w.Write((byte)i);w.Write((byte)Math.Max(n,0));
            for(int j=0;j<n;j++){
                var v=skin.damagePoints[j];for(int k=0;k<4;k++)w.Write(Safe(v[k],1000000));
                w.Write(skin.damagePointTimeStamps!=null && j<skin.damagePointTimeStamps.Length?Safe(Time.time-skin.damagePointTimeStamps[j],1000000):0);
            }
        }
    }
    void ReceiveWounds(BinaryReader r){
        uint seq=r.ReadUInt32();
        while(r.BaseStream.Position<r.BaseStream.Length){
            int id=r.ReadInt32(),i=r.ReadByte(),n=r.ReadByte();
            long end=r.BaseStream.Position+n*20;
            if(n>52 || end>r.BaseStream.Length)throw new InvalidDataException();
            ApplyWound(r,seq,id,i,n);r.BaseStream.Position=end;
        }
    }
    void ApplyWound(BinaryReader r,uint seq,int id,int i,int n){
        Item item;
        if(!world.TryGetValue(id,out item)||i>=item.parts.Length||n>52)return;
        var b=item.parts[i];if(!b.limb || !Wire.Newer(b.wounds,seq))return;
        var s=b.limb.SkinMaterialHandler;if(!s || s.damagePoints==null || n>s.damagePoints.Length)return;
        b.wounds=seq;
        for(int j=0;j<n;j++){
            Vector4 v=Vector4.zero;for(int k=0;k<4;k++)v[k]=Wire.Number(r,1000000);
            s.damagePoints[j]=v;float age=Wire.Number(r,1000000);
            if(s.damagePointTimeStamps!=null && j<s.damagePointTimeStamps.Length)s.damagePointTimeStamps[j]=Time.time-age;
        }
        s.currentDamagePointCount=n;s.Sync();
    }
}
}
