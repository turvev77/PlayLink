using System;
using System.IO;
using System.Linq;
using UnityEngine;
using HarmonyLib;

namespace PlayLink {
public sealed partial class Link {
    static readonly System.Reflection.FieldInfo holderField=AccessTools.Field(typeof(DecalControllerBehaviour),"decalHolder");
    static readonly System.Reflection.MethodInfo addMark=AccessTools.Method(typeof(DecalControllerBehaviour),"Decal");
    static GameObject Holder(DecalControllerBehaviour c){return c?holderField.GetValue(c) as GameObject:null;}
    static DecalControllerBehaviour BlastLayer(PhysicalBehaviour body){
        if(!Global.main || !body)return null;
        foreach(var c in body.GetComponents<DecalControllerBehaviour>())
            if(c && c.DecalDescriptor==Global.main.BlastMarkDecal)return c;
        return null;
    }
    // The game adds the decal controller only after the first impact.
    static void MarkChanged(DecalControllerBehaviour __instance){
        if(!self || !self.host || !Global.main || __instance.DecalDescriptor!=Global.main.BlastMarkDecal)return;
        int id,index;
        if(self.Address(__instance.GetComponent<Rigidbody2D>(),out id,out index) && id!=0)
            self.world[id].parts[index].marksDirty=true;
    }
    static void CaptureMarks(Item item,int index){
        var part=item.parts[index];part.marksDirty=false;part.marks=null;
        var layer=BlastLayer(part.phys);var holder=Holder(layer);if(!holder)return;
        using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
            var root=holder.transform;
            for(int i=Math.Max(0,root.childCount-40);i<root.childCount;i++){
                var tr=root.GetChild(i);var sprite=tr.GetComponent<SpriteRenderer>();
                if(!sprite || !sprite.sprite)continue;
                int variant=Array.IndexOf(layer.DecalDescriptor.Sprites,sprite.sprite);
                if(variant<0 || variant>255)continue;
                w.Write((byte)variant);WritePos(w,layer.transform.InverseTransformPoint(tr.position));
                w.Write(Safe(tr.localScale.x,100));w.Write(tr.localEulerAngles.z);
                Color32 color=sprite.color;w.Write(color.r);w.Write(color.g);w.Write(color.b);w.Write(color.a);
            }
            if(stream.Length>0)part.marks=stream.ToArray();
        }
    }
    static void WriteMarks(BinaryWriter w,int id,int slot,byte[] bytes){
        w.Write(id);w.Write((byte)slot);if(bytes!=null)w.Write(bytes);
    }
    void PublishMarks(Item item){
        for(int i=0;i<item.parts.Length;i++){
            var part=item.parts[i];if(!part.marksDirty)continue;
            CaptureMarks(item,i);int slot=i;
            All(Op.Mark,w=>WriteMarks(w,item.id,slot,part.marks));
        }
    }
    void ReadMark(BinaryReader reader){
        Item item;if(!world.TryGetValue(reader.ReadInt32(),out item))return;
        int slot=reader.ReadByte();if(slot>=item.parts.Length)return;
        int length=(int)(reader.BaseStream.Length-reader.BaseStream.Position);
        if(length>840 || length%21!=0)return;
        var part=item.parts[slot];var bytes=reader.ReadBytes(length);
        if(part.marks!=null && part.marks.SequenceEqual(bytes))return;
        part.marks=bytes;StartCoroutine(ApplyMarks(part,bytes));
    }
    System.Collections.IEnumerator ApplyMarks(Part part,byte[] bytes){
        yield return null;
        var body=part.phys;
        if(!Guest || !body || part.marks!=bytes || !Global.main)yield break;
        var desc=Global.main.BlastMarkDecal;if(!desc)yield break;
        var layer=BlastLayer(body);
        if(layer && Holder(layer))layer.Clear();
        if(bytes.Length==0 || !UserPreferenceManager.Current.Decals)yield break;
        using(var r=new BinaryReader(new MemoryStream(bytes))){
            while(r.BaseStream.Position<bytes.Length){
                int index=r.ReadByte();var local=ReadPos(r);float scale=Wire.Number(r,100),angle=Wire.Number(r,361);
                var color=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());
                if(index>=desc.Sprites.Length)continue;
                var holder=Holder(layer);int before=holder?holder.transform.childCount:0;
                var instruction=new DecalInstruction(desc,body.transform.TransformPoint(local),Mathf.Abs(scale));
                if(layer)addMark.Invoke(layer,new object[]{instruction});
                else{body.gameObject.SendMessage("Decal",instruction,SendMessageOptions.DontRequireReceiver);layer=BlastLayer(body);}
                holder=Holder(layer);if(!holder || holder.transform.childCount<=before)continue;
                var sprite=holder.transform.GetChild(before).GetComponent<SpriteRenderer>();if(!sprite)continue;
                sprite.sprite=desc.Sprites[index];sprite.color=color;
                sprite.transform.localScale=Vector3.one*scale;
                sprite.transform.localRotation=Quaternion.Euler(0,0,angle);
            }
        }
    }
}
}

