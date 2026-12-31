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
        if((flags&32)!=0)ReadMix(r,b==null?null:b.tank);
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
    void Predict(Part b,float time){
        float age=Mathf.Max(0,time-b.received);
        float f=b.duration<=0?1:Mathf.Clamp01(age/b.duration);
        var pos=Vector2.Lerp(b.blendOrigin,b.pos,f);
        float angle=Mathf.LerpAngle(b.blendAngle,b.angle,f);
        if(scene && !scene.Paused && b.originalType==RigidbodyType2D.Dynamic && age<.22f && !b.contact){
            float horizon=Mathf.Clamp(b.spacing+.00035f*peers[0].rtt,.02f,.09f);
            float lead=Mathf.Min(age,horizon)*Time.timeScale*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.22f,age)));
            pos+=Vector2.ClampMagnitude(b.lastVelocity*lead,.85f)*f;
            angle+=Mathf.Clamp(b.lastSpin*lead,-24,24)*f;
        }
        var t=b.rb.transform;
        if(f>=1 && b.lastVelocity==Vector2.zero && b.lastSpin==0 &&
            ((Vector2)t.position-pos).sqrMagnitude<.00000001f && Mathf.Abs(Mathf.DeltaAngle(t.eulerAngles.z,angle))<.001f)return;
        t.SetPositionAndRotation(new Vector3(pos.x,pos.y,t.position.z),Quaternion.Euler(0,0,angle));
    }
}
}
