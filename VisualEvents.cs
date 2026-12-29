using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    // IDs are local to this protocol. Never resolve a resource name supplied by a peer.
    static readonly string[] visualNames={
        "BlasterImpact","LargeBlasterImpact","IonExplosion","Explosion","BigExplosion","EnormousExplosion",
        "FireballExplosion","RayCannonExplosion","SpikeExplosion Variant","Disintegration","BigZap","Spark","HugeZap",
        "BrokenElectronicsSpark","Power hammer impact","StunImpact","MachineGunImpact","MachineGunRicochet",
        "Slime Splat","Glow gas","EnergySwordClash","Tank muzzle flash Variant","RigidifyMuzzleFlash Variant",
        "HealGunMuzzleflash","LavaImpact","FuseBlown","Big muzzle flash Variant","BloodExplosion","Alien Blood Explosion Variant",
        "FireworksBurst1","FireworksBurst2","FireworksBurst3","FireworksBurst4","FireworksBurst5","FireworksBurst6",
        "FireworksBurst7","FireworksBurst8","FireworksBurst9","FireworksBurst10","FireworksBurst11","FireworksBurst12","Spike Repeater Muzzleflash"
    };
    readonly GameObject[] visualPrefabs=new GameObject[visualNames.Length];
    float rescanAt;
    void PatchVisuals(){
        var targets=new[]{
            "FirearmBehaviour.Shoot","AcceleratorGunBehaviour.SpawnProjectile","BlasterBehaviour.Shoot","LaserTurretBehaviour.Shoot","RocketLauncherBehaviour.Use","ExcaliburBehaviour.CastSpell","GorseDroolingBehaviour.Fire","AcceleratorBoltBehaviour.OnHit","EnergySwordBladeClashBehaviour.OnCollisionEnter2D","FireballBehaviour.OnCollisionEnter2D",
            "IonBoltBehaviour.DoHitCheck","IonBoltBehaviour.<Awake>b__14_0","LavaBehaviour.DoSplash",
            "PowerHammerBehaviour.OnCollisionEnter2D","AndroidSparkCreator.FixedUpdate","BlasterboltBehaviour.Impact",
            "DamagableMachineryBehaviour.OnEMPHit","DamagableMachineryBehaviour.Update","DamagableMachineryBehaviour.ActOnDamage",
            "DecimatorBehaviour.OnTriggerEnter2D","EffectGunBehaviour.Use","EnergyVesselLightningBehaviour.Update",
            "FireworksBehaviour.Explode","GenericScifiWeapon40Behaviour.Fire","GorseProjectileBehaviour.OnCollisionEnter2D",
            "JavelinMissileBehaviour.Explode","JavelinMissileBehaviour.OnEMPHit","LaserTurretBehaviour.SetAsBroken",
            "MachineGunBehaviour.OnEntry","MachineGunBehaviour.OnExit","MachineGunBehaviour.OnRicochet","LimbBehaviour.Crush",
            "StunnerBehaviour.Update","TankBarrelBehaviour.Shoot","TeslaCoilLightningBoltBehaviour.Update",
            "CathodeLightBehaviour.Break","GlowtubeBehaviour.Break","AdhesiveCouplerBehaviour.Stick","AdhesiveCouplerBehaviour.StickTo",
            "InstantiateObjectBehaviour.Instantiate","PhysicalBehaviour.OnCollisionEnter2D",
            "ProjectileLauncherBehaviour+<LaunchRoutine>d__36.MoveNext","SpikeGrenadeBehaviour+<IgniteRoutine>d__13.MoveNext",
            "RayCannonBehaviour+<ShootRoutine>d__27.MoveNext"
        };
        var game=typeof(Global).Assembly;
        foreach(var name in targets){
            try{
                int split=name.LastIndexOf('.');var type=game.GetType(name.Substring(0,split));
                if(type==null)continue;
                foreach(var method in AccessTools.GetDeclaredMethods(type).Where(m=>m.Name==name.Substring(split+1)))
                    hooks.Patch(method,transpiler:new HarmonyMethod(typeof(Link),"VisualCalls"));
            }catch(Exception e){Trace("visual hook "+name+" "+e.Message);}
        }
    }
    static IEnumerable<CodeInstruction> VisualCalls(IEnumerable<CodeInstruction> code,MethodBase __originalMethod){
        foreach(var ins in code){
            var method=ins.operand as MethodInfo;
            if(__originalMethod.DeclaringType==typeof(EnergyVesselLightningBehaviour)){
                // Native lightning owns its sparks. The guest must not also deal damage.
                if(method!=null && method.DeclaringType==typeof(ExplosionCreator) && method.Name=="Explode"){
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    ins.operand=AccessTools.Method(typeof(Link),"LightningImpact");
                }
            }else if(__originalMethod.DeclaringType==typeof(FirearmBehaviour)){
                if(method!=null && method.DeclaringType==typeof(ParticleSystem) && method.Name=="Emit" &&
                    method.GetParameters().Length==2 && method.GetParameters()[0].ParameterType==typeof(ParticleSystem.EmitParams)){
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    ins.opcode=OpCodes.Call;ins.operand=AccessTools.Method(typeof(Link),"EmitShell");
                }
            }else if(ins.opcode==OpCodes.Call && method!=null && method.Name=="Instantiate" &&
                method.DeclaringType==typeof(UnityEngine.Object) && method.ReturnType==typeof(GameObject)){
                var args=method.GetParameters().Select(x=>x.ParameterType).ToArray();
                if(args.SequenceEqual(new[]{typeof(GameObject),typeof(Vector3),typeof(Quaternion)})){
                    if(__originalMethod.DeclaringType==typeof(RocketLauncherBehaviour)){
                        yield return new CodeInstruction(OpCodes.Ldarg_0);
                        ins.operand=AccessTools.Method(typeof(Link),"SpawnRocket");
                    }else ins.operand=AccessTools.Method(typeof(Link),"SpawnVisual");
                }
                else if(args.SequenceEqual(new[]{typeof(GameObject),typeof(Vector3),typeof(Quaternion),typeof(Transform)}))ins.operand=AccessTools.Method(typeof(Link),"SpawnChildVisual");
            }
            yield return ins;
        }
    }
    static void EmitShell(ParticleSystem system,ParticleSystem.EmitParams emission,int count,FirearmBehaviour gun){
        system.Emit(emission,count);
        if(!self || !self.host || self.peers.Count==0)return;
        Item item;
        if(!self.audioOwners.TryGetValue(gun.transform.root.gameObject,out item))return;
        int slot=Array.IndexOf(item.guns,gun);
        if(slot>=0)Burst(15,emission.position,emission.velocity,item.id,slot,emission.rotation);
    }
    static GameObject SpawnRocket(GameObject prefab,Vector3 position,Quaternion rotation,RocketLauncherBehaviour launcher){
        var go=Instantiate(prefab,position,rotation);
        // Vanilla aligns the rocket only after Instantiate. Include that direction in the first packet.
        if(self && self.host && go){
            go.transform.right=launcher.BarrelDirection;
            self.StartFlight(prefab,go);
        }
        return go;
    }
    static GameObject SpawnVisual(GameObject prefab,Vector3 position,Quaternion rotation){
        var go=Instantiate(prefab,position,rotation);ObserveVisual(prefab,go);return go;
    }
    static GameObject SpawnChildVisual(GameObject prefab,Vector3 position,Quaternion rotation,Transform parent){
        var go=Instantiate(prefab,position,rotation,parent);
        if(self && self.host && prefab.name=="BlasterImpactHole")self.SendHole(go,parent);
        else ObserveVisual(prefab,go);
        return go;
    }
    static void ObserveVisual(GameObject prefab,GameObject go){
        if(!self || !self.host || !go || !prefab)return;
        int index=Array.IndexOf(visualNames,prefab.name);
        if(index<0){if(go.GetComponentInChildren<Rigidbody2D>(true))self.TrackSecondary(prefab,go);
            else self.StartFlight(prefab,go);return;}
        self.StartCoroutine(self.VisualPose(go,index));
    }
    System.Collections.IEnumerator VisualPose(GameObject go,int index){
        yield return null;
        if(!go)yield break;
        int tint=0;
        var blood=go.GetComponentInChildren<BloodExplosionBehaviour>(true);
        if(blood && bloodColors.TryGetValue(blood,out tint))bloodColors.Remove(blood);
        if(host)Burst(12,go.transform.position,go.transform.lossyScale,tint,index,go.transform.eulerAngles.z);
    }
    void ShowVisual(int index,Vector2 position,Vector2 scale,float angle,int tint=0){
        if(index<0 || index>=visualNames.Length || Mathf.Abs(scale.x)>100 || Mathf.Abs(scale.y)>100)return;
        if(!visualPrefabs[index] && Now>=rescanAt){
            rescanAt=Now+5;
            foreach(var particle in Resources.FindObjectsOfTypeAll<ParticleSystem>()){
                if(!particle || particle.gameObject.scene.IsValid())continue;
                var go=particle.transform.root.gameObject;
                int k=Array.IndexOf(visualNames,go.name);
                if(k<0 || visualPrefabs[k] || go.GetComponentInChildren<Rigidbody2D>(true))continue;
                if(go.GetComponentsInChildren<MonoBehaviour>(true).Any(b=>b && !VisualScript(b)))continue;
                visualPrefabs[k]=go;
            }
        }
        var prefab=visualPrefabs[index];if(!prefab)return;
        var copy=Instantiate(prefab,position,Quaternion.Euler(0,0,angle));
        foreach(var component in copy.GetComponentsInChildren<MonoBehaviour>(true))
            if(component is ExplosiveBehaviour || component is OnlyExplosionBehaviour || component is BloodExplosionBehaviour)component.enabled=false;
        var poolHelper=copy.GetComponentInChildren<PoolableParticleSystemHelper>(true);
        if(poolHelper){
            Destroy(poolHelper);
            var particles=copy.GetComponentInChildren<ParticleSystem>(true);
            if(particles){var main=particles.main;main.stopAction=ParticleSystemStopAction.None;particles.Play(true);}
        }
        var blood=copy.GetComponentInChildren<BloodExplosionBehaviour>(true);
        if(blood && tint!=0)blood.SetColor(new Color32((byte)tint,(byte)(tint>>8),(byte)(tint>>16),(byte)(tint>>24)));
        copy.transform.localScale=new Vector3(scale.x,scale.y,copy.transform.localScale.z);
        Destroy(copy,15);
    }
    static bool VisualScript(MonoBehaviour b){
        return b is PoolableParticleSystemHelper || b is ExplosionSoundBehviour || b is ActivateIfFancyEffects || b is DeleteAfterTime ||
            b is AudioSourceTimeScaleBehaviour || b is ExplosiveBehaviour || b is OnlyExplosionBehaviour ||
            b is BloodExplosionBehaviour || b is FancyBloodSplatController || b is Optout;
    }
}
}
