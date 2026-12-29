using System;
using System.Collections.Generic;
using System.Linq;
using Steamworks;
using UnityEngine;
namespace PlayLink {
public sealed partial class Link {
    readonly Queue<string> lines=new Queue<string>();
    
    Friend[] friends=new Friend[0];

    float lastLine;
    void Log(string s){lines.Enqueue(Wire.Clean(s,150));while(lines.Count>5)lines.Dequeue();lastLine=Now;}
    void Refresh(){
        friends=SteamClient.IsValid ? SteamFriends.GetFriends().Where(f=>f.IsOnline).OrderByDescending(f=>f.IsPlayingThisGame).ToArray():new Friend[0];
    }
    readonly Dictionary<ulong,Peer> otherPlayers=new Dictionary<ulong,Peer>();
    void SharePointers(){
        foreach(var viewer in peers)if(viewer.ready){
            var others=peers.Where(p=>p!=viewer && p.ready && p.cursorSeq!=0 && Now-p.lastPointer<1).Take(2).ToArray();
            if(others.Length==0)continue;
            Send(viewer,Op.Pointers,w=>{
                w.Write((byte)others.Length);
                foreach(var other in others){
                    w.Write(other.id);w.Write(other.name);w.Write(other.cursorSeq);WritePos(w,other.pointer);
                }
            },true);
        }
    }
    void ReceivePointers(System.IO.BinaryReader r){
        foreach(var key in otherPlayers.Where(x=>Now-x.Value.lastPointer>1).Select(x=>x.Key).ToArray())otherPlayers.Remove(key);
        int n=r.ReadByte();if(n>2)return;
        for(int i=0;i<n;i++){
            ulong id=r.ReadUInt64();string name=Wire.Clean(Wire.Str(r,24),24);
            uint seq=r.ReadUInt32();var pos=ReadPos(r);Peer p;
            if(!otherPlayers.TryGetValue(id,out p)){
                if(otherPlayers.Count>=2)continue;
                otherPlayers[id]=p=new Peer{id=id,name=name};
            }
            if(!Wire.Newer(p.cursorSeq,seq))continue;
            p.origin=p.cursorSeq==0?pos:CursorAt(p);
            p.blendTime=Mathf.Clamp(Now-p.lastPointer,.02f,.08f);
            p.pointer=pos;p.lastPointer=Now;p.cursorSeq=seq;
        }
    }
    void DrawPointer(Peer p,Color color){
        if(p.cursorSeq==0 || Now-p.lastPointer>=1)return;
        var v=scene.camera.WorldToScreenPoint(CursorAt(p));
        GUI.color=color;
        GUI.Label(new Rect(v.x-6,Screen.height-v.y-11,230,25),"+  "+p.name);
        GUI.color=Color.white;
    }
    void OnGUI(){
        if(!Active || !scene || !scene.camera || open || scene.GetPausedMenu())return;
        int n=0;
        foreach(var p in peers)if(p.ready)DrawPointer(p,n++==0?Color.cyan:Color.white);
        foreach(var p in otherPlayers.Values)DrawPointer(p,n++==1?Color.green:Color.yellow);
        if(lines.Count>0 && Now-lastLine<5){
            var style=new GUIStyle(GUI.skin.box){alignment=TextAnchor.MiddleCenter,richText=false};
            string msg=lines.Last();float width=Mathf.Min(Screen.width-20,style.CalcSize(new GUIContent(msg)).x+28);
            GUI.Box(new Rect((Screen.width-width)/2,Screen.height-90,width,32),msg,style);
        }
    }
}
}
