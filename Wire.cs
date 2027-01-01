using System;
using System.IO;
using System.Text;
namespace PPGO {
internal enum Op : byte { Hello, Welcome, Bye, Heart, Cursor, Chat, Create, Remove, Frame, Action, Spawn, Time, Reset, Sync, Notice, Feedback, Ping, Pong, Detail, Cable, Wounds, Grip, Effect, Blueprint, Burst, Clock, Permissions, Pointers, Device, Extra, Mark, Audio, Clear, Flight, Stream, Holes, Packed, Inventory, Batch, ModMismatch, View, Undo, Preview, Share, ModEvent, Handoff, Pin, Cameras, RoomState, SavePart, SaveReceipt, Snapshot, Lightning, Travel, Access, Admin, Audit, Repair }
internal enum Act : byte { Grab, Drop, Use, Freeze, Delete, RotateL, RotateR, Inspect, Ignite, Extinguish, Weight, Heat, Repair, Hold, StopUse, Collision }
internal static class Wire {
    internal const int Channel=3923, MaxPacket=1150, MaxObjects=6144, MaxBodies=8192, MaxBuildBytes=8*1024*1024;
    internal const byte Version=41;
    internal static string LobbyVersion {get{return Version.ToString(System.Globalization.CultureInfo.InvariantCulture);}}
    // Adjacent fragments use different recovery groups to tolerate bursts of loss.
    internal static int Groups(int total){return total<3?0:(total+7)/8;}
    internal static byte[][] Stripe(System.Collections.Generic.IList<byte[]> parts,int group){
        int stride=Groups(parts.Count);
        if(group<0 || group>=stride)throw new InvalidDataException();
        var result=new byte[(parts.Count-group+stride-1)/stride][];
        for(int i=group;i<parts.Count;i+=stride)result[i/stride]=parts[i];
        return result;
    }
    internal static bool Restore(byte[][] slots,byte[][] parity){
        int groups=Groups(slots.Length);
        if(groups==0 || parity==null || parity.Length!=groups)return false;
        for(int group=0;group<groups;group++){
            int lost=-1;
            for(int i=group;i<slots.Length;i+=groups)if(slots[i]==null){
                if(lost>=0)return false;lost=i;
            }
            if(lost<0)continue;
            var parts=Stripe(slots,group);
            if(!Recover(parts,parity[group]))return false;
            slots[lost]=parts[lost/groups];
        }
        return true;
    }
    internal static byte[] Parity(System.Collections.Generic.IList<byte[]> fragments){
        int max=0;
        foreach(var f in fragments)if(f!=null)max=Math.Max(max,f.Length);
        if(max>MaxPacket-20 || max==0)throw new InvalidDataException();
        var result=new byte[max+2];
        foreach(var f in fragments)if(f!=null){
            result[0]^=(byte)f.Length;result[1]^=(byte)(f.Length>>8);
            for(int i=0;i<f.Length;i++)result[i+2]^=f[i];
        }
        return result;
    }
    internal static bool Recover(byte[][] slots,byte[] parity){
        int missing=-1;
        for(int i=0;i<slots.Length;i++)if(slots[i]==null){
            if(missing>=0)return false;missing=i;
        }
        if(missing<0 || parity==null || parity.Length<3 || parity.Length>MaxPacket-18)return false;
        int n=parity[0]|(parity[1]<<8);
        foreach(var f in slots)if(f!=null)n^=f.Length;
        if(n<1 || n>parity.Length-2)return false;
        var recovered=new byte[n];Buffer.BlockCopy(parity,2,recovered,0,n);
        foreach(var f in slots)if(f!=null)
            for(int i=0;i<Math.Min(n,f.Length);i++)recovered[i]^=f[i];
        slots[missing]=recovered;return true;
    }
    internal static bool SameBytes(byte[] previous,byte[] buffer,int offset,int count){
        if(previous==null || previous.Length!=count || offset<0 || offset>buffer.Length-count)return false;
        for(int i=0;i<count;i++)if(previous[i]!=buffer[offset+i])return false;
        return true;
    }
    internal static void WriteRecord(BinaryWriter writer,byte[] record){
        if(record.Length<1 || record.Length>MaxPacket-18)throw new InvalidDataException();
        writer.Write((ushort)record.Length);writer.Write(record);
    }
    internal static byte[] ReadRecord(BinaryReader r){
        int n=r.ReadUInt16();
        if(n<1 || n>MaxPacket-18 || n>r.BaseStream.Length-r.BaseStream.Position)throw new InvalidDataException();
        return r.ReadBytes(n);
    }
    // Guest edits refer to the scene visible when the guest issued them.
    internal static bool SceneCommand(Op op){
        switch(op){
            case Op.Repair:case Op.Device:case Op.Undo:case Op.Pin:case Op.ModEvent:case Op.Preview:case Op.Share:case Op.Clear:case Op.Spawn:case Op.Blueprint:case Op.Cable:
            case Op.Action:case Op.Inventory:case Op.Sync:case Op.Cursor:case Op.Clock:return true;
            default:return false;
        }
    }
    internal static bool ObsoleteAfterClear(Op op,bool host){
        if(!host)return SceneCommand(op);
        switch(op){
            case Op.Snapshot:case Op.Pin:case Op.ModEvent:case Op.Preview:case Op.Share:case Op.Create:case Op.Remove:case Op.Batch:case Op.Cable:case Op.Mark:
            case Op.Blueprint:case Op.Holes:case Op.Frame:case Op.Packed:case Op.Detail:
            case Op.Wounds:case Op.Device:case Op.Flight:case Op.Stream:case Op.Audio:
            case Op.Burst:case Op.Effect:case Op.Extra:case Op.Clear:return true;
            default:return false;
        }
    }
    internal static byte[] Pack(Op op, long session, Action<BinaryWriter> payload=null) {
        using(var stream=new MemoryStream())
        using(var w=new BinaryWriter(stream)) {
            w.Write((ushort)0x4C50); w.Write(Version); w.Write((byte)op); w.Write(session);
            if(payload!=null) payload(w);
            if(stream.Length>MaxPacket) throw new InvalidDataException();
            return stream.ToArray();
        }
    }
    internal static Op Header(BinaryReader r,out long key) {
        if(r.BaseStream.Length>MaxPacket || r.ReadUInt16()!=0x4C50 || r.ReadByte()!=Version) throw new InvalidDataException();
        var op=(Op)r.ReadByte(); key=r.ReadInt64();
        if(op>Op.Repair) throw new InvalidDataException();
        return op;
    }
    // Signed 24-bit world coordinates at 1/512 of a game unit.
    internal static void Coord(BinaryWriter w,float v){
        int n=(int)Math.Round(v*512);
        if(n<-5120000 || n>5120000)throw new InvalidDataException();
        w.Write((ushort)n);w.Write((byte)(n>>16));
    }
    internal static float Coord(BinaryReader r){
        int n=r.ReadUInt16()|(r.ReadSByte()<<16);
        if(n<-5120000 || n>5120000)throw new InvalidDataException();
        return n/512f;
    }
    internal static byte[] Compress(byte[] src,int len){
        using(var result=new MemoryStream()){
            using(var zip=new System.IO.Compression.DeflateStream(result,System.IO.Compression.CompressionMode.Compress,true))
                zip.Write(src,0,len);
            return result.ToArray();
        }
    }
    internal static byte[] Expand(BinaryReader r,int size,int limit=MaxPacket){
        if(size<=0 || size>limit)throw new InvalidDataException();
        var result=new byte[size];
        using(var zip=new System.IO.Compression.DeflateStream(r.BaseStream,System.IO.Compression.CompressionMode.Decompress,true)){
            for(int i=0;i<size;){
                int n=zip.Read(result,i,size-i);
                if(n<=0)throw new InvalidDataException();i+=n;
            }
            if(zip.ReadByte()!=-1)throw new InvalidDataException();
        }
        return result;
    }
    internal static float Number(BinaryReader r,float max=10000) {
        float v=r.ReadSingle();
        if(!(Math.Abs(v)<=max)) throw new InvalidDataException();
        return v;
    }
    internal static string Clean(string s,int max=100) {
        var b=new StringBuilder();
        foreach(char c in s??"") if(!char.IsControl(c)&&c!='<'&&c!='>'&&b.Length<max) b.Append(c);
        return b.ToString();
    }
    internal static string Str(BinaryReader r,int limit=100) {
        string s=r.ReadString();
        if(s.Length>limit) throw new InvalidDataException();
        return s;
    }
    // Joint and link records share the same 32-byte endpoint prefix.
    internal static bool Touches(byte[] data,System.Collections.Generic.HashSet<int> objects){
        return data!=null && data.Length>=32 && data[4]!=0 &&
            (objects.Contains(BitConverter.ToInt32(data,6)) || objects.Contains(BitConverter.ToInt32(data,19)));
    }
    internal static uint IdSummary(System.Collections.Generic.IEnumerable<int> ids){
        unchecked{
            uint sum=0;
            foreach(int id in ids){
                uint v=(uint)id;
                v^=v>>16;v*=0x7feb352dU;v^=v>>15;
                sum+=v;
            }
            return sum;
        }
    }
    internal static float IdleSeconds(int id,int slot){
        return 24f+((id*109+slot*71)&1023)/64f;
    }
    internal static float DelayFactor(float ping,float jitter){
        return Math.Min(1.65f,1f+Math.Max(0,ping-85)*.002f+Math.Max(0,jitter-12)*.004f);
    }
    internal sealed class Playback {
        internal float stamp,position,period,delay;
        float offset,arrival,rendered,variation;
        bool started;
        internal void Reset(){started=false;}
        internal void Accept(float sent,float now,float interval,float jitter,bool dragging=false,float ping=0){
            if(!started || now-arrival>.6f || sent<=stamp)variation=0;
            else{
                float sample=Math.Min(.14f,Math.Abs((now-arrival)-(sent-stamp)));
                variation+=(sample>variation?.3f:.04f)*(sample-variation);
            }
            jitter=Math.Max(jitter,variation*1200);
            float target=dragging?Math.Min(.11f,interval*.2f+Math.Min(.055f,jitter*.0004f)):
                Math.Min(.21f,interval*1.08f+Math.Min(.065f,jitter*.0007f)+Math.Min(.028f,Math.Max(0,ping-45)*.00022f));
            if(!started || now-arrival>.6f || sent-stamp>.6f || sent<stamp){
                offset=sent-now;delay=target;position=sent-delay;rendered=now;started=true;
            }else{
                // Adjust phase gradually. Bursts must never wind the presentation clock back.
                offset+=.075f*Math.Max(-.08f,Math.Min(.08f,sent-now-offset));
                delay+=.12f*(target-delay);
            }
            stamp=sent;arrival=now;period=interval;
        }
        internal float Advance(float now){
            if(!started)return 0;
            float dt=Math.Max(0,now-rendered);
            float error=now+offset-delay-(position+dt);
            position+=dt+Math.Max(-dt*.12f,Math.Min(dt*.12f,error*dt*5));
            rendered=now;return position;
        }
    }
    internal static bool Newer(uint current,uint incoming) {
        return unchecked((int)(incoming-current))>0;
    }
}
}
