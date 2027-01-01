using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    static readonly System.Reflection.FieldInfo namesField=AccessTools.Field(typeof(CatalogBehaviour),"spawnableByName"),
        beforeField=AccessTools.Field(typeof(CatalogBehaviour),"beforeSpawnByAsset"),
        afterField=AccessTools.Field(typeof(CatalogBehaviour),"afterSpawnByAsset"),
        ownerField=AccessTools.Field(typeof(CatalogBehaviour),"spawnableByMod"),
        metadataField=AccessTools.Field(typeof(SpawnableAsset),"RelevantModMetadata");

    static IModInfo Owner(SpawnableAsset a){
        var owners=(Dictionary<SpawnableAsset,IModInfo>)ownerField.GetValue(CatalogBehaviour.Main);
        IModInfo info;return owners.TryGetValue(a,out info)?info:(IModInfo)metadataField.GetValue(a);
    }
    static Action<GameObject> Callback(System.Reflection.FieldInfo field,SpawnableAsset a){
        var actions=(Dictionary<SpawnableAsset,Action<GameObject>>)field.GetValue(CatalogBehaviour.Main);
        Action<GameObject> action;
        return actions!=null && actions.TryGetValue(a,out action)?action:null;
    }
    // Only the active local game registry supplies assets, delegates and prefabs.
    // No scripts, paths or assembly names are accepted from the network.
    string ModCatalog(out string label){
        var registry=(Dictionary<string,SpawnableAsset>)namesField.GetValue(CatalogBehaviour.Main);
        var labels=new SortedSet<string>(StringComparer.Ordinal);
        using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
            LoadLiquids();w.Write(liquids.Length);
            foreach(var liquid in liquids)w.Write(Liquid.GetIdentity(liquid));
            foreach(var pair in registry.OrderBy(x=>x.Key,StringComparer.Ordinal)){
                var a=pair.Value;if(!a)continue;
                var owner=Owner(a);
                w.Write(pair.Key);w.Write(a.Prefab?a.Prefab.name:"");w.Write(a.VisibleInCatalog);
                w.Write(a.InstantiateOverride!=null);
                w.Write(Callback(beforeField,a)!=null);w.Write(Callback(afterField,a)!=null);
                w.Write(owner!=null);
                if(owner!=null){
                    w.Write(owner.Identifier??"");w.Write(owner.Name??"");w.Write(owner.Version??"");
                    labels.Add(Wire.Clean((owner.Name??owner.Identifier)+" "+owner.Version,64));
                }else if(!CatalogBehaviour.Main.Catalog.Items.Contains(a))labels.Add(Wire.Clean(a.name,48));
            }
            label=labels.Count==0?"базовый каталог":Wire.Clean(string.Join(", ",labels.Take(6).ToArray()),180);
            if(labels.Count>6)label+=" …";
            using(var sha=System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream.ToArray())).Replace("-","");
        }
    }
    void SendGreeting(Peer p){
        string label;var catalog=ModCatalog(out label);
        Send(p,Op.Hello,w=>{w.Write(p.challenge);w.Write(GameInfo.Version.ToString());w.Write(Match);w.Write(catalog);w.Write(p.nonce);if(p.nonce!=0 && roomKey!=null)w.Write(Proof(roomKey,p.nonce,p.challenge,Steamworks.SteamClient.SteamId.Value));});
    }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GameObject,object> initialisedMods=
        new System.Runtime.CompilerServices.ConditionalWeakTable<GameObject,object>();
    bool InitialiseMod(GameObject obj,SpawnableAsset a){
        if(!obj || !a)return false;
        object token;if(initialisedMods.TryGetValue(obj,out token))return (bool)token;
        var before=Callback(beforeField,a);var after=Callback(afterField,a);
        if(before==null && after==null)return true;
        initialisedMods.Add(obj,true);
        try{
            var physical=obj.GetComponentsInChildren<PhysicalBehaviour>(true)
                .Where(x=>x && x.rigidbody).Select(x=>new {body=x,mass=x.rigidbody.mass,baseline=x.TrueInitialMass}).ToArray();
            if(before!=null)before(obj);
            if(obj && after!=null)after(obj);
            // PhysicalBehaviour.Start recomputes mass from the baseline set in Awake.
            // Respect a baseline explicitly supplied by the mod itself.
            foreach(var entry in physical){
                var body=entry.body;
                if(!body || !body.rigidbody || body.IsWeightless || body.TrueInitialMass!=entry.baseline || body.rigidbody.mass==entry.mass)continue;
                var scale=body.transform.lossyScale;float area=Mathf.Abs(scale.x*scale.y);
                if(area>.00001f)body.TrueInitialMass=body.rigidbody.mass/area;
            }
            return obj;
        }catch(Exception e){
            initialisedMods.Remove(obj);initialisedMods.Add(obj,false);
            Logger.LogWarning("Mod spawn "+a.name+" "+e);
            Log("Ошибка мода · "+Wire.Clean(a.name,60));return false;
        }
    }
    GameObject InstantiateLocal(SpawnableAsset a,Vector2 pos,ref bool flip){
        try{
            if(a.InstantiateOverride!=null)return a.InstantiateOverride((Vector3)pos,ref flip);
            return UnityEngine.Object.Instantiate(a.Prefab,(Vector3)pos,Quaternion.identity);
        }catch(Exception e){Logger.LogWarning("Mod factory "+a.name+" "+e);return null;}
    }
}
}
