using System;
using System.IO;
using System.Linq;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    static readonly Action<PhysicalBehaviour,bool> SetBurning=(Action<PhysicalBehaviour,bool>)
        Delegate.CreateDelegate(typeof(Action<PhysicalBehaviour,bool>),HarmonyLib.AccessTools.PropertySetter(typeof(PhysicalBehaviour),"OnFire"));
    static void RestoreEnergy(Part b){
        var phys=b.phys;
        if(!phys || !b.receivedStatus)return;
        // Ignite rolls flammability and ignites all local points. Extinguish clamps temperature.
        if(phys.OnFire!=b.networkFire)SetBurning(phys,b.networkFire);
        phys.Temperature=b.networkTemp;phys.Charge=b.networkCharge;
    }
    static void ReadHeatMap(BinaryReader r,Part b){
        int n=r.ReadByte();
        var map=b!=null && b.phys?b.phys.LocalFirePropagationMap:null;
        bool apply=map && map.Points!=null && map.Points.Length==n;
        for(int i=0;i<n;i++){
            float intensity=r.ReadByte()/255f;
            if(apply)map.Points[i].FireIntensity=intensity;
        }
    }
    static void CachePhysics(Part b){
        b.tank=b.rb.GetComponent<BloodContainer>();
        if(b.tank is CirculationBehaviour)b.tank=null;
        b.joints=b.rb.GetComponents<Joint2D>().Where(j=>j && j.connectedBody && j.connectedBody.transform.root==b.rb.transform.root).Take(32).ToArray();
    }
    static uint Connected(Part b){
        uint mask=0;
        for(int i=0;i<b.joints.Length;i++)if(b.joints[i] && b.joints[i].enabled && b.joints[i].connectedBody)mask|=1u<<i;
        return mask;
    }
    void ReadPhysics(BinaryReader r,Part b,int flags){
        if((flags&128)!=0)ReadHeatMap(r,b);
        if((flags&32)!=0){
            float pressure=Wire.Number(r,1e6f);
            ReadMix(r,b==null?null:b.tank);
            if(b!=null && b.tank)b.tank.MeasuredPressure=pressure;
        }
        if((flags&64)!=0){
            int n=r.ReadByte();uint bits=r.ReadUInt32();
            if(b!=null && b.joints.Length==n)for(int i=0;i<n;i++){
                var j=b.joints[i];if(j && j.connectedBody)j.enabled=(bits&(1u<<i))!=0;
            }
        }
    }
    static short QuantiseMotion(float v,float factor){
        return (short)Mathf.RoundToInt(Safe(v*factor,32767));
    }
    static void WriteMotion(BinaryWriter w,Rigidbody2D rb){
        var v=rb.velocity;w.Write(QuantiseMotion(v.x,64));w.Write(QuantiseMotion(v.y,64));
        w.Write(QuantiseMotion(rb.angularVelocity,4));
    }
    static void Contact(PhysicalBehaviour __instance){
        if(!self || !self.host || !__instance || !__instance.rigidbody)return;
        int id,index;Item item;
        if(!self.Address(__instance.rigidbody,out id,out index) || !self.world.TryGetValue(id,out item))return;
        var b=item.parts[index];b.resend=0;b.statusDue=0;b.contact=true;
    }
    struct Sample {
        public float at,angle,spin;
        public Vector2 point,speed;
        public bool hit;
    }
    sealed class Trail {
        public readonly Sample[] samples=new Sample[8];
        public int count;
        public float correctAt,rotation;
        public Vector2 correction;
        public void Add(Sample s){
            if(count>0 && s.at<=samples[count-1].at){samples[count-1]=s;return;}
            if(count==samples.Length){Array.Copy(samples,1,samples,0,--count);}
            samples[count++]=s;
        }
    }
    void RecordPose(Part b,bool first){
        float rate=playbackScale;
        var last=b.latest;
        var next=new Sample{at=playback.stamp,point=b.pos,angle=b.angle,speed=b.lastVelocity*rate,spin=b.lastSpin*rate,hit=b.contact};
        b.latest=next;
        if(first || (next.point-last.point).sqrMagnitude>400){
            b.trail=null;SetPose(b,next.point,next.angle);return;
        }
        if(b.trail==null){
            if(next.point==last.point && next.angle==last.angle && next.speed==Vector2.zero && next.spin==0)return;
            b.trail=new Trail();
            last.at=Mathf.Max(last.at,next.at-playback.period);
            b.trail.Add(last);
        }
        var path=b.trail;
        if(next.at-last.at>playback.period*3 && last.speed==Vector2.zero){path.count=0;last.at=next.at-playback.period;path.Add(last);}
        path.Add(next);
        if(playback.position>last.at && playback.position-last.at<.5f){
            // Preserve the last displayed position if a late packet replaces extrapolation.
            Vector2 point;float angle;
            Evaluate(b,b.joints!=null && b.joints.Length>0?Mathf.Min(playback.position,next.at):playback.position,out point,out angle);
            var tr=b.rb.transform;
            path.correction=Vector2.ClampMagnitude((Vector2)tr.position-b.displayLead-point,1.5f);
            path.rotation=Mathf.Clamp(Mathf.DeltaAngle(angle,tr.eulerAngles.z),-45,45);
            path.correctAt=playback.position;
        }
    }
    static void SetPose(Part b,Vector2 point,float angle){
        var t=b.rb.transform;
        t.SetPositionAndRotation(new Vector3(point.x,point.y,t.position.z),Quaternion.Euler(0,0,angle));
    }
    static float Curve(float delta,float from,float to,float u){
        // Limit slopes at a reversal so the curve never passes its end points.
        if(Mathf.Abs(delta)<.00001f)return delta*u;
        float a=Mathf.Clamp(from/delta,0,2),z=Mathf.Clamp(to/delta,0,2);
        return delta*u*(a+u*(3-2*a-z+u*(a+z-2)));
    }
    void Evaluate(Part b,float time,out Vector2 point,out float angle){
        var path=b.trail;
        var end=b.latest;
        if(time>=end.at){
            point=end.point;angle=end.angle;
            if(end.hit || !scene || scene.Paused || b.originalType!=RigidbodyType2D.Dynamic)return;
            float age=time-end.at;
            float horizon=Mathf.Clamp(playback.period*2.35f,.07f,.115f);
            float lead=Mathf.Min(age,horizon);
            point+=Vector2.ClampMagnitude(end.speed*lead,1.5f);
            angle+=Mathf.Clamp(end.spin*lead,-60,60);
            return;
        }
        var a=path.samples[0];
        for(int i=1;i<path.count;i++){
            var z=path.samples[i];
            if(z.at<time){a=z;continue;}
            float dt=z.at-a.at,u=Mathf.Clamp01((time-a.at)/dt);
            float turn=Mathf.DeltaAngle(a.angle,z.angle);
            if(a.hit || z.hit || (a.speed==Vector2.zero && z.speed==Vector2.zero && a.spin==0 && z.spin==0)){
                point=Vector2.Lerp(a.point,z.point,u);angle=a.angle+turn*u;return;
            }
            float expected=(a.spin+z.spin)*.5f*dt;
            if(Mathf.Abs(expected)>150 && dt<.25f)turn+=360*Mathf.Round((expected-turn)/360);
            point=a.point+new Vector2(Curve(z.point.x-a.point.x,a.speed.x*dt,z.speed.x*dt,u),
                Curve(z.point.y-a.point.y,a.speed.y*dt,z.speed.y*dt,u));
            angle=a.angle+Curve(turn,a.spin*dt,z.spin*dt,u);
            return;
        }
        point=a.point;angle=a.angle;
    }
    void Predict(Part b,float time,bool connected,Vector2 offset){
        b.displayLead=offset;
        if(connected)time=Mathf.Min(time,b.latest.at);
        var path=b.trail;
        if(path==null){
            var tr=b.rb.transform;
            if(((Vector2)tr.position-(b.pos+offset)).sqrMagnitude>.000001f || Mathf.Abs(Mathf.DeltaAngle(tr.eulerAngles.z,b.angle))>.01f)SetPose(b,b.pos+offset,b.angle);
            return;
        }
        Vector2 point;float angle;Evaluate(b,time,out point,out angle);
        float weight=1-Mathf.SmoothStep(0,1,(time-path.correctAt)/.065f);
        if(connected){weight=0;SetPose(b,point+offset,angle);}
        else SetPose(b,point+path.correction*weight+offset,angle+path.rotation*weight);
        if(time>=b.latest.at && weight==0 && b.latest.speed==Vector2.zero && b.latest.spin==0)b.trail=null;
    }
}
}
