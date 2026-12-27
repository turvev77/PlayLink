using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Steamworks;
using BepInEx;
using HarmonyLib;

namespace PlayLink {
[BepInPlugin("playlink.ppg.coop","PlayLink","0.5.0")]
public sealed partial class Link : BaseUnityPlugin {
    class Peer {
        public ulong id;
        public string name;
        public long key,challenge;
        public float seen,nextHello,nextChat,nextSpawn,nextSync,window,lastPointer,nextRelease;
        public Build build;public float nextBuild;
        public int drops,txBytes,rxBytes,rtt,errors; public float report,resume; public int packets,actions,sent,received; public float nextError;
        public bool ready,edit=true,spawn=true,delete;
        public Vector2 pointer,origin; public uint cursorSeq; public float blendTime;
        public Rigidbody2D held;public TargetJoint2D spring;public float turn,clockAt;public int inspected;public byte part;
    }
    readonly List<Peer> peers=new List<Peer>();
    static Link self;
    Harmony hooks;
    bool host,open,installed,wasPaused,wasSlow;
    Global scene,blocked;
    float tick,heartbeat,cursorTick,scanAt; uint cursorSeq;
    string status="Steam  •  PlayLink 0.5";
    bool Guest { get {return !host && peers.Count!=0;} }
    bool Active { get {return host || Guest;} }
    float Now { get {return Time.realtimeSinceStartup;} }
    static long Token(){return BitConverter.ToInt64(Guid.NewGuid().ToByteArray(),0)|1L;}
    string Match { get {return GameInfo.Version+"@"+MapLoaderBehaviour.CurrentMap.UniqueIdentity+"@"+MapLoaderBehaviour.CurrentMap.name;} }
    void Awake(){
        self=this;
        hooks=new Harmony("playlink.ppg.coop");
        try {
            Patch(typeof(CatalogBehaviour),"Spawn","OnSpawn",new[]{typeof(SpawnableAsset),typeof(bool)});
            Patch(typeof(CatalogBehaviour),"Spawn","OnBlueprint",new[]{typeof(Contraption),typeof(bool)});
            Patch(typeof(ToolControllerBehaviour),"Update","LocalOnly",Type.EmptyTypes);
            Patch(typeof(ToolControllerBehaviour),"FixedUpdate","LocalOnly",Type.EmptyTypes);
            SteamFriends.OnGameLobbyJoinRequested+=JoinRequested;
            SteamFriends.OnGameRichPresenceJoinRequested+=RichJoin;
            Patch(typeof(Global),"TogglePaused","PauseInput",Type.EmptyTypes);
            Patch(typeof(Global),"ToggleSlowmotion","SlowInput",Type.EmptyTypes);
            PatchEffects();
            installed=true;
            Logger.LogInfo("PlayLink ready. F8 / game "+GameInfo.Version);
        } catch(Exception e){Logger.LogError(e);hooks.UnpatchSelf();}
    }
    void Patch(Type t,string method,string prefix,Type[] args){
        hooks.Patch(AccessTools.Method(t,method,args),new HarmonyMethod(typeof(Link),prefix));
    }
    static bool LocalOnly(){return !self || !self.Guest;}
    static bool OnSpawn(SpawnableAsset __0,bool __1){
        if(LocalOnly())return true;
        if(__0 && self.peers[0].ready && !self.open){
            Vector2 v=Global.main.MousePosition;
            self.Trace("spawn request "+__0.name); self.Send(self.peers[0],Op.Spawn,w=>{w.Write(__0.name);w.Write(__1);WritePos(w,v);});
        }
        return false;
    }
    void OnDestroy(){SteamFriends.OnGameRichPresenceJoinRequested-=RichJoin;SteamFriends.OnGameLobbyJoinRequested-=JoinRequested;Stop();if(hooks!=null)hooks.UnpatchSelf();self=null;}
    void OnApplicationQuit(){Stop();}
    void Block(bool value){
        if(blocked && (!value || blocked!=Global.main)){blocked.RemoveUiBlocker();blocked=null;}
        if(value && !blocked && Global.main){blocked=Global.main;blocked.AddUiBlocker();}
    }
    void Add(Friend f){
        if(peers.Count>=3 || peers.Any(x=>x.id==f.Id.Value))return;
        scene=Global.main;
        if(!host){wasPaused=scene.Paused;wasSlow=scene.SlowMotion;}
        var p=new Peer{id=f.Id,name=Wire.Clean(f.Name,24),seen=Now,challenge=Token()};
        peers.Add(p);
        SteamNetworkingUtils.InitRelayNetworkAccess();
        Trace("start "+(host?"host":"guest")+" map="+Match+" relay="+SteamNetworkingUtils.Status);
        status="Ожидание второго игрока…";
    }
    void Remove(Peer p,string reason,bool send=true){
        if(!peers.Contains(p))return;
        if(SteamClient.IsValid){
            if(send && p.ready)Send(p,Op.Bye);
            SteamPipe.Close(p.id);
        }
        Trace("end tx="+p.sent+" rx="+p.received+" ready="+p.ready+" relay="+SteamNetworkingUtils.Status);
        Release(p);peers.Remove(p);
        if(!host){LeaveRoom();pendingMap=null;loading=null;}
        if(!host){
            ClearWorld();
            if(scene && scene==Global.main){
                if(scene.Paused!=wasPaused)scene.TogglePaused();
                if(scene.SlowMotion!=wasSlow)scene.ToggleSlowmotion();
            }
        }
        status=reason; Log(reason);open=true;
    }
    void Stop(){LeaveRoom();
        foreach(var p in peers.ToArray())Remove(p,"Сеанс завершён");
        ClearWorld();host=false;scene=null;Block(false);
        lines.Clear();draft="";drag=false;
    }
    void Send(Peer p,Op op,Action<BinaryWriter> payload=null,bool fast=false){
        if(fast && Now<p.resume)return;
        var bytes=Wire.Pack(op,op==Op.Hello?0:p.key,payload);
        int result=SteamPipe.Send(p.id,bytes,fast);p.sent++;p.txBytes+=bytes.Length;if(result!=1)p.errors++;
        if(result!=1 && fast)p.resume=Now+1;
        if(result!=1 && Now>=p.nextError){
            p.nextError=Now+3;status="Steam · "+(Result)result;
            Trace("send "+op+" result="+(Result)result+" relay="+SteamNetworkingUtils.Status);
        }
    }
    void All(Op op,Action<BinaryWriter> payload=null,bool fast=false){
        foreach(var p in peers)if(p.ready)Send(p,op,payload,fast);
    }
    void Update(){
        try{
            if(Input.GetKeyDown(KeyCode.F8)){open=!open;if(open){menuItem=null;Refresh();}}
            RoomUpdate();Block(open || menuItem!=null);
            if(!Active)return;
            if(Guest && loading!=null){FinishMap();return;}
            if(!Global.main || scene!=Global.main || !MapLoaderBehaviour.CurrentMap || !SteamClient.IsValid){
                Stop();status="Карта или Steam недоступны";return;
            }
            if(host && Now>=scanAt){scanAt=Now+.09f;Scan();}
            foreach(var p in peers.ToArray()){

                if(!p.ready && Now>=p.nextHello){
                    p.nextHello=Now+2;
                    if(p.sent%5==0)Trace("waiting tx="+p.sent+" rx="+p.received+" relay="+SteamNetworkingUtils.Status);
                    if(host)Send(p,Op.Heart);
                    else Send(p,Op.Hello,w=>{w.Write(p.challenge);w.Write(GameInfo.Version.ToString());w.Write(Match);});
                }
            }
            for(int i=0;i<256;i++){
                ulong from;byte[] data;
                if(!SteamPipe.Next(out from,out data))break;
                Peer p=peers.Find(x=>x.id==from);
                if(p==null || data==null)continue;
                p.received++;p.rxBytes+=data.Length;
                if(p.received==1)Trace("first packet bytes="+data.Length);
                if(Now-p.window>=1){p.window=Now;p.packets=p.actions=0;}
                ++p.packets;
                // Preserve session control and reliable spawns when a paused client catches up.
                if(data.Length<12 || Shed(p,data[3]))continue;
                try{using(var r=new BinaryReader(new MemoryStream(data)))Receive(p,r);}
                catch(IOException){Remove(p,"Повреждённый пакет");}
                catch(InvalidDataException){Remove(p,"Неверные данные");}
                catch(FormatException){Remove(p,"Неверный формат");}
                if(loading!=null) return;
            }
            foreach(var p in peers.ToArray()){
                if(Now>=p.report){
                    Trace("peer#"+peers.IndexOf(p)+" ready="+p.ready+" tx="+p.sent+"/"+p.txBytes+"B rx="+p.received+"/"+p.rxBytes+"B dropped="+p.drops+" failed="+p.errors+" ping="+p.rtt+"ms bodies="+count+" relay="+SteamNetworkingUtils.Status);
                    p.report=Now+10;
                }
                if(!host && p.ready && Now-p.seen>6 && Now>=p.nextSync){
                    p.nextSync=Now+5;Trace("no updates; requesting fresh snapshot");Send(p,Op.Sync);
                }
                if(Now-p.seen>(p.ready?40:120)){
                    Trace("timeout tx="+p.sent+" rx="+p.received+" relay="+SteamNetworkingUtils.Status);
                    Remove(p,p.received==0?"Нет ответа Steam. Проверьте выбор друга и PlayLink 0.5 на обоих ПК.":"Потеря связи с "+p.name);
                }
            }
            if(Guest && peers[0].ready)Controls();
            if(Now>=heartbeat){heartbeat=Now+1;All(Op.Ping,w=>w.Write(Now),true);All(Op.Heart);}
            if(Now>=cursorTick && peers.Count!=0){
                cursorTick=Now+0.032f; ++cursorSeq;
                Vector2 v=Global.main.MousePosition;
                All(Op.Cursor,w=>{w.Write(cursorSeq);WritePos(w,v);w.Write(drag);w.Write(turnInput);},true);
            }
            if(host && peers.Any(q=>q.ready)){
                if(Now>=tick){tick=Now+(count>600?.12f:count>120?.067f:.039f);Frames();}
                PublishDetails();
            }
        }catch(Exception e){Logger.LogError(e);Stop();open=true;status="Ошибка сеанса. См. BepInEx/LogOutput.log";}
    }
    bool Shed(Peer p,byte op){
        if(p.packets<=(host?100:900) || (op!=(byte)Op.Cursor && op!=(byte)Op.Frame && op!=(byte)Op.Time))return false;
        if(++p.drops==1)Trace("burst: skipping transient updates");
        return true;
    }
    Vector2 CursorAt(Peer p){
        return Vector2.Lerp(p.origin,p.pointer,(Now-p.lastPointer)/Mathf.Max(.001f,p.blendTime));
    }
    void Receive(Peer p,BinaryReader r){
        long key;var op=Wire.Header(r,out key);
        if(host && op==Op.Hello){
            long c=r.ReadInt64();string version=Wire.Str(r,40);string map=Wire.Str(r,200);
            if(p.ready && p.challenge==c){
                if(Now>=p.nextSync){Send(p,Op.Welcome,w=>{w.Write(c);w.Write(Match);});Sync(p);}
                return;
            }
            if(version!=GameInfo.Version.ToString() || map!=Match){
                if(Now<p.nextSync)return;
                p.nextSync=Now+1;
                status=version!=GameInfo.Version.ToString()?"Версии игры различаются":"Гость переходит на вашу карту…";
                Trace("map offer "+Match+" guest="+Wire.Clean(map,200));
                Send(p,Op.Notice,w=>{w.Write(c);w.Write(GameInfo.Version.ToString());w.Write(MapLoaderBehaviour.CurrentMap.UniqueIdentity);});
                return;
            }
            p.challenge=c;p.key=Token();p.ready=true;p.seen=Now;Release(p);
            Send(p,Op.Welcome,w=>{w.Write(c);w.Write(Match);});
            Sync(p);Log(p.name+" в игре");status="Подключено";Trace("host accepted "+Match);return;
        }
        if(!host && !p.ready && op==Op.Notice){
            if(r.ReadInt64()!=p.challenge || pendingMap || loading!=null)return;
            if(Wire.Str(r,40)!=GameInfo.Version.ToString()){Remove(p,"Разные версии игры");return;}
            Offer(p,Wire.Str(r,128));return;
        }
        if(!host && !p.ready && op==Op.Welcome && key!=0 && r.ReadInt64()==p.challenge && Wire.Str(r,200)==Match){
            p.key=key;p.ready=true;p.seen=Now;status="Подключено";Log("Хост · "+p.name);Trace("guest ready "+Match);return;
        }
        if(!p.ready || p.key!=key)return;
        p.seen=Now;
        switch(op){
            case Op.Bye:Remove(p,"Игрок отключился",false);return;
            case Op.Heart:return;
            case Op.Ping:float t=r.ReadSingle();Send(p,Op.Pong,w=>w.Write(t),true);return;
            case Op.Pong:float dt=Now-r.ReadSingle();if(dt>=0 && dt<40)p.rtt=(int)(dt*1000);return;
            case Op.Feedback:if(!host){status=Wire.Clean(Wire.Str(r,150),150);Trace(status);Log(status);}return;
            case Op.Cursor:
                uint seq=r.ReadUInt32(); if(!Wire.Newer(p.cursorSeq,seq))return;
                Vector2 next=ReadPos(r);
                p.origin=p.cursorSeq==0 || Now-p.lastPointer>0.5f?next:CursorAt(p);
                p.blendTime=Mathf.Clamp(Now-p.lastPointer,0.018f,0.062f);
                p.cursorSeq=seq;p.pointer=next;p.lastPointer=Now;
                bool down=r.ReadBoolean();p.turn=Wire.Number(r,540);
                if(!down && host && p.held && Now-p.nextRelease>0)Release(p);
                return;
            case Op.Chat:
                if(Now<p.nextChat)return;
                p.nextChat=Now+(host?0.4f:0);
                string msg=Wire.Clean(Wire.Str(r,150),150);
                if(host){msg=p.name+" · "+Wire.Clean(msg);foreach(var other in peers)if(other.ready && other!=p)Send(other,Op.Chat,w=>w.Write(msg));}
                Log(msg);return;
        }
        if(host){
            if(op==Op.Clock){
                if(p.edit && Now>=p.clockAt){
                    p.clockAt=Now+.08f;
                    if(r.ReadBoolean())scene.ToggleSlowmotion();else scene.TogglePaused();
                    BroadcastClock();
                }
                return;
            }
            if(op==Op.Blueprint){ReadBuild(p,r);return;}
            if(++p.actions>32){p.drops++;return;}
            if(op==Op.Spawn){
                string asset=Wire.Str(r,160);bool flip=r.ReadBoolean();Vector2 pos=ReadPos(r);
                string reply=!p.spawn?"Хост запретил создание":Now<p.nextSpawn?"Слишком частый спавн":world.Count>=Wire.MaxObjects?"Лимит объектов 1024":!Allowed(asset)?"Нет предмета в каталоге хоста":!Spawn(asset,pos,flip)?"Недостаточно места для физических тел":null;
                if(Now>=p.nextSpawn)p.nextSpawn=Now+0.16f;
                Trace("spawn "+Wire.Clean(asset)+" result="+(reply??"ok"));if(reply!=null)Send(p,Op.Feedback,w=>w.Write(Wire.Clean(reply,140)));
            }else if(op==Op.Action)Apply(p,r);
            else if(op==Op.Sync && Now>=p.nextSync)Sync(p);
        }else Replica(op,r);
    }
}
}


