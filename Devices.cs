using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using HarmonyLib;

namespace PPGO {
public sealed partial class Link {
    readonly System.Collections.Generic.HashSet<MonoBehaviour> replicas=new System.Collections.Generic.HashSet<MonoBehaviour>();
    void PatchDevices(){
        foreach(var type in new[]{typeof(ThrusterbedBehaviour),typeof(IonThrusterBehaviour),typeof(HoverThrusterBehaviour),
            typeof(JetEngineBehaviour),typeof(FanBehaviour),typeof(GeneratorBehaviour),typeof(BoatMotorBehaviour),typeof(CarBehaviour),
            typeof(CentrifugeBehaviour),typeof(DetectorBehaviour),typeof(EnergySwordBehaviour),typeof(GyrostabiliserBehaviour),typeof(HeatingElementBehaviour),typeof(HoverboxBehaviour),typeof(HovercarBehaviour),typeof(ImmobilityFieldBehaviour),typeof(IndustrialGyrostabiliserBehaviour),typeof(MagnetBehaviour),typeof(PistonBehaviour),typeof(TeslaCoilBehaviour)}){
            EffectHook(type,"FixedUpdate","SimulateDevice");
        }
    }
    static bool SimulateDevice(MonoBehaviour __instance){
        return !self || !self.Guest || !self.replicas.Contains(__instance);
    }
    // IDs and methods are local constants. Peers only send a state or a variant index.
    class Device {
        public MonoBehaviour target;
        public byte kind;
        public FieldInfo field,variants;
        public MethodInfo refresh;
        public bool sent,pending;
        public int value,received;
        public float progress,speed;
        static readonly FieldInfo elapsed=AccessTools.Field(typeof(ThrusterbedBehaviour),"time");
        static readonly MethodInfo flame=AccessTools.Method(typeof(ThrusterbedBehaviour),"UpdateParticleSystem");
        public float Progress(){return Mathf.Clamp01((float)elapsed.GetValue(target));}
        public void UpdateFlame(float time){
            var thruster=target as ThrusterbedBehaviour;
            if(thruster && thruster.effect && thruster.StartupStrengthCurve!=null)
                flame.Invoke(target,new object[]{thruster.StartupStrengthCurve.Evaluate(time)});
        }
        public static Device Bind(MonoBehaviour c){
            if(!c)return null;
            var t=c.GetType();
            byte k;string method=null,array=null;
            if(t==typeof(RandomSpriteBehaviour)){k=1;array="sprites";method="SetSpriteToIndex";}
            else if(t==typeof(RandomCarTextureBehaviour)){k=2;array="Textures";method="SetSpritesToIndex";}
            else if(t==typeof(RandomNewCarSpriteBehaviour)){k=3;array="Sprites";method="Set";}
            else if(t==typeof(RotorBehaviour))k=4;
            else if(t==typeof(MotorisedHingeBehaviour))k=5;
            else if(t==typeof(ThrusterbedBehaviour)){k=6;method="UpdateActivated";}
            else if(t==typeof(IonThrusterBehaviour)){k=7;method="UpdateEffectState";}
            else if(t==typeof(HoverThrusterBehaviour)){k=8;method="UpdateActivation";}
            else if(t==typeof(JetEngineBehaviour))k=9;
            else if(t==typeof(LEDBulbBehaviour)){k=10;method="UpdateActivation";}
            else if(t==typeof(CathodeLightBehaviour)){k=11;method="UpdateActivation";}
            else if(t==typeof(SingleFloodlightBehaviour)){k=12;method="UpdateActivation";}
            else if(t==typeof(FanBehaviour)){k=13;method="UpdateActivated";}
            else if(t==typeof(GeneratorBehaviour)){k=14;method="UpdateActivation";}
            else if(t==typeof(CarBehaviour)){k=15;method="UpdateActivated";}
            else if(t==typeof(BoatMotorBehaviour))k=16;
            else if(t==typeof(BulbBehaviour))k=17;
            else if(t==typeof(SirenBehaviour))k=18;
            else if(t==typeof(ActivationToggleBehaviour)){k=19;method="UpdateActivation";}
            else if(t==typeof(CentrifugeBehaviour)){k=20;method="UpdateActivation";}
            else if(t==typeof(DetectorBehaviour)){k=21;method="UpdateActivated";}
            else if(t==typeof(EnergySwordBehaviour)){k=22;}
            else if(t==typeof(GyrostabiliserBehaviour)){k=23;}
            else if(t==typeof(HeatingElementBehaviour)){k=24;}
            else if(t==typeof(HoverboxBehaviour)){k=25;}
            else if(t==typeof(HovercarBehaviour)){k=26;}
            else if(t==typeof(ImmobilityFieldBehaviour)){k=27;method="UpdateActivation";}
            else if(t==typeof(IndustrialGyrostabiliserBehaviour)){k=28;}
            else if(t==typeof(LaserBehaviour)){k=29;method="UpdateActivation";}
            else if(t==typeof(MagnetBehaviour)){k=30;method="UpdateActivated";}
            else if(t==typeof(ParticleMachineBehaviour)){k=31;method="UpdateActivation";}
            else if(t==typeof(PistonBehaviour)){k=32;}
            else if(t==typeof(PointerBehaviour)){k=33;method="UpdateLight";}
            else if(t==typeof(SpeedometerBehaviour)){k=34;method="UpdateActivation";}
            else if(t==typeof(TelevisionBehaviour)){k=35;method="UpdateActivation";}
            else if(t==typeof(TeslaCoilBehaviour)){k=36;method="UpdateBolts";}
            else if(t==typeof(ThermometerBehaviour)){k=37;method="UpdateActivation";}
            else if(t==typeof(HeartMonitorBehaviour)){k=38;method="UpdateActivation";}
            else if(t==typeof(CardiopulmonaryBypassMachineBehaviour)){k=39;method="UpdateActivation";}
            else if(t==typeof(MetronomeBehaviour)){k=40;method="UpdateActivation";}
            else return null;
            var d=new Device{target=c,kind=k,field=AccessTools.Field(t,k==3?"CurrentIndex":k<3?"chosenIndex":"Activated")};
            if(array!=null)d.variants=AccessTools.Field(t,array);
            if(method!=null)d.refresh=AccessTools.Method(t,method,k==3?new[]{typeof(int)}:Type.EmptyTypes);
            return d.field==null || (array!=null && d.variants==null) || (method!=null && d.refresh==null)?null:d;
        }
        public int Read(){return kind<=3?(int)field.GetValue(target):((bool)field.GetValue(target)?1:0);}
        public void Apply(){
            pending=false;if(!target)return;
            if(kind<=3){
                var a=variants.GetValue(target) as Array;
                if(a==null || value<0 || value>=a.Length)return;
                if(kind==3)refresh.Invoke(target,new object[]{value});
                else{field.SetValue(target,value);refresh.Invoke(target,null);}
                return;
            }
            bool active=value==1;
            if(Read()!=value){
                field.SetValue(target,active);
                if(kind==22)AccessTools.Method(typeof(EnergySwordBehaviour),"SetActivation").Invoke(target,new object[]{false});
                if(refresh!=null)refresh.Invoke(target,null);
            }
            if(active && kind==6)UpdateFlame(progress);
            var light=kind==4?((RotorBehaviour)target).ActiveLight:kind==5?((MotorisedHingeBehaviour)target).ActiveLight:null;
            if(light)light.enabled=active;
        }
    }
    void BindDevices(Item item){
        BindStreams(item);
        var scripts=item.root.GetComponentsInChildren<MonoBehaviour>(true);item.parameters=BindOptions(scripts);
        item.devices=scripts.Select(Device.Bind).Where(d=>d!=null).Take(64).ToArray();
        item.bomb=item.root.GetComponentInChildren<ExplosiveBehaviour>(true);
        audioOwners[item.root]=item;
        item.minigun=item.root.GetComponentInChildren<MinigunBehaviour>(true);
        item.saw=item.root.GetComponentInChildren<ChainsawBehaviour>(true);
        item.sword=item.root.GetComponentInChildren<ExcaliburBehaviour>(true);
        item.guns=item.root.GetComponentsInChildren<FirearmBehaviour>(true).Take(128).ToArray();
        item.shots=new UnityEngine.Events.UnityAction[item.guns.Length];
        foreach(var gun in item.guns)if(!gun.Phys)gun.Phys=gun.GetComponentInParent<PhysicalBehaviour>();
        if(!host){foreach(var d in item.devices)replicas.Add(d.target);return;}
        var bomb=item.bomb;
        if(bomb && (bomb.VFXOverride || bomb.UnderwaterVFXOverride)){
            if(bomb.OnExplode==null)bomb.OnExplode=new UnityEngine.Events.UnityEvent();
            item.blast=()=>{
                if(!bomb)return;
                var pos=bomb.transform.position;
                bool wet=WaterBehaviour.IsPointUnderWater(pos);
                if(wet?bomb.UnderwaterVFXOverride:bomb.VFXOverride)Burst((byte)(wet?7:5),pos,Vector2.zero,item.id);
            };
            bomb.OnExplode.AddListener(item.blast);
        }
        for(int i=0;i<item.guns.Length;i++){
            int slot=i;var gun=item.guns[i];
            if(gun.OnFire==null)gun.OnFire=new UnityEngine.Events.UnityEvent();
            item.shots[i]=()=>{if(gun)Burst(6,gun.BarrelPosition,gun.BarrelDirection,item.id,slot);};
            gun.OnFire.AddListener(item.shots[i]);
        }
    }
    void DetachDevices(Item item){
        beams.Remove(item.id);
        foreach(var d in item.devices)replicas.Remove(d.target);
        if(item.bomb && item.blast!=null)item.bomb.OnExplode.RemoveListener(item.blast);
        audioOwners.Remove(item.root);
        for(int i=0;i<item.guns.Length;i++)if(item.guns[i] && item.shots[i]!=null)item.guns[i].OnFire.RemoveListener(item.shots[i]);
    }
    void WriteDevices(Peer target,System.Collections.Generic.IEnumerable<Item> items){
        foreach(var item in items){
            if(!item.root)continue;
            for(int i=0;i<item.devices.Length;i++){
                var d=item.devices[i];if(!d.target)continue;
                int v=d.Read();float speed=d.kind==4?Safe(((RotorBehaviour)d.target).Speed,10000):0;
                if(target==null){
                    if(d.sent && v==d.value && speed==d.speed)continue;
                    d.sent=true;d.speed=speed;d.value=v;
                }
                byte slot=(byte)i;
                Action<BinaryWriter> write=w=>{w.Write(item.id);w.Write(slot);w.Write(d.kind);w.Write(v);if(d.kind==4)w.Write(speed);};
                if(target!=null)Send(target,Op.Device,write);else All(Op.Device,write);
            }
        }
    }
    void ReceiveDevice(BinaryReader r){
        Item item;if(!world.TryGetValue(r.ReadInt32(),out item))return;
        int i=r.ReadByte();if(i>=128){ReadParameter(item,i-128,r);return;}if(i>=item.devices.Length)return;
        var d=item.devices[i];if(d.kind!=r.ReadByte())return;
        int v=r.ReadInt32();if(d.kind>3 && (uint)v>1)return;
        // Unity Start can randomise a replica after its creation packet.
        if(d.kind==4 && d.target)((RotorBehaviour)d.target).Speed=Wire.Number(r,10000);d.value=v;d.pending=true;d.received=Time.frameCount;
    }
}
}
