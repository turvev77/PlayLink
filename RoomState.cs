using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace PPGO {
public sealed partial class Link {
    struct Rights {
        public byte mask;
        public int limit;
        public Rights(Peer p){
            bool s=p.spectating;
            mask=(byte)(((s?p.savedEdit:p.edit)?1:0)|((s?p.savedSpawn:p.spawn)?2:0)|
                ((s?p.savedDelete:p.delete)?4:0)|((s?p.savedClear:p.clear)?8:0)|(s?16:0)|(p.admin?32:0));
            limit=p.limit;
        }
        public void Apply(Peer p){
            p.admin=(mask&32)!=0;p.spectating=(mask&16)!=0;p.limit=limit;
            p.savedEdit=(mask&1)!=0;p.savedSpawn=(mask&2)!=0;
            p.savedDelete=(mask&4)!=0;p.savedClear=(mask&8)!=0;
            p.edit=!p.spectating && p.savedEdit;p.spawn=!p.spectating && p.savedSpawn;
            p.delete=!p.spectating && p.savedDelete;p.clear=!p.spectating && p.savedClear;
        }
    }
    const int RememberedPlayers=80;
    readonly Dictionary<ulong,Rights> rights=new Dictionary<ulong,Rights>();
    void RestoreRights(Peer p){
        Rights saved;
        if(rights.TryGetValue(p.id,out saved))saved.Apply(p);
    }
    void PublishRights(Peer player){
        if(!host || player.id==0)return;
        if(!rights.ContainsKey(player.id) && rights.Count>=RememberedPlayers){
            var expired=rights.Keys.First(id=>!peers.Any(p=>p.id==id));
            rights.Remove(expired);
        }
        rights[player.id]=new Rights(player);
        All(Op.RoomState,WriteRights);
    }
    void WriteRights(BinaryWriter w){
        w.Write(saveLimit);w.Write((byte)rights.Count);
        foreach(var entry in rights){
            w.Write(entry.Key);w.Write(entry.Value.mask);w.Write((ushort)entry.Value.limit);
        }
    }
    void ReadRights(BinaryReader r){
        int size=r.ReadInt32(),n=r.ReadByte();
        if(n>RememberedPlayers || size<262144 || size>Wire.MaxBuildBytes || (size&(size-1))!=0 ||
            r.BaseStream.Length-r.BaseStream.Position!=n*11)return;
        var updated=new Dictionary<ulong,Rights>();
        for(int i=0;i<n;i++){
            ulong id=r.ReadUInt64();var v=new Rights{mask=r.ReadByte(),limit=r.ReadUInt16()};
            if(id==0 || updated.ContainsKey(id) || v.mask>63 || v.limit<1 || v.limit>Wire.MaxObjects)return;
            updated.Add(id,v);
        }
        rights.Clear();foreach(var entry in updated)rights.Add(entry.Key,entry.Value);
        saveLimit=size;
    }
    bool AwaitCleanScene(Map target){
        if(!target || !CatalogBehaviour.SpawnedGameObjects.Any(x=>x && !tracked.Contains(x)))return false;
        pendingMap=target;status="На карте есть объекты. При переходе они исчезнут.";
        return true;
    }
}
}
