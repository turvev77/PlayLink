using System;
using System.IO;
using UnityEngine;
namespace PlayLink {
public sealed partial class Link {
    void PatchEffects(){
        EffectHook(typeof(ExplosionCreator),"CreateFragmentationExplosion","Blast",typeof(ExplosionCreator.ExplosionParameters));
        EffectHook(typeof(ExplosionCreator),"CreatePulseExplosion","Pulse",typeof(Vector3),typeof(float),typeof(float),typeof(bool),typeof(bool));
        EffectHook(typeof(PhysicalBehaviour),"CreateImpactEffect","Impact",typeof(Vector2),typeof(Vector2),typeof(float));
        hooks.Patch(HarmonyLib.AccessTools.Method(typeof(BallisticsEmitter),"CreateTracer"),null,new HarmonyLib.HarmonyMethod(typeof(Link),"RecordTracer"));
    }
    void EffectHook(Type type,string method,string hook,params Type[] args){
        try{Patch(type,method,hook,args);}catch(Exception e){Trace("Hook "+method+" skipped "+e.Message);}
    }
    static void Blast(ExplosionCreator.ExplosionParameters __0){
        if(__0.CreateParticlesAndSound)Burst((byte)Mathf.Clamp((int)__0.EffectSize,0,2),__0.Position,Vector2.zero);
    }
    static void Pulse(Vector3 __0,bool __3){if(__3)Burst(0,__0,Vector2.zero);}
    readonly System.Collections.Generic.List<LineRenderer> traces=new System.Collections.Generic.List<LineRenderer>();
    static void RecordTracer(LineRenderer __result){
        if(self && self.host && __result && self.traces.Count<64)self.traces.Add(__result);
    }
    void PublishTraces(){
        for(int i=traces.Count-1;i>=0;i--){
            var line=traces[i];
            if(!line || !line.gameObject.activeInHierarchy || line.positionCount<2){traces.RemoveAt(i);continue;}
            var a=line.GetPosition(0);var b=line.GetPosition(1);
            if(!line.useWorldSpace){a=line.transform.TransformPoint(a);b=line.transform.TransformPoint(b);}
            Burst(3,a,b,0,0,line.widthMultiplier);
        }
    }
    static void Impact(PhysicalBehaviour __instance,Vector2 __0,Vector2 __1,float __2){
        int id,index;
        if(self && self.host && __instance.rigidbody && self.Address(__instance.rigidbody,out id,out index))
            Burst(4,__0,__1,id,index,__2);
    }
    float nextBurst;
    int explosions,impacts;
    static void Burst(byte kind,Vector2 pos,Vector2 end,int id=0,int index=0,float size=0){
        if(!self || !self.host || !Valid(pos) || !Valid(end))return;
        if(self.Now>=self.nextBurst){self.nextBurst=self.Now+.1f;self.explosions=self.impacts=0;}
        if(kind==3 || kind==4){if(++self.impacts>14)return;}
        else if(++self.explosions>32)return;
        try{self.All(Op.Burst,w=>{w.Write(kind);WritePos(w,pos);WritePos(w,end);w.Write(id);w.Write((byte)index);w.Write(Safe(size,1000));},kind==3 || kind==4);}
        catch(Exception e){self.Trace("fx "+e.Message);}
    }
    void RenderBurst(BinaryReader r){
        int kind=r.ReadByte();Vector2 pos=ReadPos(r),end=ReadPos(r);
        if(kind<3){
            var prefab=ExplosionCreator.GetEffectPrefabForSize((ExplosionCreator.EffectSize)kind);
            if(prefab)Destroy(Instantiate(prefab,pos,Quaternion.identity),12);
            return;
        }
        int id=r.ReadInt32(),index=r.ReadByte();float size=Wire.Number(r,1000);
        if(kind==5 || kind==6 || kind==7){
            Item item;if(!world.TryGetValue(id,out item))return;
            if(kind==6){
                var gun=item.gun;if(!gun)return;
                if(gun.MuzzleFlashEffectOverride){
                    var effect=Instantiate(gun.MuzzleFlashEffectOverride,pos,Quaternion.identity);
                    effect.transform.right=end;
                }else{
                    var flash=HarmonyLib.AccessTools.Field(typeof(FirearmBehaviour),"flash").GetValue(gun) as ParticleSystem;
                    if(flash)flash.Play(true);else StartCoroutine(FlashAfterStart(gun));
                }
            }else if(item.bomb){
                var prefab=kind==7?item.bomb.UnderwaterVFXOverride:item.bomb.VFXOverride;
                if(prefab)Instantiate(prefab,pos,Quaternion.identity);
            }
        }else if(kind==4){
            var body=ResolveBody(id,index);
            if(body)HarmonyLib.AccessTools.Method(typeof(PhysicalBehaviour),"CreateImpactEffect",new[]{typeof(Vector2),typeof(Vector2),typeof(float)})
                .Invoke(body.GetComponent<PhysicalBehaviour>(),new object[]{pos,end,size});
        }else if(kind==3 && BulletTracerPool.Instance){
            var pool=BulletTracerPool.Instance;
            var go=pool.Request(pos);if(!go)return;
            var line=go.GetComponent<LineRenderer>();
            if(line){
                line.widthMultiplier=size;
                line.SetPosition(0,line.useWorldSpace?(Vector3)pos:go.transform.InverseTransformPoint(pos));
                line.SetPosition(1,line.useWorldSpace?(Vector3)end:go.transform.InverseTransformPoint(end));
            }
            StartCoroutine(ReturnTracer(pool,go));
        }
    }
    System.Collections.IEnumerator FlashAfterStart(FirearmBehaviour gun){
        yield return null;
        if(!gun)yield break;
        var flash=HarmonyLib.AccessTools.Field(typeof(FirearmBehaviour),"flash").GetValue(gun) as ParticleSystem;
        if(flash)flash.Play(true);
    }
    System.Collections.IEnumerator ReturnTracer(BulletTracerPool pool,GameObject go){
        yield return null;
        if(pool && go && go.activeSelf)pool.Return(go);
    }
}
}
