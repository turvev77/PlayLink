using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    sealed class Option {
        public FieldInfo field;public float lo,hi;public bool editable;
        public Option(Type type,string name,float min,float max,bool edit=true){
            field=type.GetField(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
            lo=min;hi=max;editable=edit;
        }
        public float Clamp(float v){return Mathf.Clamp(Safe(v,1e6f),lo,hi);}
        public object Value(float v){
            if(field.FieldType==typeof(bool))return v>.5f;
            if(field.FieldType==typeof(int))return Mathf.RoundToInt(v);
            return v;
        }
    }
    static readonly Option[] options={
        new Option(typeof(RotorBehaviour),"Speed",-10000,10000),
        new Option(typeof(MotorisedHingeBehaviour),"Speed",-10000,10000),
        new Option(typeof(MotorisedHingeBehaviour),"Force",0,1e6f),
        new Option(typeof(MotorisedHingeBehaviour),"Delta",-360,360),
        new Option(typeof(PistonBehaviour),"MotorSpeedMutliplier",-1000,1000),
        new Option(typeof(PistonBehaviour),"CorrectionSpeedMultiplier",0,1000),
        new Option(typeof(ThrusterbedBehaviour),"ThrustingForce",-1e6f,1e6f),
        new Option(typeof(GeneratorBehaviour),"TargetCharge",-1e6f,1e6f),
        new Option(typeof(HeatingElementBehaviour),"TargetTemperature",-273.15f,1e6f),
        new Option(typeof(MetronomeBehaviour),"TempoModifier",0,1000),
        new Option(typeof(LagboxBehaviour),"DelayModifier",0,10000),
        new Option(typeof(GateBehaviour),"Threshold",-1e6f,1e6f),
        new Option(typeof(GateBehaviour),"DoubleTrigger",0,1),
        new Option(typeof(CounterBehaviour),"ResetValue",-100000,100000),
        new Option(typeof(CounterBehaviour),"CurrentCounter",-100000,100000,false),
        new Option(typeof(MetronomeBehaviour),"animationTimer",0,10000,false),
        new Option(typeof(LagboxBehaviour),"t",0,10000,false),
        new Option(typeof(LagboxBehaviour),"isBusy",0,1,false)
    };
    sealed class Parameter {
        public MonoBehaviour target;public byte key;public bool known;public float last;
        public float Get(){var opt=options[key];return opt.Clamp(Convert.ToSingle(opt.field.GetValue(target)));}
        public void Set(float v){
            var opt=options[key];opt.field.SetValue(target,opt.Value(opt.Clamp(v)));last=Get();known=true;
            var counter=target as CounterBehaviour;
            if(counter && counter.NixieTubeBehaviour)counter.NixieTubeBehaviour.SetValue(counter.CurrentCounter);
        }
    }
    static Parameter[] BindOptions(MonoBehaviour[] scripts){
        var result=new List<Parameter>();
        foreach(var c in scripts)if(c){
            var type=c.GetType();
            for(byte k=0;k<options.Length;k++){
                var f=options[k].field;
                if(f!=null && (f.DeclaringType==type || (type==typeof(TimedGateBehaviour) && f.DeclaringType==typeof(LagboxBehaviour))))
                    result.Add(new Parameter{target=c,key=k});
                if(result.Count==120)return result.ToArray();
            }
        }
        return result.ToArray();
    }
    static void WriteOptions(BinaryWriter w,Type t,IDictionary fields){
        for(byte k=0;k<options.Length;k++){
            var f=options[k].field;
            if(f!=null && f.DeclaringType.IsAssignableFrom(t) && fields[f.Name]!=null && k<15){
                w.Write(k);w.Write(options[k].Clamp(Convert.ToSingle(fields[f.Name])));
            }
        }
        w.Write((byte)255);
    }
    static void ReadOptions(BinaryReader r,Type t,IDictionary fields){
        int last=-1;
        for(int k=r.ReadByte();k!=255;k=r.ReadByte()){
            if(k<=last || k>=15 || options[k].field==null || !options[k].field.DeclaringType.IsAssignableFrom(t))throw new InvalidDataException();
            var o=options[k];fields[o.field.Name]=o.Value(o.Clamp(Wire.Number(r,1e6f)));last=k;
        }
    }
    float nextOption;
    void PollOptions(Peer target){
        if(target==null){if(Now<nextOption)return;nextOption=Now+.15f;}
        foreach(var item in world.Values)for(int j=0;j<item.parameters.Length;j++){
            var v=item.parameters[j];if(!v.target)continue;
            if(!host && (!v.known || !options[v.key].editable))continue;
            float x=v.Get();if(target==null && v.known && x==v.last)continue;
            byte slot=(byte)(128+j);
            Action<BinaryWriter> write=w=>{w.Write(item.id);w.Write(slot);w.Write(v.key);w.Write(x);};
            if(target!=null)Send(target,Op.Device,write);
            else if(host){v.last=x;v.known=true;All(Op.Device,write);}
            else if(peers[0].edit && peers[0].ready && Send(peers[0],Op.Device,write))v.last=x;
            else v.Set(v.last);
        }
    }
    void ReadParameter(Item item,int i,BinaryReader r){
        if(i>=item.parameters.Length)return;
        var v=item.parameters[i];if(!v.target || r.ReadByte()!=v.key || (host && !options[v.key].editable))return;
        v.Set(Wire.Number(r,1e6f));if(host)v.known=false;
    }
    static void WriteLayer(BinaryWriter w,PhysicalBehaviour p){
        var group=p?p.SortingGroup:null;var sprite=p?p.spriteRenderer:null;
        w.Write(group?group.sortingLayerID:sprite?sprite.sortingLayerID:0);
        w.Write((short)(group?group.sortingOrder:sprite?sprite.sortingOrder:0));
        int layer=p?p.gameObject.layer:0;w.Write((byte)(layer==9 || layer==10?layer:0));
    }
    static void ReadLayer(PhysicalBehaviour p,int layer,int order,int collision,bool fromGuest){
        if(!p)return;
        if(!fromGuest && (collision==9 || collision==10) && p.gameObject.layer!=collision && (p.gameObject.layer==9 || p.gameObject.layer==10))
            Utils.SetLayer(p.gameObject,collision,true);
        if(!SortingLayer.IsValid(layer))return;
        if(fromGuest)Utils.GetOrAddComponent<SerialisedLayerBehaviour>(p.gameObject).SetOrder(layer,order);
        else if(p.SortingGroup){p.SortingGroup.sortingLayerID=layer;p.SortingGroup.sortingOrder=order;}
        else if(p.spriteRenderer){p.spriteRenderer.sortingLayerID=layer;p.spriteRenderer.sortingOrder=order;}
    }
    static void EditedLayer(SerialisedLayerBehaviour __instance){
        if(!self || !self.Guest || !LayerEditorController.Instance || !LayerEditorController.Instance.IsOpen || !self.peers[0].edit)return;
        var p=__instance.GetComponent<PhysicalBehaviour>();int id,i;
        if(p && self.Address(p.rigidbody,out id,out i))self.Send(self.peers[0],Op.Device,w=>{
            w.Write(id);w.Write((byte)255);w.Write((byte)i);WriteLayer(w,p);
        });
    }
    void GuestOption(BinaryReader r){
        Item item;if(!world.TryGetValue(r.ReadInt32(),out item))return;
        int slot=r.ReadByte();if(slot==255){
            int index=r.ReadByte();if(index>=item.parts.Length)return;
            var body=item.parts[index];ReadLayer(body.phys,r.ReadInt32(),r.ReadInt16(),r.ReadByte(),true);body.detailDue=0;return;
        }
        if(slot>=128)ReadParameter(item,slot-128,r);
    }
}
}
