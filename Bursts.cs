using System;
using System.IO;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    void PatchEffects(){
        EffectHook(typeof(EMPBehaviour),"Activate","EmpFlash");
        EffectHook(typeof(BalloonBehaviour),"Pop","PopBalloon");
        EffectHook(typeof(SeismicChargeExplosionBehaviour),"Awake","SeismicFlash");
        EffectHook(typeof(BlackHoleBehaviour),"Awake","Singularity");
        EffectHook(typeof(BlackHoleBehaviour),"FixedUpdate","LocalOnly");
        EffectHook(typeof(DecimatorBehaviour),"FixedUpdate","LocalOnly");
        PatchVisuals();
        foreach(var method in new[]{"Decal","Clear"})
            hooks.Patch(HarmonyLib.AccessTools.Method(typeof(DecalControllerBehaviour),method),null,new HarmonyLib.HarmonyMethod(typeof(Link),"MarkChanged"));
        EffectHook(typeof(AtomBombBehaviour),"Use","Atom",typeof(ActivationPropagation));
        EffectHook(typeof(SyringeExplosionBehaviour),"Start","Vapour");
        EffectHook(typeof(ExplosionCreator),"CreateFragmentationExplosion","Blast",typeof(ExplosionCreator.ExplosionParameters));
        EffectHook(typeof(ExplosionCreator),"CreatePulseExplosion","Pulse",typeof(Vector3),typeof(float),typeof(float),typeof(bool),typeof(bool));
        EffectHook(typeof(PhysicalBehaviour),"CreateImpactEffect","Impact",typeof(Vector2),typeof(Vector2),typeof(float));
        hooks.Patch(HarmonyLib.AccessTools.Method(typeof(BallisticsEmitter),"CreateTracer"),null,new HarmonyLib.HarmonyMethod(typeof(Link),"RecordTracer"));
    }
    void EffectHook(Type type,string method,string hook,params Type[] args){
        try{Patch(type,method,hook,args);}catch(Exception e){Trace("Hook "+method+" skipped "+e.Message);}
    }
    static void EmpFlash(EMPBehaviour __instance){
        if(self && self.host && __instance.Effect)Burst(10,__instance.transform.position,Vector2.zero);
    }
    static void PopBalloon(BalloonBehaviour __instance,bool ___popped){
        if(!self || !self.host || ___popped)return;
        int id,index;
        if(self.Address(__instance.GetComponent<Rigidbody2D>(),out id,out index) && id!=0)
            Burst(11,__instance.transform.position,Vector2.zero,id,index);
    }
    static void Atom(AtomBombBehaviour __instance){
        if(self && self.host && __instance.enabled)Burst(8,__instance.transform.position,Vector2.zero,0,__instance.ExplosionPrefab && __instance.ExplosionPrefab.name=="ThermonuclearBombVFX"?1:0);
    }
    static void Vapour(SyringeExplosionBehaviour __instance){
        if(!self || !self.host)return;
        Color32 c=__instance.Colour;
        Burst(9,__instance.transform.position,Vector2.zero,c.r|(c.g<<8)|(c.b<<16)|(c.a<<24));
    }
    static void Blast(ExplosionCreator.ExplosionParameters __0){
        if(__0.CreateParticlesAndSound)Burst((byte)Mathf.Clamp((int)__0.EffectSize,0,2),__0.Position,Vector2.zero);
    }
    static void Pulse(Vector3 __0,bool __3){if(__3)Burst(0,__0,Vector2.zero);}
    readonly System.Collections.Generic.List<LineRenderer> traces=new System.Collections.Generic.List<LineRenderer>();
    static void RecordTracer(LineRenderer __result){
        if(self && self.host && __result && self.traces.Count<64)self.traces.Add(__result);
    }
    float traceTime;
    void PublishTraces(){
        if(Now<traceTime)return;
        traceTime=Now+.024f;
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
    int explosions,impacts,sparks,major;
    static void Burst(byte kind,Vector2 pos,Vector2 end,int id=0,int index=0,float size=0){
        if(!self || !self.host || !Valid(pos) || !Valid(end))return;
        if(self.Now>=self.nextBurst){self.nextBurst=self.Now+.1f;self.major=self.sprays=self.explosions=self.impacts=self.sparks=0;}
        bool spark=kind==12 && index>=10 && index<=13;
        if(kind==18 || kind==19 || kind==8){if(++self.major>32)return;}
        else if(kind==16){if(++self.sprays>16)return;}
        else if(spark){if(++self.sparks>10)return;}
        else if(kind==3 || kind==4){if(++self.impacts>14)return;}
        else if(++self.explosions>32)return;
        try{self.All(Op.Burst,w=>{w.Write(kind);WritePos(w,pos);WritePos(w,end);w.Write(id);w.Write((byte)index);w.Write(Safe(size,1000));},(kind==16 && index<2) || spark || kind==3 || kind==4);}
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
        if(kind==18 || kind==19){PlayTimedVisual(kind,pos,size);return;}
        if(kind==16){PlayPool(index,pos,end,size);return;}
        if(kind==15){
            Item owner;if(!world.TryGetValue(id,out owner) || index>=owner.guns.Length)return;
            var weapon=owner.guns[index];
            if(weapon)StartCoroutine(PlayShell(weapon,end,size));
            return;
        }
        if(kind==13 || kind==14){
            var rb=ResolveBody(id,index);if(!rb)return;
            var machine=rb.GetComponent<MachineGunBehaviour>();var sword=rb.GetComponent<ExcaliburBehaviour>();
            if(kind==13 && machine && machine.Effect)machine.Effect.Play();
            if(kind==14 && sword && sword.SpellChargeParticleSystem)sword.SpellChargeParticleSystem.Emit(12);
            return;
        }
        if(kind==10){
            var empAsset=Allowed("EMP Generator",true);
            var emp=empAsset?empAsset.Prefab.GetComponentInChildren<EMPBehaviour>(true):null;
            if(emp && emp.Effect)Instantiate(emp.Effect,pos,Quaternion.identity);
            return;
        }
        if(kind==11){
            var body=ResolveBody(id,index);
            var balloon=body?body.GetComponent<BalloonBehaviour>():null;
            if(balloon && balloon.PoppedEffect){
                var pop=balloon.PoppedEffect;pop.transform.SetParent(null);pop.transform.position=pos;
                var source=body.GetComponent<SpriteRenderer>();var particles=pop.GetComponent<ParticleSystem>();
                if(source && source.sprite && particles){var shape=particles.shape;shape.texture=source.sprite.texture;}
                pop.SetActive(true);if(particles)particles.Play(true);Destroy(pop,12);
            }
            return;
        }
        if(kind==12){ShowVisual(index,pos,end,size,id);return;}
        if(kind==8){
            var asset=Allowed(index==1?"Fusion Bomb":"Atom Bomb",true);
            var atom=asset?asset.Prefab.GetComponentInChildren<AtomBombBehaviour>(true):null;
            if(atom && atom.ExplosionPrefab){
                var fx=Instantiate(atom.ExplosionPrefab,pos,Quaternion.identity);
                foreach(var collider in fx.GetComponentsInChildren<Collider2D>(true))collider.enabled=false;
                foreach(var force in fx.GetComponentsInChildren<Effector2D>(true))force.enabled=false;
                var shock=fx.GetComponentInChildren<NewAtomBombExplosionBehaviour>(true);
                if(shock){shock.enabled=false;StartCoroutine(VisualShock(shock));}
            }
            return;
        }
        if(kind==9){
            var fx=Instantiate(Resources.Load<GameObject>("Prefabs/SyringeExplosion"),pos,Quaternion.identity);
            var vapour=fx.GetComponent<SyringeExplosionBehaviour>();if(vapour)vapour.enabled=false;
            var particles=fx.GetComponent<ParticleSystem>();var main=particles.main;
            main.startColor=(Color)new Color32((byte)id,(byte)(id>>8),(byte)(id>>16),(byte)(id>>24));
            particles.Play();return;
        }
        if(kind==5 || kind==6 || kind==7){
            Item item;if(!world.TryGetValue(id,out item))return;
            if(kind==6){
                if(index>=item.guns.Length)return;
                var gun=item.guns[index];if(!gun)return;
                if(item.fx.created==Time.frameCount)StartCoroutine(FlashAfterStart(gun));else PlayMuzzle(gun);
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
    System.Collections.IEnumerator VisualShock(NewAtomBombExplosionBehaviour shock){
        var update=HarmonyLib.AccessTools.Method(typeof(NewAtomBombExplosionBehaviour),"Update");
        while(shock && shock.gameObject.activeInHierarchy){update.Invoke(shock,null);yield return null;}
    }
    System.Collections.IEnumerator PlayShell(FirearmBehaviour gun,Vector2 velocity,float rotation){
        yield return null;
        if(!gun || !Guest)yield break;
        var casing=HarmonyLib.AccessTools.Field(typeof(FirearmBehaviour),"bulletCasing").GetValue(gun) as ParticleSystem;
        if(casing)casing.Emit(new ParticleSystem.EmitParams{position=gun.CasingPosition,rotation=rotation,velocity=velocity},1);
    }
    System.Collections.IEnumerator FlashAfterStart(FirearmBehaviour gun){
        yield return null;
        if(gun)PlayMuzzle(gun);
    }
    System.Collections.IEnumerator ReturnTracer(BulletTracerPool pool,GameObject go){
        yield return new WaitForSecondsRealtime(.035f);
        if(pool && go && go.activeSelf)pool.Return(go);
    }
}
}
