using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    // Network data can only describe catalog items and known vanilla connectors.
    // The local game creates the disk format. No CLR type or path is accepted from a peer.
    static readonly Type[] portableTypes=savedKindsPortable();
    static Type[] savedKindsPortable(){
        return new[]{typeof(SerialisableIdentity),typeof(CableBehaviour),typeof(RigidWireBehaviour),
            typeof(CopperWireBehaviour),typeof(EnergyWireBehaviour),typeof(BloodWireBehaviour),typeof(ChainBehaviour),
            typeof(FixedCableBehaviour),typeof(SpringCableBehaviour),typeof(UseWireBehaviour),typeof(HeatPipeBehaviour),
            typeof(RopeBehaviour),typeof(WoodStrutBehaviour),typeof(SteelBindingBehaviour),typeof(WoodenBindingBehaviour),
            typeof(AppliedBandageBehaviour),typeof(ActivationLinkBehaviour),typeof(PhaseLinkBehaviour)};
    }
    static readonly string[] portableFields={"UniqueIdentity","Joint_ConnectedAnchor","Joint_Anchor","WireWidth","WireColor",
        "LegacyColour","WireMaterialName","currentConnectedAnchor","currentAnchor","currentBreakingForce",
        "currentDistance","targetDistance","localRenderEndpoint","originalRotation","SpringStrength","CanBreak",
        "Channel","Invisible","OtherLocalOffset","LocalOffset","Distance","UseDistance","Collisions","SpringDamping",
        "Frequency","DampingRatio","MaxDistanceOnly","BreakingForce","WireLength","currentMaxDistanceOnly"};
    static readonly System.Reflection.FieldInfo stored=AccessTools.Field(typeof(MonoBehaviourPrototype),"storedFields"),
        references=AccessTools.Field(typeof(MonoBehaviourPrototype),"storedReferenceFields");
    static readonly Type referenceType=references.FieldType.GetGenericArguments()[1];
    static void WriteParts(BinaryWriter w,MonoBehaviourPrototype[] parts){
        var list=(parts??new MonoBehaviourPrototype[0]).Where(c=>c!=null && Array.IndexOf(portableTypes,c.Type)>=0).ToArray();
        if(list.Length>MaxCables+MaxLinks+1)throw new InvalidDataException();
        w.Write((ushort)list.Length);
        foreach(var c in list){
            w.Write((byte)Array.IndexOf(portableTypes,c.Type));w.Write(c.Enabled);
            var fields=(IDictionary)stored.GetValue(c);
            for(byte i=0;i<portableFields.Length;i++){
                object v=fields[portableFields[i]];if(v==null)continue;
                if(v is Guid){w.Write(i);w.Write(((Guid)v).ToByteArray());}
                else if(v is bool){w.Write(i);w.Write((bool)v);}
                else if(v is Vector2){w.Write(i);WritePos(w,(Vector2)v);}
                else if(v is float){w.Write(i);w.Write((float)v);}
                else if(v is Color){var col=(Color)v;w.Write(i);w.Write(col.r);w.Write(col.g);w.Write(col.b);w.Write(col.a);}
                else if(v is ushort){w.Write(i);w.Write((ushort)v);}
                else if(v is string && i==6){w.Write(i);w.Write((string)v);}
            }
            w.Write((byte)255);
            var refs=(IDictionary)references.GetValue(c);
            var dest=refs["otherPhysicalBehaviour"]??refs["Other"];
            w.Write((dest==null?Guid.Empty:(Guid)AccessTools.Field(referenceType,"UniqueIdentity").GetValue(dest)).ToByteArray());
        }
    }
    static MonoBehaviourPrototype[] ReadParts(BinaryReader r,ref int remaining){
        int n=r.ReadUInt16();remaining-=n;if(remaining<0)throw new InvalidDataException();
        var result=new MonoBehaviourPrototype[n];
        for(int j=0;j<n;j++){
            int kind=r.ReadByte();if(kind>=portableTypes.Length)throw new InvalidDataException();
            Type type=portableTypes[kind];
            var c=result[j]=(MonoBehaviourPrototype)Activator.CreateInstance(typeof(MonoBehaviourPrototype),true);
            c.Type=type;c.Enabled=r.ReadBoolean();
            var fields=(IDictionary)stored.GetValue(c);int last=-1;
            for(;;){
                int i=r.ReadByte();if(i==255)break;
                if(i<=last || i>=portableFields.Length)throw new InvalidDataException();last=i;
                string name=portableFields[i];var field=AccessTools.Field(type,name);
                if(field==null)throw new InvalidDataException(name);
                Type t=field.FieldType;object v;
                if(t==typeof(Guid))v=new Guid(r.ReadBytes(16));
                else if(t==typeof(bool))v=r.ReadBoolean();
                else if(t==typeof(Vector2))v=ReadPos(r);
                else if(t==typeof(float)){
                    float f=r.ReadSingle();
                    if(!(Math.Abs(f)<=1e9f) && !(name=="currentBreakingForce" && float.IsPositiveInfinity(f)))throw new InvalidDataException(name);
                    if(name=="WireWidth" && (f<0 || f>100))throw new InvalidDataException();
                    v=f;
                }else if(t==typeof(Color))v=new Color(Wire.Number(r,100),Wire.Number(r,100),Wire.Number(r,100),Wire.Number(r,100));
                else if(t==typeof(ushort))v=r.ReadUInt16();
                else if(t==typeof(string) && i==6){
                    string material=Wire.Str(r,96);
                    if(material.Any(ch=>char.IsControl(ch) || ch=='/' || ch=='\\' || ch==':') || material.Contains(".."))throw new InvalidDataException();
                    v=material;
                }else throw new InvalidDataException(name);
                fields[name]=v;
            }
            var id=new Guid(r.ReadBytes(16));
            if(id!=Guid.Empty && kind!=0){
                string key=typeof(LinkDeviceBehaviour).IsAssignableFrom(type)?"Other":"otherPhysicalBehaviour";
                var field=AccessTools.Field(type,key);
                if(field==null)throw new InvalidDataException(key);
                ((IDictionary)references.GetValue(c))[key]=Activator.CreateInstance(referenceType,id,field.FieldType);
            }
        }
        return result;
    }
    static TransformPrototype ReadTransform(BinaryReader r){
        var pos=ReadPos(r);var scale=ReadPos(r);
        if(scale.x==0 || scale.y==0 || Math.Abs(scale.x)>1000 || Math.Abs(scale.y)>1000)throw new InvalidDataException();
        return new TransformPrototype(pos,Wire.Number(r,1e6f),new Vector3(scale.x,scale.y,1));
    }
    static byte[] EncodeSave(ObjectState[] states,ContraptionOutline outline,int limit){
        if(states.Length<1 || states.Length>Wire.MaxObjects)throw new InvalidDataException();
        using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
            w.Write((ushort)states.Length);
            foreach(var s in states){
                w.Write(s.SpawnableAssetName);WriteTransform(w,s.Root);WriteParts(w,s.RootComponentData);WriteSettings(w,s.RootComponentData);
                if(s.Children.Count>1024 || s.ChildComponentData.Count>1024)throw new InvalidDataException();
                w.Write((ushort)s.Children.Count);
                foreach(var e in s.Children){w.Write(e.Key);WriteTransform(w,e.Value);}
                w.Write((ushort)s.ChildComponentData.Count);
                foreach(var e in s.ChildComponentData){w.Write(e.Key);WriteParts(w,e.Value);WriteSettings(w,e.Value);}
                if(stream.Length>limit)throw new InvalidDataException();
            }
            var boxes=outline.Rectangles??new RotatedRectangle[0];if(boxes.Length>Wire.MaxBodies)throw new InvalidDataException();
            w.Write((ushort)boxes.Length);
            foreach(var rect in boxes){WritePos(w,rect.Center);WritePos(w,rect.Size);w.Write(rect.AngleDegrees);}
            if(stream.Length>limit)throw new InvalidDataException();
            return stream.ToArray();
        }
    }
    Clipboard DecodeSave(byte[] bytes){
        using(var r=new BinaryReader(new MemoryStream(bytes))){
            int n=r.ReadUInt16(),settings=Wire.MaxBodies*8,budget=MaxCables+MaxLinks+Wire.MaxBodies,paths=32768;
            if(n<1 || n>Wire.MaxObjects)throw new InvalidDataException();
            var states=new ObjectState[n];
            for(int i=0;i<n;i++){
                string name=Wire.Str(r,160);if(!Allowed(name,true))throw new InvalidDataException("Missing item: "+Wire.Clean(name,50));
                var state=states[i]=new ObjectState(name,ReadTransform(r),new Dictionary<string,TransformPrototype>());
                var prefab=Allowed(name,true).Prefab.transform;
                state.RootComponentData=ReadSettings(r,prefab,"",ref settings,ReadParts(r,ref budget));
                int children=r.ReadUInt16();if(children>1024 || (paths-=children)<0)throw new InvalidDataException();
                for(int j=0;j<children;j++)state.Children.Add(Wire.Str(r,512),ReadTransform(r));
                int parts=r.ReadUInt16();if(parts>1024 || (paths-=parts)<0)throw new InvalidDataException();
                for(int j=0;j<parts;j++){var path=Wire.Str(r,512);state.ChildComponentData.Add(path,ReadSettings(r,prefab,path,ref settings,ReadParts(r,ref budget)));}
            }
            int count=r.ReadUInt16();if(count>Wire.MaxBodies)throw new InvalidDataException();
            var boxes=new RotatedRectangle[count];
            for(int j=0;j<count;j++){
                var center=ReadPos(r);var size=ReadPos(r);float angle=Wire.Number(r,1e6f);
                boxes[j]=new RotatedRectangle(center,size,center,angle);
            }
            if(r.BaseStream.Position!=bytes.Length)throw new InvalidDataException();
            return new Clipboard(states,new ContraptionOutline(boxes));
        }
    }
}
}
