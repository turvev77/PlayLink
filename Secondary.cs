using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using HarmonyLib;
namespace PPGO {
public sealed partial class Link {
    readonly Dictionary<BloodExplosionBehaviour,int> bloodColors=new Dictionary<BloodExplosionBehaviour,int>();
    static void BloodTint(BloodExplosionBehaviour __instance,Color __0){
        if(!self || !self.host || !__instance)return;
        if(self.bloodColors.Count>256)self.bloodColors.Clear();
        Color32 c=__0;self.bloodColors[__instance]=c.r|(c.g<<8)|(c.b<<16)|(c.a<<24);
    }
    static void BeforeReturn(ObjectPoolBehaviour __instance,GameObject __0){
        if(self && self.host && __0 && self.flying.Count!=0 && __0.GetComponent<ArchelixCasterBoltBehaviour>())self.EndFlight(__0);
        if(!self || !self.host || !__0 || !(__instance is BulletTracerPool))return;
        var line=__0.GetComponent<LineRenderer>();
        if(!line || !self.traces.Remove(line) || line.positionCount<2)return;
        var a=line.GetPosition(0);var b=line.GetPosition(1);
        if(!line.useWorldSpace){a=line.transform.TransformPoint(a);b=line.transform.TransformPoint(b);}
        if((a-b).sqrMagnitude>.0001f)Burst(3,a,b,0,0,line.widthMultiplier);
    }
    void PlayMuzzle(FirearmBehaviour gun){
        if(gun.MuzzleFlashEffectOverride){
            var obj=Instantiate(gun.MuzzleFlashEffectOverride,gun.BarrelPosition,Quaternion.identity);
            obj.transform.right=gun.BarrelDirection;
            return;
        }
        var muzzle=AccessTools.Field(typeof(FirearmBehaviour),"muzzleTransform").GetValue(gun) as Transform;
        var flash=AccessTools.Field(typeof(FirearmBehaviour),"flash").GetValue(gun) as ParticleSystem;
        if(!muzzle || !flash)return;
        float scale=gun.Cartridge?Mathf.Clamp(Mathf.Pow(gun.Cartridge.Damage*gun.BulletsPerShot,.6f)/4,.5f,2.5f):1;
        muzzle.localScale=new Vector3(gun.transform.lossyScale.x>0?scale:-scale,scale,scale);
        muzzle.position=gun.BarrelPosition;
        flash.Play(true);
    }
    readonly Dictionary<string,GameObject> secondary=new Dictionary<string,GameObject>();
    void LoadSecondary(){
        if(secondary.Count!=0 || !CatalogBehaviour.Main)return;
        foreach(var asset in CatalogBehaviour.Main.Catalog.Items){
            if(!asset || !asset.Prefab || asset.IsLocked)continue;
            foreach(var c in asset.Prefab.GetComponentsInChildren<MonoBehaviour>(true)){
                if(!c)continue;
                string field=c is DestroyableBehaviour?"DebrisPrefab":c is ExcaliburBehaviour?"FireBallPrefab":
                    c is GorseDroolingBehaviour || c is TankBarrelBehaviour?"Projectile":
                    c is ProjectileLauncherBehaviour?"projectilePrefab":c is SpikeGrenadeBehaviour?"SpikePrefab":null;
                if(field==null)continue;
                var info=AccessTools.Field(c.GetType(),field);
                var prefab=info==null?null:info.GetValue(c) as GameObject;
                if(prefab && prefab.GetComponentInChildren<Rigidbody2D>(true))secondary["@"+prefab.name]=prefab;
            }
        }
    }
    static void DebrisCreated(DestroyableBehaviour __instance,GameObject __0){
        if(self && self.host && __instance && __0)self.TrackSecondary(__instance.DebrisPrefab,__0);
    }
    void TrackSecondary(GameObject prefab,GameObject obj){
        if(!prefab || !obj || tracked.Contains(obj))return;
        LoadSecondary();GameObject allowed;
        if(!secondary.TryGetValue("@"+prefab.name,out allowed) || prefab!=allowed){
            var asset=CatalogBehaviour.Main.Catalog.Items.FirstOrDefault(x=>x && !x.IsLocked && x.Prefab==prefab);
            if(asset)Track(obj,asset.name,++serial);
            return;
        }
        Track(obj,"@"+prefab.name,++serial);
    }
    void CreateSecondary(SpawnRecord record){
        LoadSecondary();GameObject prefab;
        if(!secondary.TryGetValue(record.name,out prefab) || !prefab)return;
        var staging=new GameObject("PPGO staging");staging.SetActive(false);
        var obj=Instantiate(prefab,record.pos,Quaternion.Euler(0,0,record.angle),staging.transform);
        Resize(obj.transform,record.size);
        foreach(var script in obj.GetComponentsInChildren<MonoBehaviour>(true)){
            if(!script)continue;
            if(script is RandomForceAtStart || script is FireballBehaviour || script is GorseProjectileBehaviour ||
                script is ProjectileBehaviour || script is OnlyExplosionBehaviour || script is ExplosiveBehaviour ||
                script is JavelinMissileBehaviour || script is InstantiateObjectBehaviour || script is DoAtTimeOnce ||
                script is PointToVelocityBehaviour || script is DeleteAfterTime)script.enabled=false;
        }
        if(!Track(obj,record.name,record.id)){Destroy(staging);return;}
        obj.transform.SetParent(null,true);Destroy(staging);
    }
}
}
