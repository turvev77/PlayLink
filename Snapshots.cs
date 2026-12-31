using System;
using System.IO;
using System.Linq;
namespace PPGO {
public sealed partial class Link {
    const int SnapshotLimit=16*1024*1024,BlockSize=1120;
    bool completeScene;
    static bool SceneRecord(Op op){
        switch(op){
            case Op.Reset:case Op.Batch:case Op.Frame:case Op.Cable:case Op.Create:
            case Op.Mark:case Op.Holes:case Op.Wounds:case Op.Detail:case Op.Packed:
            case Op.Burst:case Op.Effect:case Op.Extra:case Op.Device:return true;
            default:return false;
        }
    }
    void Sync(Peer p){
        if(p.collect!=null)return;
        Bulk(()=>{
            if(!FlushBatch(p))return;
            using(var buffer=new MemoryStream()){
                p.collect=buffer;
                try{SyncRecords(p);FlushBatch(p);}
                finally{p.collect=null;}
                if(buffer.Length>SnapshotLimit){
                    Send(p,Op.Feedback,w=>w.Write("Снимок сцены больше 16 МиБ"));
                    Trace("snapshot limit exceeded");return;
                }
                int size=(int)buffer.Length;long token=++p.sendSnapshot;var data=buffer.GetBuffer();
                for(int start=0;start<size;start+=BlockSize){
                    int len=Math.Min(BlockSize,size-start);
                    if(!Send(p,Op.Snapshot,w=>{w.Write(token);w.Write(size);w.Write(start);w.Write(data,start,len);}))break;
                }
            }
        });
    }
    void ReadSnapshot(Peer p,BinaryReader r){
        long token=r.ReadInt64();int size=r.ReadInt32(),start=r.ReadInt32();
        if(size<7 || size>SnapshotLimit || start<0 || start>=size || start%BlockSize!=0)return;
        int n=Math.Min(BlockSize,size-start);
        if(r.BaseStream.Length-r.BaseStream.Position!=n)return;
        if(start==0){
            if(token<=p.snapshotToken)return;
            p.snapshotToken=token;p.snapshot=new byte[size];p.progress=0;
        }
        if(p.snapshot==null || token!=p.snapshotToken || size!=p.snapshot.Length || start!=p.progress)return;
        if(r.Read(p.snapshot,start,n)!=n)return;
        p.progress+=n;p.loadingUntil=Now+15;
        if(p.progress!=size)return;
        var data=p.snapshot;p.snapshot=null;
        using(var reader=new BinaryReader(new MemoryStream(data))){
            var stream=reader.BaseStream;
            // Validate the entire record envelope before replacing the live world.
            while(stream.Position<size){
                bool first=stream.Position==0;
                if(size-stream.Position<3)return;
                var op=(Op)reader.ReadByte();int length=reader.ReadUInt16();
                if(!SceneRecord(op) || first!=(op==Op.Reset) || length>Wire.MaxPacket-12 ||
                    length>size-stream.Position || (first && length!=4))return;
                stream.Position+=length;
            }
            stream.Position=0;
            while(stream.Position<size){
                var op=(Op)reader.ReadByte();int length=reader.ReadUInt16();
                using(var part=new BinaryReader(new MemoryStream(reader.ReadBytes(length))))Replica(op,part);
            }
        }
        p.loadingUntil=0;completeScene=true;
        if(room.HasValue)room.Value.SetMemberData("ppgo-ready","1");
    }
    void RequestSnapshot(Peer p){
        if(p.snapshot!=null && Now>=p.loadingUntil){
            p.snapshot=null;p.loadingUntil=0;p.nextSync=Now+4;Send(p,Op.Sync);
        }
    }
}
}
