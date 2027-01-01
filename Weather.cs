using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    EnvironmentalSettings savedWeather,lastWeather;
    readonly Dictionary<WaterBehaviour,float[]> originalWater=new Dictionary<WaterBehaviour,float[]>();
    WaterBehaviour[] water;
    MapConfig waterMap;
    static EnvironmentalSettings CopyWeather(EnvironmentalSettings from){
        var copy=new EnvironmentalSettings();from.CopyTo(copy);return copy;
    }
    static int Conditions(EnvironmentalSettings s){
        return (s.Floodlights?1:0)|(s.Rain?2:0)|(s.Snow?4:0)|(s.Fog?8:0);
    }
    static bool Different(EnvironmentalSettings a,EnvironmentalSettings b){
        return a==null || Conditions(a)!=Conditions(b) || a.Gravity!=b.Gravity || a.Lightning_chance!=b.Lightning_chance || a.Ambient_temperature!=b.Ambient_temperature;
    }
    WaterBehaviour[] Waters(){
        if(water==null || waterMap!=MapConfig.Instance){
            waterMap=MapConfig.Instance;
            water=FindObjectsOfType<WaterBehaviour>().OrderBy(x=>x.transform.position.x).ThenBy(x=>x.transform.position.y).Take(32).ToArray();
        }
        return water;
    }
    static void SetWater(WaterBehaviour w,float[] values){
        w.LocalSurfaceLevel=values[0];w.Drag=values[1];w.Buoyancy=values[2];w.FreezingPointCelsius=values[3];w.BoilingPointCelsius=values[4];
    }
    static float[] ReadWater(WaterBehaviour w){
        return new[]{w.LocalSurfaceLevel,w.Drag,w.Buoyancy,w.FreezingPointCelsius,w.BoilingPointCelsius};
    }
    void SendWeather(){
        var map=MapConfig.Instance;
        var s=lastWeather=map && map.Settings!=null?CopyWeather(map.Settings):new EnvironmentalSettings{Gravity=Physics2D.gravity.y,Ambient_temperature=lastAmbient};
        var pools=Waters();
        All(Op.Time,w=>{
            w.Write(lastPause);w.Write(lastSlow);w.Write(Safe(lastAmbient,1e6f));
            w.Write((byte)Conditions(s));w.Write(Safe(s.Gravity,10000));w.Write(Mathf.Clamp(s.Lightning_chance,0,100));
            w.Write((byte)pools.Length);
            foreach(var pool in pools){
                w.Write((bool)pool);if(!pool)continue;
                WritePos(w,pool.transform.position);foreach(float v in ReadWater(pool))w.Write(Safe(v,1e6f));
            }
        });
    }
    void ReadWeather(BinaryReader r,float temp){
        int bits=r.ReadByte();
        var next=new EnvironmentalSettings{Floodlights=(bits&1)!=0,Rain=(bits&2)!=0,Snow=(bits&4)!=0,Fog=(bits&8)!=0,
            Ambient_temperature=temp,Gravity=Wire.Number(r,10000),Lightning_chance=Wire.Number(r,100)};
        var map=MapConfig.Instance;if(!map || map.Settings==null)return;
        if(adjustedMap!=map){savedWeather=CopyWeather(map.Settings);adjustedMap=map;originalWater.Clear();}
        var pools=Waters();int total=r.ReadByte();bool changed=false;
        if(total>32)throw new InvalidDataException();
        for(int i=0;i<total;i++){
            if(!r.ReadBoolean())continue;
            var point=ReadPos(r);var values=new float[5];
            for(int j=0;j<5;j++)values[j]=Wire.Number(r,1e6f);
            if(i>=pools.Length || !pools[i] || ((Vector2)pools[i].transform.position-point).sqrMagnitude>.01f)continue;
            var pool=pools[i];var old=ReadWater(pool);
            if(values.SequenceEqual(old))continue;
            if(!originalWater.ContainsKey(pool))originalWater[pool]=old;
            SetWater(pool,values);changed=true;
        }
        if(changed || Different(map.Settings,next) || PhysicalBehaviour.AmbientTemperature!=temp)map.ApplySettings(next);
    }
    void RestoreAmbient(){
        foreach(var entry in originalWater)if(entry.Key)SetWater(entry.Key,entry.Value);
        originalWater.Clear();water=null;
        if(adjustedMap && adjustedMap==MapConfig.Instance && savedWeather!=null)adjustedMap.ApplySettings(savedWeather);
        adjustedMap=null;savedWeather=null;
        if(bolt && boltVisible)Light(false);
        boltVisible=false;bolt=null;
    }
    WeatherLightningBehaviour bolt;
    bool boltVisible;
    float boltUntil,lastThunder,searchBolt;
    bool FindBolt(){
        if(!bolt && Now>=searchBolt){searchBolt=Now+1;bolt=FindObjectOfType<WeatherLightningBehaviour>();}
        return bolt && bolt.LineRenderer && bolt.LightSprite;
    }
    void Light(bool on){bolt.LineRenderer.enabled=bolt.LightSprite.enabled=on;boltVisible=on;}
    void WeatherTick(){
        if(!Active || !scene || loading!=null || !FindBolt())return;
        if(!host){if(boltVisible && Now>boltUntil)Light(false);return;}
        var line=bolt.LineRenderer;bool on=line.enabled && line.gameObject.activeInHierarchy;
        if(on==boltVisible)return;boltVisible=on;
        if(!on){All(Op.Lightning,w=>w.Write((byte)0));return;}
        int n=Math.Min(line.positionCount,128);if(n<2)return;
        All(Op.Lightning,w=>{
            w.Write((byte)n);WritePos(w,bolt.LightSprite.transform.position);
            for(int i=0;i<n;i++)WritePos(w,line.GetPosition(i*(line.positionCount-1)/(n-1)));
        });
    }
    void Flash(BinaryReader r){
        int n=r.ReadByte();if(n>128 || !FindBolt())return;
        if(n<2){if(boltVisible)boltUntil=Mathf.Min(boltUntil,Now+.04f);return;}
        bolt.LightSprite.transform.position=ReadPos(r);
        var line=bolt.LineRenderer;int count=line.positionCount;
        var vertices=new Vector2[n];
        for(int i=0;i<n;i++)vertices[i]=ReadPos(r);
        for(int i=0;i<count;i++){
            float u=i*(n-1f)/Math.Max(1,count-1);int start=Math.Min(n-2,(int)u);
            line.SetPosition(i,Vector2.Lerp(vertices[start],vertices[start+1],u-start));
        }
        Light(true);boltUntil=Now+.45f;
        if(Now>lastThunder && bolt.AudioSource && bolt.Thunder!=null && bolt.Thunder.Length>0){
            bolt.AudioSource.PlayOneShot(bolt.Thunder[0]);lastThunder=Now+1;
        }
    }
}
}
