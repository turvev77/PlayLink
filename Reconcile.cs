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
        uint check=Wire.IdSummary(ids);
        All(Op.Heart,w=>{w.Write(world.Count);w.Write(ids.Length);w.Write(check);});
    }
    void CheckWires(Peer p,int expected,uint summary){
        var ids=LiveWires().ToArray();
        if(ids.Length==expected && Wire.IdSummary(ids)==summary){p.wireChecks=0;return;}
        if(++p.wireChecks<2 || Now<p.nextInventory)return;
        p.nextInventory=Now+4;p.wireChecks=0;
        Trace("wire inventory "+ids.Length+"/"+expected);
        for(int offset=0;offset==0 || offset<ids.Length;offset+=256){
            int end=Math.Min(offset+256,ids.Length);
            if(!Send(p,Op.Inventory,w=>{
                w.Write((ushort)offset);w.Write(end==ids.Length);
                for(int i=offset;i<end;i++)w.Write(ids[i]);
            }))break;
        }
    }
    void ReadInventory(Peer p,BinaryReader r){
        int offset=r.ReadUInt16();bool last=r.ReadBoolean();
        long bytes=r.BaseStream.Length-r.BaseStream.Position;
        if(bytes>1024 || bytes%4!=0 || (!last && bytes!=1024) || offset+bytes/4>MaxCables+MaxLinks)return;
        if(offset==0){
            if(Now<p.nextInventory)return;
            p.nextInventory=Now+3;p.inventory=new HashSet<int>();
        }
        var have=p.inventory;
        if(have==null || have.Count!=offset)return;
        while(r.BaseStream.Position<r.BaseStream.Length)if(!have.Add(r.ReadInt32())){p.inventory=null;return;}
        if(!last)return;
        p.inventory=null;
        // Only replay descriptions already published by the host. Never modify the host scene.
        int restored=0,removed=0;
        foreach(var pair in p.sentWires){
            if(have.Remove(pair.Key))continue;
            if(restored<64 && Send(p,Op.Cable,w=>w.Write(pair.Value)))restored++;
        }
        foreach(var id in have.Take(64)){
            if(cables.ContainsKey(id)||links.ContainsKey(id))continue;
            if(Send(p,Op.Cable,w=>{w.Write(id);w.Write(false);}))removed++;
        }
        Trace("wire repair restored="+restored+" removed="+removed);
    }
}
}
