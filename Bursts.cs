using System;
using System.IO;
using UnityEngine;
namespace PlayLink {
public sealed partial class Link {
    void PatchEffects(){
        EffectHook(typeof(ExplosionCreator),"CreateFragmentationExplosion","Blast",typeof(ExplosionCreator.ExplosionParameters));
        EffectHook(typeof(ExplosionCreator),"CreatePulseExplosion","Pulse",typeof(Vector3),typeof(float),typeof(float),typeof(bool),typeof(bool));
        EffectHook(typeof(BallisticsEmitter),"Emit","Tracer",typeof(Vector2),typeof(Vector2));
        EffectHook(typeof(PhysicalBehaviour),"Shot","Impact",typeof(Shot));
        EffectHook(typeof(FancyBloodSplatController),"CreateParticle","Splash",typeof(int));
    }
    void EffectHook(Type type,string method,string hook,params Type[] args){
        try{Patch(type,method,hook,args);}catch(Exception e){Trace("Hook "+method+" skipped "+e.Message);}
    }
    static void Blast(ExplosionCreator.ExplosionParameters __0){
        if(__0.CreateParticlesAndSound)Burst((byte)Mathf.Clamp((int)__0.EffectSize,0,2),__0.Position,Vector2.zero);
    }
    static void Pulse(Vector3 __0,bool __3){Burst((byte)(__3?2:0),__0,Vector2.zero);}
    static void Tracer(BallisticsEmitter __instance,Vector2 __0,Vector2 __1){
        if(!self || !self.host)return;
        var hit=Physics2D.Raycast(__0,__1,120,__instance.LayersToHit);
        Burst(3,__0,hit.collider?hit.point:__0+__1.normalized*120);
    }
    static void Impact(PhysicalBehaviour __instance,Shot __0){
        if(self && self.host)Burst((byte)(__instance.GetComponent<LimbBehaviour>()?4:5),__0.point,__0.normal);
    }
    static void Splash(FancyBloodSplatController __instance){
        if(self && self.host)Burst(4,__instance.transform.position,__instance.Direction.normalized);
    }
    float nextBurst;
    int explosions,impacts;
    static void Burst(byte kind,Vector2 pos,Vector2 end){
        if(!self || !self.host || !Valid(pos) || !Valid(end))return;
        if(self.Now>=self.nextBurst){self.nextBurst=self.Now+.1f;self.explosions=self.impacts=0;}
        if(kind<3?++self.explosions>6:++self.impacts>14)return;
        try{self.All(Op.Burst,w=>{w.Write(kind);WritePos(w,pos);WritePos(w,end);},kind>=3);}
        catch(Exception e){self.Trace("fx "+e.Message);}
    }
    Material burstMaterial;
    ParticleSystem spray;
    void ClearBursts(){
        if(spray)Destroy(spray.gameObject);
        if(burstMaterial)Destroy(burstMaterial);
    }
    void RenderBurst(BinaryReader r){
        int kind=r.ReadByte();Vector2 pos=ReadPos(r),end=ReadPos(r);
        if(kind<3){
            var prefab=ExplosionCreator.GetEffectPrefabForSize((ExplosionCreator.EffectSize)kind);
            if(prefab)Destroy(Instantiate(prefab,pos,Quaternion.identity),12);
            return;
        }
        if(!burstMaterial)burstMaterial=new Material(Shader.Find("Sprites/Default"));
        Color gold=new Color(1,.79f,.34f);
        if(kind==3){
            var line=new GameObject("PlayLink tracer").AddComponent<LineRenderer>();
            line.sharedMaterial=burstMaterial;line.sortingOrder=2000;line.positionCount=2;
            line.SetPosition(0,pos);line.SetPosition(1,end);line.startWidth=.025f;line.endWidth=.009f;
            line.startColor=gold;line.endColor=new Color(1,.91f,.6f,.45f);
            Destroy(line.gameObject,.055f);return;
        }
        if(!spray){
            spray=new GameObject("PlayLink impacts").AddComponent<ParticleSystem>();
            spray.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var emission=spray.emission;emission.enabled=false;
            var main=spray.main;main.simulationSpace=ParticleSystemSimulationSpace.World;main.gravityModifier=1;
            var renderer=spray.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial=burstMaterial;renderer.sortingOrder=1999;spray.Play();
        }
        bool red=kind==4;
        for(int i=0;i<12;i++){
            var e=new ParticleSystem.EmitParams();
            e.position=pos;e.velocity=end.normalized*2+UnityEngine.Random.insideUnitCircle*3;
            e.startLifetime=red?.45f:.14f;e.startSize=red?.045f:.024f;
            e.startColor=red?new Color(.65f,.025f,.018f):gold;spray.Emit(e,1);
        }
    }
}
}
