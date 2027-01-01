// Compile this file together with src/Wire.cs using the .NET Framework C# compiler.
using System;
using System.IO;
using PPGO;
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
        var clock=new Wire.Playback();
        float last=0;
        for(int j=0;j<600;j++){
            float now=j/144f;
            if(j%6==0)clock.Accept(10+now,now,.04f,j%12==0?70:5);
            float current=clock.Advance(now);
            Check(current>=last && (j==0 || current-last<.008f));last=current;
        }
        clock.Reset();clock.Accept(2,20,.04f,0);Check(clock.Advance(20)<2);var shortDelay=new Wire.Playback();shortDelay.Accept(2,20,.04f,0,true);Check(shortDelay.delay<clock.delay);
        var far=new Wire.Playback();far.Accept(2,20,.04f,0,false,210);Check(far.delay>clock.delay);
        float prev=far.Advance(20);
        for(int i=1;i<=200;i++){
            float now=20+i*.04f+(i%3==0?.027f:0);
            far.Accept(2+i*.04f,now,.04f,40,false,180);
            float at=far.Advance(now);Check(at>=prev && far.delay<=.21f);prev=at;
        }
        foreach(var edit in new[]{Op.Spawn,Op.Clear,Op.Blueprint,Op.Action,Op.Sync,Op.Inventory,Op.Cable,Op.Clock,Op.Cursor}){
            Check(Wire.SceneCommand(edit));
            Check(Wire.ObsoleteAfterClear(edit,false));
        }
        foreach(var keep in new[]{Op.Hello,Op.Welcome,Op.Permissions,Op.Chat,Op.Bye,Op.Ping}){
            Check(!Wire.SceneCommand(keep));
            Check(!Wire.ObsoleteAfterClear(keep,true) && !Wire.ObsoleteAfterClear(keep,false));
        }
        foreach(var stale in new[]{Op.Create,Op.Remove,Op.Batch,Op.Cable,Op.Frame,Op.Blueprint,Op.Clear,Op.Flight})
            Check(Wire.ObsoleteAfterClear(stale,true));
        Check(Wire.Newer(uint.MaxValue,0));
        Check(Wire.DelayFactor(20,0)==1 && Wire.DelayFactor(160,20)>1);
        Check(Wire.DelayFactor(1000,500)<=1.65f);


        for(int i=1;i<=128;i++)Check(Wire.IdleSeconds(i,0)>=24 && Wire.IdleSeconds(i,0)<40);
        foreach(int points in new[]{1,52,53,104,105,127,128}){
            int delivered=0;
            for(int start=0;start<points;start+=52){
                int n=Math.Min(52,points-start);
                var part=Wire.Pack(Op.Wounds,7,w=>{w.Write(11u);w.Write(4);w.Write((byte)2);w.Write((byte)points);w.Write((byte)start);w.Write(new byte[n*20]);});
                Check(part.Length<=Wire.MaxPacket);delivered+=n;
            }
            Check(delivered==points);
        }
        var bytes=Wire.Pack(Op.Chat,123,w=>w.Write("Привет!"));
        long key;
        foreach(var op in new[]{Op.Audio,Op.Clear,Op.Flight,Op.Stream,Op.Holes,Op.Packed,Op.Inventory,Op.Batch,Op.ModMismatch,Op.View,Op.Undo,Op.Preview,Op.Share,Op.ModEvent,Op.Handoff,Op.Pin,Op.Cameras,Op.RoomState,Op.SavePart,Op.SaveReceipt,Op.Snapshot}){
            var packet=Wire.Pack(op,42);
            Check(Wire.Header(Reader(packet),out key)==op && key==42);
            packet[2]=34;
            Reject(()=>Wire.Header(Reader(packet),out key));
        }
        foreach(float value in new[]{-9999.99f,-123.015f,-1f,0f,.033f,123.4f,9999f}){
            var coord=Wire.Pack(Op.Frame,1,w=>Wire.Coord(w,value));
            var rd=Reader(coord);Wire.Header(rd,out key);
            Check(coord.Length==15 && Math.Abs(Wire.Coord(rd)-value)<=.0011);
        }
        Reject(()=>Wire.Coord(Reader(new byte[]{255,255,127})));
        var big=new byte[Wire.MaxBuildBytes];
        big[big.Length-1]=1;
        var packedBuild=Wire.Compress(big,big.Length);
        Check(Wire.Expand(Reader(packedBuild),big.Length,Wire.MaxBuildBytes).SequenceEqual(big));
        Reject(()=>Wire.Expand(Reader(packedBuild),big.Length+1,Wire.MaxBuildBytes));
        Reject(()=>Wire.Expand(Reader(packedBuild),big.Length));
        var source=Enumerable.Range(0,1100).Select(x=>(byte)(x%19)).ToArray();
        var zip=Wire.Compress(source,source.Length);
        Check(Wire.Expand(Reader(zip),1100).SequenceEqual(source));
        Reject(()=>Wire.Expand(Reader(zip),1151));
        Reject(()=>Wire.Expand(Reader(zip),1099));
        Reject(()=>Wire.Expand(Reader(zip),1101));
        Check(Wire.IdSummary(new[]{10,20,30})==Wire.IdSummary(new[]{30,10,20}));
        Check(Wire.IdSummary(new[]{10,20,30})!=Wire.IdSummary(new[]{10,20,31}));
        var damaged=new System.Collections.Generic.HashSet<int>{42};
        foreach(int kind in new[]{6,22}){
            using(var edges=new MemoryStream())using(var w=new BinaryWriter(edges)){
                w.Write(1234);w.Write(true);w.Write((byte)kind);
                w.Write(17);w.Write((byte)1);w.Write(0f);w.Write(0f);
                w.Write(42);w.Write((byte)0);w.Write(0f);w.Write(0f);
                var edge=edges.ToArray();
                Check(Wire.Touches(edge,damaged));
                Check(Wire.Touches(edge,new System.Collections.Generic.HashSet<int>{17}));
                Check(!Wire.Touches(edge,new System.Collections.Generic.HashSet<int>{1234}));
                Check(!Wire.Touches(edge.Take(22).ToArray(),damaged));
                edge[4]=0;Check(!Wire.Touches(edge,damaged));
            }
        }
        var sceneIds=Enumerable.Range(1,600).ToArray();
        Check(Wire.IdSummary(sceneIds)!=Wire.IdSummary(sceneIds.Skip(1).Concat(new[]{90001})));
        for(int count=3;count<=216;count++){
            var items=Enumerable.Range(0,count).Select(j=>Enumerable.Repeat((byte)(j+1),17+j).ToArray()).ToArray();
            int stripes=Wire.Groups(count);
            var fec=Enumerable.Range(0,stripes).Select(j=>Wire.Parity(Wire.Stripe(items,j))).ToArray();
            var loss=items.ToArray();
            for(int j=0;j<stripes;j++)loss[j+1]=null;
            Check(Wire.Restore(loss,fec) && items.Zip(loss,(a,b)=>a.SequenceEqual(b)).All(x=>x));
            loss[0]=loss[stripes]=null;
            Check(!Wire.Restore(loss,fec));
        }
        var batch=Wire.Pack(Op.Holes,1,w=>w.Write(new byte[45*25]));
        Check(batch.Length==1137);
        Reject(()=>Wire.Pack(Op.Holes,1,w=>w.Write(new byte[46*25])));
        var unknown=Wire.Pack(Op.Heart,42);unknown[3]=255;
        Reject(()=>Wire.Header(Reader(unknown),out key));
        var hold=Wire.Pack(Op.Action,42,w=>{w.Write((byte)Act.Hold);w.Write(5f);w.Write(-8f);});
        var command=Reader(hold);
        Check(Wire.Header(command,out key)==Op.Action && command.ReadByte()==(byte)Act.Hold && Wire.Number(command)==5 && Wire.Number(command)==-8);
        var mark=Wire.Pack(Op.Mark,555,w=>{w.Write(900);w.Write((byte)127);w.Write(new byte[40*21]);});
        Check(mark.Length==857 && mark.Length<=Wire.MaxPacket);
        var mr=Reader(mark);
        Check(Wire.Header(mr,out key)==Op.Mark && key==555);
        Check(mr.ReadInt32()==900 && mr.ReadByte()==127 && mr.ReadBytes(840).Length==840);
        mark[2]=11;
        Reject(()=>Wire.Header(Reader(mark),out key));
        var chunk=Wire.Pack(Op.Blueprint,7,w=>{w.Write(0);w.Write(2097152);w.Write(new byte[1040]);});
        Check(chunk.Length==1060 && chunk.Length<=Wire.MaxPacket);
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
        Check(Wire.LobbyVersion==Wire.Version.ToString());
        Check(!Wire.Newer(1,uint.MaxValue));
        Check(Wire.Newer(0,1));
        var exact=Wire.Pack(Op.Effect,42,w=>{w.Write(123u);Wire.WriteRecord(w,new byte[Wire.MaxPacket-18]);});
        Check(exact.Length==Wire.MaxPacket);
        var rr=Reader(exact);Check(Wire.Header(rr,out key)==Op.Effect && key==42);
        Check(rr.ReadUInt32()==123u && Wire.ReadRecord(rr).Length==Wire.MaxPacket-18);
        Reject(()=>Wire.ReadRecord(Reader(new byte[]{0,0})));
        Reject(()=>Wire.ReadRecord(Reader(new byte[]{2,0,1})));
        Reject(()=>Wire.Pack(Op.Effect,42,w=>Wire.WriteRecord(w,new byte[Wire.MaxPacket-17])));
        var group=Wire.Pack(Op.Effect,4,w=>{Wire.WriteRecord(w,new byte[]{4,5});Wire.WriteRecord(w,new byte[]{8,9,10});});
        var g=Reader(group);Wire.Header(g,out key);
        Check(Wire.ReadRecord(g).SequenceEqual(new byte[]{4,5}));
        Check(Wire.ReadRecord(g).SequenceEqual(new byte[]{8,9,10}));
        Check(g.BaseStream.Position==g.BaseStream.Length);
        Reject(()=>Wire.Header(Reader(Wire.Pack((Op)255,1)),out key));
        Reject(()=>Wire.Str(Reader(new byte[]{3,65,66,67}),2));
        var content=new byte[]{3,4,5};
        Check(Wire.SameBytes(content,new byte[]{2,3,4,5,6},1,3));
        Check(!Wire.SameBytes(content,new byte[]{3,4,7},0,3));
        Check(!Wire.SameBytes(content,new byte[]{3,4},0,3));
        Check(!Wire.SameBytes(null,new byte[]{3,4},0,2));
        Check(!Wire.SameBytes(content,new byte[]{3,4,5},-1,3));
        var rng=new Random(731);
        foreach(int size in new[]{3,4,9,24,48,64}){
            var fragments=Enumerable.Range(0,size).Select(i=>{var data=new byte[rng.Next(1,1032)];rng.NextBytes(data);return data;}).ToArray();
            var parity=Wire.Parity(fragments);
            Check(parity.Length+18<=Wire.MaxPacket);
            for(int i=0;i<size;i++){
                var test=fragments.ToArray();test[i]=null;
                Check(Wire.Recover(test,parity) && test[i].SequenceEqual(fragments[i]));
            }
            var missing=fragments.ToArray();missing[0]=missing[1]=null;
            Check(!Wire.Recover(missing,parity));
            Check(!Wire.Recover(fragments,parity));
            missing[1]=fragments[1];Check(!Wire.Recover(missing,new byte[]{1,2}));
        }
        Reject(()=>Wire.Parity(new byte[][]{new byte[1200]}));
        for(int i=0;i<324;i++){
            int index=i;
            var frame=Wire.Pack(Op.Frame,1,w=>{w.Write(1u);w.Write((ushort)index);w.Write((ushort)288);w.Write(123.25f);w.Write(.04f);w.Write(.5f);w.Write(new byte[1096]);});
            using(var reader=new BinaryReader(new MemoryStream(frame))){
                long token;Check(Wire.Header(reader,out token)==Op.Frame && reader.ReadUInt32()==1 && reader.ReadUInt16()==i && reader.ReadUInt16()==288 && reader.ReadSingle()==123.25f && reader.ReadSingle()==.04f && reader.ReadSingle()==.5f);
            }
        }
        Console.WriteLine("Passed: "+checks);
    }
}
