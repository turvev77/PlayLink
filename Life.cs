using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    Liquid[] liquids;
    Dictionary<Liquid,ushort> liquidIds;
    static readonly System.Reflection.FieldInfo colourCached=HarmonyLib.AccessTools.Field(typeof(BloodContainer),"isComputedColourCached");
    void LoadLiquids(){
        var registry=(Dictionary<string,Liquid>)HarmonyLib.AccessTools.Field(typeof(Liquid),"Registry").GetValue(null);
        liquids=registry.Values.Distinct().OrderBy(x=>Liquid.GetIdentity(x),StringComparer.Ordinal).ToArray();
        if(liquids.Length>ushort.MaxValue)throw new InvalidDataException();
        liquidIds=new Dictionary<Liquid,ushort>();
        for(int i=0;i<liquids.Length;i++)liquidIds[liquids[i]]=(ushort)i;
    }
    void WriteLife(BinaryWriter w,LimbBehaviour l){
        var c=l.CirculationBehaviour;var p=l.Person;
        w.Write(l.BruiseCount);
        w.Write((ushort)((l.Frozen?1:0)|(l.LungsPunctured?2:0)|(l.IsZombie?4:0)|(l.ImmuneToDamage?8:0)|
            (l.IsActiveInCurrentPose?16:0)|(c && c.IsDisconnected?32:0)|(c && c.ImmuneToDamage?64:0)|
            (p && p.Braindead?128:0)|(l.HasBrain?256:0)|(l.HasLungs?512:0)|(l.Joint && l.Joint.enabled?1024:0)));
        w.Write(Safe(l.RegenerationSpeed,1e6f));w.Write(Safe(l.RegenerateBurnProgressSpeed,1e6f));
        w.Write(Safe(l.BaseStrength,1e6f));w.Write(Safe(l.BloodMuscleStrengthRatio,1e6f));
        w.Write(Safe(l.BalanceMuscleMovement,1e6f));w.Write(Safe(l.BodyTemperature,1e6f));
        var motor=l.Joint?l.Joint.motor:default(JointMotor2D);
        w.Write(l.Joint && l.Joint.useMotor);w.Write(Safe(motor.motorSpeed,1e6f));w.Write(Safe(motor.maxMotorTorque,1e6f));
        w.Write(p?p.OverridePoseIndex:-1);w.Write(p && p.Poses!=null?p.Poses.IndexOf(p.ActivePose):-1);
        w.Write(Safe(p?p.GlobalRigidityMultiplier:0,1e6f));w.Write(Safe(p?p.AdrenalineLevel:0,1e6f));
        w.Write(Safe(p?p.Heartbeat:0,1e6f));w.Write(Safe(p?p.SeizureTime:0,1e6f));
        w.Write(Safe(p?p.DesiredWalkingDirection:0,1e6f));w.Write(Safe(p?p.BrainDamagedTime:0,1e6f));
        w.Write((bool)c);if(!c)return;
        w.Write(c.BleedingPointCount);w.Write(c.StabWoundCount);w.Write(c.GunshotWoundCount);
        w.Write(Safe(c.ArtificialHeartbeat,1e6f));w.Write(Safe(c.BloodRegenerationPerSecond,1e6f));
        w.Write(Safe(c.BloodLossRateMultiplier,1e6f));w.Write(Safe(c.MeasuredPressure,1e6f));
        WriteMix(w,c);
    }
    void WriteMix(BinaryWriter w,BloodContainer c){
        if(liquidIds==null)LoadLiquids();
        var mix=c.LiquidDistribution;
        if(mix.Count>128 || mix.Keys.Any(x=>!liquidIds.ContainsKey(x))){w.Write((byte)255);return;}
        w.Write((byte)mix.Count);
        foreach(var entry in mix){w.Write(liquidIds[entry.Key]);w.Write(Mathf.Max(0,Safe(entry.Value.Raw,1e6f)));}
    }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<BloodContainer,Dictionary<Liquid,float>> initialMix=
        new System.Runtime.CompilerServices.ConditionalWeakTable<BloodContainer,Dictionary<Liquid,float>>();
    static void CirculationStarted(CirculationBehaviour __instance){
        Dictionary<Liquid,float> values;
        if(!self || !self.Guest || !initialMix.TryGetValue(__instance,out values))return;
        initialMix.Remove(__instance);ApplyMix(__instance,values);
    }
    void ReadMix(BinaryReader r,BloodContainer c){
        int n=r.ReadByte();if(n==255)return;
        if(liquids==null)LoadLiquids();
        if(n>128)throw new InvalidDataException();
        var contents=new Dictionary<Liquid,float>();
        for(int j=0;j<n;j++){
            int index=r.ReadUInt16();float amount=Wire.Number(r,1e6f);
            if(index>=liquids.Length || amount<0 || contents.ContainsKey(liquids[index]))throw new InvalidDataException();
            contents.Add(liquids[index],amount);
        }
        if(!c)return;
        initialMix.Remove(c);initialMix.Add(c,contents);
        ApplyMix(c,contents);
    }
    static void ApplyMix(BloodContainer c,Dictionary<Liquid,float> contents){
        // Apply the host's contents without re-triggering injection effects.
        var mix=c.LiquidDistribution;
        foreach(var old in mix.Keys.Where(x=>!contents.ContainsKey(x)).ToArray())mix.Remove(old);
        foreach(var pair in contents){
            BloodContainer.RefFloat value;
            if(mix.TryGetValue(pair.Key,out value))value.Raw=pair.Value;
            else mix.Add(pair.Key,new BloodContainer.RefFloat(pair.Value));
        }
        c.ForceRecalculateTotalLiquidAmount();colourCached.SetValue(c,false);
    }
    static float Stat(BinaryReader r){return Wire.Number(r,1e6f);}
    void ReadLife(BinaryReader r,LimbBehaviour l){
        var c=l?l.CirculationBehaviour:null;var p=l?l.Person:null;
        ushort bruises=r.ReadUInt16(),bits=r.ReadUInt16();
        float regen=Stat(r),burn=Stat(r),strength=Stat(r),ratio=Stat(r),balance=Stat(r),heat=Stat(r);
        bool enabled=r.ReadBoolean();float speed=Stat(r),torque=Stat(r);
        int pose=r.ReadInt32(),active=r.ReadInt32();
        float rigidity=Stat(r),adrenaline=Stat(r),beat=Stat(r),seizure=Stat(r),walk=Stat(r),damage=Stat(r);
        if(r.ReadBoolean()){
            byte points=r.ReadByte();ushort stabs=r.ReadUInt16(),shots=r.ReadUInt16();
            float artificial=Stat(r),replenish=Stat(r),loss=Stat(r),pressure=Stat(r);
            ReadMix(r,c);
            if(c){
                c.BleedingPointCount=points;c.StabWoundCount=stabs;c.GunshotWoundCount=shots;
                c.ArtificialHeartbeat=artificial;c.BloodRegenerationPerSecond=replenish;
                c.BloodLossRateMultiplier=loss;c.MeasuredPressure=pressure;
                c.IsDisconnected=(bits&32)!=0;c.ImmuneToDamage=(bits&64)!=0;
            }
        }
        if(!l)return;
        l.BruiseCount=bruises;l.Frozen=(bits&1)!=0;l.LungsPunctured=(bits&2)!=0;
        l.IsZombie=(bits&4)!=0;l.ImmuneToDamage=(bits&8)!=0;l.IsActiveInCurrentPose=(bits&16)!=0;
        l.HasBrain=(bits&256)!=0;l.HasLungs=(bits&512)!=0;
        l.RegenerationSpeed=regen;l.RegenerateBurnProgressSpeed=burn;l.BaseStrength=strength;
        l.BloodMuscleStrengthRatio=ratio;l.BalanceMuscleMovement=balance;l.BodyTemperature=heat;
        if(l.Joint){
            l.Joint.enabled=(bits&1024)!=0;l.Joint.useMotor=enabled;
            l.Joint.motor=new JointMotor2D{motorSpeed=speed,maxMotorTorque=Mathf.Max(0,torque)};
        }
        if(p){
            p.Braindead=(bits&128)!=0;p.GlobalRigidityMultiplier=rigidity;p.AdrenalineLevel=adrenaline;
            p.Heartbeat=beat;p.SeizureTime=seizure;p.DesiredWalkingDirection=walk;p.BrainDamagedTime=damage;
            if(p.Poses!=null){
                if(pose>=-1 && pose<p.Poses.Count)p.OverridePoseIndex=pose;
                if(active>=0 && active<p.Poses.Count)p.ActivePose=p.Poses[active];
            }
        }
    }
}
}
