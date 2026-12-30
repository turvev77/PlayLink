using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;
namespace PPGO {
public sealed partial class Link {
    sealed class TimedVisual {
        public GameObject root;
        public byte kind;
        public float started;
        public SeismicChargeExplosionBehaviour charge;
    }
    readonly List<TimedVisual> activeVisuals=new List<TimedVisual>();
    static readonly System.Reflection.FieldInfo seismicTime=AccessTools.Field(typeof(SeismicChargeExplosionBehaviour),"time");
    static readonly System.Reflection.FieldInfo seismicMute=AccessTools.Field(typeof(SeismicChargeExplosionBehaviour),"muted");
    static void SeismicFlash(SeismicChargeExplosionBehaviour __instance){
        if(self && self.host)self.RegisterVisual(__instance.gameObject,18,__instance);
    }
    static void Singularity(BlackHoleBehaviour __instance){
        if(self && self.host)self.RegisterVisual(__instance.gameObject,19,null);
    }
    void RegisterVisual(GameObject root,byte kind,SeismicChargeExplosionBehaviour charge){
        activeVisuals.RemoveAll(x=>!x.root);
        activeVisuals.Add(new TimedVisual{root=root,started=Time.time,kind=kind,charge=charge});
        if(peers.Count!=0)Burst(kind,root.transform.position,Vector2.zero);
    }
    void SyncVisuals(Peer p){
        activeVisuals.RemoveAll(x=>!x.root);
        foreach(var entry in activeVisuals){
            var pos=(Vector2)entry.root.transform.position;
            if(!Valid(pos) || !entry.root.activeInHierarchy)continue;
            float age=entry.charge?(float)seismicTime.GetValue(entry.charge):Time.time-entry.started;
            if(entry.charge && age>=entry.charge.MuteEndSecond)continue;
            Send(p,Op.Burst,w=>{
                w.Write(entry.kind);WritePos(w,pos);WritePos(w,Vector2.zero);
                w.Write(0);w.Write((byte)0);w.Write(Mathf.Max(0,age));
            });
        }
    }
    static void LightningImpact(ExplosionCreator.ExplosionParameters args,EnergyVesselLightningBehaviour bolt){
        if(self && self.Guest && bolt.GetComponentInParent<SeismicChargeExplosionBehaviour>())return;
        ExplosionCreator.Explode(args);
    }
    void PlayTimedVisual(int kind,Vector2 pos,float age){
        if(age<0 || age>60)return;
        GameObject prefab=null;
        if(kind==18){
            var asset=Allowed("Energy Vessel Explosive",true);
            var source=asset?asset.Prefab.GetComponentInChildren<SeismicChargeBehaviour>(true):null;
            if(source)prefab=source.ExplosionPrefab;
        }else{
            var asset=Allowed("Decimator",true);
            var source=asset?asset.Prefab.GetComponentInChildren<DecimatorBehaviour>(true):null;
            if(source)prefab=source.BlackHole;
        }
        if(!prefab)return;
        var life=prefab.GetComponent<DeleteAfterTime>();
        if(life && age>=life.Life)return;
        activeVisuals.RemoveAll(x=>!x.root);
        var copy=Instantiate(prefab,pos,Quaternion.identity);
        var effect=copy.GetComponent<SeismicChargeExplosionBehaviour>();
        var hole=copy.GetComponent<BlackHoleBehaviour>();
        // The native timeline re-enables this script. LocalOnly blocks its physics on guests.
        if(!hole && !effect){Destroy(copy);return;}
        activeVisuals.Add(new TimedVisual{root=copy,charge=effect,kind=(byte)kind});
        foreach(var hit in copy.GetComponentsInChildren<Collider2D>(true))hit.enabled=false;
        foreach(var force in copy.GetComponentsInChildren<Effector2D>(true)){
            force.useColliderMask=true;force.colliderMask=0;
        }
        if(age<=0)return;
        if(effect)seismicTime.SetValue(effect,age);
        var expiry=copy.GetComponent<DeleteAfterTime>();
        if(expiry)AccessTools.Field(typeof(DeleteAfterTime),"time").SetValue(expiry,age);
        var timed=copy.GetComponent<DoAtTime>();
        if(timed){
            AccessTools.Field(typeof(DoAtTime),"time").SetValue(timed,age);
            foreach(var step in timed.Events)if(step.Time<=age && step.Name=="shock")step.Passed=true;
        }
        StartCoroutine(SeekVisualSound(copy,age));
    }
    System.Collections.IEnumerator SeekVisualSound(GameObject copy,float age){
        yield return null;
        if(!copy)yield break;
        foreach(var source in copy.GetComponentsInChildren<AudioSource>()){
            if(!source || !source.clip || !source.isPlaying || source.clip.length<=0)continue;
            if(!source.loop && age>=source.clip.length)source.Stop();
            else source.time=age%source.clip.length;
        }
    }
    bool mutedByVisual;
    void CheckVisualMute(){
        if(activeVisuals.Count==0 && !mutedByVisual)return;
        bool muted=false;
        for(int i=activeVisuals.Count-1;i>=0;i--){
            var entry=activeVisuals[i];
            if(!entry.root){activeVisuals.RemoveAt(i);continue;}
            if(entry.charge && (bool)seismicMute.GetValue(entry.charge))muted=true;
        }
        // Vanilla uses one mute flag, even when two charges overlap.
        if(CameraListenerBehaviour.main){
            if(muted)CameraListenerBehaviour.main.Mute();
            else if(mutedByVisual)CameraListenerBehaviour.main.Unmute();
        }
        mutedByVisual=muted;
    }
    void ClearSeismic(){
        if(!host)foreach(var entry in activeVisuals)if(entry.root){
            if(entry.charge && (bool)seismicMute.GetValue(entry.charge))mutedByVisual=true;
            entry.root.SetActive(false);Destroy(entry.root);
        }
        activeVisuals.Clear();
        if(mutedByVisual && CameraListenerBehaviour.main)CameraListenerBehaviour.main.Unmute();
        mutedByVisual=false;
    }
}
}
