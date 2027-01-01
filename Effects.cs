using System;
using System.IO;
using System.Linq;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    class Effects {
        public SpriteRenderer[] sprites;
        public SpriteRenderer[] extra;
        
        public ParticleSystem[] more;
        public byte[] lastExtra,deferred;
        public uint extraSeq;
        public float extraDue;
        public int created=Time.frameCount;
        public ParticleSystem[] particles;
        public float[] lastTime;
        public byte[] particleCycle;
        public System.Collections.Generic.Dictionary<string,AudioClip> clipsByName;
        public AudioSource[] sounds;
        public Light[] lamps;
        public CosmeticRotationBehaviour[] wheels;
        public Animator[] anim;
        public TrivialAnimationBehaviour[] clips;
        public Animation[] legacy;
        public Transform[] rotors;
        public float[] angles;
        public float intensity;
        public JetEngineBehaviour jet;
        public uint seq;
        public byte[] previous;
        public float repeat,poll;
        public bool simple;
        public static Effects Cache(GameObject go){

            var e=new Effects();
            e.jet=go.GetComponentInChildren<JetEngineBehaviour>(true);
            var particles=go.GetComponentsInChildren<ParticleSystem>(true);
            e.particles=particles.Length<=16?particles:particles.Take(16).ToArray();
            e.lastTime=new float[e.particles.Length];
            e.particleCycle=new byte[e.particles.Length];
            e.lamps=go.GetComponentsInChildren<Light>(true).Take(8).ToArray();
            e.sounds=go.GetComponentsInChildren<AudioSource>(true).Take(16).ToArray();
            e.wheels=go.GetComponentsInChildren<CosmeticRotationBehaviour>(true).Take(8).ToArray();
            e.anim=go.GetComponentsInChildren<Animator>(true).Take(4).ToArray();
            var sprites=go.GetComponentsInChildren<SpriteRenderer>(true);
            e.sprites=sprites.Length<=24?sprites:sprites.Take(24).ToArray();
            
            e.extra=sprites.Skip(24).Take(120).ToArray();
            e.more=particles.Skip(16).Take(48).ToArray();
            e.clips=go.GetComponentsInChildren<TrivialAnimationBehaviour>(true).Take(12).ToArray();
            e.legacy=go.GetComponentsInChildren<Animation>(true).Take(4).ToArray();
            e.rotors=e.sprites.Where(x=>x.transform!=go.transform && !x.GetComponent<Rigidbody2D>()).Select(x=>x.transform).Distinct().Take(12).ToArray();
            e.angles=new float[e.rotors.Length];
            e.simple=e.lamps.Length+e.anim.Length+e.particles.Length+e.clips.Length+e.legacy.Length+e.rotors.Length+e.wheels.Length==0 &&
                !e.jet && e.sprites.Length<=1 && !e.sounds.Any(x=>x && x.loop);
            return e;
        }
    }
    static readonly System.Reflection.FieldInfo spinField=HarmonyLib.AccessTools.Field(typeof(MinigunBehaviour),"rotation");
    static readonly System.Reflection.FieldInfo sawField=HarmonyLib.AccessTools.Field(typeof(ChainsawBehaviour),"rotationSpeed");
    float nextEffects;
    uint effectSerial;
    void PublishEffects(){
        PublishTraces();PublishStreams();
        if(Now<nextEffects)return;
        nextEffects=Now+.05f;
        WriteEffects(null,world.Values);
    }
    // A joining peer gets a full visual state without consuming other peers' deltas.
    void WriteEffects(Peer target,System.Collections.Generic.IEnumerable<Item> items){
        WriteDevices(target,items);
        if(++effectSerial==0)++effectSerial;
        using(var batch=new MemoryStream())using(var output=new BinaryWriter(batch)){
        using(var ms=new MemoryStream(768))using(var w=new BinaryWriter(ms))
        foreach(var item in items){
            var e=item.fx;if(e==null || !item.root)continue;
            if(target==null)PublishMarks(item);
            if(target==null && count>120 && e.simple && item.devices.Length==0){
                if(e.poll>Now && e.repeat>Now)continue;
                e.poll=Now+(count>500 && item.parts.Length==1 && Resting(item.parts[0])?.55f:.16f)+(item.id%7)*.011f;
            }
            SendExtra(item,e,target);
            ms.SetLength(0);
            {
                w.Write(item.id);
                w.Write(item.minigun?Safe(Convert.ToSingle(spinField.GetValue(item.minigun)),1000000):0f);
                w.Write(item.saw?Safe(item.saw.CurrentSpeed,100000):0f);
                w.Write(item.sword && item.sword.SpellChargeGlow?Safe(item.sword.SpellChargeGlow.localScale.x,1000):0f);
                foreach(var d in item.devices)if(d.kind==6)Unit(w,d.target?d.Progress():0);
                Unit(w,e.jet && e.jet.PlasmaJet?e.jet.PlasmaJet.color.a:0);
                w.Write((byte)e.sprites.Length);
                foreach(var s in e.sprites){
                    w.Write(s && s.enabled && s.gameObject.activeInHierarchy && (item.asset.StartsWith("@") || s.transform.IsChildOf(item.root.transform)));
                    Color32 c=s?s.color:Color.clear;w.Write(c.r);w.Write(c.g);w.Write(c.b);w.Write(c.a);
                    w.Write(s?s.sortingOrder:0);
                }
                w.Write((byte)e.particles.Length);
                for(int i=0;i<e.particles.Length;i++){
                    var f=e.particles[i];
                    bool playing=f && f.gameObject.activeInHierarchy && f.isEmitting && f.emission.enabled;
                    if(target==null && playing && !f.main.loop && (e.lastTime[i]<0 || f.time<e.lastTime[i]))e.particleCycle[i]=(byte)((e.particleCycle[i]+1)&127);
                    if(target==null)e.lastTime[i]=playing?f.time:-1;
                    w.Write((byte)((playing?128:0)|e.particleCycle[i]));
                    w.Write(f?Safe(f.emission.rateOverTimeMultiplier,10000):0);
                    w.Write(f?Safe(f.main.startSpeedMultiplier,10000):0);
                }
                w.Write((byte)e.sounds.Length);
                foreach(var a in e.sounds){
                    bool loop=a && a.loop && a.clip && a.isPlaying;
                    w.Write(loop);Unit(w,a?a.volume:0);w.Write(a?Safe(a.pitch,3):1);
                }

                w.Write((byte)e.wheels.Length);
                foreach(var wheel in e.wheels){w.Write(wheel && wheel.ShouldRotate);w.Write(wheel?Safe(wheel.RotationSpeedTarget,100000):0);}
                w.Write((byte)e.anim.Length);
                foreach(var a in e.anim){
                    int layers=a && a.isActiveAndEnabled && a.runtimeAnimatorController?Math.Min(a.layerCount,5):0;
                    w.Write((byte)layers);
                    for(int i=0;i<layers;i++){
                        var state=a.GetCurrentAnimatorStateInfo(i);
                        w.Write(state.fullPathHash);w.Write(Safe(state.normalizedTime,100000));w.Write(Safe(a.speed,100));Unit(w,a.GetLayerWeight(i));
                    }
                }
                w.Write((byte)e.clips.Length);w.Write((byte)e.legacy.Length);w.Write((byte)e.rotors.Length);
                foreach(var clip in e.clips)w.Write(clip && clip.IsPlaying);
                foreach(var animation in e.legacy){
                    var state=animation?animation.Cast<AnimationState>().Take(128).FirstOrDefault(x=>x.enabled):null;
                    w.Write((byte)(state==null?255:animation.Cast<AnimationState>().TakeWhile(x=>x!=state).Count()));
                    if(state!=null){w.Write(Safe(state.normalizedTime,100000));w.Write(Safe(state.speed,100));}
                }
                foreach(var t in e.rotors)w.Write(t?t.localEulerAngles.z:0);
                WriteVisualTail(w,e);
                bool same=Wire.SameBytes(e.previous,ms.GetBuffer(),0,(int)ms.Length);
                if(target==null && same && e.repeat>Now)continue;
                var packet=same?e.previous:ms.ToArray();
                if(target==null){
                    e.repeat=Now+(same?RefreshVisual(item,1):.28f);
                    e.previous=packet;
                }
                if(batch.Length+packet.Length+18>Wire.MaxPacket){SendAnimations(batch,target);batch.SetLength(0);}
                Wire.WriteRecord(output,packet);
            }
        }
        SendAnimations(batch,target);
        }
    }
    void SendExtra(Item item,Effects e,Peer target){
        if(e.extra.Length+e.more.Length==0)return;
        using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
            w.Write(item.id);w.Write((byte)e.extra.Length);w.Write((byte)e.more.Length);
            foreach(var s in e.extra){
                w.Write(s && s.enabled && s.gameObject.activeInHierarchy);
                Color32 c=s?s.color:Color.clear;w.Write(c.r);w.Write(c.g);w.Write(c.b);w.Write(c.a);
            }
            foreach(var f in e.more)w.Write(f && f.isEmitting);
            var bytes=stream.ToArray();
            if(target!=null){
                Send(target,Op.Extra,x=>{x.Write(effectSerial);x.Write(bytes);});return;
            }
            bool sameExtra=e.lastExtra!=null && bytes.SequenceEqual(e.lastExtra);
            if(sameExtra && Now<e.extraDue)return;
            e.lastExtra=bytes;e.extraDue=Now+(sameExtra?RefreshVisual(item,2):.4f);
            All(Op.Extra,x=>{x.Write(effectSerial);x.Write(bytes);},true);
        }
    }
    void ReadExtra(BinaryReader r){
        uint seq=r.ReadUInt32();Item item;if(!world.TryGetValue(r.ReadInt32(),out item))return;
        var e=item.fx;if(!Wire.Newer(e.extraSeq,seq) || r.ReadByte()!=e.extra.Length || r.ReadByte()!=e.more.Length)return;
        e.extraSeq=seq;
        foreach(var s in e.extra){
            bool on=r.ReadBoolean();var c=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());
            if(s && (!s.GetComponent<PhysicalBehaviour>() || (on && c.a>0))){s.enabled=on;s.color=c;}
        }
        foreach(var f in e.more){
            bool on=r.ReadBoolean();if(!f || on==f.isEmitting)continue;
            if(on)f.Play(false);else f.Stop(false,ParticleSystemStopBehavior.StopEmitting);
        }
    }
    void SendAnimations(MemoryStream batch,Peer target){
        if(batch.Length>0)SendPacked(Op.Effect,effectSerial,batch,target);
    }
    void ReceiveEffects(BinaryReader r){
        uint seq=r.ReadUInt32();
        while(r.BaseStream.Position<r.BaseStream.Length){
            using(var record=new BinaryReader(new MemoryStream(Wire.ReadRecord(r))))ReadAnimation(seq,record);
        }
    }
    void ReadAnimation(uint seq,BinaryReader r){
        Item item;
        if(!world.TryGetValue(r.ReadInt32(),out item)||!item.root||item.fx==null)return;
        var e=item.fx;if(!Wire.Newer(e.seq,seq))return;e.seq=seq;
        if(e.created==Time.frameCount){
            r.BaseStream.Position=0;e.deferred=r.ReadBytes((int)r.BaseStream.Length);return;
        }
        e.deferred=null;
        float barrelSpin=Wire.Number(r,1000000);
        if(item.minigun)spinField.SetValue(item.minigun,barrelSpin);
        float speedSaw=Wire.Number(r,100000),glow=Wire.Number(r,1000);
        if(item.saw)sawField.SetValue(item.saw,speedSaw);
        if(item.sword && item.sword.SpellChargeGlow)item.sword.SpellChargeGlow.localScale=new Vector3(glow,glow,1);
        foreach(var d in item.devices)if(d.kind==6){
            d.progress=r.ReadByte()/255f;
            if(!d.pending && d.value==1)d.UpdateFlame(d.progress);
        }
        float jet=e.intensity=r.ReadByte()/255f;
        if(e.jet && e.jet.PlasmaJet && e.jet.Lighting)e.jet.SetVisualJetIntensity(jet);
        if(r.ReadByte()!=e.sprites.Length)return;
        for(int n=0;n<e.sprites.Length;n++){
            var s=e.sprites[n];
            bool visible=r.ReadBoolean();var color=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());int order=r.ReadInt32();
            if(!s)continue;
            if(visible && !s.gameObject.activeSelf && !s.GetComponent<Rigidbody2D>())s.gameObject.SetActive(true);
            if(!s.GetComponent<PhysicalBehaviour>() || (n>0 && item.bomb && !s.transform.Equals(item.root.transform))){s.enabled=visible;s.color=color;}
            else if(visible && color.a>0){s.enabled=true;s.color=color;}s.sortingOrder=order;
        }
        if(r.ReadByte()!=e.particles.Length)return;
        for(int i=0;i<e.particles.Length;i++){
            var f=e.particles[i];
            byte flags=r.ReadByte();bool play=(flags&128)!=0;
            bool restart=e.particleCycle[i]!=(flags&127);
            e.particleCycle[i]=(byte)(flags&127);
            float rate=Wire.Number(r),speed=Wire.Number(r);if(!f)continue;
            if(play){
                if(!f.gameObject.activeSelf)f.gameObject.SetActive(true);
                var emission=f.emission;emission.enabled=true;emission.rateOverTimeMultiplier=Mathf.Max(0,rate);
                var main=f.main;main.startSpeedMultiplier=speed;
                if(restart && !main.loop)f.Stop(false,ParticleSystemStopBehavior.StopEmitting);
                if((restart || (main.loop?!f.isEmitting:!f.isPlaying)) && f.gameObject.activeInHierarchy)f.Play(false);
            }else if(f.isPlaying)f.Stop(false,ParticleSystemStopBehavior.StopEmitting);
        }
        if(r.ReadByte()!=e.sounds.Length)return;
        foreach(var a in e.sounds){
            bool playing=r.ReadBoolean();float volume=r.ReadByte()/255f,pitch=Wire.Number(r,3);
            if(!a || !a.gameObject.activeInHierarchy)continue;
            if(playing && item.minigun && a==item.minigun.RattleAudioSource){if(a.clip!=item.minigun.BarrelLoop)a.clip=item.minigun.BarrelLoop;a.loop=true;}
            if(!a.loop || !a.clip)continue;
            if(playing && !a.enabled)a.enabled=true;
            a.volume=volume;a.pitch=pitch;if(playing && !a.isPlaying)a.Play();else if(!playing && a.isPlaying)a.Stop();
        }
        if(r.ReadByte()!=e.wheels.Length)return;
        foreach(var wheel in e.wheels){
            bool spin=r.ReadBoolean();float speed=Wire.Number(r,100000);
            if(wheel){wheel.ShouldRotate=spin;wheel.RotationSpeedTarget=speed;}
        }
        if(r.ReadByte()!=e.anim.Length)return;
        foreach(var a in e.anim){
            int layers=r.ReadByte();if(layers>5)return;
            if(layers>0 && a && !a.isActiveAndEnabled && !a.GetComponent<Rigidbody2D>()){a.gameObject.SetActive(true);a.enabled=true;}
            for(int i=0;i<layers;i++){
                int hash=r.ReadInt32();float time=Wire.Number(r,100000),speed=Wire.Number(r,100),weight=r.ReadByte()/255f;
                if(hash!=0 && a && a.isActiveAndEnabled && a.runtimeAnimatorController && i<a.layerCount && a.HasState(i,hash)){
                    a.speed=Mathf.Max(0,speed);if(i>0)a.SetLayerWeight(i,weight);
                    var state=a.GetCurrentAnimatorStateInfo(i);
                    if(state.fullPathHash!=hash || Mathf.Abs(state.normalizedTime-time)>.08f)a.Play(hash,i,time);
                }
            }
        }
        if(r.ReadByte()!=e.clips.Length || r.ReadByte()!=e.legacy.Length || r.ReadByte()!=e.rotors.Length)return;
        foreach(var clip in e.clips){
            bool play=r.ReadBoolean();if(!clip || !clip.isActiveAndEnabled || clip.IsPlaying==play)continue;
            if(play)clip.Play();else clip.Stop();
        }
        foreach(var animation in e.legacy){
            int i=r.ReadByte();if(i==255){if(animation && animation.isPlaying)animation.Stop();continue;}
            float time=Wire.Number(r,100000),speed=Wire.Number(r,100);
            if(!animation || !animation.isActiveAndEnabled)continue;
            var state=animation.Cast<AnimationState>().ElementAtOrDefault(i);if(state==null)continue;
            if(!state.enabled)animation.Play(state.name);
            state.speed=speed;state.normalizedTime=time;
        }
        for(int i=0;i<e.angles.Length;i++)e.angles[i]=Wire.Number(r,361);
        if(r.BaseStream.Position<r.BaseStream.Length)ReadVisualTail(r,item,e);
    }
    void RefreshAnimations(){
        foreach(var item in world.Values){
            foreach(var d in item.devices)if(d.pending && Time.frameCount>d.received)d.Apply();
            var e=item.fx;if(e==null || e.seq==0)continue;
            if(e.deferred!=null && e.created!=Time.frameCount){
                uint seq=e.seq;e.seq=0;
                using(var reader=new BinaryReader(new MemoryStream(e.deferred)))ReadAnimation(seq,reader);
            }
            if(e.deferred!=null)continue;
            foreach(var device in item.devices)if(device.kind==4 && device.target && !device.pending){
                var rotor=(RotorBehaviour)device.target;
                if(rotor.ActiveLight)rotor.ActiveLight.enabled=device.value==1;
            }
            if(e.jet && e.jet.PlasmaJet && e.jet.Lighting)e.jet.SetVisualJetIntensity(e.intensity);
            for(int i=0;i<e.rotors.Length;i++){
                var t=e.rotors[i];if(!t)continue;
                var angles=t.localEulerAngles;angles.z=Mathf.LerpAngle(angles.z,e.angles[i],1-Mathf.Exp(-45*Time.unscaledDeltaTime));t.localEulerAngles=angles;
            }
        }
    }
}
}
