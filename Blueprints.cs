using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
namespace PlayLink {
public sealed partial class Link {
    class Build {
        public string digest;
        public Vector2 pos;
        public bool flip;
        public int total;
        public List<Piece> pieces=new List<Piece>();
    }
    class Piece { public string name;public Vector2 pos,size;public float rotation; }
    static string Digest(ContraptionMetaData m){
        if(m==null || !File.Exists(m.PathToDataFile))return "";
        try{
            using(var f=File.OpenRead(m.PathToDataFile))
            using(var sha=System.Security.Cryptography.SHA256.Create()){
                if(f.Length>33554432)return "";
                return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");
            }
        }catch(IOException){return "";}
    }
    static bool OnBlueprint(Contraption __0,bool __1){
        if(LocalOnly())return true;
        if(__0!=null && self.peers[0].ready && !self.open)self.SendBuild(__0,__1);
        return false;
    }
    float nextBlueprint;
    void SendBuild(Contraption save,bool flip){
        if(!peers[0].spawn){Log("Хост отключил создание объектов");return;}
        if(Now<nextBlueprint)return;
        var states=save.ObjectStates;
        if(states==null || states.Length<1 || states.Length>Wire.MaxObjects){Log("Постройка пустая или больше 1024 объектов");return;}
        if(states.Any(x=>string.IsNullOrEmpty(x.SpawnableAssetName) || x.SpawnableAssetName.Length>160 || System.Text.Encoding.UTF8.GetByteCount(x.SpawnableAssetName)>200)){
            Log("Неподдерживаемое название предмета");return;
        }
        nextBlueprint=Now+2.1f;
        string hash=Digest(CatalogBehaviour.Main.SelectedContraptionMetaData);
        Vector2 pos=scene.MousePosition;
        for(int i=0;i<states.Length;){
            int start=i;
            using(var ms=new MemoryStream())
            using(var w=new BinaryWriter(ms)){
                while(i<states.Length && ms.Length<700){
                    var state=states[i++];var t=state.Root;
                    w.Write(state.SpawnableAssetName);WritePos(w,t.RelativePosition);WritePos(w,t.LocalScale);w.Write(t.RelativeRotation);
                }
                Send(peers[0],Op.Blueprint,x=>{
                    x.Write(start);
                    if(start==0){x.Write(hash);WritePos(x,pos);x.Write(flip);x.Write(states.Length);}
                    x.Write(ms.GetBuffer(),0,(int)ms.Length);
                });
            }
        }
    }
    void ReadBuild(Peer p,BinaryReader r){
        int start=r.ReadInt32();
        if(start==0){
            p.build=null;
            if(!p.spawn || Now<p.nextBuild){Send(p,Op.Feedback,w=>w.Write(!p.spawn?"Спавн запрещён":"Подождите перед следующей постройкой"));return;}
            p.nextBuild=Now+2;
            var b=new Build{digest=Wire.Str(r,64),pos=ReadPos(r),flip=r.ReadBoolean(),total=r.ReadInt32()};
            if(b.total<1 || b.total>Wire.MaxObjects-world.Count){Send(p,Op.Feedback,w=>w.Write("Недостаточно места для постройки"));return;}
            p.build=b;
        }
        var plan=p.build;
        if(!p.spawn || plan==null || plan.pieces.Count!=start)return;
        while(r.BaseStream.Position<r.BaseStream.Length){
            var piece=new Piece{name=Wire.Str(r,200),pos=ReadPos(r),size=ReadPos(r),rotation=Wire.Number(r,1000000)};
            if(plan.pieces.Count>=plan.total || Mathf.Abs(piece.size.x)>1000 || Mathf.Abs(piece.size.y)>1000){p.build=null;return;}
            plan.pieces.Add(piece);
        }
        if(plan.pieces.Count<plan.total)return;
        p.build=null;
        try{
            string result=Place(plan);
            Trace("blueprint parts="+plan.total+" result="+(result??"ok"));
            if(result!=null)Send(p,Op.Feedback,w=>w.Write(result));
        }catch(Exception e){Logger.LogWarning(e);Send(p,Op.Feedback,w=>w.Write("Ошибка загрузки постройки"));}
    }
    string Place(Build b){
        if(world.Count+b.total>Wire.MaxObjects)return "Лимит объектов";
        int bodies=count;
        foreach(var piece in b.pieces){
            var delta=piece.pos;if(b.flip)delta.x=-delta.x;
            if(!Valid(delta+b.pos) || piece.size.x==0 || piece.size.y==0)return "Некорректное положение или размер детали";
            var a=Allowed(piece.name,true);if(!a)return "Недоступен предмет "+Wire.Clean(piece.name,60);
            int n=a.Prefab.GetComponentsInChildren<Rigidbody2D>(true).Length;
            if(n==0 || n>64 || (bodies+=n)>Wire.MaxBodies)return "Постройка превышает лимит физических тел";
        }
        // Never deserialize objects, paths or component types supplied by a peer.
        if(b.digest.Length==64){
            foreach(var button in CatalogBehaviour.Main.Contraptions){
                if(!button || button.Local==null || Digest(button.Local)!=b.digest)continue;
                var saved=ContraptionSerialiser.LoadContraption(button.Local);
                if(saved==null || !saved.ObjectStates.Select(o=>o.SpawnableAssetName).SequenceEqual(b.pieces.Select(x=>x.name)))break;
                ObjectStateConverter.Convert(saved.ObjectStates,b.pos,b.flip);
                Scan();return null;
            }
        }
        foreach(var part in b.pieces){
            var pos=part.pos;if(b.flip)pos.x=-pos.x;
            var asset=Allowed(part.name,true);var obj=Make(asset,pos+b.pos,false);
            if(!obj)continue;
            var size=part.size;if(b.flip)size.x=-size.x;
            Resize(obj.transform,size);
            obj.transform.rotation=Quaternion.Euler(0,0,b.flip?-part.rotation:part.rotation);
            Track(obj,asset.name,++serial);
        }
        return "На хосте нет копии сохранения. Размещены детали без связей.";
    }
}
}
