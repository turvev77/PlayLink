using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;
namespace PPGO {
public sealed partial class Link {
    readonly List<SeismicChargeExplosionBehaviour> seismic=new List<SeismicChargeExplosionBehaviour>();
    static void SeismicFlash(SeismicChargeExplosionBehaviour __instance){
        if(self && self.host && self.peers.Count!=0)Burst(18,__instance.transform.position,Vector2.zero);
    }
    static void LightningImpact(ExplosionCreator.ExplosionParameters args,EnergyVesselLightningBehaviour bolt){
        if(self && self.seismic.Count>0 && self.seismic.Contains(bolt.GetComponentInParent<SeismicChargeExplosionBehaviour>()))return;
        ExplosionCreator.Explode(args);
    }
    void PlaySeismic(Vector2 pos){
        var asset=Allowed("Energy Vessel Explosive",true);
        var charge=asset?asset.Prefab.GetComponentInChildren<SeismicChargeBehaviour>(true):null;
        if(!charge || !charge.ExplosionPrefab)return;
        seismic.RemoveAll(x=>!x);
        var copy=Instantiate(charge.ExplosionPrefab,pos,Quaternion.identity);
        var effect=copy.GetComponentInChildren<SeismicChargeExplosionBehaviour>(true);
        if(!effect){Destroy(copy);return;}
        seismic.Add(effect);
        // Keep the native timing and bolt shutdown, but exclude all bodies from the impulse.
        foreach(var hit in copy.GetComponentsInChildren<Collider2D>(true))hit.enabled=false;
        foreach(var force in copy.GetComponentsInChildren<Effector2D>(true)){
            force.useColliderMask=true;force.colliderMask=0;
        }
    }
    void ClearSeismic(){
        foreach(var effect in seismic)if(effect){
            if(CameraListenerBehaviour.main && (bool)AccessTools.Field(typeof(SeismicChargeExplosionBehaviour),"muted").GetValue(effect))
                CameraListenerBehaviour.main.Unmute();
            Destroy(effect.gameObject);
        }
        seismic.Clear();
    }
}
}
