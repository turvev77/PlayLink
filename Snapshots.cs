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
                    Send(p,Op.Feedback,w=>w.Write("Scene snapshot exceeds 16 MiB"));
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
        if(token>p.snapshotToken){
            p.snapshotToken=token;p.snapshot=new byte[size];p.progress=0;
            p.blocks=new bool[(size+BlockSize-1)/BlockSize];
        }
        int index=start/BlockSize;
        if(p.snapshot==null || token!=p.snapshotToken || size!=p.snapshot.Length || p.blocks[index])return;
        if(r.Read(p.snapshot,start,n)!=n)return;
        p.blocks[index]=true;p.progress+=n;p.loadingUntil=Now+15;
        if(p.progress!=size)return;
        var data=p.snapshot;EndSnapshot(p,true);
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
                using(var part=new BinaryReader(new MemoryStream(data,(int)stream.Position,length,false)))Replica(op,part);
                stream.Position+=length;
            }
        }
        p.needsSnapshot=false;completeScene=true;completedUntil=Now+.65f;
        if(room.HasValue)room.Value.SetMemberData("ppgo-ready","1");
    }
    static void EndSnapshot(Peer p,bool retry){
        p.snapshot=null;p.blocks=null;p.progress=0;p.loadingUntil=0;p.needsSnapshot=retry;
    }
    void RequestSnapshot(Peer p){
        if(!p.ready)return;
        if(p.snapshot!=null){
            if(Now<p.loadingUntil)return;
            EndSnapshot(p,true);
        }
        // Keep retrying even if the host was busy and object IDs still match.
        if(!p.needsSnapshot || Now<p.nextSync)return;
        p.nextSync=Now+4;Send(p,Op.Sync);
    }
}
}
