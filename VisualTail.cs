using System;
using System.IO;
using System.Text;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    // Optional extension of a length-prefixed animation record. Older readers ignore the tail.
    static void WriteVisualTail(BinaryWriter w,Effects e){
        var s=w.BaseStream;
        long start=s.Position;
        const int max=Wire.MaxPacket-18;
        if(start+2>max)return;
        w.Write((byte)1);
        foreach(var a in e.sounds){
            if(!a || !a.loop || !a.clip || !a.isPlaying)continue;
            string name=a.clip.name;
            if(name.Length>96 || s.Position+4+Encoding.UTF8.GetByteCount(name)>max)continue;
            w.Write((byte)(64+Array.IndexOf(e.sounds,a)));w.Write(name);
        }
        for(int i=0;i<e.lamps.Length && s.Position+14<=max;i++){
            var l=e.lamps[i];if(!l)continue;
            w.Write((byte)(80+i));w.Write(l.isActiveAndEnabled);
            Color32 c=l.color;w.Write(c.r);w.Write(c.g);w.Write(c.b);
            w.Write(Safe(l.intensity,1000));w.Write(Safe(l.range,10000));
        }
        for(int i=0;i<e.sprites.Length && s.Position+18<=max;i++){
            var sprite=e.sprites[i];if(!sprite)continue;
            var t=sprite.transform;var c=sprite.color;
            bool child=Array.IndexOf(e.rotors,t)>=0;
            bool hdr=c.r>1 || c.g>1 || c.b>1;
            
            if(hdr && s.Position+30>max)break;
            w.Write((byte)i);w.Write((byte)((sprite.flipX?1:0)|(sprite.flipY?2:0)|(child?4:0)|(hdr?8:0)));
            if(child){
                var p=t.localPosition;var scale=t.localScale;
                w.Write(Safe(p.x,1000));w.Write(Safe(p.y,1000));w.Write(Safe(scale.x,1000));w.Write(Safe(scale.y,1000));
            }
            if(hdr){w.Write(Safe(c.r,100));w.Write(Safe(c.g,100));w.Write(Safe(c.b,100));}
        }
        if(s.Position==start+1){s.SetLength(start);s.Position=start;}
    }
    void ReadVisualTail(BinaryReader r,Item item,Effects e){
        if(r.ReadByte()!=1)return;
        while(r.BaseStream.Position<r.BaseStream.Length){
            int slot=r.ReadByte();
            if(slot>=80){
                if(slot-80>=e.lamps.Length)return;
                var lamp=e.lamps[slot-80];bool on=r.ReadBoolean();
                Color c=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),255);
                float intensity=Wire.Number(r,1000),range=Wire.Number(r,10000);
                if(lamp){lamp.enabled=on;lamp.color=c;lamp.intensity=Mathf.Max(0,intensity);lamp.range=Mathf.Max(.01f,range);}
            }else if(slot>=64){
                if(slot-64>=e.sounds.Length)return;
                var a=e.sounds[slot-64];string name=Wire.Str(r,96);
                if(!a || !a.gameObject.activeInHierarchy || (a.clip && a.clip.name==name && a.isPlaying))continue;
                var clip=SoundClip(item,name);if(!clip)continue;
                a.enabled=true;a.loop=true;a.clip=clip;a.Play();
            }else{
                if(slot>=e.sprites.Length)return;
                var sprite=e.sprites[slot];int flags=r.ReadByte();
                if(sprite){sprite.flipX=(flags&1)!=0;sprite.flipY=(flags&2)!=0;}
                if((flags&4)!=0){
                    float x=Wire.Number(r,1000),y=Wire.Number(r,1000),sx=Wire.Number(r,1000),sy=Wire.Number(r,1000);
                    if(sprite && Array.IndexOf(e.rotors,sprite.transform)>=0){
                        var t=sprite.transform;
                        t.localPosition=new Vector3(x,y,t.localPosition.z);t.localScale=new Vector3(sx,sy,t.localScale.z);
                    }
                }
                if((flags&8)!=0){
                    float red=Wire.Number(r,100),green=Wire.Number(r,100),blue=Wire.Number(r,100);
                    if(sprite)sprite.color=new Color(red,green,blue,sprite.color.a);
                }
            }
        }
    }
}
}
