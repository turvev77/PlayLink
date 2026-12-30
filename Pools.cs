using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;
namespace PPGO {
public sealed partial class Link {
    static readonly string[] poolNames={"FireExtSprayEffect Poolable","FlamethrowerVFX Poolable","Poolable railgun impact","Archelix Impact Poolable","Beam repeater impact poolable","Spike Repeater Muzzleflash"};
    readonly List<KeyValuePair<int,GameObject>> pooled=new List<KeyValuePair<int,GameObject>>();
    readonly List<GameObject> holes=new List<GameObject>();
    readonly GameObject[] poolAssets=new GameObject[poolNames.Length];
    GameObject holeAsset;
    int sprays;
    static void OnPool(GameObject __0,GameObject __result){
        if(!self || !self.host || !__result || !__0 || self.peers.Count==0)return;
        var name=__0.name;
        if(name=="Archelix bolt poolable"){self.StartFlight(__0,__result);return;}
        int n=Array.IndexOf(poolNames,name);
        if(n>=0 && self.pooled.Count<64)self.pooled.Add(new KeyValuePair<int,GameObject>(n,__result));
    }
    void EndFlight(GameObject go){
        foreach(var pair in flying){
            if(pair.Value.go!=go)continue;
            int id=pair.Key;uint seq=++flightTick;
            All(Op.Flight,w=>{WriteFlight(w,id,pair.Value,seq);w.Write(id);w.Write(seq+1);w.Write((byte)255);});
            flightTick++;flying.Remove(id);break;
        }
    }
    void FlushPools(){
        foreach(var pair in pooled){
            if(!pair.Value)continue;
            var t=pair.Value.transform;
            Burst(16,t.position,t.localScale,0,pair.Key,t.eulerAngles.z);
        }
        pooled.Clear();
    }
    void PlayPool(int slot,Vector2 pos,Vector2 scale,float angle){
        if(slot>=poolNames.Length || !PoolGenerator.Instance || scale.sqrMagnitude>10000)return;
        if(!poolAssets[slot]){
            foreach(var ps in Resources.FindObjectsOfTypeAll<ParticleSystem>()){
                if(ps.gameObject.scene.IsValid())continue;
                var root=ps.transform.root.gameObject;
                int n=Array.IndexOf(poolNames,root.name);
                if(n>=0)poolAssets[n]=root;
            }
        }
        if(!poolAssets[slot])return;
        var go=PoolGenerator.Instance.RequestPrefab(poolAssets[slot],pos);if(!go)return;
        go.transform.localScale=new Vector3(scale.x,scale.y,1);
        go.transform.rotation=Quaternion.Euler(0,0,angle);
        var particles=go.GetComponentInChildren<ParticleSystem>();
        if(particles && !particles.isPlaying)particles.Play(true);
    }
    sealed class AttachedHole {
        public GameObject mark;
        public long serial;
        public int id,index;
        public Vector2 local;
    }
    readonly List<AttachedHole> hostHoles=new List<AttachedHole>();
    long holeSerial;
    bool pendingHoles;
    void FlushHoles(){
        if(!pendingHoles)return;
        pendingHoles=false;
        foreach(var peer in peers)if(peer.ready)SyncHoles(peer);
    }
    void SyncHoles(Peer peer,bool full=false){
        hostHoles.RemoveAll(h=>!h.mark || !Valid(h.mark.transform.position) || !Valid(h.local) || (h.id!=0 && !world.ContainsKey(h.id)));
        // A reliable packet contains up to 45 marks of 25 bytes each.
        int first=0;
        if(!full)while(first<hostHoles.Count && hostHoles[first].serial<=peer.lastHole)first++;
        for(int start=first;start<hostHoles.Count;start+=45){
            int end=Math.Min(start+45,hostHoles.Count);
            if(!Send(peer,Op.Holes,w=>{
                for(int i=start;i<end;i++){
                    var h=hostHoles[i];
                    w.Write(h.id);w.Write((byte)h.index);WritePos(w,h.mark.transform.position);
                    WritePos(w,h.local);w.Write(h.mark.transform.eulerAngles.z);
                }
            })){pendingHoles=true;break;}
            peer.lastHole=hostHoles[end-1].serial;
        }
    }
    void ReadHoles(BinaryReader r){
        long length=r.BaseStream.Length-r.BaseStream.Position;
        if(length%25!=0 || length>1125)return;
        for(int i=0;i<length/25;i++)PlaceHole(r.ReadInt32(),r.ReadByte(),ReadPos(r),ReadPos(r),Wire.Number(r,361));
    }
    void SendHole(GameObject go,Transform parent){
        int id=0,index=0;Vector2 local=Vector2.zero;
        var body=parent?parent.GetComponentInParent<Rigidbody2D>():null;
        if(body && Address(body,out id,out index))local=body.transform.InverseTransformPoint(go.transform.position);
        if(hostHoles.Count>=384)hostHoles.RemoveAt(0);
        hostHoles.Add(new AttachedHole{serial=++holeSerial,mark=go,id=id,index=index,local=local});
        pendingHoles=true;
    }
    void PlaceHole(int id,int index,Vector2 pos,Vector2 local,float angle){
        if(!holeAsset){
            var asset=Allowed("Blaster",true);if(!asset)return;
            var gun=asset.Prefab.GetComponentInChildren<BlasterBehaviour>(true);if(!gun)return;
            var bolt=AccessTools.Field(typeof(BlasterBehaviour),"Bolt").GetValue(gun) as GameObject;if(!bolt)return;
            holeAsset=AccessTools.Field(typeof(BlasterboltBehaviour),"HitDecal").GetValue(bolt.GetComponent<BlasterboltBehaviour>()) as GameObject;
        }
        if(!holeAsset)return;
        Transform parent=null;Item owner;
        if(id!=0){
            if(!world.TryGetValue(id,out owner) || index>=owner.parts.Length || !owner.parts[index].rb)return;
            parent=owner.parts[index].rb.transform;pos=parent.TransformPoint(local);
        }
        if(holes.Count>=384){if(holes[0])Destroy(holes[0]);holes.RemoveAt(0);}
        holes.Add(Instantiate(holeAsset,pos,Quaternion.Euler(0,0,angle),parent));
    }
}
}
