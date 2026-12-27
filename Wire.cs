using System;
using System.IO;
using System.Text;
namespace PlayLink {
internal enum Op : byte { Hello, Welcome, Bye, Heart, Cursor, Chat, Create, Remove, Frame, Action, Spawn, Time, Reset, Sync, Notice, Feedback, Ping, Pong, Detail, Cable, Wounds, Grip, Effect, Blueprint, Burst, Clock, Context }
internal enum Act : byte { Grab, Drop, Use, Freeze, Delete, RotateL, RotateR, Inspect, Ignite, Extinguish, Weight, Heat, Repair }
internal static class Wire {
    internal const int Channel=3923, MaxPacket=1150, MaxObjects=1024, MaxBodies=1536;
    internal const byte Version=5;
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
        if(op>Op.Context) throw new InvalidDataException();
        return op;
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
    internal static bool Newer(uint current,uint incoming) {
        return unchecked((int)(incoming-current))>0;
    }
}
}














