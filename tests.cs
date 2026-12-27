// Compile this file together with src/Wire.cs using the .NET Framework C# compiler.
using System;
using System.IO;
using PlayLink;
using System.Linq;
class ProtocolTests {
    static int checks;
    static void Check(bool success){if(!success)throw new Exception("Test "+(checks+1));checks++;}
    static void Reject(Action a){
        try{a();}catch(InvalidDataException){checks++;return;}catch(EndOfStreamException){checks++;return;}
        throw new Exception("Bad input accepted");
    }
    static BinaryReader Reader(byte[] b){return new BinaryReader(new MemoryStream(b));}
    static void Main(){
        var bytes=Wire.Pack(Op.Chat,123,w=>w.Write("Привет!"));
        long key;
        var r=Reader(bytes);
        Check(Wire.Header(r,out key)==Op.Chat && key==123);
        Check(Wire.Str(r)=="Привет!");
        Check(Wire.Newer(uint.MaxValue,1));
        Check(!Wire.Newer(123,122));
        Check(!Wire.Newer(123,123));
        Check(Wire.Clean("a<>\nb")=="ab");
        Reject(()=>Wire.Pack(Op.Frame,0,w=>w.Write(new byte[1200])));
        Reject(()=>Wire.Number(Reader(BitConverter.GetBytes(float.NaN))));
        Reject(()=>Wire.Number(Reader(BitConverter.GetBytes(float.NegativeInfinity))));
        Reject(()=>Wire.Number(Reader(BitConverter.GetBytes(20000f))));
        for(int i=0;i<12;i++)Reject(()=>{long k;Wire.Header(Reader(new ArraySegment<byte>(bytes,0,i).ToArray()),out k);});
        bytes[2]++;Reject(()=>{long k;Wire.Header(Reader(bytes),out k);});
        Console.WriteLine("Passed: "+checks);
    }
}
