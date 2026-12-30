using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;
namespace PPGO {
public sealed partial class Link {
    sealed class Beam {
        public LineRenderer line;
        public LightningGunBehaviour lightning;
        public byte[] previous;
        public Vector3[] points;
        public float due,width;
        public Color start,end;
        public uint stamp;
        public bool visible;
    }
    readonly Dictionary<int,Beam[]> beams=new Dictionary<int,Beam[]>();
    uint streamSeq;
    float nextStream;
    void BindStreams(Item item){
        var slots=item.root.GetComponentsInChildren<LineRenderer>(true).Take(16).Select(l=>new Beam{line=l}).ToList();
        var storm=item.root.GetComponentInChildren<LightningGunBehaviour>(true);
        if(storm)slots.Add(new Beam{lightning=storm});
        if(slots.Count!=0)beams[item.id]=slots.ToArray();
    }
    static void WriteColor(BinaryWriter w,Color c){
        w.Write(Safe(c.r,128));w.Write(Safe(c.g,128));w.Write(Safe(c.b,128));w.Write(Safe(c.a,128));
    }
    static Color ReadColor(BinaryReader r){
        return new Color(Wire.Number(r,128),Wire.Number(r,128),Wire.Number(r,128),Wire.Number(r,128));
    }
    void PublishStreams(){
        FlushPools();FlushHoles();
        if(Now<nextStream || beams.Count==0)return;
        nextStream=Now+.033f;
        using(var ms=new MemoryStream(1080))using(var w=new BinaryWriter(ms)){
            foreach(var pair in beams)for(int i=0;i<pair.Value.Length;i++){
                var b=pair.Value[i];var line=b.line;var storm=b.lightning;
                if(!line && !storm)continue;
                bool on=storm?storm.ParticleSystem && storm.ParticleSystem.isPlaying && storm.TargetPosition:
                    line.enabled && line.gameObject.activeInHierarchy && line.positionCount>=2;
                if(!on && !b.visible && b.previous!=null && Now<b.due)continue;
                ms.SetLength(0);w.Write(pair.Key);w.Write((byte)i);w.Write(on);
                if(on && storm)WritePos(w,storm.TargetPosition.position);
                else if(on){
                    int n=Math.Min(86,line.positionCount);w.Write((byte)n);
                    w.Write(Safe(line.widthMultiplier,1000));WriteColor(w,line.startColor);WriteColor(w,line.endColor);
                    for(int j=0;j<n;j++){
                        var pt=line.GetPosition(j*(line.positionCount-1)/(n-1));
                        w.Write(Safe(pt.x,100000));w.Write(Safe(pt.y,100000));w.Write(Safe(pt.z,100000));
                    }
                }
                int len=(int)ms.Length;
                if(Now<b.due && Wire.SameBytes(b.previous,ms.GetBuffer(),0,len))continue;
                bool reliable=b.previous==null || b.visible!=on;
                b.visible=on;b.due=Now+(on?.4f:4.7f);
                var packet=b.previous=ms.ToArray();uint seq=++streamSeq;
                All(Op.Stream,x=>{x.Write(seq);x.Write(packet);},!reliable);
            }
        }
    }
    void ReadStream(BinaryReader r){
        uint seq=r.ReadUInt32();int id=r.ReadInt32(),slot=r.ReadByte();Beam[] set;
        if(!beams.TryGetValue(id,out set) || slot>=set.Length)return;
        var b=set[slot];if(!Wire.Newer(b.stamp,seq))return;
        bool on=r.ReadBoolean();
        if(on && b.lightning)b.points=new Vector3[]{ReadPos(r)};
        else if(on){
            int n=r.ReadByte();if(n<2 || n>86)return;
            b.width=Wire.Number(r,1000);b.start=ReadColor(r);b.end=ReadColor(r);
            if(b.points==null || b.points.Length!=n)b.points=new Vector3[n];
            for(int i=0;i<n;i++)b.points[i]=new Vector3(Wire.Number(r,100000),Wire.Number(r,100000),Wire.Number(r,100000));
        }
        b.stamp=seq;b.visible=on;
        if(b.lightning && b.lightning.ParticleSystem){
            var ps=b.lightning.ParticleSystem;
            if(on && !ps.isPlaying)ps.Play(true);
            if(!on && ps.isPlaying)ps.Stop(true);
        }
    }
    void ApplyStreams(){
        foreach(var set in beams.Values)foreach(var b in set){
            if(b.stamp==0)continue;
            if(b.lightning){
                if(b.visible && b.lightning.TargetPosition)b.lightning.TargetPosition.position=b.points[0];
                continue;
            }
            var line=b.line;if(!line)continue;
            if(line.enabled!=b.visible)line.enabled=b.visible;
            if(!b.visible)continue;
            if(!line.gameObject.activeSelf && !line.GetComponent<Rigidbody2D>())line.gameObject.SetActive(true);
            line.positionCount=b.points.Length;line.SetPositions(b.points);
            line.widthMultiplier=b.width;line.startColor=b.start;line.endColor=b.end;
        }
    }
    void ClearStreams(){
        beams.Clear();pooled.Clear();hostHoles.Clear();pendingHoles=false;
        foreach(var mark in holes)if(mark)Destroy(mark);
        holes.Clear();
    }
}
}
