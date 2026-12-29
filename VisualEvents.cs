using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
namespace PlayLink {
public sealed partial class Link {
    // IDs are local to this protocol. Never resolve a resource name supplied by a peer.
    static readonly string[] visualNames={
        "BlasterImpact","LargeBlasterImpact","IonExplosion","Explosion","BigExplosion","EnormousExplosion",
        "FireballExplosion","RayCannonExplosion","SpikeExplosion Variant","Disintegration","BigZap","Spark","HugeZap",
        "BrokenElectronicsSpark","Power hammer impact","StunImpact","MachineGunImpact","MachineGunRicochet",
        "Slime Splat","Glow gas","EnergySwordClash","Tank muzzle flash Variant","RigidifyMuzzleFlash Variant",
        "HealGunMuzzleflash","LavaImpact","FuseBlown","Big muzzle flash Variant","BloodExplosion","Alien Blood Explosion Variant",
        "FireworksBurst1","FireworksBurst2","FireworksBurst3","FireworksBurst4","FireworksBurst5","FireworksBurst6",
        "FireworksBurst7","FireworksBurst8","FireworksBurst9","FireworksBurst10","FireworksBurst11","FireworksBurst12"
    };
    readonly GameObject[] visualPrefabs=new GameObject[visualNames.Length];
    float rescanAt;
    void PatchVisuals(){
        var targets=new[]{
            "AcceleratorBoltBehaviour.OnHit","EnergySwordBladeClashBehaviour.OnCollisionEnter2D","FireballBehaviour.OnCollisionEnter2D",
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
    static IEnumerable<CodeInstruction> VisualCalls(IEnumerable<CodeInstruction> code){
        foreach(var ins in code){
            var method=ins.operand as MethodInfo;
            if(ins.opcode==OpCodes.Call && method!=null && method.Name=="Instantiate" &&
                method.DeclaringType==typeof(UnityEngine.Object) && method.ReturnType==typeof(GameObject)){
                var args=method.GetParameters().Select(x=>x.ParameterType).ToArray();
                if(args.SequenceEqual(new[]{typeof(GameObject),typeof(Vector3),typeof(Quaternion)}))ins.operand=AccessTools.Method(typeof(Link),"SpawnVisual");
                else if(args.SequenceEqual(new[]{typeof(GameObject),typeof(Vector3),typeof(Quaternion),typeof(Transform)}))ins.operand=AccessTools.Method(typeof(Link),"SpawnChildVisual");
            }
            yield return ins;
        }
    }
    static GameObject SpawnVisual(GameObject prefab,Vector3 position,Quaternion rotation){
        var go=Instantiate(prefab,position,rotation);ObserveVisual(prefab,go);return go;
    }
    static GameObject SpawnChildVisual(GameObject prefab,Vector3 position,Quaternion rotation,Transform parent){
        var go=Instantiate(prefab,position,rotation,parent);ObserveVisual(prefab,go);return go;
    }
    static void ObserveVisual(GameObject prefab,GameObject go){
        if(!self || !self.host || !go || !prefab)return;
        int index=Array.IndexOf(visualNames,prefab.name);if(index<0)return;
        self.StartCoroutine(self.VisualPose(go,index));
    }
    System.Collections.IEnumerator VisualPose(GameObject go,int index){
        yield return null;
        if(host && go)Burst(12,go.transform.position,go.transform.lossyScale,0,index,go.transform.eulerAngles.z);
    }
    void ShowVisual(int index,Vector2 position,Vector2 scale,float angle){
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
        copy.transform.localScale=new Vector3(scale.x,scale.y,copy.transform.localScale.z);
        Destroy(copy,15);
    }
    static bool VisualScript(MonoBehaviour b){
        return b is ExplosionSoundBehviour || b is ActivateIfFancyEffects || b is DeleteAfterTime ||
            b is AudioSourceTimeScaleBehaviour || b is ExplosiveBehaviour || b is OnlyExplosionBehaviour ||
            b is BloodExplosionBehaviour || b is FancyBloodSplatController || b is Optout;
    }
}
}
