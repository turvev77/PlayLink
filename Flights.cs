using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    static readonly string[] flights={"BlasterBolt","LaserCannonBolt Variant","Machine BlasterBolt Variant","Rifle Blaster Bolt Variant","BigBlaserBolt Variant","AcceleratorBolt","ion bolt","Stunbolt","LaunchedRocket","Archelix bolt poolable","Launched bazooka round"};
    bool flightsLoaded;
    readonly GameObject[] flightAssets=new GameObject[flights.Length];
    sealed class Flight{
        public GameObject go;
        public int kind;
        public Vector2 pos;
        public float angle,until,arrived,duration;public Vector2 from;
        public uint stamp;
    }
    readonly Dictionary<int,Flight> flying=new Dictionary<int,Flight>();
    int flightSerial,clearedFlight;uint flightTick;float nextFlight;
    void ClearFlights(){
        if(!host)foreach(var f in flying.Values)if(f.go)Destroy(f.go);
        flying.Clear();finished.Clear();
    }
    void StartFlight(GameObject prefab,GameObject go){
        int kind=Array.IndexOf(flights,prefab.name);
        if(kind<0 || flying.Count>=128 || peers.Count==0)return;
        EndFlight(go);
        var f=new Flight{go=go,kind=kind,until=Now+30};
        flying[++flightSerial]=f;
        uint seq=++flightTick;
        All(Op.Flight,w=>WriteFlight(w,flightSerial,f,seq));
    }
    static void WriteFlight(BinaryWriter w,int id,Flight f,uint seq){
        w.Write(id);w.Write(seq);w.Write((byte)f.kind);WritePos(w,f.go.transform.position);w.Write(f.go.transform.eulerAngles.z);
    }
    void PublishFlights(){
        if(flying.Count==0 || Now<nextFlight)return;
        nextFlight=Now+.025f;
        using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
            foreach(var pair in flying.ToArray()){
                var f=pair.Value;
                if(!f.go || !f.go.activeInHierarchy || f.until<Now){
                    flying.Remove(pair.Key);
                    uint seq=++flightTick;
                    All(Op.Flight,x=>{if(f.go)WriteFlight(x,pair.Key,f,seq);x.Write(pair.Key);x.Write(seq);x.Write((byte)255);});continue;
                }
                WriteFlight(w,pair.Key,f,++flightTick);
                if(stream.Length>=1000){var packet=stream.ToArray();All(Op.Flight,x=>x.Write(packet),true);stream.SetLength(0);}
            }
            if(stream.Length>0)All(Op.Flight,x=>x.Write(stream.ToArray()),true);
        }
    }
    readonly Dictionary<int,float> finished=new Dictionary<int,float>();
    void ReadFlight(BinaryReader r){
        while(r.BaseStream.Position<r.BaseStream.Length){
            int id=r.ReadInt32();uint seq=r.ReadUInt32();int kind=r.ReadByte();Flight f;
            if(kind==255){
                if(flying.TryGetValue(id,out f) && f.go){f.go.transform.position=f.pos;Destroy(f.go,f.go.GetComponent<ArchelixCasterBoltBehaviour>()?.045f:0f);}
                flying.Remove(id);
                if(finished.Count>=512)finished.Clear();
                finished[id]=Now+1;continue;
            }
            var pos=ReadPos(r);float angle=Wire.Number(r,361);float until;
            if(id<=clearedFlight || kind>=flights.Length || (finished.TryGetValue(id,out until) && until>Now))continue;
            if(!flying.TryGetValue(id,out f)){
                if(flying.Count>=128)continue;
                if(!flightAssets[kind] && !flightsLoaded){
                    flightsLoaded=true;
                    foreach(var asset in CatalogBehaviour.Main.Catalog.Items.Where(x=>x && x.Prefab && !x.IsLocked)){
                        foreach(var component in asset.Prefab.GetComponentsInChildren<MonoBehaviour>(true)){
                            if(!component)continue;
                            string field=component is ArchelixCasterBehaviour?"projectilePrefab":component is AcceleratorGunBehaviour?"ProjectilePrefab":component is BlasterBehaviour?"Bolt":component is LaserTurretBehaviour?"projectile":component is ProjectileLauncherBehaviour?"projectilePrefab":component is RocketLauncherBehaviour?"Projectile":null;
                            if(field==null)continue;
                            var go=HarmonyLib.AccessTools.Field(component.GetType(),field).GetValue(component) as GameObject;
                            if(!go)continue;
                            int n=Array.IndexOf(flights,go.name);if(n>=0)flightAssets[n]=go;
                        }
                    }
                }
                if(!flightAssets[kind])continue;
                var copy=Instantiate(flightAssets[kind],pos,Quaternion.Euler(0,0,angle));
                foreach(var rb in copy.GetComponentsInChildren<Rigidbody2D>(true))rb.simulated=false;
                foreach(var c in copy.GetComponentsInChildren<Collider2D>(true))c.enabled=false;
                foreach(var c in copy.GetComponentsInChildren<MonoBehaviour>(true))if(c && !(c is ActivateIfFancyEffects || c is AudioSourceTimeScaleBehaviour))c.enabled=false;
                copy.SetActive(true);
                foreach(var trail in copy.GetComponentsInChildren<TrailRenderer>())trail.Clear();
                flying[id]=f=new Flight{go=copy,kind=kind};
            }
            if(!Wire.Newer(f.stamp,seq))continue;
            f.from=f.go?f.go.transform.position:(Vector3)pos;
            f.duration=f.stamp==0?0:Mathf.Clamp(Now-f.arrived,.012f,.06f);
            f.arrived=Now;f.stamp=seq;f.pos=pos;f.angle=angle;f.until=Now+.8f;
        }
    }
    void MoveFlights(){
        if(flying.Count==0)return;
        foreach(var pair in flying.ToArray()){
            var f=pair.Value;
            if(!f.go || Now>f.until){if(f.go)Destroy(f.go);flying.Remove(pair.Key);continue;}
            var t=f.go.transform;
            t.SetPositionAndRotation(Vector2.Lerp(f.from,f.pos,f.duration==0?1:(Now-f.arrived)/f.duration),Quaternion.Euler(0,0,f.angle));
        }
    }
}
}
