using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    // IDs are local constants. Only restore components already on the catalog prefab.
    static readonly Type[] settingTypes={typeof(PhysicalBehaviour),
        typeof(RotorBehaviour),
        typeof(MotorisedHingeBehaviour),
        typeof(ThrusterbedBehaviour),
        typeof(IonThrusterBehaviour),
        typeof(HoverThrusterBehaviour),
        typeof(JetEngineBehaviour),
        typeof(LEDBulbBehaviour),
        typeof(CathodeLightBehaviour),
        typeof(SingleFloodlightBehaviour),
        typeof(FanBehaviour),
        typeof(GeneratorBehaviour),
        typeof(CarBehaviour),
        typeof(BoatMotorBehaviour),
        typeof(BulbBehaviour),
        typeof(SirenBehaviour),
        typeof(ActivationToggleBehaviour),
        typeof(CentrifugeBehaviour),
        typeof(DetectorBehaviour),
        typeof(EnergySwordBehaviour),
        typeof(GyrostabiliserBehaviour),
        typeof(HeatingElementBehaviour),
        typeof(HoverboxBehaviour),
        typeof(HovercarBehaviour),
        typeof(ImmobilityFieldBehaviour),
        typeof(IndustrialGyrostabiliserBehaviour),
        typeof(LaserBehaviour),
        typeof(MagnetBehaviour),
        typeof(ParticleMachineBehaviour),
        typeof(PistonBehaviour),
        typeof(PointerBehaviour),
        typeof(SpeedometerBehaviour),
        typeof(TelevisionBehaviour),
        typeof(TeslaCoilBehaviour),
        typeof(ThermometerBehaviour),
        typeof(HeartMonitorBehaviour),
        typeof(CardiopulmonaryBypassMachineBehaviour),typeof(MetronomeBehaviour),typeof(CounterBehaviour),
        typeof(GateBehaviour),typeof(LagboxBehaviour),typeof(TimedGateBehaviour),typeof(SerialisedLayerBehaviour),
        typeof(LayerSerialisationBehaviour),typeof(FreezeBehaviour)};
    static readonly System.Reflection.FieldInfo properties=AccessTools.Field(typeof(MonoBehaviourPrototype),"storedProperties");
    const string fireKey="PPGO.OnFire";
    static void CaptureFire(MonoBehaviourPrototype __instance,MonoBehaviour __0){
        var p=__0 as PhysicalBehaviour;
        if(p && self && self.Active && (p.OnFire || p.BurnIntensity>0))
            ((IDictionary)stored.GetValue(__instance))[fireKey]=p.OnFire;
    }
    static void LoadedFire(MonoBehaviourPrototype __instance,MonoBehaviour __0){
        var p=__0 as PhysicalBehaviour;
        if(!p || !self || !self.Active)return;
        var f=(IDictionary)stored.GetValue(__instance);
        if(f==null)return;
        bool burning=f[fireKey] is bool?(bool)f[fireKey]:p.BurnIntensity>0 && p.BurnProgress<1;
        if(burning && !p.OnFire){p.Ignite(true);if(!p.OnFire)SetBurning(p,true);}
    }
    static float Scalar(IDictionary fields,string key,float fallback){
        return fields[key] is float?(float)fields[key]:fallback;
    }
    static void WriteSettings(BinaryWriter w,MonoBehaviourPrototype[] parts){
        ulong emitted=0;if(parts!=null)foreach(var c in parts){
            if(c==null)continue;
            int k=Array.IndexOf(settingTypes,c.Type);if(k<0 || (emitted&(1UL<<k))!=0)continue;emitted|=1UL<<k;
            var f=(IDictionary)stored.GetValue(c);if(f==null)continue;
            if(k!=0){
                w.Write((byte)k);
                if(c.Type==typeof(SerialisedLayerBehaviour)){
                    foreach(string name in new[]{"SortingLayerID","SortingOrder"}){
                        var o=f[name] is OptionalInt?(OptionalInt)f[name]:default(OptionalInt);w.Write(o.Active);w.Write(o.Value);
                    }
                }else if(c.Type==typeof(LayerSerialisationBehaviour))w.Write(Field(c,"Layer",9)==10);
                else{
                    if(k<=37)w.Write(Field(c,"Activated",false));
                    WriteOptions(w,c.Type,f);
                }
                continue;
            }
            var props=(IDictionary)properties.GetValue(c);
            float intensity=Scalar(props,"BurnIntensity",Scalar(f,"burnIntensity",0)),burn=Scalar(props,"BurnProgress",0);
            w.Write((byte)0);
            w.Write(Safe(Scalar(f,"Temperature",20),1e6f));w.Write(Safe(Scalar(props,"Charge",Scalar(f,"charge",0)),1e6f));
            w.Write(Safe(Scalar(f,"Wetness",0),10000));w.Write(Safe(Scalar(f,"BuoyancyModifier",1),10000));
            Unit(w,burn);Unit(w,intensity);
            w.Write(f[fireKey] is bool?(bool)f[fireKey]:intensity>0 && burn<1);
            foreach(string key in physicalFlags)w.Write(f[key] is bool?(bool)f[key]:key!="IsWeightless");
        }
        w.Write((byte)255);
    }
    static readonly string[] physicalFlags={"IsWeightless","SimulateTemperature","AmbientTemperatureTransfer","ConductOverride"};
    static MonoBehaviourPrototype[] ReadSettings(BinaryReader r,Transform prefab,string path,ref int budget,MonoBehaviourPrototype[] existing=null){
        int k=r.ReadByte();if(k==255)return existing??new MonoBehaviourPrototype[0];
        var node=path.Length==0?prefab:prefab.Find(path);
        var list=existing==null?new List<MonoBehaviourPrototype>():new List<MonoBehaviourPrototype>(existing);
        ulong seen=0;
        for(;k!=255;k=r.ReadByte()){
            if(--budget<0 || k>=settingTypes.Length || (seen&(1UL<<k))!=0)throw new InvalidDataException("Invalid item settings");
            seen|=1UL<<k;
            var type=settingTypes[k];
            var source=node?node.GetComponent(type) as MonoBehaviour:null;
            var c=(MonoBehaviourPrototype)Activator.CreateInstance(typeof(MonoBehaviourPrototype),true);
            c.Type=type;c.Enabled=source && source.enabled;
            var f=(IDictionary)stored.GetValue(c);
            if(k!=0){
                if(type==typeof(SerialisedLayerBehaviour)){
                    foreach(string name in new[]{"SortingLayerID","SortingOrder"}){
                        bool active=r.ReadBoolean();int value=r.ReadInt32();
                        if(active && (name=="SortingLayerID"?SortingLayer.IsValid(value):Math.Abs((long)value)<=32767))f[name]=new OptionalInt(value);
                    }
                }else if(type==typeof(LayerSerialisationBehaviour))f["Layer"]=r.ReadBoolean()?10:9;
                else{
                    if(k<=37)f["Activated"]=r.ReadBoolean();
                    ReadOptions(r,type,f);
                }
            }else{
                var props=(IDictionary)properties.GetValue(c);
                f["Temperature"]=Wire.Number(r,1e6f);props["Charge"]=Wire.Number(r,1e6f);
                f["Wetness"]=Wire.Number(r,10000);f["BuoyancyModifier"]=Wire.Number(r,10000);
                props["BurnProgress"]=r.ReadByte()/255f;props["BurnIntensity"]=r.ReadByte()/255f;
                f[fireKey]=r.ReadBoolean();
                foreach(string key in physicalFlags)f[key]=r.ReadBoolean();
            }
            if(source && source.GetType()==type)list.Add(c);
            else if(node && node.GetComponent<PhysicalBehaviour>() && (type==typeof(SerialisedLayerBehaviour) || type==typeof(LayerSerialisationBehaviour) || type==typeof(FreezeBehaviour))){c.Enabled=true;list.Add(c);}
        }
        return list.ToArray();
    }
}
}
