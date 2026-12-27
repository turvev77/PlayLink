using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
namespace PlayLink {
public sealed partial class Link {
    class CableView {
        public LineRenderer line;
        public Vector2[] shape;
        public Vector2 a,b;
        public Transform start,end;
        public uint seq;
        public float seen;
    }
    readonly Dictionary<int,CableView> cables=new Dictionary<int,CableView>();
    Material cableMaterial;
    uint cableSeq;
    void ClearCables(){
        foreach(var c in cables.Values)if(c.line)Destroy(c.line.gameObject);
        cables.Clear();if(cableMaterial)Destroy(cableMaterial);confirmed=null;
    }
    void Anchor(BinaryWriter w,Rigidbody2D body,Vector2 point){
        if(body)foreach(var item in world.Values){
            for(int i=0;i<item.parts.Length;i++)if(item.parts[i].rb==body){
                w.Write(item.id);w.Write((byte)i);WritePos(w,body.transform.InverseTransformPoint(point));return;
            }
        }
        w.Write(0);WritePos(w,point);
    }
    Transform Endpoint(BinaryReader r,out Vector2 pos){
        int id=r.ReadInt32();int i=id==0?0:r.ReadByte();pos=ReadPos(r);
        Item item;
        return world.TryGetValue(id,out item)&&i<item.parts.Length&&item.parts[i].rb?item.parts[i].rb.transform:null;
    }
    void PublishCables(){
        ++cableSeq;
        using(var ms=new MemoryStream())
        using(var w=new BinaryWriter(ms)){
            int sent=0;
            foreach(var wire in FindObjectsOfType<WireBehaviour>()){
                var lr=wire.lineRenderer;var joint=wire.untypedJoint;
                if(!lr || !lr.enabled || !lr.gameObject.activeInHierarchy || !joint || lr.positionCount<2)continue;
                if(++sent>512)break;
                int n=Math.Min(16,lr.positionCount);var pts=new Vector2[n];bool valid=true;
                for(int j=0;j<n;j++){
                    var v=lr.GetPosition(Mathf.RoundToInt(j*(lr.positionCount-1f)/(n-1)));
                    pts[j]=lr.useWorldSpace?v:lr.transform.TransformPoint(v);valid &=Valid(pts[j]);
                }
                if(!valid)continue;
                var src=joint.attachedRigidbody;var dst=joint.connectedBody;
                Vector2 local=joint.transform.TransformPoint(joint.anchor);
                if((pts[0]-local).sqrMagnitude>(pts[n-1]-local).sqrMagnitude)Array.Reverse(pts);
                w.Write(wire.GetInstanceID());w.Write((byte)n);
                Anchor(w,src,pts[0]);Anchor(w,dst,pts[n-1]);
                Color32 color=wire.WireColor;if(color.a==0)color=lr.startColor;
                w.Write(color.r);w.Write(color.g);w.Write(color.b);w.Write(color.a);
                w.Write(Mathf.Clamp(wire.WireWidth>0?wire.WireWidth:lr.startWidth,.002f,5f));
                w.Write(lr.sortingOrder);w.Write(lr.sortingLayerID);
                for(int j=0;j<n;j++)WritePos(w,pts[j]);
                if(ms.Length>875){CableBatch(ms);ms.SetLength(0);}
            }
            if(ms.Length>0)CableBatch(ms);
        }
    }
    void CableBatch(MemoryStream ms){All(Op.Cable,w=>{w.Write(cableSeq);w.Write(ms.GetBuffer(),0,(int)ms.Length);},true);}
    void ReceiveCables(BinaryReader r){
        uint seq=r.ReadUInt32();
        while(r.BaseStream.Position<r.BaseStream.Length){
            int id=r.ReadInt32(),n=r.ReadByte();if(n<2||n>16)throw new InvalidDataException();
            Vector2 a,b;var start=Endpoint(r,out a);var end=Endpoint(r,out b);
            Color32 color=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());
            float width=Wire.Number(r,5);int order=r.ReadInt32(),layer=r.ReadInt32();
            var pts=new Vector2[n];for(int i=0;i<n;i++)pts[i]=ReadPos(r);
            CableView c;
            if(!cables.TryGetValue(id,out c)){
                if(cables.Count>=512)continue;
                if(!cableMaterial)cableMaterial=new Material(Shader.Find("Sprites/Default"));
                c=new CableView();cables.Add(id,c);
                c.line=new GameObject("PlayLink cable").AddComponent<LineRenderer>();c.line.sharedMaterial=cableMaterial;
                c.line.useWorldSpace=true;c.line.numCapVertices=3;
            }
            if(!Wire.Newer(c.seq,seq))continue;
            c.seq=seq;c.seen=Now;c.start=start;c.end=end;c.a=a;c.b=b;c.shape=pts;
            c.line.positionCount=n;c.line.startWidth=c.line.endWidth=width;
            c.line.sortingOrder=order;c.line.sortingLayerID=layer;c.line.startColor=c.line.endColor=color;
        }
    }
    void DrawCables(){
        foreach(var pair in cables.ToArray()){
            var c=pair.Value;
            if(!c.line || Now-c.seen>.52f){if(c.line)Destroy(c.line.gameObject);cables.Remove(pair.Key);continue;}
            int n=c.shape.Length;
            var da=c.start?(Vector2)c.start.TransformPoint(c.a)-c.shape[0]:Vector2.zero;
            var db=c.end?(Vector2)c.end.TransformPoint(c.b)-c.shape[n-1]:Vector2.zero;
            for(int i=0;i<n;i++)c.line.SetPosition(i,c.shape[i]+Vector2.Lerp(da,db,i/(n-1f)));
        }
    }
}
}


