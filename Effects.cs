using System;
using System.IO;
using System.Linq;
using UnityEngine;
namespace PlayLink {
public sealed partial class Link {
    class Effects {
        public SpriteRenderer[] sprites;
        public ParticleSystem[] particles;
        public AudioSource[] sounds;
        public CosmeticRotationBehaviour[] wheels;
        public Animator[] anim;
        public JetEngineBehaviour jet;
        public uint seq;
        public byte[] previous;
        public float repeat;
        public static Effects Cache(GameObject go){
            if(go.GetComponentInChildren<PersonBehaviour>(true))return null;
            var e=new Effects();
            e.jet=go.GetComponentInChildren<JetEngineBehaviour>(true);
            e.particles=go.GetComponentsInChildren<ParticleSystem>(true).Take(16).ToArray();
            e.sounds=go.GetComponentsInChildren<AudioSource>(true).Take(16).ToArray();
            e.wheels=go.GetComponentsInChildren<CosmeticRotationBehaviour>(true).Take(8).ToArray();
            e.anim=go.GetComponentsInChildren<Animator>(true).Take(4).ToArray();
            e.sprites=go.GetComponentsInChildren<SpriteRenderer>(true).Take(24).ToArray();
            return e;
        }
    }
    float nextEffects;
    uint effectSerial;
    void PublishEffects(){
        if(Now<nextEffects)return;
        ++effectSerial;nextEffects=Now+.09f;
        foreach(var item in world.Values){
            var e=item.fx;if(e==null || !item.root)continue;
            using(var ms=new MemoryStream())
            using(var w=new BinaryWriter(ms)){
                w.Write(item.id);
                Unit(w,e.jet && e.jet.PlasmaJet?e.jet.PlasmaJet.color.a:0);
                w.Write((byte)e.sprites.Length);
                foreach(var s in e.sprites){
                    w.Write(s && s.enabled && s.gameObject.activeInHierarchy);
                    Color32 c=s?s.color:Color.clear;w.Write(c.r);w.Write(c.g);w.Write(c.b);w.Write(c.a);
                    w.Write(s?s.sortingOrder:0);
                }
                w.Write((byte)e.particles.Length);
                foreach(var f in e.particles){
                    w.Write(f && f.isPlaying && f.gameObject.activeInHierarchy && f.emission.enabled);
                    w.Write(f?Safe(f.emission.rateOverTimeMultiplier,10000):0);
                    w.Write(f?Safe(f.main.startSpeedMultiplier,10000):0);
                }
                w.Write((byte)e.sounds.Length);
                foreach(var a in e.sounds){
                    w.Write(a && a.loop && a.isPlaying);Unit(w,a?a.volume:0);w.Write(a?Safe(a.pitch,3):1);
                }
                w.Write((byte)e.wheels.Length);
                foreach(var wheel in e.wheels){w.Write(wheel && wheel.ShouldRotate);w.Write(wheel?Safe(wheel.RotationSpeedTarget,100000):0);}
                w.Write((byte)e.anim.Length);
                foreach(var a in e.anim){
                    var state=a && a.isActiveAndEnabled && a.runtimeAnimatorController && a.layerCount>0?a.GetCurrentAnimatorStateInfo(0):default(AnimatorStateInfo);
                    w.Write(state.fullPathHash);w.Write(Safe(state.normalizedTime,100000));w.Write(a?Safe(a.speed,100):0);
                }
                var packet=ms.ToArray();
                if(e.previous!=null && e.repeat>Now && packet.SequenceEqual(e.previous))continue;
                e.previous=packet;e.repeat=Now+1.2f;
                All(Op.Effect,x=>{x.Write(effectSerial);x.Write(packet);},true);
            }
        }
    }
    void ReceiveEffects(BinaryReader r){
        uint seq=r.ReadUInt32();Item item;
        if(!world.TryGetValue(r.ReadInt32(),out item)||!item.root||item.fx==null)return;
        var e=item.fx;if(!Wire.Newer(e.seq,seq))return;e.seq=seq;
        float jet=r.ReadByte()/255f;
        if(e.jet && e.jet.PlasmaJet && e.jet.Lighting)e.jet.SetVisualJetIntensity(jet);
        if(r.ReadByte()!=e.sprites.Length)return;
        foreach(var s in e.sprites){
            bool visible=r.ReadBoolean();var color=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());int order=r.ReadInt32();
            if(!s)continue;
            if(visible && !s.gameObject.activeSelf && !s.GetComponent<Rigidbody2D>())s.gameObject.SetActive(true);
            s.enabled=visible;s.color=color;s.sortingOrder=order;
        }
        if(r.ReadByte()!=e.particles.Length)return;
        foreach(var f in e.particles){
            bool play=r.ReadBoolean();float rate=Wire.Number(r),speed=Wire.Number(r);if(!f)continue;
            if(play){
                if(!f.gameObject.activeSelf)f.gameObject.SetActive(true);
                var emission=f.emission;emission.enabled=true;emission.rateOverTimeMultiplier=Mathf.Max(0,rate);
                var main=f.main;main.startSpeedMultiplier=speed;
                if(!f.isPlaying && f.gameObject.activeInHierarchy)f.Play(false);
            }else if(f.isPlaying)f.Stop(false,ParticleSystemStopBehavior.StopEmitting);
        }
        if(r.ReadByte()!=e.sounds.Length)return;
        foreach(var a in e.sounds){
            bool playing=r.ReadBoolean();float volume=r.ReadByte()/255f,pitch=Wire.Number(r,3);
            if(!a || !a.loop || !a.clip || !a.isActiveAndEnabled)continue;
            a.volume=volume;a.pitch=pitch;if(playing && !a.isPlaying)a.Play();else if(!playing && a.isPlaying)a.Stop();
        }
        if(r.ReadByte()!=e.wheels.Length)return;
        foreach(var wheel in e.wheels){
            bool spin=r.ReadBoolean();float speed=Wire.Number(r,100000);
            if(wheel){wheel.ShouldRotate=spin;wheel.RotationSpeedTarget=speed;}
        }
        if(r.ReadByte()!=e.anim.Length)return;
        foreach(var a in e.anim){
            int hash=r.ReadInt32();float time=Wire.Number(r,100000),speed=Wire.Number(r,100);
            if(hash!=0 && a && a.runtimeAnimatorController && a.isActiveAndEnabled && a.HasState(0,hash)){
                a.speed=Mathf.Max(0,speed);var v=a.GetCurrentAnimatorStateInfo(0);
                if(v.fullPathHash!=hash || Mathf.Abs(v.normalizedTime-time)>.16f)a.Play(hash,0,time);
            }
        }
    }
}
}
