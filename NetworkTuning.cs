using System;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    float nextView;
    void SendView(Peer p){
        if(!scene.camera || Now<nextView)return;
        nextView=Now+.25f;
        Vector2 center=scene.camera.transform.position;
        float halfHeight=scene.camera.orthographicSize;
        if(!Valid(center) || halfHeight<=0)return;
        Send(p,Op.View,w=>{
            WritePos(w,center);w.Write(Mathf.Min(10000,halfHeight*scene.camera.aspect));
            w.Write(Mathf.Min(10000,halfHeight));
        },true);
    }
    void ReadView(Peer p,System.IO.BinaryReader r){
        Vector2 center=ReadPos(r);float x=Wire.Number(r),y=Wire.Number(r);
        if(x<=0 || y<=0)return;
        p.zoom=y;p.viewCenter=center;p.viewHalf=new Vector2(x*1.15f+3,y*1.15f+3);
        p.viewExpires=Now+1.5f;
    }
    // A shared frame must keep connected parts together. Use the union of viewers.
    bool InView(Vector2 point,float time){
        foreach(var p in peers)if(p.ready){
            if(time>=p.viewExpires)return true;
            var delta=point-p.viewCenter;
            if(Mathf.Abs(delta.x)<=p.viewHalf.x && Mathf.Abs(delta.y)<=p.viewHalf.y)return true;
        }
        return false;
    }
    static bool Resting(Part b){
        return b.rb && !b.limb && !b.lastFire && !b.settling &&
            (b.rb.bodyType==RigidbodyType2D.Static || b.rb.IsSleeping());
    }
    float RefreshPart(Part b,int id,int slot){
        return Resting(b)?Wire.IdleSeconds(id,slot):RefreshInterval(id,slot);
    }
    float RefreshVisual(Item item,int slot){
        return item.parts.Length==1?RefreshPart(item.parts[0],item.id,slot):RefreshInterval(item.id,slot);
    }
    float motionLoad;
    float TickPeriod(){
        float baseRate=count>2500?.085f:count>600?.06f:count>120?.048f:.039f;
        foreach(var p in peers)if(p.held){baseRate=Mathf.Min(baseRate,.033f);break;}
        return Mathf.Clamp(Mathf.Max(baseRate,motionLoad)*sendLoad,.021f,.45f);
    }
    void SamplePing(Peer p,float seconds){
        if(seconds<0 || seconds>=40 || float.IsNaN(seconds))return;
        float ms=seconds*1000;
        if(p.meanPing<=0)p.meanPing=ms;
        p.jitter=Mathf.Lerp(p.jitter,Mathf.Abs(ms-p.meanPing),.25f);
        p.meanPing=Mathf.Lerp(p.meanPing,ms,.25f);
        p.rtt=Mathf.RoundToInt(ms);
        if(p.meanPing>=180 || p.jitter>=55)p.warningUntil=Now+3;
    }
    void DrawConnection(){
        foreach(var p in peers)if(p.ready && Now>=p.loadingUntil){
            float gap=Now-p.seen;bool stalled=gap>3;
            if(!stalled && Now>=p.warningUntil)continue;
            var saved=GUI.color;
            var msg=(host?Wire.Clean(p.name,16)+"  ":"")+(stalled?(russian?"Нет ответа · ":"No response · ")+(int)gap+(russian?" с":" s"):(russian?"Слабая связь · ":"Weak connection · ")+p.rtt+" ms");
            float width=GUI.skin.label.CalcSize(new GUIContent(msg)).x+10;
            var box=new Rect((Screen.width-width)*.5f,12,width,26);
            GUI.color=Color.black;GUI.Label(new Rect(box.x+1,box.y+1,width,26),msg);
            GUI.color=stalled?new Color(1,.34f,.25f):new Color(1,.78f,.24f);GUI.Label(box,msg);
            GUI.color=saved;break;
        }
    }
}
}
