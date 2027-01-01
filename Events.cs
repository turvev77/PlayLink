using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using HarmonyLib;
namespace PPGO {
public sealed partial class Link {
    bool usingKey;
    ContinuousActivationBehaviour continuous;
    void BindContinuous(){
        if(!host || !Global.main || continuous==ContinuousActivationBehaviour.Instance)return;
        if(continuous)continuous.OnContinuousUpdate.RemoveListener(HeldUpdate);
        continuous=ContinuousActivationBehaviour.Instance;
        if(continuous)continuous.OnContinuousUpdate.AddListener(HeldUpdate);
    }
    void HeldUpdate(float dt){
        if(!host || !scene || scene.Paused || peers.Count==0)return;
        foreach(var p in peers.ToArray()){
            var body=p.usingBody;
            if(!body || !p.edit || Now>p.useUntil || !body.isActiveAndEnabled || !body.Selectable){
                p.usingBody=null;continue;
            }
            var activation=new ActivationPropagation(true,0,null);
            Utils.Activations.SendContinuous(activation,body);
            body.gameObject.BroadcastMessage("UseContinuous",activation,SendMessageOptions.DontRequireReceiver);
        }
    }
    void PatchEvents(){
        hooks.Patch(AccessTools.Method(typeof(PoolGenerator),"RequestPrefab"),null,new HarmonyMethod(typeof(Link),"OnPool"));
        EffectHook(typeof(ClearButtonBehaviour),"ClearEverything","ClearClick");
        EffectHook(typeof(BloodExplosionBehaviour),"SetColor","BloodTint",typeof(Color));
        EffectHook(typeof(AudioSource),"PlayOneShot","PlayedClip",typeof(AudioClip),typeof(float));
        EffectHook(typeof(AudioSource),"Play","PlayedSource");
        EffectHook(typeof(MachineGunBehaviour),"Shoot","MachineFlash");
        EffectHook(typeof(ExcaliburBehaviour),"Use","SwordStart",typeof(ActivationPropagation));
        EffectHook(typeof(ObjectPoolBehaviour),"Return","BeforeReturn",typeof(GameObject));
        EffectHook(typeof(DestroyableBehaviour),"Break","HostBreak",typeof(Vector2));
        foreach(var type in new[]{typeof(DestroyableBehaviour),typeof(VaseBehaviour)}){
            var method=AccessTools.DeclaredMethod(type,"OnDebrisCreated");
            if(method!=null)hooks.Patch(method,null,new HarmonyMethod(typeof(Link),"DebrisCreated"));
        }
    }
    // The host transmits both the removal and its tracked debris. Local heat and
    // impact checks must not spawn an independent second set on the replica.
    static bool HostBreak(DestroyableBehaviour __instance){
        if(!self || !self.Guest || !__instance)return true;
        var body=__instance.GetComponentInParent<Rigidbody2D>();
        return !body || !self.addresses.ContainsKey(body);
    }
    static void MachineFlash(MachineGunBehaviour __instance){
        if(!self || !self.host || !__instance || !__instance.enabled)return;
        int id,index;
        if(self.Address(__instance.GetComponent<Rigidbody2D>(),out id,out index) && id!=0)
            Burst(13,__instance.transform.position,Vector2.zero,id,index);
    }
    static void SwordStart(ExcaliburBehaviour __instance,bool ___performingSpell){
        if(!self || !self.host || ___performingSpell)return;
        int id,index;
        if(self.Address(__instance.GetComponent<Rigidbody2D>(),out id,out index) && id!=0)
            Burst(14,__instance.transform.position,Vector2.zero,id,index);
    }
    static bool ClearClick(ClearButtonBehaviour __instance){
        if(!self || !self.Active)return true;
        if(self.clearing && self.host){self.AnnounceClear();return true;}
        self.ConfirmClear(__instance);return false;
    }
    void RequestClear(Peer p){
        if(!p.ready || !p.clear || p.spectating || Now<p.nextClear)return;
        var button=Resources.FindObjectsOfTypeAll<ClearButtonBehaviour>().FirstOrDefault(x=>x && x.gameObject.scene==scene.gameObject.scene);
        if(!button)return;
        p.nextClear=Now+2;
        RunClear(button);
    }
    // Native ClearMap scans active objects by layer. Include inactive and
    // detached pieces, but only from this scene's spawn list and network items.
    void ClearSpawned(){
        var old=new HashSet<GameObject>();
        foreach(var root in CatalogBehaviour.SpawnedGameObjects)
            if(root && root.scene==scene.gameObject.scene)old.Add(root);
        foreach(var item in world.Values){
            if(item.root)old.Add(item.root);
            foreach(var part in item.parts)
                if(part.rb && (!item.root || !part.rb.transform.IsChildOf(item.root.transform)))
                    old.Add(part.rb.gameObject);
        }
        foreach(var root in old)CatalogBehaviour.SpawnedGameObjects.Remove(root);
        if(host){
            foreach(var f in flying.Values)if(f.go && f.go.activeInHierarchy)old.Add(f.go);
            foreach(var entry in activeVisuals)if(entry.root)old.Add(entry.root);
        }
        foreach(var p in peers){
            // Preserve session messages, permissions and chat in their original order.
            int queued=p.backlog.Count;
            for(int i=0;i<queued;i++){
                var bytes=p.backlog.Dequeue();
                if(!Wire.ObsoleteAfterClear((Op)bytes[3],host))p.backlog.Enqueue(bytes);
            }
            if(p.backlog.Count<queued){p.congested=false;p.queueStart=Now;}
            p.batch.SetLength(0);
            p.usingBody=null;Release(p);p.build=null;p.sentWires.Clear();
            p.nextSync=p.nextSpawn=p.nextBuild=0;
            p.loadingUntil=p.nextObjects=p.nextRepair=p.nextInventory=0;
        }
        ClearWorld();
        // Destroy is deferred by Unity. The old roots have already left the
        // catalogue so a scan later in this frame cannot register them again.
        foreach(var root in old)if(root)Destroy(root);
        scanAt=Now+.15f;
    }
    void AnnounceClear(){
        ClearSpawned();
        foreach(var p in peers)if(p.ready){
            p.clearFrame=frame;p.clearFlight=flightSerial;
            p.sceneRevision=unchecked(p.sceneRevision+1);
            Send(p,Op.Clear,w=>{w.Write(p.sceneRevision);w.Write(frame);w.Write(flightSerial);});
        }
    }
    void ClearReplica(BinaryReader r){
        var peer=peers[0];uint revision=r.ReadUInt32();
        if(!Wire.Newer(peer.sceneRevision,revision))return;
        ApplyClear(peer,revision,r.ReadUInt32(),r.ReadInt32());
    }
    void ApplyClear(Peer peer,uint revision,uint boundary,int flight){
        clearedFlight=flight;
        EndSnapshot(peer,false);peer.sceneRevision=revision;
        var button=Resources.FindObjectsOfTypeAll<ClearButtonBehaviour>().FirstOrDefault(x=>x && x.gameObject.scene==scene.gameObject.scene);
        ClearSpawned();lastApplied=boundary;
        if(button)scene.ClearMap(button.ToRemove,false);
        NotificationControllerBehaviour.Show("Cleared chamber");
    }
    readonly Dictionary<GameObject,Item> audioOwners=new Dictionary<GameObject,Item>();
    static readonly Dictionary<Type,FieldInfo[]> clipFields=new Dictionary<Type,FieldInfo[]>();
    static IEnumerable<AudioClip> Clips(GameObject root){
        foreach(var source in root.GetComponentsInChildren<AudioSource>(true))if(source.clip)yield return source.clip;
        foreach(var c in root.GetComponentsInChildren<MonoBehaviour>(true)){
            if(!c)continue;
            var physical=c as PhysicalBehaviour;
            if(physical && physical.Properties){
                foreach(var field in typeof(PhysicalProperties).GetFields(BindingFlags.Instance|BindingFlags.Public)){
                    if(field.FieldType==typeof(AudioClip)){var clip=field.GetValue(physical.Properties) as AudioClip;if(clip)yield return clip;}
                    if(field.FieldType==typeof(AudioClip[])){
                        var clips=field.GetValue(physical.Properties) as AudioClip[];
                        if(clips!=null)foreach(var clip in clips)if(clip)yield return clip;
                    }
                }
            }
            var t=c.GetType();FieldInfo[] fields;
            if(!clipFields.TryGetValue(t,out fields))clipFields[t]=fields=t.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
                .Where(f=>f.FieldType==typeof(AudioClip)||f.FieldType==typeof(AudioClip[])).ToArray();
            foreach(var field in fields){
                var value=field.GetValue(c);var one=value as AudioClip;
                if(one)yield return one;
                var list=value as AudioClip[];if(list!=null)foreach(var clip in list)if(clip)yield return clip;
            }
        }
    }
    static void PlayedClip(AudioSource __instance,AudioClip __0,float __1){
        if(!self || !self.host || !__instance || !__instance.isActiveAndEnabled || !__0 || self.peers.Count==0)return;
        try{self.EmitSound(__instance,__0,__1);}catch(Exception e){self.Trace("sound "+e.Message);}
    }
    static void PlayedSource(AudioSource __instance){
        if(self && self.host && __instance && !__instance.loop)PlayedClip(__instance,__instance.clip,1);
    }
    float soundWindow;int soundCount;
    void EmitSound(AudioSource source,AudioClip clip,float volume){
        Item item=null;
        for(var t=source.transform;t;t=t.parent)if(audioOwners.TryGetValue(t.gameObject,out item))break;
        if(item==null || !item.root)return;
        if(Now>=soundWindow){soundWindow=Now+.1f;soundCount=0;}
        if(soundCount>=18)return;
        var all=item.root.GetComponentsInChildren<AudioSource>(true);
        int slot=Array.IndexOf(all,source);if(slot<0 || slot>254 || clip.name.Length>128)return;
        soundCount++;
        All(Op.Audio,w=>{w.Write(item.id);w.Write((byte)slot);w.Write(clip.name);w.Write(Safe(volume,3));w.Write(Safe(source.volume,1));w.Write(Safe(source.pitch,3));});
    }
    void ReadSound(BinaryReader r){
        Item item;if(!world.TryGetValue(r.ReadInt32(),out item)||!item.root)return;
        int slot=r.ReadByte();var name=Wire.Str(r,128);float gain=Wire.Number(r,3),volume=Wire.Number(r,1),pitch=Wire.Number(r,3);
        if(item.fx.created==Time.frameCount)StartCoroutine(DelayedSound(item,slot,name,gain,volume,pitch));
        else LocalSound(item,slot,name,gain,volume,pitch);
    }
    System.Collections.IEnumerator DelayedSound(Item item,int slot,string name,float gain,float volume,float pitch){
        yield return null;
        if(Guest && item.root)LocalSound(item,slot,name,gain,volume,pitch);
    }
    AudioClip SoundClip(Item item,string name){
        if(item.fx.clipsByName==null){
            item.fx.clipsByName=new Dictionary<string,AudioClip>();
            foreach(var clip in Clips(item.root))item.fx.clipsByName[clip.name]=clip;
        }
        AudioClip sound;
        if(item.fx.clipsByName.TryGetValue(name,out sound))return sound;
        return null;
    }
    void LocalSound(Item item,int slot,string name,float gain,float volume,float pitch){
        var sound=SoundClip(item,name);if(!sound)return;
        var sources=item.root.GetComponentsInChildren<AudioSource>(true);
        if(slot>=sources.Length || !sources[slot])return;
          if(!sources[slot].gameObject.activeInHierarchy){var proxy=item.root.GetComponentInChildren<AudioSource>();if(proxy && proxy.isActiveAndEnabled)proxy.PlayOneShot(sound,Mathf.Clamp(gain*volume,0,3));return;}
        var source=sources[slot];
        if(!source.enabled)source.enabled=true;
        source.volume=Mathf.Clamp01(volume);source.pitch=pitch;source.PlayOneShot(sound,Mathf.Max(0,gain));
    }
}
}
