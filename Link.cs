using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Steamworks;
using BepInEx;
using HarmonyLib;

namespace PPGO {
[BepInPlugin("ppgo.ppg.coop","PPGO","0.9.6")]
public sealed partial class Link : BaseUnityPlugin {
    class Peer {
        public MemoryStream collect;public long snapshotToken,sendSnapshot;public byte[] snapshot;public bool[] blocks;public bool needsSnapshot;public int progress;
        public Parcel outgoing,partialSave;public float nextParcel,receiptUntil,nextReceipt;
        public long waitingToken,returnKey;public Peer returnPeer;
        public byte tint;public float zoom;
        public bool clear=true,spectating,savedEdit,savedSpawn,savedDelete,savedClear;
        public int limit=Wire.MaxObjects,maxBytes=Wire.MaxBuildBytes;
        public int retries;public float handoff;public long transferId;public uint transferObjects,transferWires;
        public float modWindow;public int modCount;
        public readonly List<IUndoableAction> undo=new List<IUndoableAction>();public float previewDue,nextShare;public List<int> share;public int shareTotal;
        public Vector2 viewCenter,viewHalf;
        public int probes,answers;public float pendingPing=-1;
        public float viewExpires,meanPing,jitter,warningUntil;
        public ulong id;public uint sceneRevision,clearFrame;public int clearFlight;
        public string name;
        public bool admin;public long nonce,login,key,challenge,lastHole;
        public float seen,nextHello,nextChat,nextSpawn,nextSync,window,lastPointer,nextRelease;
        public float nextPatch;public int repairAttempts;public float nextObjects,nextRepair;public bool objectList;
        public Build build,upload;
        public readonly MemoryStream batch=new MemoryStream();public float nextBuild,loadingUntil;
        public readonly Queue<byte[]> backlog=new Queue<byte[]>();
        public int bulkFrame,bulkSent;
        public float retryAt,queueStart;public bool congested;
        public float rateAt,upRate,downRate;public long lastTx,lastRx;
        public long txBytes,rxBytes;public int drops,rtt,errors,previousErrors;
        public float loadFactor=1f; public float report,resume; public int packets,actions,sent,received; public float nextError;
        public PhysicalBehaviour usingBody;public float useUntil,nextClear;
        public bool ready,edit=true,spawn=true,delete=true;
        public Vector2 pointer,origin; public uint cursorSeq; public float blendTime;
        public Rigidbody2D held;public HingeJoint2D grip;public Rigidbody2D hand;public bool holdingAngle;public float turn,clockAt,nextGreeting;public int missingChecks,wireChecks;public float nextInventory;public HashSet<int> inventory;public readonly Dictionary<int,byte[]> sentWires=new Dictionary<int,byte[]>();
    }
    readonly List<Peer> peers=new List<Peer>();
    static Link self;
    Harmony hooks;
    bool host,open,wasPaused,wasSlow;
    Global scene,blocked;
    float tick,heartbeat,cursorTick,scanAt; uint cursorSeq;
    string status="Steam";
    bool Guest { get {return !host && peers.Count!=0;} }
    bool Active { get {return host || Guest;} }
    float Now { get {return Time.realtimeSinceStartup;} }
    static long Token(){return BitConverter.ToInt64(Guid.NewGuid().ToByteArray(),0)|1L;}
    string Match { get {return GameInfo.Version+"@"+MapKey(LoadedMap);} }
    void Awake(){
        self=this;
        hooks=new Harmony("ppgo.ppg.coop");
        try {
            Patch(typeof(CatalogBehaviour),"Spawn","OnSpawn",new[]{typeof(SpawnableAsset),typeof(bool)});
            Patch(typeof(CatalogBehaviour),"Spawn","OnBlueprint",new[]{typeof(Contraption),typeof(bool)});
            SteamFriends.OnGameLobbyJoinRequested+=JoinRequested;
            SteamFriends.OnGameRichPresenceJoinRequested+=RichJoin;
            Patch(typeof(TankBarrelBehaviour),"Update","TankInput",Type.EmptyTypes);
            Patch(typeof(Global),"TogglePaused","PauseInput",Type.EmptyTypes);
            Patch(typeof(Global),"ToggleSlowmotion","SlowInput",Type.EmptyTypes);
            Patch(typeof(SteamworksInitialiser),"OnDestroy","SteamDestroy",Type.EmptyTypes);
            Patch(typeof(Global),"ClearMap","NativeMap",new[]{typeof(LayerMask),typeof(bool)});
            Patch(typeof(SceneSwitchBehaviour),"Switch","Switching",Type.EmptyTypes);
            Patch(typeof(Global),"ClosePauseMenu","ResumeInput",Type.EmptyTypes);
            PatchVanilla();PatchEffects();PatchDevices();PatchEvents();
            hooks.Patch(AccessTools.Method(typeof(CirculationBehaviour),"Start"),null,new HarmonyMethod(typeof(Link),"CirculationStarted"));
            Patch(typeof(PhysicalBehaviour),"OnCollisionEnter2D","Contact",new[]{typeof(Collision2D)});
            Patch(typeof(WeatherLightningBehaviour),"Update","LocalOnly",Type.EmptyTypes);
            PatchBuilding();PatchChatKeys();

            hooks.Patch(AccessTools.Method(typeof(MapLoaderBehaviour),"InstantiateMap"),null,new HarmonyMethod(typeof(Link),"BuiltMap"));
            hooks.Patch(AccessTools.Method(typeof(Global),"Update"),transpiler:new HarmonyMethod(typeof(Link),"KeepSimulation"));
            multiplayerEnabled=Config.Bind("General","Enabled",true,"Show multiplayer").Value;
            ModLoaderRegistry.AddLoader(new RegistryEntry(this));
            Logger.LogInfo("PPGO ready. Multiplayer / game "+GameInfo.Version);
        } catch(Exception e){Logger.LogError(e);hooks.UnpatchSelf();}
    }
    void Patch(Type t,string method,string prefix,Type[] args){
        hooks.Patch(AccessTools.Method(t,method,args),new HarmonyMethod(typeof(Link),prefix));
    }
    static bool TankInput(TankBarrelBehaviour __instance,DrivableBehaviour ___Drivable){
        return !self || !self.Active || ___Drivable;
    }
    static bool LocalOnly(){return !self || !self.Guest;}
    static bool OnSpawn(SpawnableAsset __0,bool __1){
        if(LocalOnly())return true;
        if(__0 && self.peers[0].ready && !self.open){
            if(!self.peers[0].spawn){self.Log("Object spawning disabled by host");return false;}
            Vector2 v=Global.main.MousePosition;
            self.Trace("spawn request "+__0.name); self.Send(self.peers[0],Op.Spawn,w=>{w.Write(__0.name);w.Write(__1);WritePos(w,v);});
        }
        return false;
    }
    void OnDestroy(){ClearFaces();if(continuous)continuous.OnContinuousUpdate.RemoveListener(HeldUpdate);if(pointerIcon)Destroy(pointerIcon);if(messageTick)Destroy(messageTick);SteamFriends.OnGameRichPresenceJoinRequested-=RichJoin;SteamFriends.OnGameLobbyJoinRequested-=JoinRequested;if(!quitting)Stop();if(hooks!=null)hooks.UnpatchSelf();self=null;}
    bool quitting;
    static bool SteamDestroy(SteamworksInitialiser __instance){
        if(!self || self.quitting)return true;
        // Menu reload destroys its duplicate initialiser in Awake.
        return !UnityEngine.Object.FindObjectsOfType<SteamworksInitialiser>().Any(x=>x && x!=__instance);
    }
    static bool Switching(SceneSwitchBehaviour __instance){
        if(self && self.Active && !self.loadingScene && __instance.SceneName=="Main" && LoadedMap){
            if(self.host)self.FollowMap(LoadedMap);
            else self.Log("Only the host can restart the map");
            return false;
        }
        if(self && self.request!=null)self.CancelRequest("Connection cancelled");
        if(self && self.Active && !self.startingScene && self.loading==null){
            self.Stop();self.CloseNetwork();
        }
        return true;
    }
    void OnApplicationQuit(){
        quitting=true;
        MarkClosed();
        // Steam and the scene may already be tearing down. Let Steam close the session.
        peers.Clear();host=false;scene=null;room=null;
    }
    void Block(bool value){
        if(blocked && (!value || blocked!=Global.main)){blocked.RemoveUiBlocker();blocked=null;}
        if(value && !blocked && Global.main){blocked=Global.main;blocked.AddUiBlocker();}
    }
    Peer NewPeer(ulong id,string name){
        var p=new Peer{id=id,name=Wire.Clean(name,24),seen=Now,challenge=Token()};
        if(host)RestoreRights(p);
        return p;
    }
    void Add(Friend f){
        if(peers.Count>=Capacity-1 || peers.Any(x=>x.id==f.Id.Value))return;
        scene=Global.main;
        if(!host){clearedFlight=0;skippedTicks=recoveredTicks=0;wasPaused=scene.Paused;wasSlow=scene.SlowMotion;}
        var p=NewPeer(f.Id.Value,f.Name);
        peers.Add(p);
        SteamNetworkingUtils.InitRelayNetworkAccess();
        Trace("start "+(host?"host":"guest")+" map="+Match+" relay="+SteamNetworkingUtils.Status);
        status="Waiting for another player…";
    }
    void Remove(Peer p,string reason,bool send=true){
        sketches.Remove(p.id);
        if(!peers.Contains(p))return;
        if(SteamClient.IsValid){
            try{
                if(send && p.ready)Send(p,Op.Bye);
                SteamPipe.Close(p.id);
            }catch(Exception e){Logger.LogWarning(e.Message);}
        }
        Trace("end tx="+p.sent+" rx="+p.received+" ready="+p.ready);
        Release(p);peers.Remove(p);
        if(!host){chatHistory.Clear();CloseChat();otherPlayers.Clear();LeaveRoom();pendingMap=null;loading=null;}
        if(!host){
            ClearWorld();RestoreAmbient();
            if(scene && scene==Global.main){
                if(scene.Paused!=wasPaused)scene.TogglePaused();
                if(scene.SlowMotion!=wasSlow)scene.ToggleSlowmotion();
            }
        }
        status=reason; Log(reason);
    }
    void Stop(){
        MarkClosed();
        pendingMap=null;loading=null;
        if(request!=null)CancelRequest("Connection cancelled");
        foreach(var p in peers.ToArray())Remove(p,"Session ended");
        LeaveRoom();ClearWorld();host=false;scene=null;Block(false);
        chatHistory.Clear();CloseChat();drag=false;
    }
    int bulkDepth;
    static bool BulkOp(Op op){
        return op==Op.Create || op==Op.Cable || op==Op.Remove || op==Op.Mark;
    }
    void Bulk(Action publish){
        bulkDepth++;
        try{publish();}
        finally{if(--bulkDepth==0)foreach(var p in peers)FlushBatch(p);}
    }
    bool FlushBatch(Peer p){
        if(p.batch.Length==0)return true;
        var data=p.batch.ToArray();p.batch.SetLength(0);
        if(Send(p,Op.Batch,w=>w.Write(data)))return true;
        p.sentWires.Clear();return false;
    }
    void ReadBatch(BinaryReader r){
        while(r.BaseStream.Position<r.BaseStream.Length){
            var kind=(Op)r.ReadByte();
            if(!BulkOp(kind))throw new InvalidDataException();
            var data=Wire.ReadRecord(r);
            using(var part=new BinaryReader(new MemoryStream(data)))Replica(kind,part);
        }
    }
    bool Send(Peer p,Op op,Action<BinaryWriter> payload=null,bool fast=false){
        if(fast && (Now<p.resume || p.backlog.Count>0))return false;
        if(!host && Wire.SceneCommand(op)){
            var write=payload;
            payload=w=>{w.Write(p.sceneRevision);if(write!=null)write(w);};
        }
        var bytes=Wire.Pack(op,op==Op.Hello?0:p.key,payload);
        if(bulkDepth>0 && op!=Op.Batch){
            if(!fast && BulkOp(op) && bytes.Length<=Wire.MaxPacket-7){
                int size=bytes.Length-12;
                if(p.batch.Length+size+3>Wire.MaxPacket-12 && !FlushBatch(p))return false;
                p.batch.WriteByte((byte)op);p.batch.WriteByte((byte)size);p.batch.WriteByte((byte)(size>>8));
                p.batch.Write(bytes,12,size);return true;
            }
            if(!FlushBatch(p))return false;
        }
        if(p.collect!=null && SceneRecord(op)){
            int length=bytes.Length-12;
            if(p.collect.Length<=SnapshotLimit){
                p.collect.WriteByte((byte)op);p.collect.WriteByte((byte)length);p.collect.WriteByte((byte)(length>>8));
                p.collect.Write(bytes,12,length);
            }
            return p.collect.Length<=SnapshotLimit;
        }
        if(!fast && p.backlog.Count>0 && op!=Op.Bye)return Enqueue(p,bytes);
        // Pace large reliable scene transfers. Normal controls bypass this budget.
        if(host && bulkDepth>0 && !fast && (op==Op.Snapshot || op==Op.Batch || op==Op.Frame || op==Op.Detail || op==Op.Packed)){
            if(p.bulkFrame!=Time.frameCount){p.bulkFrame=Time.frameCount;p.bulkSent=0;}
            if(++p.bulkSent>32){
                bool queued=Enqueue(p,bytes);
                p.retryAt=Now;
                return queued;
            }
        }
        int result=SteamPipe.Send(p.id,bytes,fast);
        if(result==1){p.sent++;p.txBytes+=bytes.Length;return true;}
        p.errors++;
        if(result!=1 && fast)p.resume=Now+.15f;
        if(result!=1 && Now>=p.nextError){
            p.nextError=Now+3;status="Steam · "+(Result)result;
            Trace("send "+op+" result="+(Result)result+" relay="+SteamNetworkingUtils.Status);
        }
        if(!fast && op!=Op.Bye && (Result)result==Result.LimitExceeded)return Enqueue(p,bytes);
        return false;
    }
    bool Enqueue(Peer p,byte[] bytes){
        bool snapshotQueue=host && ((Op)bytes[3]==Op.Snapshot || (p.backlog.Count>0 && (Op)p.backlog.Peek()[3]==Op.Snapshot));
        int maxQueued=snapshotQueue?SnapshotLimit/BlockSize+128:2048;
        if(p.backlog.Count>=maxQueued){p.congested=true;return false;}
        if(p.backlog.Count==0){p.retryAt=Now+.08f;p.queueStart=Now;}
        p.backlog.Enqueue(bytes);return true;
    }
    void Drain(Peer p){
        if(p.backlog.Count==0 || Now<p.retryAt)return;
        if(p.congested || Now-p.queueStart>10){
            if(Guest && RetryPeer(p))return;
            Remove(p,"Steam queue full. Please reconnect.",false);return;
        }
        for(int i=0;i<24 && p.backlog.Count>0;i++){
            var bytes=p.backlog.Peek();
            if(SteamPipe.Send(p.id,bytes,false)!=1){p.retryAt=Now+.12f;p.errors++;return;}
            p.backlog.Dequeue();p.queueStart=Now;p.sent++;p.txBytes+=bytes.Length;
        }
        if(p.backlog.Count==0)Trace("Steam queue drained");
        else p.queueStart=Now;
    }
    void Permissions(Peer p){
        PublishRights(p);
        if(!p.edit){p.usingBody=null;Release(p);}
        if(!p.spawn)p.build=null;
        if(p.ready)Send(p,Op.Permissions,w=>{w.Write(p.edit);w.Write(p.spawn);w.Write(p.delete);w.Write(p.clear);w.Write(p.spectating);w.Write(saveLimit);w.Write(p.admin);});
    }
    void All(Op op,Action<BinaryWriter> payload=null,bool fast=false){
        foreach(var p in peers)if(p.ready)Send(p,op,payload,fast);
    }
    float sendLoad=1f;
    float fpsStart,fps;
    int fpsFrames;
    void Update(){
        fpsFrames++;if(Now-fpsStart>=.75f){fps=fpsFrames/(Now-fpsStart);fpsFrames=0;fpsStart=Now;}
        try{
            if(quitting || !multiplayerEnabled)return;
            BindContinuous();
            ChatTick();
            MenuTick();
            RoomUpdate();
            if(!Active)return;
            if(Guest && pendingMap && loading==null){peers[0].seen=Now;return;}
            if(loading!=null){FinishMap();return;}
            if(!Global.main || scene!=Global.main || !MapLoaderBehaviour.CurrentMap || !SteamClient.IsValid){
                Stop();status="Map or Steam unavailable";return;
            }
            foreach(var queued in peers.ToArray()){
                Drain(queued);
                if(!peers.Contains(queued))continue;
                if(Guest)RequestSnapshot(queued);
                PumpSave(queued);
                if(Guest)PumpUpload(queued);
                else if(queued.build!=null && Now>=queued.build.expires){
                    queued.build=null;Send(queued,Op.Feedback,w=>w.Write("Transfer timed out. Paste again."));
                }
            }
            if(!Active)return;
            if(host && Now>=scanAt){scanAt=Now+(count>1500?.28f:count>500?.19f:.09f);Scan();}
            foreach(var p in peers.ToArray()){

                if(!p.ready && Now>=p.nextHello){
                    p.nextHello=Now+2;
                    if(p.sent%5==0)Trace("waiting tx="+p.sent+" rx="+p.received+" relay="+SteamNetworkingUtils.Status);
                    if(host)Send(p,Op.Heart);
                    else SendGreeting(p);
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
                catch(IOException){Remove(p,"Invalid packet");}
                catch(InvalidDataException){Remove(p,"Invalid data");}
                catch(FormatException){Remove(p,"Invalid format");}
                if(loading!=null || pendingMap)return;
            }
            sendLoad=1f;
            foreach(var p in peers.ToArray()){
                if(Now>=p.rateAt+1){
                    float interval=p.rateAt==0?1:Now-p.rateAt;
                    p.upRate=(p.txBytes-p.lastTx)/(interval*1024);p.downRate=(p.rxBytes-p.lastRx)/(interval*1024);
                    if(p.errors>p.previousErrors || p.backlog.Count>96)p.warningUntil=Now+2;
                    if(host && p.ready){
                        bool saturated=p.errors>p.previousErrors || p.backlog.Count>0 || p.upRate>155;
                        if(saturated)p.loadFactor=Mathf.Min(1.95f,p.loadFactor*1.22f);
                        else if(p.upRate<125)p.loadFactor=Mathf.Max(1f,p.loadFactor-.12f);
                    }
                    p.previousErrors=p.errors;
                    p.rateAt=Now;p.lastTx=p.txBytes;p.lastRx=p.rxBytes;
                }
                if(host && p.ready)sendLoad=Mathf.Max(sendLoad,Mathf.Max(p.loadFactor,Wire.DelayFactor(p.meanPing,p.jitter)));
                if(Now>=p.report){
                    Trace("peer#"+peers.IndexOf(p)+" ready="+p.ready+" tx="+p.sent+"/"+p.txBytes+"B rx="+p.received+"/"+p.rxBytes+"B dropped="+p.drops+" failed="+p.errors+" queued="+p.backlog.Count+" repaired="+recoveredTicks+" skipped="+skippedTicks+" ping="+p.rtt+"ms bodies="+count+" upKiB="+p.upRate.ToString("F1")+" load="+p.loadFactor.ToString("F2")+" relay="+SteamNetworkingUtils.Status);
                    p.report=Now+10;
                }
                if(!host && p.ready && Now>=p.loadingUntil && Now-p.seen>6 && Now>=p.nextSync){
                    p.nextSync=Now+5;Trace("no updates; requesting fresh snapshot");Send(p,Op.Sync);
                }
                if(!host && (p.ready || p.retries>0) && Now>=p.loadingUntil && Now-p.seen>12 && RetryPeer(p))continue;
                if(Now>=p.loadingUntil && Now-p.seen>(p.ready?40:p.retries>0?25:120)){
                    Trace("timeout tx="+p.sent+" rx="+p.received+" relay="+SteamNetworkingUtils.Status);
                    Remove(p,p.received==0?"No response from Steam. Check your friend and PPGO version on both PCs.":"Lost connection to "+p.name);
                }
            }

            if(Guest && peers[0].ready){Controls();SendView(peers[0]);}
            if(scene && (host || (Guest && peers[0].ready)))PublishPreview();
            
            if(scene && (host || completeScene))PollOptions(null);
            if(Now>=heartbeat){heartbeat=Now+1;foreach(var remote in peers)if(remote.ready){
                if(remote.pendingPing>=0)remote.probes++;
                remote.pendingPing=Now;Send(remote,Op.Ping,w=>w.Write(remote.pendingPing),true);
            }if(host)Heartbeat();else All(Op.Heart);}
            if(Now>=cursorTick && peers.Count!=0){
                cursorTick=Now+(drag?.016f:.032f); ++cursorSeq;
                Vector2 v=Global.main.MousePosition;
                if(!Valid(v))v=Vector2.zero;
                All(Op.Cursor,w=>{w.Write(cursorSeq);WritePos(w,v);w.Write(myColor);w.Write(drag);w.Write(turnInput);w.Write(usingKey);},true);
                if(host && peers.Count>1)SharePointers();
            }
            if(host && peers.Any(q=>q.ready)){
                if(Now>=tick){
                    float period=TickPeriod(),now=Now;
                    tick=now+period-Mathf.Min(period*.4f,now-tick);
                    Frames();
                }
                PublishFlights();PublishDetails();
            }
        }catch(Exception e){Logger.LogError(e);Stop();CloseNetwork();status="Session error. See BepInEx/LogOutput.log";}
    }
    bool Shed(Peer p,byte op){
        if(!host && op==(byte)Op.Frame && Now<p.loadingUntil)return false;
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
            if(Now<p.nextGreeting)return;p.nextGreeting=Now+1;
            long c=r.ReadInt64();string version=Wire.Str(r,40);string map=Wire.Str(r,200);string remoteCatalog=Wire.Str(r,64);
            if(p.ready && p.challenge==c && p.nonce==0){
                if(p.backlog.Count==0 && Now>=p.nextSync){Send(p,Op.Welcome,w=>{w.Write(c);w.Write(Match);});Sync(p);}
                return;
            }
            if(!Admit(p,c,r))return;
            if(version!=GameInfo.Version.ToString() || map!=Match){
                if(Now<p.nextSync)return;
                p.nextSync=Now+1;
                status=version!=GameInfo.Version.ToString()?"Game versions differ":"Guest is loading your map…";
                Trace("map offer "+Match+" guest="+Wire.Clean(map,200));
                Send(p,Op.Notice,w=>{w.Write(c);w.Write(GameInfo.Version.ToString());w.Write(MapKey(LoadedMap));});
                return;
            }
            string localMods;
            if(ModCatalog(out localMods)!=remoteCatalog){
                status="Different mods · "+p.name;
                Send(p,Op.ModMismatch,w=>{w.Write(c);w.Write(localMods);});
                Trace("incompatible item catalogs: "+localMods);return;
            }
            p.waitingToken=0;p.returnPeer=null;p.outgoing=p.partialSave=null;p.handoff=0;p.backlog.Clear();p.sceneRevision=0;p.congested=false;p.cursorSeq=0;p.build=null;p.challenge=c;p.key=Token();p.ready=true;p.seen=Now;Release(p);
            Send(p,Op.Welcome,w=>{w.Write(c);w.Write(Match);});
            Sync(p);Log(p.name+" joined");status="Connected";Trace("host accepted "+Match);return;
        }
        if(op==Op.Access){AccessReply(p,r);return;}
        if(!host && !p.ready && op==Op.ModMismatch){
            if(r.ReadInt64()==p.challenge){
                string local;ModCatalog(out local);
                var remote=Wire.Clean(Wire.Str(r,190),190);
                Trace("item catalogs differ: host="+remote+" guest="+local);
                Remove(p,"Different mods. Host has · "+remote);
            }
            return;
        }
        if(!host && !p.ready && op==Op.Notice){
            if(r.ReadInt64()!=p.challenge || pendingMap || loading!=null)return;
            if(Wire.Str(r,40)!=GameInfo.Version.ToString()){Remove(p,"Different game versions");return;}
            Offer(p,Wire.Str(r,128));return;
        }
        if(!host && !pendingMap && !p.ready && op==Op.Welcome && key!=0 && r.ReadInt64()==p.challenge && Wire.Str(r,200)==Match){
            p.snapshotToken=0;EndSnapshot(p,false);p.retries=0;p.key=key;p.sceneRevision=0;p.ready=true;p.seen=Now;status="Connected";Log("Host · "+p.name);Trace("guest ready "+Match);return;
        }
        if(!p.ready || p.key!=key)return;
        if(host && Wire.SceneCommand(op) && r.ReadUInt32()!=p.sceneRevision)return;
        p.seen=Now;
        switch(op){
            case Op.Snapshot:if(!host)ReadSnapshot(p,r);return;
            case Op.SaveReceipt:FinishParcel(p,r.ReadInt64(),r.ReadBoolean());return;
            case Op.SavePart:ReadSave(p,r);return;
            case Op.Audit:if(!host && completeScene && incoming==null && p.snapshot==null)CheckBatch(p,r);return;
            case Op.Repair:if(host)PatchItems(p,r);return;
            case Op.Admin:AdminPacket(p,r);return;
            case Op.RoomState:if(!host)ReadRights(r);return;
            case Op.Permissions:
                if(!host){
                    p.edit=r.ReadBoolean();p.spawn=r.ReadBoolean();p.delete=r.ReadBoolean();p.clear=r.ReadBoolean();p.spectating=r.ReadBoolean();p.maxBytes=Mathf.Clamp(r.ReadInt32(),1,Wire.MaxBuildBytes);p.admin=r.ReadBoolean();
                    if(!p.edit){drag=false;turnInput=0;}
                }
                return;
            case Op.Bye:Remove(p,"Player disconnected",false);return;
            case Op.Heart:
                p.loadingUntil=0;
                if(!host && r.BaseStream.Position<r.BaseStream.Length){
                    int objects=r.ReadInt32(),wireCount=r.ReadInt32();
                    uint summary=r.ReadUInt32(),objectSummary=r.ReadUInt32(),revision=r.ReadUInt32();
                    if(revision!=p.sceneRevision){
                        if(!Wire.Newer(p.sceneRevision,revision))return;
                        ApplyClear(p,revision,r.ReadUInt32(),r.ReadInt32());
                        Trace("missed clear; requesting snapshot");
                        EndSnapshot(p,true);RequestSnapshot(p);return;
                    }
                    if(p.snapshot!=null || !completeScene || p.needsSnapshot){EndSnapshot(p,true);RequestSnapshot(p);return;}
                    // A host heartbeat follows the reliable end marker, never the middle of a paste.
                    if(incoming!=null){
                        incoming=null;p.missingChecks=0;
                        Trace("incomplete paste; requesting snapshot");EndSnapshot(p,true);p.nextSync=Now;RequestSnapshot(p);return;
                    }
                    CheckObjects(p,objects,objectSummary,wireCount,summary);
                }
                return;
            case Op.Ping:float t=r.ReadSingle();Send(p,Op.Pong,w=>w.Write(t),true);return;
            case Op.Pong:float stamp=r.ReadSingle();if(stamp>=0 && stamp==p.pendingPing){p.pendingPing=-1;p.answers++;p.probes++;SamplePing(p,Now-stamp);}return;
            case Op.Handoff:Handoff(p,r);return;
            case Op.ModEvent:ReadModMessage(p,r);return;
            case Op.Preview:ReadPreview(p,r);return;
            case Op.Share:ReadSelection(p,r);return;
            case Op.View:if(host)ReadView(p,r);return;
            case Op.Feedback:if(!host){status=Wire.Clean(Wire.Str(r,150),150);Trace(status);Log(status);}return;
            case Op.Pointers:if(!host)ReceivePointers(r);return;
            case Op.Lightning:if(!host)Flash(r);return;
            case Op.Travel:if(!host){var dest=FindMap(Wire.Str(r,64));if(!dest)Remove(p,"Host map unavailable on this PC");else FollowMap(dest);}return;
            case Op.Pin:return;
            case Op.Cameras:return;
            case Op.Cursor:
                uint seq=r.ReadUInt32(); if(!Wire.Newer(p.cursorSeq,seq))return;
                Vector2 next=ReadPos(r);p.tint=r.ReadByte();
                p.origin=p.cursorSeq==0 || Now-p.lastPointer>0.5f?next:CursorAt(p);
                p.blendTime=Mathf.Clamp(Now-p.lastPointer,0.018f,0.062f);
                p.cursorSeq=seq;p.pointer=next;p.lastPointer=Now;
                bool down=r.ReadBoolean();p.turn=Wire.Number(r,10000);
                if(r.ReadBoolean() && p.usingBody && Now<p.useUntil)p.useUntil=Now+.45f;
                if(!down && host && p.held && Now-p.nextRelease>0)Release(p);
                return;
            case Op.Chat:
                if(Now<p.nextChat)return;
                p.nextChat=Now+(host?0.4f:0);
                string msg=Wire.Clean(Wire.Str(r,150),150);
                ReceiveChat(p,msg);return;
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
            if(op==Op.Inventory){ReadInventory(p,r);return;}
            author=p;try{
            if(op==Op.Blueprint){ReadBuild(p,r);return;}
            if(op==Op.Sync){if(p.backlog.Count==0 && Now>=p.nextSync)Sync(p);return;}
            if(++p.actions>64){p.drops++;return;}
            if(p.spectating)return;
            if(op==Op.Undo){PersonalUndo(p);return;}
            if(op==Op.Clear){RequestClear(p);return;}
            if(op==Op.Cable){if(p.edit)ReceiveCables(r,p);return;}
            if(op==Op.Device){if(p.edit)GuestOption(r);return;}
            if(op==Op.Spawn){
                string asset=Wire.Str(r,160);bool flip=r.ReadBoolean();Vector2 pos=ReadPos(r);
                string reply=!p.spawn?"Spawning disabled by host":!HasSpace(p,1)?"Player item limit":Now<p.nextSpawn?"Spawning too fast":world.Count>=Wire.MaxObjects?"Object limit "+Wire.MaxObjects:!Allowed(asset)?"Item missing from host catalog":!Spawn(asset,pos,flip)?"Physics body limit reached":null;
                if(Now>=p.nextSpawn)p.nextSpawn=Now+0.16f;
                Trace("spawn "+Wire.Clean(asset)+" result="+(reply??"ok"));if(reply!=null)Send(p,Op.Feedback,w=>w.Write(Wire.Clean(reply,140)));
            }else if(op==Op.Action)Apply(p,r);
            }finally{author=null;}

        }else if(op!=Op.Reset && (completeScene || op==Op.Clear || op==Op.Time))Replica(op,r);
    }
}
}
