using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PPGO {
public sealed partial class Link {
    class Part {
        public BloodContainer tank;public Joint2D[] joints;
        public bool contact,wasMoving;public float networkCharge;public bool networkFire;
        public RigidbodyType2D originalType;
        public bool userFrozen;public Vector2 displayLead;
        public Vector2 lastVelocity;public float lastSpin;
        public byte[] marks;
        public bool marksDirty;
        public Rigidbody2D rb;
        public PhysicalBehaviour phys;
        public LimbBehaviour limb;
        public Vector2 pos;
        public float angle;
        public uint stamp,detail,wounds;
        public WoundSet pendingSkin;
        public float lastMotion;
        public RigidbodyInterpolation2D interpolation;
        public Sample latest;
        public Trail trail;
        public float networkTemp;
        public DamagableMachineryBehaviour machine;
        public DestroyableBehaviour destruct;
        public bool hadWounds,previousAlive,settling,recheckStatus,receivedStatus;
        public float detailDue,woundDue;
        public byte[] lastDetails;
        public Vector4[] lastPoints;
        public float[] lastTimes;
        public float statusDue,resend,lastHP,lastTemp,lastCharge;
        public bool lastFire;
    }
    class Item {
        public ulong owner;
        public int id;
        public GameObject root;
        public string asset;
        public Part[] parts;public Effects fx;
        public Parameter[] parameters;public Device[] devices;
        public ExplosiveBehaviour bomb;
        public UnityEngine.Events.UnityAction blast;
        public FirearmBehaviour[] guns;
        public UnityEngine.Events.UnityAction[] shots;
        public ChainsawBehaviour saw;
        public MinigunBehaviour minigun;
        public ExcaliburBehaviour sword;
    }
    readonly Dictionary<int,Item> world=new Dictionary<int,Item>();
    readonly HashSet<GameObject> tracked=new HashSet<GameObject>();
    int serial,count;
    uint frame;
    bool drag;
    static void WritePos(BinaryWriter w,Vector2 v){w.Write(v.x);w.Write(v.y);}
    static Vector2 ReadPos(BinaryReader r){return new Vector2(Wire.Number(r),Wire.Number(r));}
    static float Safe(float v,float limit){return float.IsNaN(v)?0:Mathf.Clamp(v,-limit,limit);}
    static bool Valid(Vector2 pos){return Mathf.Abs(pos.x)<10000 && Mathf.Abs(pos.y)<10000;}
    GameObject Make(SpawnableAsset a,Vector2 pos,bool flip){
        // 1.28.81 PerformInstantiation reads SelectedItem.Prefab even for remote requests.
        var obj=InstantiateLocal(a,pos,ref flip);
        if(!obj)return null;
        if(flip){var s=obj.transform.localScale;s.x*=-1;obj.transform.localScale=s;}
        obj.AddComponent<DeregisterBehaviour>();
        obj.AddComponent<TexturePackApplier>();
        obj.AddComponent<AudioSourceTimeScaleBehaviour>();
        obj.AddComponent<SerialiseInstructions>().OriginalSpawnableAsset=a;
        obj.name=a.name;
        if(!InitialiseMod(obj,a)){if(obj)Destroy(obj);return null;}
        // Replicas belong to this session only. Never put them into the local spawn history.
        if(host)CatalogBehaviour.SpawnedGameObjects.Add(obj);
        return obj;
    }
    SpawnableAsset Allowed(string name,bool saved=false){
        var a=CatalogBehaviour.Main.GetSpawnable(name);
        return a && (a.VisibleInCatalog || saved) && !a.IsLocked && a.Prefab && a.name.Length<=160?a:null;
    }
    bool Spawn(string name,Vector2 pos,bool flip){
        var a=Allowed(name);
        if(!a || world.Count>=Wire.MaxObjects || count>=Wire.MaxBodies)return false;
        var obj=Make(a,pos,flip);
        if(obj && !Track(obj,a.name,++serial)){CatalogBehaviour.SpawnedGameObjects.Remove(obj);Destroy(obj);return false;}
        if(obj && author!=null)RememberUndo(new ObjectCreationAction(obj));return obj!=null;
    }
    bool Track(GameObject obj,string name,int id){
        var bodies=obj.GetComponentsInChildren<Rigidbody2D>(true);
        if(bodies.Length==0 || bodies.Length>128 || count+bodies.Length>Wire.MaxBodies || world.Count>=Wire.MaxObjects)return false;
        var item=new Item{fx=Effects.Cache(obj),id=id,root=obj,asset=name,parts=bodies.Select(b=>new Part{rb=b,
            machine=b.GetComponent<DamagableMachineryBehaviour>(),destruct=b.GetComponent<DestroyableBehaviour>(),phys=b.GetComponent<PhysicalBehaviour>(),limb=b.GetComponent<LimbBehaviour>()}).ToArray()};
        foreach(var b in item.parts)CachePhysics(b);
        if(author!=null)Attribute(item,author.id);
        world.Add(id,item);RememberBodies(item);BindDevices(item);
        if(host)for(int i=0;i<item.parts.Length;i++)CaptureMarks(item,i);tracked.Add(obj);count+=bodies.Length;
        if(host){foreach(var p in peers)if(p.ready)Describe(p,item);}
        else foreach(var b in item.parts){b.originalType=b.rb.bodyType;b.interpolation=b.rb.interpolation;b.rb.interpolation=RigidbodyInterpolation2D.None;b.rb.bodyType=RigidbodyType2D.Kinematic;b.rb.simulated=true;}
        return true;
    }
    void Forget(Item item){
        Uncount(item);ForgetBodies(item);DetachDevices(item);tracked.Remove(item.root);world.Remove(item.id);count-=item.parts.Length;
        if(!host){
            foreach(var part in item.parts)if(part.rb && (!item.root || !part.rb.transform.IsChildOf(item.root.transform)))Destroy(part.rb.gameObject);
            if(item.root)Destroy(item.root);
        }
    }
    void ClearWorld(){
        pendingMachines.Clear();auditOrder.Clear();chunks.Clear();sketches.Clear();offered=null;foreach(var player in peers){player.undo.Clear();player.share=null;}
        if(!host && scene && SelectionController.Main!=null && world.Count>0)SelectionController.Main.ClearSelection();
        foreach(var item in world.Values.ToArray())Forget(item);
        ClearFlights();ClearStreams();ClearSeismic();
        foreach(var peer in peers){
            peer.upload=null;peer.inventory=null;peer.repairAttempts=peer.wireChecks=peer.missingChecks=0;
        }
        usingKey=false;incoming=null;nextBlueprint=0;pendingFrames.Clear();repair.Clear();playback.Reset();lastApplied=0;turnInput=0;tracked.Clear();wiredItems.Clear();motionLoad=0;ClearLead();drag=false;ClearCables();
    }
    // Defer replica creation until the last reliable description arrives.
    sealed class SpawnRecord {
        public ulong owner;
        public int id,bodyCount;public string name;public Vector2 pos,size;public float angle;
    }
    List<SpawnRecord> incoming;
    void Scan(){Bulk(ScanRecords);}
    void ScanRecords(){
        foreach(var item in world.Values.ToArray())if(!item.root){
            All(Op.Remove,w=>w.Write(item.id));Forget(item);
        }
        bool batch=false;
        try{
        foreach(var o in CatalogBehaviour.SpawnedGameObjects){
            if(world.Count>=Wire.MaxObjects || count>=Wire.MaxBodies)break;
            if(!o || tracked.Contains(o) || privateScene.Contains(o))continue;
            if(!batch){All(Op.Blueprint,w=>w.Write(true));batch=true;}
            var si=o.GetComponents<SerialiseInstructions>().LastOrDefault(x=>x.OriginalSpawnableAsset);
            if(si && si.OriginalSpawnableAsset && Allowed(si.OriginalSpawnableAsset.name,true)==si.OriginalSpawnableAsset && InitialiseMod(o,si.OriginalSpawnableAsset))
                Track(o,si.OriginalSpawnableAsset.name,++serial);
        }
        }finally{if(batch)All(Op.Blueprint,w=>w.Write(false));}
    }
    void Describe(Peer p,Item item){
        var t=item.root.transform;
        var pos=(Vector2)t.position;
        if(!Valid(pos))return;
        Send(p,Op.Create,w=>{w.Write(item.id);w.Write(item.owner);w.Write(item.asset);w.Write((byte)item.parts.Length);WritePos(w,pos);Scale(w,t);w.Write(t.eulerAngles.z);});
    }
    void SyncRecords(Peer p){
        if(count>500)p.loadingUntil=Now+120;
        foreach(var set in beams.Values)foreach(var b in set)b.previous=null;
        p.usingBody=null;Release(p);Permissions(p);p.sentWires.Clear();p.inventory=null;clockNext=0;p.nextSync=Now+3;Send(p,Op.Reset,w=>w.Write(frame));
        SyncVisuals(p);
        foreach(var item in world.Values){if(!item.root)continue;Describe(p,item);for(int i=0;i<item.parts.Length;i++){
                var bytes=item.parts[i].marks;int slot=i;
                if(bytes!=null)Send(p,Op.Mark,w=>WriteMarks(w,item.id,slot,bytes));
            }
            }
        SyncHoles(p,true);
        // Keep the new peer's initial pose and properties ordered behind its creates.
        // Leave the other peers' delta baselines and refresh timers intact.
        PublishCables();
        WriteFrames(p);
        WriteDetails(p);
        WriteEffects(p,world.Values);PollOptions(p);
    }
    readonly List<byte[]> chunks=new List<byte[]>();
    // Apply all chunks of a simulation tick before drawing the next pose.
    float RefreshInterval(int id,int slot){
        return 3.25f+((id*37+slot*17)&255)*.01f;
    }
    readonly HashSet<int> urgent=new HashSet<int>();
    void Frames(){SendClockIfChanged();WriteFrames(null);}
    void WriteFrames(Peer target){
        if(++frame==0)++frame;
        urgent.Clear();
        foreach(var player in peers){
            int id,index;
            if(player.held && Address(player.held,out id,out index))urgent.Add(id);
        }
        chunks.Clear();float time=Now,interval=TickPeriod(),speed=scene && scene.Paused?0:Mathf.Clamp(Time.timeScale,0,10);int moving=0;
        using(var stream=new MemoryStream())
        using(var w=new BinaryWriter(stream)){
            int lastId=0;
            foreach(var item in world.Values){
                if(!item.root)continue;
                for(int i=0;i<item.parts.Length;i++){
                    var b=item.parts[i];var rb=b.rb;
                    bool priority=urgent.Contains(item.id);
                    if(target==null && count>=500 && !priority && b.previousAlive && !b.contact && !b.lastFire && b.resend>time && b.statusDue>time &&
                        ((frame+item.id+i)&3)!=0 && !b.limb && rb && rb.IsSleeping() && rb.gameObject.activeInHierarchy &&
                        (rb.position-b.pos).sqrMagnitude<.000001f && Mathf.Abs(rb.rotation-b.angle)<.012f)continue;
                    bool alive=rb && rb.gameObject.activeInHierarchy && Valid(rb.position) && (!b.phys || !b.phys.isDisintegrated);
                    float hp=b.limb?b.limb.Health:0,temp=b.phys?b.phys.Temperature:0,charge=b.phys?b.phys.Charge:0;bool fire=b.phys && b.phys.OnFire;
                    bool motion=alive && !rb.IsSleeping() && (rb.velocity.sqrMagnitude>.00025f || Mathf.Abs(rb.angularVelocity)>.125f);
                    bool vital=alive && (b.contact || motion!=b.wasMoving || !b.previousAlive || Mathf.Abs(hp-b.lastHP)>.05f || (hp<=0)!=(b.lastHP<=0) ||
                        Mathf.Abs(temp-b.lastTemp)>.1f || Mathf.Abs(charge-b.lastCharge)>.02f || fire!=b.lastFire);
                    bool status=alive && (target!=null || vital || time>=b.statusDue);
                    bool still=alive==b.previousAlive && (!alive || ((b.pos-rb.position).sqrMagnitude<.000001f && Mathf.Abs(b.angle-rb.rotation)<.012f));
                    if(target==null){
                        if(still && b.resend>time && !status)continue;
                        if(alive && !still && !b.contact){
                            if(!priority && b.previousAlive && !vital && !status && item.parts.Length==1 && count>120 &&
                                time-b.lastMotion<.22f && !wiredItems.Contains(item.id) && !InView(rb.position,time))continue;
                            b.lastMotion=time;moving++;
                        }
                        if(!still){b.settling=true;b.resend=Now+.18f;}
                        else if(b.settling){b.settling=false;b.resend=Now+.45f;}
                        else b.resend=Now+RefreshPart(b,item.id,i);
                        b.previousAlive=alive;
                    }
                    if(stream.Length==0 || lastId!=item.id){w.Write((byte)255);w.Write(item.id);lastId=item.id;}
                    w.Write((byte)i);
                    w.Write((byte)((alive?1:0)|(status?2:0)|(fire?4:0)|(motion?8:0)|(b.contact?16:0)));
                    if(target==null){b.wasMoving=motion;b.contact=false;}
                    if(alive){
                        if(target==null){b.pos=rb.position;b.angle=rb.rotation;}
                        Wire.Coord(w,rb.position.x);Wire.Coord(w,rb.position.y);
                        w.Write((ushort)Mathf.RoundToInt(Mathf.Repeat(rb.rotation,360)*(65536f/360f)));
                        if(motion)WriteMotion(w,rb);
                        if(status){
                            if(target==null){
                                b.lastHP=hp;b.lastTemp=temp;b.lastCharge=charge;b.lastFire=fire;
                                b.statusDue=Now+(vital?.22f:b.recheckStatus?.48f:RefreshPart(b,item.id,i));
                                b.recheckStatus=vital;
                            }
                            w.Write(Safe(temp,1000000));w.Write(Safe(charge,1000000));w.Write(Safe(hp,1000000));
                        }
                    }
                    if(stream.Length>=1060){Flush(stream);stream.SetLength(0);}
                }
            }
            if(stream.Length>0)Flush(stream);
            if(target==null)motionLoad=Mathf.Lerp(motionLoad,Mathf.Min(.34f,moving*.000068f),.35f);
            for(int j=0;j<chunks.Count;j++){
                Action<BinaryWriter> payload=outgoing=>{outgoing.Write(frame);outgoing.Write((ushort)j);outgoing.Write((ushort)chunks.Count);outgoing.Write(time);outgoing.Write(interval);outgoing.Write(speed);outgoing.Write(chunks[j]);};
                if(target!=null)Send(target,Op.Frame,payload);
                else All(Op.Frame,payload,true);
            }
            if(target!=null){chunks.Clear();return;}
            for(int group=0;group<Wire.Groups(chunks.Count);group++){
                var extra=Wire.Parity(Wire.Stripe(chunks,group));
                All(Op.Frame,x=>{x.Write(frame);x.Write((ushort)(chunks.Count+group));x.Write((ushort)chunks.Count);x.Write(time);x.Write(interval);x.Write(speed);x.Write(extra);},true);
            }
            chunks.Clear();
        }
    }
    void Flush(MemoryStream stream){
        int n=(int)stream.Length;
        if(n>=512){
            var zip=Wire.Compress(stream.GetBuffer(),n);
            if(zip.Length+16<n){
                var block=new byte[zip.Length+3];block[1]=(byte)n;block[2]=(byte)(n>>8);
                Buffer.BlockCopy(zip,0,block,3,zip.Length);chunks.Add(block);return;
            }
        }
        chunks.Add(stream.ToArray());
    }
    void CreateReplica(SpawnRecord record){
        Item existing;
        if(world.TryGetValue(record.id,out existing)){
            if(existing.root)return;
            Forget(existing);
        }
        if(world.Count>=Wire.MaxObjects)return;
        var a=Allowed(record.name,true);
        if(!a && record.name.StartsWith("@",StringComparison.Ordinal)){CreateSecondary(record);return;}
        if(!a){status="Недоступно · "+record.name;Trace(status);Log(status);return;}
        var obj=Make(a,record.pos,false);if(!obj)return;
        if(obj.GetComponentsInChildren<Rigidbody2D>(true).Length!=record.bodyCount){
            Destroy(obj);Log("Различается физика предмета · "+Wire.Clean(record.name,60));return;
        }
        Resize(obj.transform,record.size);
        obj.transform.rotation=Quaternion.Euler(0,0,record.angle);
        if(!Track(obj,a.name,record.id))Destroy(obj);else Attribute(world[record.id],record.owner);
    }
    void Replica(Op op,BinaryReader r){
        if(op==Op.Batch){ReadBatch(r);return;}
        if(op==Op.Packed){ReceivePacked(r);return;}
        if(op==Op.Holes){ReadHoles(r);return;}
        if(op==Op.Stream){ReadStream(r);return;}
        if(op==Op.Flight){ReadFlight(r);return;}
        if(op==Op.Clear){ClearReplica(r);return;}
        if(op==Op.Audio){ReadSound(r);return;}
        if(op==Op.Mark){ReadMark(r);return;}
        if(op==Op.Blueprint){
            byte stage=r.ReadByte();
            if(stage==2){peers[0].loadingUntil=Now+120;return;}
            if(stage==1)incoming=new List<SpawnRecord>();
            else if(incoming!=null){
                var records=incoming;incoming=null;
                foreach(var record in records)CreateReplica(record);
                peers[0].seen=Now;peers[0].loadingUntil=0;
            }
            return;
        }
        if(op==Op.Extra){ReadExtra(r);return;}
        if(op==Op.Device){ReceiveDevice(r);return;}
        Item item;
        if(op==Op.Burst){RenderBurst(r);return;}
        if(op==Op.Effect){ReceiveEffects(r);return;}
        if(op==Op.Cable){ReceiveCables(r);return;}
        if(op==Op.Detail){ReceiveDetails(r);return;}
        if(op==Op.Wounds){ReceiveWounds(r);return;}
        if(op==Op.Reset){
            // A snapshot replaces only the incoming scene. A concurrent upload
            // still belongs to this session and the host expects its next offset.
            uint boundary=r.ReadUInt32();var peer=peers[0];var upload=peer.upload;
            float deadline=nextBlueprint;
            ClearWorld();lastApplied=boundary;peer.loadingUntil=Now+30;
            if(peer.spawn){peer.upload=upload;nextBlueprint=deadline;}
            return;
        }
        if(op==Op.Time){ReadClock(r);return;}
        if(op==Op.Remove){if(world.TryGetValue(r.ReadInt32(),out item))Forget(item);return;}
        if(op==Op.Create){
            var record=new SpawnRecord{id=r.ReadInt32(),owner=r.ReadUInt64(),name=Wire.Str(r,160),bodyCount=r.ReadByte(),pos=ReadPos(r),size=ReadPos(r),angle=Wire.Number(r,361)};
            if(incoming==null)CreateReplica(record);
            else if(incoming.Count<Wire.MaxObjects)incoming.Add(record);
            return;
        }
        if(op!=Op.Frame)return;
        CollectFrame(r);
    }
    void Pose(uint n,BinaryReader r){
        Item item;int id=0;
        while(r.BaseStream.Position<r.BaseStream.Length){
            int index=r.ReadByte();
            if(index==255){id=r.ReadInt32();index=r.ReadByte();}
            int flags=r.ReadByte();bool alive=(flags&1)!=0,status=(flags&2)!=0,fire=(flags&4)!=0;
            Vector2 velocity=Vector2.zero;float spin=0;
            Vector2 pos=Vector2.zero;float rot=0,temp=0,charge=0,hp=0;
            if(alive){
                pos=new Vector2(Wire.Coord(r),Wire.Coord(r));rot=r.ReadUInt16()*(360f/65536);
                if((flags&8)!=0){velocity=new Vector2(r.ReadInt16()/64f,r.ReadInt16()/64f);spin=r.ReadInt16()/4f;}
                if(status){temp=Wire.Number(r,1000000);charge=Wire.Number(r,1000000);hp=Wire.Number(r,1000000);}
            }
            if(!world.TryGetValue(id,out item)||index>=item.parts.Length)continue;
            Part b=item.parts[index];
            if(!b.rb || !Wire.Newer(b.stamp,n))continue;
            bool first=b.stamp==0;b.stamp=n;
            if(b.rb.gameObject.activeSelf!=alive)b.rb.gameObject.SetActive(alive);
            if(!alive){b.trail=null;b.latest=default(Sample);continue;}
            b.lastVelocity=velocity;b.lastSpin=spin;b.contact=(flags&16)!=0;
            b.pos=pos;b.angle=rot;
            RecordPose(b,first || b.latest.at==0);
            if(!status)continue;
            b.receivedStatus=true;b.networkTemp=temp;b.networkCharge=charge;b.networkFire=fire;
            if(b.limb)b.limb.Health=hp;
            RestoreEnergy(b);
        }
    }
    void LateUpdate(){
        FinishChatFrame();WeatherTick();if(pendingMachines.Count>0)StartMachines();
        if(startingWires.Count!=0)startingWires.RemoveWhere(c=>!c || c.lineRenderer);
        if(Guest){
            UpdateConnected();UpdateLead();float time=playback.Advance(Now);
            int tick=Time.frameCount;
            foreach(var item in world.Values){
                bool connected=item.parts.Length>1 || wiredItems.Contains(item.id);
                bool leading=leadIds.Count!=0 && leadIds.Contains(item.id);
                bool stagger=world.Count>=500 && !connected && !leading && ((tick+item.id)&3)!=0;
                foreach(var b in item.parts){
                    if(b.stamp==0 || b.latest.at==0 || !b.rb)continue;
                    if(stagger && b.trail==null && b.displayLead==Vector2.zero && !b.networkFire && !b.limb && b.networkCharge==0)continue;
                    RestoreEnergy(b);
                    Predict(b,time,connected,leading?lead:Vector2.zero);
                }
            }
            RefreshAnimations();MoveFlights();ApplyStreams();CheckVisualMute();
        }else if(host && scene)MoveGrabs();
    }
    void Controls(){
        var p=peers[0];Vector2 pos=scene.MousePosition;
        if(usingKey && (!InputSystem.Held("activateDirect") || open || typing || Global.ActiveUiBlock || scene.GetPausedMenu() || !p.edit || !(CurrentTool() is DragTool))){
            usingKey=false;ActionPacket(p,Act.StopUse,Vector2.zero);
        }
        float previousTurn=turnInput;turnInput=0;
        if(drag && (!Input.GetMouseButton(0)||typing || open || !Valid(pos) || !(CurrentTool() is DragTool))){drag=false;ActionPacket(p,Act.Drop,Vector2.zero);}
        if(open || Global.ActiveUiBlock || scene.GetPausedMenu() || (EventSystem.current && EventSystem.current.IsPointerOverGameObject()))return;
        if(!p.edit)return;
        if(!Valid(pos))return;
        if(!drag && !(CurrentTool() is DragTool))return;
        if(drag){
            float direction=(InputSystem.Held("left") || Input.GetKey(KeyCode.LeftArrow)?1:0)-(InputSystem.Held("right") || Input.GetKey(KeyCode.RightArrow)?1:0);
            if(direction!=0){
                if(previousTurn*direction<=0)rotationRamp=1;
                rotationRamp+=15*Time.unscaledDeltaTime;
                turnInput=direction*Mathf.Min(10000,rotationRamp*(InputSystem.Held("fast")?100:25));
            }
            if(previousTurn*turnInput<=0 && previousTurn!=turnInput)cursorTick=0;
        }
        if(Input.GetMouseButtonDown(0)){drag=true;ActionPacket(p,Act.Grab,pos);}
        if(InputSystem.Down("activateDirect")){usingKey=true;ActionPacket(p,Act.Hold,pos);}
        if(Input.GetKeyDown(KeyCode.X))ActionPacket(p,Act.Freeze,pos);
        if(Input.GetKeyDown(KeyCode.Comma))ActionPacket(p,Act.RotateL,pos);
        if(Input.GetKeyDown(KeyCode.Period))ActionPacket(p,Act.RotateR,pos);
    }
    void ActionPacket(Peer p,Act a,Vector2 pos){
        var hover=SelectionController.Main==null?null:SelectionController.Main.CurrentlyUnderMouse;
        BodyAddress addr=default(BodyAddress);
        bool direct=(a==Act.Grab || (!drag && (a==Act.Hold || a==Act.Freeze))) &&
            hover && hover.rigidbody && addresses.TryGetValue(hover.rigidbody,out addr);
        if(a==Act.Grab && direct)BeginLead(addr.id,pos);
        Send(p,Op.Action,w=>{
            w.Write((byte)a);WritePos(w,pos);
            if(direct){w.Write(addr.id);w.Write(0f);w.Write((byte)addr.slot);}
        });
    }
    // DragTool uses the direct channel. ForceSendUse would also trigger reverse and auxiliary channels.
    void UseOnce(PhysicalBehaviour body){
        var go=body.gameObject;
        var activation=new ActivationPropagation(true,0,go){Target=go};
        Utils.Activations.SendOnce(activation,body);
        go.BroadcastMessage("Use",activation,SendMessageOptions.DontRequireReceiver);
    }
    readonly List<Collider2D> nearby=new List<Collider2D>(32);
    void Apply(Peer p,BinaryReader r){
        Act a=(Act)r.ReadByte();var pos=ReadPos(r);
        if(a==Act.Hold)p.usingBody=null;
        if(a==Act.StopUse){p.usingBody=null;return;}
        if(a==Act.Drop){Release(p);return;}
        int requested=r.BaseStream.Position<r.BaseStream.Length?r.ReadInt32():0;
        float value=requested!=0?Wire.Number(r,1000000):0;
        if(!p.edit || a>Act.Collision)return;
        Part picked=null;Item target=null;
        if(requested!=0){
            int part=r.ReadByte();if(!world.TryGetValue(requested,out target) || part>=target.parts.Length)return;
            picked=target.parts[part];if(!picked.phys || !picked.phys.Selectable)return;
        }else if(p.held && (a==Act.RotateL || a==Act.RotateR)){if(CanTurn(p.held))p.held.rotation+=a==Act.RotateL?15:-15;else Release(p);return;}
        else if(a==Act.Hold && p.held){
            BodyAddress addr;
            if(!addresses.TryGetValue(p.held,out addr) || !world.TryGetValue(addr.id,out target))return;
            picked=target.parts[addr.slot];
        }else{
            float best=.25f*.25f;
            int bestSlot=int.MaxValue;
            nearby.Clear();
            Physics2D.OverlapCircle(pos,.25f,new ContactFilter2D().NoFilter(),nearby);
            foreach(var collider in nearby){
                var rb=collider.attachedRigidbody;BodyAddress addr;Item item;
                if(!rb || !addresses.TryGetValue(rb,out addr) || !world.TryGetValue(addr.id,out item))continue;
                var part=item.parts[addr.slot];
                if(!part.phys || !part.phys.Selectable)continue;
                float distance=(collider.ClosestPoint(pos)-pos).sqrMagnitude;
                if(distance<best || (distance==best && target!=null && (item.id<target.id || (item==target && addr.slot<bestSlot)))){
                    best=distance;bestSlot=addr.slot;picked=part;target=item;
                }
            }
            nearby.Clear();
        }
        if(picked==null || !picked.rb || !picked.phys || (a!=Act.Freeze && !(a==Act.Grab && !scene.Paused && picked.rb.bodyType==RigidbodyType2D.Dynamic) && peers.Any(q=>q!=p && q.held==picked.rb)))return;
        var body=picked.rb;
        switch(a){
            case Act.Grab:Release(p);if(!Movable(body) || body.GetComponentInChildren<Undraggable>())return;p.origin=pos;p.pointer=pos;p.lastPointer=Now;p.held=body;p.nextRelease=Now+0.15f;
                BeginGrab(p,pos);
                break;
            case Act.Collision:
                int layer=body.gameObject.layer;if(layer!=9 && layer!=10)return;
                Utils.SetLayer(body.gameObject,layer==9?10:9,true);
                Utils.GetOrAddComponent<LayerSerialisationBehaviour>(body.gameObject).Layer=body.gameObject.layer;
                picked.detailDue=0;break;
            case Act.Ignite:picked.phys.Ignite(false);break;
            case Act.Extinguish:picked.phys.Extinguish();break;
            case Act.Weight:if(picked.phys.IsWeightless)picked.phys.MakeWeightful();else picked.phys.MakeWeightless();break;
            case Act.Heat:picked.phys.Temperature=Mathf.Clamp(value,-273.15f,1000000);picked.resend=0;break;
            case Act.Repair:if(picked.machine && picked.machine.CanRepair)picked.machine.Repair();break;
            case Act.Hold:p.usingBody=picked.phys;p.useUntil=Now+.45f;UseOnce(picked.phys);break;
            case Act.Use:UseOnce(picked.phys);break;
            case Act.Delete:if(p.delete && picked.phys.Deletable){target.root.SendMessage("OnUserDelete",SendMessageOptions.DontRequireReceiver);CatalogBehaviour.SpawnedGameObjects.Remove(target.root);Destroy(target.root);}break;
            case Act.Freeze:ToggleFreeze(picked);break;
            case Act.RotateL:if(CanTurn(body))body.rotation+=15;break;
            case Act.RotateR:if(CanTurn(body))body.rotation-=15;break;
        }
    }
}
}
