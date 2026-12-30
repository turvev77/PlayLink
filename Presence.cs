using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using HarmonyLib;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    static readonly Color[] palette={Color.cyan,new Color(1,.48f,.19f),Color.green,Color.yellow,new Color(1,.47f,.78f),new Color(.54f,.56f,1),Color.white,Color.red};
    static readonly string[] colorNames={"cyan","orange","green","yellow","pink","blue","white","red"};
    byte myColor;
    class Marker { public Vector2 pos;public float expires;public string label;public byte color; }
    readonly List<Marker> pins=new List<Marker>();
    float pinDue,viewDue;
    Peer following;
    CameraControlBehaviour cameraControl;
    static readonly System.Reflection.FieldInfo cameraPos=AccessTools.Field(typeof(CameraControlBehaviour),"targetPos"),
        cameraZoom=AccessTools.Field(typeof(CameraControlBehaviour),"targetZoom");
    void History(string line){
        chatHistory.Add(line);
        if(typing){if(historyOffset>0)historyOffset++;DrawHistory();}
    }
    void Pin(Vector2 pos,string label,byte color,Peer from){
        var mark=new Marker{pos=pos,label=Wire.Clean(label??"",24),expires=Now+3,color=color};
        if(pins.Count>=24)pins.RemoveAt(0);
        pins.Add(mark);
        foreach(var p in peers)if(p.ready && p!=from)Send(p,Op.Pin,w=>{
            WritePos(w,pos);if(host){w.Write(mark.label);w.Write(color);}
        });
    }
    void ReadPin(Peer p,BinaryReader r){
        if(Now<p.pinDue)return;p.pinDue=Now+1;
        var pos=ReadPos(r);
        Pin(pos,host?p.name:Wire.Str(r,24),host?p.tint:r.ReadByte(),p);
    }
    void SocialTick(){
        pins.RemoveAll(x=>x.expires<=Now);
        if(!scene || !scene.camera)return;
        if(!typing && !open && !scene.GetPausedMenu() && !Global.ActiveUiBlock && Input.GetMouseButtonDown(2) && Now>=pinDue && Valid(scene.MousePosition)){
            pinDue=Now+1.25f;Pin(scene.MousePosition,Steamworks.SteamClient.Name,myColor,null);
        }
        if(!host || Now<viewDue)return;
        viewDue=Now+.15f;
        Vector2 center=scene.camera.transform.position;
        if(!Valid(center))return;
        foreach(var p in peers)if(p.ready){
            var others=peers.Where(q=>q!=p && q.ready && q.viewExpires>Now).Take(6).ToArray();
            Send(p,Op.Cameras,w=>{
                WritePos(w,center);w.Write(scene.camera.orthographicSize);w.Write((byte)others.Length);
                foreach(var q in others){w.Write(q.id);WritePos(w,q.viewCenter);w.Write(q.viewHalf.y/1.15f-3f/1.15f);}
            },true);
        }
    }
    void ReceiveViews(Peer p,BinaryReader r){
        UpdateView(p,r);
        int n=r.ReadByte();if(n>6)return;
        for(int i=0;i<n;i++){Peer q;otherPlayers.TryGetValue(r.ReadUInt64(),out q);UpdateView(q,r);}
    }
    void UpdateView(Peer p,BinaryReader r){
        var pos=ReadPos(r);float size=Wire.Number(r,10000);
        if(p==null || size<=0)return;
        p.viewCenter=pos;p.zoom=size;p.viewExpires=Now+1.5f;
    }
    void Focus(Peer p,bool follow){
        if(!scene || !scene.camera)return;
        if(!cameraControl)cameraControl=FindObjectOfType<CameraControlBehaviour>();
        if(!cameraControl)return;
        if(follow && p.viewExpires<=Now){following=null;return;}
        if(!follow && (p.cursorSeq==0 || Now-p.lastPointer>2)){Log("Курсор недоступен");return;}
        following=follow?p:null;
        Vector2 pos=follow?p.viewCenter:p.pointer;
        var next=new Vector3(pos.x,pos.y,Global.CameraPosition.z);
        if(follow)next=Vector3.Lerp(Global.CameraPosition,next,1-Mathf.Exp(-16*Time.unscaledDeltaTime));
        cameraControl.CurrentlyFollowing.Clear();
        cameraPos.SetValue(cameraControl,next);Global.CameraPosition=next;
        if(follow && p.zoom>0)cameraZoom.SetValue(cameraControl,Mathf.Clamp(p.zoom,cameraControl.MinZoom,cameraControl.MaxZoom));
    }
    void ViewMenu(){
        Choice("cursor: "+colorNames[myColor],()=>{myColor=(byte)((myColor+1)%palette.Length);BuildPage();});
        if(following!=null)Choice("stop following",()=>{following=null;BuildPage();});
        foreach(var person in peers.Concat(otherPlayers.Values).Where(x=>x.ready || x.lastPointer+2>Now).Take(7)){
            var friend=person;
            Choice(Wire.Clean(friend.name,24),()=>{viewPlayer=friend;Go(8);});
        }
        BackRow();
    }
    Peer viewPlayer;
    void CameraPage(){
        var friend=viewPlayer;
        Choice(Wire.Clean(friend.name,24),null);
        Choice("go to cursor",()=>{Focus(friend,false);CloseNetwork();});
        Choice("follow camera",()=>{Focus(friend,true);CloseNetwork();});
        BackRow();
    }
    static Vector2 ScreenEdge(Vector2 point){
        var mid=new Vector2(Screen.width/2f,Screen.height/2f);
        var d=point-mid;
        return mid+d/Mathf.Max(1,Mathf.Abs(d.x)/Mathf.Max(1,mid.x-24),Mathf.Abs(d.y)/Mathf.Max(1,mid.y-24));
    }
    void Direction(Vector2 point,Color color){
        var tip=ScreenEdge(point);
        var dir=(point-new Vector2(Screen.width/2f,Screen.height/2f)).normalized;
        var side=new Vector2(-dir.y,dir.x)*5;
        var old=GUI.color;GUI.color=color;
        Stroke(tip,tip-dir*10+side);Stroke(tip,tip-dir*10-side);GUI.color=old;
    }
    void DrawPins(){
        if(Event.current.type!=EventType.Repaint)return;
        foreach(var m in pins){
            Vector2 v=ScreenEdge(ScreenPoint(m.pos));var old=GUI.color;
            GUI.color=palette[m.color%palette.Length];GUI.Label(new Rect(v.x+9,v.y-13,150,26),m.label);
            Vector2 a=Vector2.right*9,b=Vector2.up*9;
            Stroke(v+a,v+b);Stroke(v+b,v-a);Stroke(v-a,v-b);Stroke(v-b,v+a);GUI.color=old;
        }
    }
}
}
