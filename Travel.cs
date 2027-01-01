using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace PPGO {
public sealed partial class Link {
    Map pendingMap;
    static Map builtMap;
    static MapLoaderBehaviour mapLoader;
    static void BuiltMap(MapLoaderBehaviour __instance,Map __0){
        mapLoader=__instance;builtMap=__0;
    }
    static Map LoadedMap {
        get{return mapLoader && mapLoader.gameObject.scene==SceneManager.GetActiveScene()?builtMap:null;}
    }
    static bool MapReady(Map target){
        if(!target || target!=LoadedMap)return false;
        if(target.InstantiateOverride!=null)return true;
        if(!target.Prefab)return false;
        foreach(Transform child in mapLoader.transform)
            if(child.gameObject.activeInHierarchy && child.name==target.Prefab.name+"(Clone)")return true;
        return false;
    }
    void JoinMap(Map target){
        if(!target){Remove(peers[0],"Карта хоста недоступна на этом ПК");return;}
        if(AwaitCleanScene(target))return;
        if(!MapReady(target)){pendingMap=target;Travel();}
    }
    AsyncOperation loading;
    float started;
    bool logFailed;
    void Trace(string message){
        Logger.LogInfo("[net "+Now.ToString("F1")+"] "+message);
        if(logFailed)return;
        try{
            var path=System.IO.Path.Combine(BepInEx.Paths.BepInExRootPath,"PPGO.log");
            if(System.IO.File.Exists(path) && new System.IO.FileInfo(path).Length>2097152){
                System.IO.File.Copy(path,path+".previous",true);
                System.IO.File.WriteAllText(path,"");
            }
            System.IO.File.AppendAllText(path,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+" 0.9.5 "+(host?"host ":"guest ")+message+Environment.NewLine);
        }catch(Exception e){logFailed=true;Logger.LogWarning(e.Message);}
    }
    void Offer(Peer p,string id){
        Map map=FindMap(id);
        if(!map || MapReady(map)){
            Trace("map unavailable "+Wire.Clean(id));Remove(p,"Карта хоста недоступна на этом ПК");return;
        }
        pendingMap=map;p.seen=Now;
        Trace("host map "+map.name);
        if(CatalogBehaviour.SpawnedGameObjects.Any(o=>o)){
            status="На карте есть объекты. При переходе они исчезнут.";
        }else Travel();
    }
    Map mapChoice;
    int mapPage;
    void MapPage(){
        if(tab==12 && mapChoice){
            Choice(T("unsaved changes will be lost"),null);
            Choice(T("load ")+mapChoice.name,()=>{pendingMap=mapChoice;CloseNetwork();Travel();});
            BackRow();return;
        }
        var maps=MapRegistry.GetAllMaps().Where(x=>x && x!=LoadedMap && !string.IsNullOrEmpty(x.UniqueIdentity) && (x.Prefab || x.InstantiateOverride!=null)).OrderBy(x=>x.name).ToArray();
        foreach(var m in maps.Skip(mapPage*5).Take(5)){
            var pick=m;Choice(Wire.Clean(m.name,32),()=>{mapChoice=pick;Go(12);});
        }
        if(mapPage>0)Choice(T("previous"),()=>{mapPage--;BuildPage();});
        if(maps.Length>5*(mapPage+1))Choice(T("next"),()=>{mapPage++;BuildPage();});
        BackRow();
    }
    void Travel(){
        CloseChat();
        status="Загрузка карты "+pendingMap.name;
        Trace("loading "+pendingMap.name);
        started=Now;
        if(Guest){
            completeScene=false;ResetTransport(peers[0]);peers[0].retries=0;
            if(room.HasValue)room.Value.SetMemberData("ppgo-ready","0");
            ClearWorld();RestoreAmbient();
        }
        if(host){
            foreach(var p in peers){Release(p);p.build=null;p.usingBody=null;p.backlog.Clear();}
            ClearWorld();privateScene.Clear();
            if(room.HasValue){room.Value.SetData("map",MapKey(pendingMap));room.Value.SetData("title",Wire.Clean(pendingMap.name,48));}
            All(Op.Travel,w=>w.Write(MapKey(pendingMap)));
            foreach(var p in peers){ResetTransport(p);p.nextGreeting=0;p.retries=0;p.loadingUntil=Now+120;}
        }
        bolt=null;boltVisible=false;searchBolt=0;water=null;lastWeather=null;
        MapLoaderBehaviour.CurrentMap=pendingMap;
        loading=SceneManager.LoadSceneAsync("Main",LoadSceneMode.Single);
    }
    void FinishMap(){
        if(Now-started>110){Stop();status="Карта загружалась слишком долго";return;}
        if(!loading.isDone || !Global.main || Global.main==scene || !CatalogBehaviour.Main)return;
        if(!MapReady(pendingMap)){if(Now-started<105)return;Stop();status="Не удалось открыть карту";return;}
        scene=Global.main;wasPaused=scene.Paused;wasSlow=scene.SlowMotion;
        loading=null;pendingMap=null;
        if(host){
            foreach(var guest in peers){guest.seen=Now;guest.nextHello=0;guest.loadingUntil=Now+120;}
            clockNext=scanAt=0;status="Карта загружена";return;
        }
        var p=peers[0];p.seen=Now;p.nextHello=0;p.challenge=Token();
        status="Карта загружена. Синхронизация…";Trace("loaded "+Match);
    }
}
}
