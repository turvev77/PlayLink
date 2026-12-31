using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using Steamworks;
using Steamworks.Data;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    const int Capacity=8;
    bool discoverable,inheritedRoom;
    Task<Lobby[]> browsing;
    Lobby[] servers=new Lobby[0];
    float nextBrowse;
    readonly HashSet<GameObject> privateScene=new HashSet<GameObject>();
    void Browse(){
        Go(5);
        if(browsing!=null || Now<nextBrowse)return;
        nextBrowse=Now+3;
        browsing=SteamMatchmaking.LobbyList.FilterDistanceWorldwide().WithKeyValue("ppgo",Wire.LobbyVersion)
            .WithKeyValue("access","public").WithSlotsAvailable(1).WithMaxResults(40).RequestAsync();
        BuildPage();
    }
    void FinishBrowse(){
        if(browsing==null || !browsing.IsCompleted)return;
        var job=browsing;browsing=null;
        if(job.IsFaulted)Trace("lobby query "+job.Exception.Message);
        servers=job.Status==TaskStatus.RanToCompletion && job.Result!=null?job.Result:new Lobby[0];
        if(tab==5 && open){listPage=0;BuildPage();}
    }
    void ServerPage(){
        if(browsing!=null){Choice("searching…",null);BackRow();return;}
        foreach(var lobby in servers.Skip(listPage*5).Take(5)){
            var id=lobby.Id.Value;
            Choice(Wire.Clean(lobby.Owner.Name,16)+" · "+Wire.Clean(lobby.GetData("title"),16)+" · "+lobby.MemberCount+"/8",
                ()=>{JoinRoom(id);BuildPage();});
        }
        if(servers.Length==0)Choice("no games found",null);
        if(listPage>0)Choice("previous",()=>{listPage--;BuildPage();});
        if((listPage+1)*5<servers.Length)Choice("next",()=>{listPage++;BuildPage();});
        Choice("refresh",Browse);BackRow();
    }
    void StartRoom(bool visible){
        discoverable=visible;
        if(inPause){CreateRoom();BuildPage();}
        else{CloseNetwork();play.onClick.Invoke();pickingMap=true;}
    }
    void Transfer(Peer target){
        if(!host || !room.HasValue || !target.ready || target.spectating || target.backlog.Count!=0 || target.build!=null)return;
        if(ProposeTransfer(target))Go(0);
    }
    bool ProposeTransfer(Peer target){
        if(!host || !target.ready || target.spectating || target.backlog.Count!=0 || target.build!=null)return false;
        foreach(var other in peers)other.handoff=0;
        target.transferId=Token();target.transferObjects=Wire.IdSummary(world.Keys);target.transferWires=Wire.IdSummary(LiveWires());
        if(!Send(target,Op.Handoff,w=>{w.Write(target.transferId);w.Write(target.transferObjects);w.Write(target.transferWires);}))return false;
        target.handoff=Now+8;
        return true;
    }
    bool ConfirmTransfer(Peer p,BinaryReader r){
        if(!host || p.handoff<=Now || p.transferId!=r.ReadInt64())return false;
        p.handoff=0;
        return r.ReadBoolean() && p.ready && !p.spectating && p.build==null && p.backlog.Count==0 &&
            p.transferObjects==Wire.IdSummary(world.Keys) && p.transferWires==Wire.IdSummary(LiveWires());
    }
    void Handoff(Peer p,BinaryReader r){
        if(host){
            if(!room.HasValue || p.handoff<=Now)return;
            if(!ConfirmTransfer(p,r)){Log("Дождитесь синхронизации и повторите");return;}
            var lobby=room.Value;
            var target=lobby.Members.FirstOrDefault(x=>x.Id.Value==p.id);
            if(target.Id.Value!=p.id)return;
            lobby.Owner=target;poll=0;
        }else{
            long nonce=r.ReadInt64();uint objects=r.ReadUInt32(),wires=r.ReadUInt32();
            bool canTake=completeScene && !p.needsSnapshot && p.snapshot==null && !p.spectating && p.upload==null && incoming==null && !pendingMap && loading==null && objects==Wire.IdSummary(world.Keys) && wires==Wire.IdSummary(LiveWires());
            Send(p,Op.Handoff,w=>{w.Write(nonce);w.Write(canTake);});
        }
    }
    void DropChannels(){
        foreach(var peer in peers){
            Release(peer);
            if(SteamClient.IsValid && peer.id!=0)SteamPipe.Close(peer.id);
        }
        peers.Clear();otherPlayers.Clear();sketches.Clear();incoming=null;pendingFrames.Clear();repair.Clear();
        drag=usingKey=false;turnInput=0;selectedPeer=null;tab=0;
    }
    void PromoteReplica(){
        DropChannels();host=true;inheritedRoom=true;privateScene.Clear();
        foreach(var root in CatalogBehaviour.SpawnedGameObjects)if(root && !tracked.Contains(root))privateScene.Add(root);
        foreach(var item in world.Values){
            serial=Math.Max(serial,item.id);
            if(!item.root)continue;
            foreach(var d in item.devices)if(d.pending)d.Apply();
            DetachDevices(item);BindDevices(item);
            if(item.asset.Length>0 && item.asset[0]!='@' && !CatalogBehaviour.SpawnedGameObjects.Contains(item.root))
                CatalogBehaviour.SpawnedGameObjects.Add(item.root);
            foreach(var b in item.parts)if(b.rb){
                if(b.stamp!=0){b.rb.position=b.pos;b.rb.rotation=b.angle;}
                RestoreEnergy(b);
                var freeze=b.rb.GetComponent<FreezeBehaviour>();
                if(b.userFrozen && !freeze)b.rb.gameObject.AddComponent<FreezeBehaviour>();
                else if(freeze && b.originalType==RigidbodyType2D.Dynamic)Destroy(freeze);
                b.rb.bodyType=b.originalType;b.rb.interpolation=b.interpolation;b.trail=null;
                if(b.originalType==RigidbodyType2D.Dynamic && b.stamp!=0){
                    b.rb.velocity=b.lastVelocity;b.rb.angularVelocity=b.lastSpin;
                }
                b.resend=b.detailDue=b.woundDue=0;b.lastDetails=null;
            }
        }
        scanAt=tick=nextWires=heartbeat=0;
    }
    void ChangeOwner(Lobby lobby){
        var owner=lobby.Owner;
        if(owner.Id.Value==0 || !scene || loading!=null || startingScene)return;
        if(owner.Id.Value==SteamClient.SteamId.Value){
            if(host)return;
            if(!Guest || !completeScene){
                var successor=lobby.Members.FirstOrDefault(x=>x.Id.Value!=SteamClient.SteamId.Value && lobby.GetMemberData(x,"ppgo-ready")=="1");
                if(successor.Id.Value!=0){lobby.Owner=successor;return;}
                Stop();return;
            }
            LoadBans(lobby.GetData("blocked"));PromoteReplica();
            lobby.SetData("owner",SteamClient.SteamId.Value.ToString());
            SteamFriends.SetRichPresence("connect","+connect_lobby "+lobby.Id.Value);
            Log("Теперь вы хост");Trace("promoted objects="+world.Count);
        }else if(host || (Guest && peers[0].id!=owner.Id.Value)){
            if(host){
                completeScene=true;lobby.SetMemberData("ppgo-ready","1");SteamFriends.SetRichPresence("connect","");
                foreach(var item in world.Values){
                    if(item.root)CatalogBehaviour.SpawnedGameObjects.Remove(item.root);
                    foreach(var b in item.parts)if(b.rb){
                        b.interpolation=b.rb.interpolation;b.rb.interpolation=RigidbodyInterpolation2D.None;b.originalType=b.rb.bodyType;b.pos=b.rb.position;b.angle=b.rb.rotation;
                        b.lastVelocity=b.rb.velocity;b.lastSpin=b.rb.angularVelocity;
                        b.receivedStatus=false;b.stamp=0;b.rb.bodyType=RigidbodyType2D.Kinematic;
                    }
                }
            }
            DropChannels();host=false;Add(owner);Log("Подключение к новому хосту");
        }
    }
    bool RetryPeer(Peer p){
        if(!room.HasValue || host || (!p.ready && p.retries==0) || p.retries>=2 || room.Value.Owner.Id.Value!=p.id)return false;
        ResetTransport(p);SteamPipe.Close(p.id);
        Log("Восстановление соединения…");return true;
    }
    void ResetTransport(Peer p){
        p.retries++;p.ready=false;p.challenge=Token();p.key=0;p.seen=Now;
        p.backlog.Clear();p.upload=null;p.nextHello=0;p.congested=false;
        drag=usingKey=false;turnInput=0;
        EndSnapshot(p,false);p.waitingToken=0;p.returnPeer=null;p.outgoing=p.partialSave=null;p.batch.SetLength(0);p.nextSync=p.loadingUntil=p.resume=p.retryAt=0;
        incoming=null;pendingFrames.Clear();repair.Clear();sketches.Clear();otherPlayers.Clear();
    }
}
}
