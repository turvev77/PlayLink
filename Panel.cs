using System;
using System.Collections.Generic;
using System.Linq;
using Steamworks;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    
    Friend[] friends=new Friend[0];

    void Log(string s){if(Active)History("· "+Wire.Clean(s,150));if(!hideOverlay && Global.main)NotificationControllerBehaviour.Show(Wire.Clean(s,150));}
    void Refresh(){
        friends=SteamClient.IsValid ? SteamFriends.GetFriends().Where(f=>f.IsOnline).OrderByDescending(f=>f.IsPlayingThisGame).ToArray():new Friend[0];
    }
    readonly Dictionary<ulong,Peer> otherPlayers=new Dictionary<ulong,Peer>();
    void SharePointers(){
        foreach(var viewer in peers)if(viewer.ready){
            var others=peers.Where(p=>p!=viewer && p.ready && p.cursorSeq!=0 && Now-p.lastPointer<1).Take(Capacity-2).ToArray();
            if(others.Length==0)continue;
            Send(viewer,Op.Pointers,w=>{
                w.Write((byte)others.Length);
                foreach(var other in others){
                    w.Write(other.id);w.Write(other.name);w.Write(other.cursorSeq);WritePos(w,other.pointer);w.Write(other.tint);
                }
            },true);
        }
    }
    void ReceivePointers(System.IO.BinaryReader r){
        foreach(var key in otherPlayers.Where(x=>Now-x.Value.lastPointer>1).Select(x=>x.Key).ToArray())otherPlayers.Remove(key);
        int n=r.ReadByte();if(n>Capacity-2)return;
        for(int i=0;i<n;i++){
            ulong id=r.ReadUInt64();string name=Wire.Clean(Wire.Str(r,24),24);
            uint seq=r.ReadUInt32();var pos=ReadPos(r);byte tint=r.ReadByte();Peer p;
            if(!otherPlayers.TryGetValue(id,out p)){
                if(otherPlayers.Count>=Capacity-2)continue;
                otherPlayers[id]=p=new Peer{id=id,name=name};
            }
            if(!Wire.Newer(p.cursorSeq,seq))continue;
            p.origin=p.cursorSeq==0?pos:CursorAt(p);
            p.blendTime=Mathf.Clamp(Now-p.lastPointer,.02f,.08f);
            p.tint=tint;p.pointer=pos;p.lastPointer=Now;p.cursorSeq=seq;
        }
    }
    Texture2D pointerIcon;
    static Texture2D MakePointer(){
        // Rasterise the outline at 4x so small fractional UI scales keep a smooth edge.
        var shape=new[]{new Vector2(.35f,.2f),new Vector2(10.85f,9.7f),
            new Vector2(6.6f,9.7f),new Vector2(8.95f,14.4f),new Vector2(5.85f,15.95f),
            new Vector2(3.55f,11.1f),new Vector2(.35f,14.1f)};
        const int zoom=4,w=11*zoom,h=16*zoom;
        var icon=new Texture2D(w,h,TextureFormat.RGBA32,true);
        icon.filterMode=FilterMode.Trilinear;icon.wrapMode=TextureWrapMode.Clamp;
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            var sample=new Vector2((x+.5f)/zoom,(y+.5f)/zoom);
            bool inside=false;
            float distance=100;
            for(int i=0;i<shape.Length;i++){
                var a=shape[i];var b=shape[(i+1)%shape.Length];var edge=b-a;
                if((a.y>sample.y)!=(b.y>sample.y) && sample.x<a.x+(sample.y-a.y)*edge.x/edge.y)inside=!inside;
                var closest=a+edge*Mathf.Clamp01(Vector2.Dot(sample-a,edge)/edge.sqrMagnitude);
                distance=Mathf.Min(distance,(sample-closest).sqrMagnitude);
            }
            icon.SetPixel(x,h-1-y,!inside?Color.clear:distance<.72f?Color.black:Color.white);
        }
        icon.Apply(true,true);return icon;
    }
    void DrawPointer(Peer p,Color color){
        if(p.cursorSeq==0 || Now-p.lastPointer>=1)return;
        color.a=cursorOpacity*.01f;
        var v=scene.camera.WorldToScreenPoint(CursorAt(p));
        if(v.z<0 || v.x<0 || v.y<0 || v.x>Screen.width || v.y>Screen.height){if(v.z>=0 && Event.current.type==EventType.Repaint)Direction(new Vector2(v.x,Screen.height-v.y),color);return;}
        if(!pointerIcon)pointerIcon=MakePointer();
        float x=Mathf.Round(v.x),y=Mathf.Round(Screen.height-v.y);
        float scale=cursorSize*.01f*Mathf.Clamp(Screen.height/1440f,.88f,1.65f);
        var saved=GUI.color;
        var label=new GUIContent(p.name);
        var size=GUI.skin.label.CalcSize(label);
        float left=x+12*scale;
        if(left+size.x>Screen.width)left=x-size.x-3;
        var box=new Rect(Mathf.Max(0,left),Mathf.Min(y+8*scale,Screen.height-size.y-2),size.x+1,size.y+1);
        var catalog=scene.CatalogToggleBehaviour;
        if(catalog && catalog.ToToggle && catalog.ToToggle.gameObject.activeInHierarchy){
            var rt=catalog.ToToggle;var cam=catalog.Canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:catalog.Canvas.worldCamera;
            Vector2 a=RectTransformUtility.WorldToScreenPoint(cam,rt.TransformPoint(rt.rect.min)),b=RectTransformUtility.WorldToScreenPoint(cam,rt.TransformPoint(rt.rect.max));
            if(new Rect(a.x,Screen.height-b.y,b.x-a.x,b.y-a.y).Overlaps(Rect.MinMaxRect(Mathf.Min(x,box.x),y,Mathf.Max(x+11*scale,box.xMax),box.yMax)))return;
        }
        GUI.color=color;GUI.DrawTexture(new Rect(x,y,11*scale,16*scale),pointerIcon);
        GUI.color=new Color(0,0,0,color.a);GUI.Label(new Rect(box.x+1,box.y+1,box.width,box.height),label);
        GUI.color=color;GUI.Label(box,label);
        GUI.color=saved;
    }
    void OnGUI(){
        if(hideOverlay || !Active)return;
        int progress=WorldPercent();
        if(progress>=0 && Event.current.type==EventType.Repaint)
            GUI.Box(new Rect(Screen.width*.5f-100,Screen.height-60,200,30),T("loading…")+" "+progress+"%");
        if(!scene || !scene.camera || open || scene.GetPausedMenu())return;
        if(Event.current.type!=EventType.Repaint)return;
        DrawConnection();if(scene)DrawBuilding();
        foreach(var p in peers)if(p.ready)DrawPointer(p,palette[p.tint%palette.Length]);
        foreach(var p in otherPlayers.Values)DrawPointer(p,palette[p.tint%palette.Length]);

    }
}
}
