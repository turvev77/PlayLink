using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace PlayLink {
public sealed partial class Link {
    Map pendingMap;
    AsyncOperation loading;
    float started;
    bool logFailed;
    void Trace(string message){
        Logger.LogInfo("[net "+Now.ToString("F1")+"] "+message);
        if(logFailed)return;
        try{
            var path=System.IO.Path.Combine(BepInEx.Paths.BepInExRootPath,"PlayLink.log");
            if(System.IO.File.Exists(path) && new System.IO.FileInfo(path).Length>2097152){
                System.IO.File.Copy(path,path+".previous",true);
                System.IO.File.WriteAllText(path,"");
            }
            System.IO.File.AppendAllText(path,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+" 0.5 "+(host?"host ":"guest ")+message+Environment.NewLine);
        }catch(Exception e){logFailed=true;Logger.LogWarning(e.Message);}
    }
    void Offer(Peer p,string id){
        Map map=MapRegistry.GetAllMaps().FirstOrDefault(m=>m && m.UniqueIdentity==id);
        if(!map || map==MapLoaderBehaviour.CurrentMap){
            Trace("map unavailable "+Wire.Clean(id));Remove(p,"Карта хоста недоступна на этом ПК");return;
        }
        pendingMap=map;p.seen=Now;
        Trace("host map "+map.name);
        if(CatalogBehaviour.SpawnedGameObjects.Any(o=>o)){
            open=true;status="На карте есть объекты. При переходе они исчезнут.";
        }else Travel();
    }
    void Travel(){
        Block(false);
        status="Загрузка карты "+pendingMap.name;
        Trace("loading "+pendingMap.name);
        started=Now;
        MapLoaderBehaviour.CurrentMap=pendingMap;
        loading=SceneManager.LoadSceneAsync("Main",LoadSceneMode.Single);
    }
    void FinishMap(){
        if(Now-started>110){Remove(peers[0],"Карта загружалась слишком долго");return;}
        if(!loading.isDone || !Global.main || Global.main==scene || !CatalogBehaviour.Main)return;
        if(!pendingMap || MapLoaderBehaviour.CurrentMap!=pendingMap){Remove(peers[0],"Не удалось открыть карту хоста");return;}
        scene=Global.main;wasPaused=scene.Paused;wasSlow=scene.SlowMotion;
        loading=null;pendingMap=null;
        var p=peers[0];p.seen=Now;p.nextHello=0;p.challenge=Token();
        status="Карта загружена. Синхронизация…";Trace("loaded "+Match);
    }
}
}






