using System;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using Steamworks;
using Steamworks.Data;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace PPGO {
public sealed partial class Link {
    Lobby? room;
    Task<Lobby?> request;
    bool creating,readArgs,startingScene;
    float requestDeadline;
    readonly List<Task<Lobby?>> cancelled=new List<Task<Lobby?>>();
    void CancelRequest(string message){
        if(request!=null){cancelled.Add(request);request=null;}
        pickingMap=false;status=message;tab=0;
    }
    void FinishCancelled(){
        for(int i=cancelled.Count-1;i>=0;i--){
            var job=cancelled[i];if(!job.IsCompleted)continue;
            cancelled.RemoveAt(i);
            if(job.IsFaulted){Trace("cancelled lobby "+job.Exception);continue;}
            if(job.IsCanceled || !job.Result.HasValue)continue;
            var old=job.Result.Value;
            if(!room.HasValue || room.Value.Id.Value!=old.Id.Value)old.Leave();
        }
    }
    volatile string invite;
    ulong wanted;
    float poll,loadStart;
    HashSet<ulong> excluded=new HashSet<ulong>();
    void RichJoin(Friend f,string args){
        const string prefix="+connect_lobby ";
        if(args!=null && args.StartsWith(prefix))invite=args.Substring(prefix.Length);
    }
    void JoinRequested(Lobby l,SteamId inviter){invite=l.Id.Value.ToString();}
    void LeaveRoom(){
        if(room.HasValue && SteamClient.IsValid){
            try{
                if(host)SteamFriends.SetRichPresence("connect","");
                room.Value.Leave();
            }catch(Exception e){Logger.LogWarning(e.Message);}
        }
        password="";roomKey=null;entering=false;admins.Clear();room=null;completeScene=false;inbox=null;rights.Clear();saveLimit=Wire.MaxBuildBytes;inheritedRoom=false;privateScene.Clear();excluded.Clear();kicked.Clear();startingScene=false;wanted=0;poll=0;
    }
    void RoomFailure(string message){
        status=message;
        if(!quitting && !DialogBox.IsAnyDialogboxOpen)DialogBoxManager.Notification(message);
    }
    void CreateRoom(){
        if(Active||request!=null||room.HasValue)return;
        if(!SteamClient.IsValid || !SteamClient.IsLoggedOn){RoomFailure("Steam недоступен");return;}
        requestDeadline=Now+25;creating=true;status="Создаём комнату Steam…";Trace("create lobby");
        request=SteamMatchmaking.CreateLobbyAsync(seats);
    }
    void JoinRoom(ulong id){
        if(id==0 || Active || request!=null || room.HasValue)return;
        if(!SteamClient.IsValid || !SteamClient.IsLoggedOn){RoomFailure("Steam недоступен");return;}
        requestDeadline=Now+25;creating=false;status="Входим в комнату…";Trace("join lobby");
        request=SteamMatchmaking.JoinLobbyAsync(id);
    }
    ulong RoomId(Friend f){
        if(!f.IsPlayingThisGame)return 0;
        var info=f.GameInfo;
        if(info.HasValue && info.Value.Lobby.HasValue)return info.Value.Lobby.Value.Id.Value;
        return 0;
    }
    void RoomUpdate(){
        FinishBrowse();
        if(request!=null && !request.IsCompleted && Now>=requestDeadline){CancelRequest("Steam не ответил. Попробуйте ещё раз.");RoomFailure(status);}
        if(!SteamClient.IsValid)return;
        if(request==null || !request.IsCompleted)FinishCancelled();
        if(!readArgs){
            readArgs=true;var a=Environment.GetCommandLineArgs();
            for(int i=0;i+1<a.Length;i++)if(a[i]=="+connect_lobby")invite=a[i+1];
        }
        if(invite!=null){
            var s=invite;invite=null;ulong id;
            if(ulong.TryParse(s,out id) && !Active && !room.HasValue){wanted=id;if(network && !inPause)ShowNetwork();Trace("Steam join requested");}
        }
        if(wanted!=0 && !Active && request==null && !room.HasValue){
            ulong id=wanted;wanted=0;JoinRoom(id);
        }
        if(request!=null && request.IsCompleted){
            var done=request;request=null;
            if(done.Status!=TaskStatus.RanToCompletion || !done.Result.HasValue){
                RoomFailure("Войти не удалось. Проверьте доступ и свободные места.");Trace("lobby failure "+done.Exception);return;
            }
            room=done.Result;var l=room.Value;
            if(creating){
                roomKey=KeyFor(password,l.Id.Value);password="";
                if(!Global.main || !LoadedMap || !l.SetData("locked",roomKey==null?"0":"1") || !l.SetData("name",roomTitle.Length==0?Wire.Clean(SteamClient.Name,36):roomTitle) || !l.SetData("about",description.Length==0?" ":description) || !l.SetData("seats",seats.ToString()) || !(discoverable?l.SetPublic():l.SetFriendsOnly()) || !l.SetData("access",discoverable?"public":"friends") || !l.SetData("title",Wire.Clean(LoadedMap.name,48)) || !l.SetData("ppgo",Wire.LobbyVersion) ||
                    !PublishMods(l) || !l.SetData("map",MapKey(LoadedMap)) || !l.SetData("owner",SteamClient.SteamId.Value.ToString())){
                    LeaveRoom();RoomFailure("Ошибка настройки комнаты");return;
                }
                l.SetJoinable(true);host=true;
                SteamFriends.SetRichPresence("connect","+connect_lobby "+l.Id.Value);scene=Global.main;tab=0;Refresh();
                status=discoverable?"Открытая комната создана":"Комната для друзей открыта";Trace("lobby ready");
            }else{
                if(l.GetData("ppgo")!=Wire.LobbyVersion){RoomFailure("Разные версии PPGO. Обновите мод на обоих ПК.");LeaveRoom();return;}
                discoverable=l.GetData("access")=="public";
                if((!discoverable && !l.Owner.IsFriend) || l.GetData("owner")!=l.Owner.Id.Value.ToString()){
                    RoomFailure("Нужен друг с PPGO 0.8.0");LeaveRoom();return;
                }
                LoadBans(l.GetData("blocked"));
                if(!CanJoin(SteamClient.SteamId.Value)){LeaveRoom();RoomFailure("Доступ к комнате закрыт");return;}
                if(!CheckMods(l)){LeaveRoom();tab=0;return;}
                Trace("joined lobby");tab=0;BeginJoin(l);
            }
        }
        if(entering){if(!DialogBox.IsAnyDialogboxOpen && Now>requestDeadline)LeaveRoom();return;}
        if(!room.HasValue)return;
        var lobby=room.Value;
        if(startingScene){
            if(Now-Mathf.Abs(loadStart)>90){LeaveRoom();status="Карта не загрузилась";return;}
            if(Global.main && CatalogBehaviour.Main && MapLoaderBehaviour.CurrentMap){
                startingScene=false;Add(lobby.Owner);JoinMap(FindMap(lobby.GetData("map")));
            }else if(loadStart>=0 && MapRegistry.GetAllMaps().Any()){
                var map=FindMap(lobby.GetData("map"));
                if(!map){LeaveRoom();status="Карта недоступна";return;}
                MapLoaderBehaviour.CurrentMap=map;SceneManager.LoadSceneAsync("Main");loadStart=-Now;
            }
            return;
        }
        if(Now<poll)return;poll=Now+1;
        ChangeOwner(lobby);if(!room.HasValue || loadingScene || pendingMap)return;
        if(LoadedMap && host && lobby.GetData("map")!=MapKey(LoadedMap)){
            lobby.SetData("map",MapKey(LoadedMap));lobby.SetData("title",Wire.Clean(LoadedMap.name,48));
        }
        if(Guest && peers[0].ready && LoadedMap && lobby.GetData("map")!=MapKey(LoadedMap)){
            var target=FindMap(lobby.GetData("map"));
            if(target)JoinMap(target);
        }
        if(host){
            PublishRoster();var members=lobby.Members.ToArray();
            foreach(var f in members)if(f.Id.Value!=SteamClient.SteamId.Value && (discoverable || f.IsFriend || inheritedRoom) && CanJoin(f.Id.Value) && !peers.Any(p=>p.id==f.Id.Value))Add(f);
            foreach(var p in peers.ToArray())if(!members.Any(x=>x.Id.Value==p.id))Remove(p,"Игрок вышел из комнаты",false);
        }
    }
}
}
