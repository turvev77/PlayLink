using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    const int MaxCables=8192,MaxLinks=2048;
    struct BodyAddress {public int id,slot;}
    readonly Dictionary<Rigidbody2D,BodyAddress> addresses=new Dictionary<Rigidbody2D,BodyAddress>();
    void RememberBodies(Item item){
        for(int i=0;i<item.parts.Length;i++){
            var rb=item.parts[i].rb;
            if(rb)addresses[rb]=new BodyAddress{id=item.id,slot=i};
        }
    }
    void ForgetBodies(Item item){
        foreach(var part in item.parts){
            BodyAddress addr;
            if(!ReferenceEquals(part.rb,null) && addresses.TryGetValue(part.rb,out addr) && addr.id==item.id)
                addresses.Remove(part.rb);
        }
    }
    IEnumerable<int> LiveWires(){
        foreach(var pair in cables)if(pair.Value && pair.Value.untypedJoint)yield return pair.Key;
        foreach(var pair in links)if(pair.Value && pair.Value.Other)yield return pair.Key;
    }
    void Heartbeat(){
        var ids=LiveWires().ToArray();
        uint check=Wire.IdSummary(ids),objects=Wire.IdSummary(world.Keys);
        foreach(var p in peers)if(p.ready)Send(p,Op.Heart,w=>{
            w.Write(world.Count);w.Write(ids.Length);w.Write(check);w.Write(objects);
            w.Write(p.sceneRevision);w.Write(p.clearFrame);w.Write(p.clearFlight);
        });
    }
    void CheckWires(Peer p,int expected,uint summary){
        var ids=LiveWires().ToArray();
        if(ids.Length==expected && Wire.IdSummary(ids)==summary){p.wireChecks=0;return;}
        if(++p.wireChecks<2 || Now<p.nextInventory)return;
        p.nextInventory=Now+4;p.wireChecks=0;
        Trace("wire inventory "+ids.Length+"/"+expected);
        SendInventory(p,ids,false);
    }
    void CheckObjects(Peer p,int expected,uint summary,int wireCount,uint wireSummary){
        if(incoming!=null)return;
        if(expected==world.Count && summary==Wire.IdSummary(world.Keys) && world.Values.All(x=>x.root)){
            p.missingChecks=p.repairAttempts=0;
            CheckWires(p,wireCount,wireSummary);return;
        }
        if(++p.missingChecks<2 || Now<p.nextObjects)return;
        p.missingChecks=p.wireChecks=0;p.nextObjects=Now+4;
        if(++p.repairAttempts>3){
            p.repairAttempts=0;p.nextObjects=Now+15;
            Send(p,Op.Sync);return;
        }
        SendInventory(p,world.Values.Where(x=>x.root).Select(x=>x.id).ToArray(),true);
    }
    void SendInventory(Peer p,int[] ids,bool objects){
        for(int offset=0;offset==0 || offset<ids.Length;offset+=256){
            int end=Math.Min(offset+256,ids.Length);
            if(!Send(p,Op.Inventory,w=>{
                w.Write((ushort)(offset|(objects?0x8000:0)));w.Write(end==ids.Length);
                for(int i=offset;i<end;i++)w.Write(ids[i]);
            }))break;
        }
    }
    void RepairObjects(Peer p,HashSet<int> have){
        var missing=world.Values.Where(x=>x.root && !have.Contains(x.id)).ToArray();
        var stale=have.Where(id=>!world.ContainsKey(id)).ToArray();
        if(missing.Length+stale.Length>256){
            if(Now>=p.nextSync)Sync(p);
            return;
        }
        foreach(int id in stale)Send(p,Op.Remove,w=>w.Write(id));
        if(missing.Length==0)return;
        foreach(var item in missing){
            Describe(p,item);
            foreach(var d in item.devices)d.sent=false;
            for(int i=0;i<item.parts.Length;i++){
                var b=item.parts[i];b.statusDue=b.resend=b.detailDue=b.woundDue=0;
                if(b.marks!=null)Send(p,Op.Mark,w=>WriteMarks(w,item.id,i,b.marks));
            }
            if(item.fx!=null)item.fx.poll=item.fx.extraDue=item.fx.repeat=0;
        }
        // Both wire types use key, present, kind, body A, slot, anchor, body B.
        var restored=new HashSet<int>(missing.Select(x=>x.id));
        foreach(var pair in p.sentWires){
            byte[] data=pair.Value;
            if(Wire.Touches(data,restored))Send(p,Op.Cable,w=>w.Write(data));
        }
        Trace("object repair restored="+missing.Length+" removed="+stale.Length);
    }
    void ReadInventory(Peer p,BinaryReader r){
        int offset=r.ReadUInt16();bool last=r.ReadBoolean();
        bool objects=(offset&0x8000)!=0;offset&=0x7fff;
        long bytes=r.BaseStream.Length-r.BaseStream.Position;
        if(bytes>1024 || bytes%4!=0 || (!last && bytes!=1024) || offset+bytes/4>(objects?Wire.MaxObjects:MaxCables+MaxLinks))return;
        if(offset==0){
            p.inventory=null;
            if(objects){
                if(Now<p.nextRepair || p.backlog.Count!=0)return;
                p.nextRepair=Now+3;
            }else{
                if(Now<p.nextInventory || p.backlog.Count!=0)return;
                p.nextInventory=Now+3;
            }
            p.objectList=objects;p.inventory=new HashSet<int>();
        }
        var have=p.inventory;
        if(have==null || p.objectList!=objects || have.Count!=offset){p.inventory=null;return;}
        while(r.BaseStream.Position<r.BaseStream.Length)if(!have.Add(r.ReadInt32())){p.inventory=null;return;}
        if(!last)return;
        p.inventory=null;
        if(objects){Bulk(()=>RepairObjects(p,have));return;}
        Bulk(()=>RepairWires(p,have));
    }
    void RepairWires(Peer p,HashSet<int> have){
        // Only replay descriptions already published by the host. Never modify the host scene.
        int restored=0,removed=0;
        foreach(var pair in p.sentWires){
            if(have.Remove(pair.Key))continue;
            if(restored<512 && Send(p,Op.Cable,w=>w.Write(pair.Value)))restored++;
        }
        foreach(var id in have.Take(512)){
            if(cables.ContainsKey(id)||links.ContainsKey(id))continue;
            if(Send(p,Op.Cable,w=>{w.Write(id);w.Write(false);}))removed++;
        }
        Trace("wire repair restored="+restored+" removed="+removed);
    }
}
}
