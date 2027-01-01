using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    class Build {
        public byte[] buffer;public int used,raw;public float expires;
        public List<Edge> edges=new List<Edge>();
        public string digest;public long fileLength;
        public Vector2 pos;
        public bool flip;
        public int total;
        public List<Piece> pieces=new List<Piece>();
    }
    class Piece { public ObjectState state; public Dictionary<string,TransformPrototype> children=new Dictionary<string,TransformPrototype>(); public string name;public Vector2 pos,size;public float rotation; }
    static long FileLength(ContraptionMetaData m){
        try{return m!=null && File.Exists(m.PathToDataFile)?new FileInfo(m.PathToDataFile).Length:0;}
        catch(IOException){return 0;}
    }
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
        if(LocalOnly()){
            if(!self || !self.host || __0==null)return true;
            var states=__0.ObjectStates;
            var error=self.CheckBuild(states.Select(x=>x.SpawnableAssetName));
            if(error==null){
                var ids=new Dictionary<Guid,Endpoint>();var edges=new List<Edge>();
                for(int i=0;i<states.Length;i++){
                    CaptureComponents(i,"",states[i].RootComponentData,ids,edges);
                    foreach(var child in states[i].ChildComponentData)CaptureComponents(i,child.Key,child.Value,ids,edges);
                }
                if(self.Fits(edges)){self.AnnounceBuild(states.Length);return true;}
                error="Недостаточно места для соединений";
            }
            self.Log(error);return false;
        }
        if(__0!=null && self.peers[0].ready && !self.open)self.SendBuild(__0,__1);
        return false;
    }
    // Native conversion blocks Unity's main thread. Avoid a second snapshot while it runs.
    void AnnounceBuild(int objects){
        if(objects<500)return;
        foreach(var p in peers)if(p.ready){
            p.loadingUntil=Now+120;
            Send(p,Op.Blueprint,w=>w.Write((byte)2));
        }
    }
    float nextBlueprint;
    void SendBuild(Contraption save,bool flip){UploadLayout(save,flip,scene.MousePosition,true);}
    void UploadLayout(Contraption save,bool flip,Vector2 pos,bool saved){
        if(!peers[0].spawn){Log("Хост отключил создание объектов");return;}
        if(peers[0].upload!=null){Log("Идёт передача постройки");return;}
        if(Now<nextBlueprint)return;
        var states=save.ObjectStates;
        if(states==null || states.Length<1 || states.Length>Wire.MaxObjects){Log("Постройка пустая или больше "+Wire.MaxObjects+" объектов");return;}
        if(states.Any(x=>string.IsNullOrEmpty(x.SpawnableAssetName) || x.SpawnableAssetName.Length>160 || System.Text.Encoding.UTF8.GetByteCount(x.SpawnableAssetName)>200)){
            Log("Неподдерживаемое название предмета");return;
        }
        nextBlueprint=Now+2.1f;
        string hash=saved?Digest(CatalogBehaviour.Main.SelectedContraptionMetaData):"";
        using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
            w.Write(hash);w.Write(saved?FileLength(CatalogBehaviour.Main.SelectedContraptionMetaData):0);WritePos(w,pos);w.Write(flip);w.Write(states.Length);
            var ids=new Dictionary<Guid,Endpoint>();var edges=new List<Edge>();
            for(int i=0;i<states.Length;i++){
                if(stream.Length>Wire.MaxBuildBytes || edges.Count>MaxCables+MaxLinks){Log("Превышен размер постройки");return;}
                var state=states[i];w.Write(state.SpawnableAssetName);WriteTransform(w,state.Root);
                WriteSettings(w,state.RootComponentData);
                w.Write(state.ChildComponentData.Count);
                foreach(var c in state.ChildComponentData){w.Write(c.Key);WriteSettings(w,c.Value);}
                CaptureComponents(i,"",state.RootComponentData,ids,edges);
                w.Write(state.Children.Count);
                foreach(var child in state.Children){w.Write(child.Key);WriteTransform(w,child.Value);}
                foreach(var child in state.ChildComponentData)CaptureComponents(i,child.Key,child.Value,ids,edges);
            }
            if(!Fits(edges) || stream.Length>Wire.MaxBuildBytes){Log("Превышен размер постройки");return;}
            w.Write(edges.Count);
            foreach(var e in edges){
                Endpoint target;
                if(e.other!=Guid.Empty && !ids.TryGetValue(e.other,out target)){Log("Не найдена деталь соединения");return;}
                target=e.other==Guid.Empty?new Endpoint{index=-1,path=""}:ids[e.other];
                w.Write(e.kind);w.Write(e.from.index);w.Write(e.from.path);w.Write(target.index);w.Write(target.path);
                WritePos(w,e.a);WritePos(w,e.b);WritePos(w,e.visual);w.Write(e.length);w.Write(e.width);w.Write(e.color.r);w.Write(e.color.g);w.Write(e.color.b);w.Write(e.color.a);w.Write(e.hidden);w.Write(e.strength);w.Write(e.slack);
            }
            if(stream.Length>Wire.MaxBuildBytes){Log("Описание постройки больше 8 МиБ");return;}
            if(stream.Length>peers[0].maxBytes){Log("Превышен лимит сохранения комнаты");return;}
            int n=(int)stream.Length;
            var zip=Wire.Compress(stream.GetBuffer(),n);
            var p=peers[0];
            p.upload=new Build{buffer=zip.Length<n?zip:stream.ToArray(),raw=zip.Length<n?n:0};
            Trace("upload parts="+states.Length+" edges="+edges.Count+" bytes="+n+" compressed="+p.upload.buffer.Length);
            PumpUpload(p);
        }
    }
    void PumpUpload(Peer p){
        var b=p.upload;if(b==null)return;
        if(!p.spawn || !p.ready){p.upload=null;return;}
        for(int i=0;i<8 && p.backlog.Count==0;i++){
            int length=b.buffer.Length,n=Math.Min(1040,length-b.used);
            if(!Send(p,Op.Blueprint,w=>{w.Write(b.used);w.Write(length);w.Write(b.raw);w.Write(b.buffer,b.used,n);})){
                p.upload=null;Log("Не удалось передать постройку");return;
            }
            b.used+=n;
            if(b.used==length){p.upload=null;return;}
        }
    }
    bool Fits(List<Edge> edges){
        int devices=edges.Count(e=>e.kind>=22);
        return devices+links.Count<=MaxLinks && edges.Count-devices+cables.Count<=MaxCables;
    }
    string CheckBuild(IEnumerable<string> names){
        int bodies=count,objects=world.Count;
        var sizes=new Dictionary<string,int>();
        foreach(string name in names){
            if(++objects>Wire.MaxObjects)return "На карте недостаточно места для постройки";
            int n;
            if(!sizes.TryGetValue(name,out n)){
                var a=Allowed(name,true);if(!a)return "Недоступен предмет "+Wire.Clean(name,60);
                sizes[name]=n=a.Prefab.GetComponentsInChildren<Rigidbody2D>(true).Length;
            }
            if(n==0 || n>128 || (bodies+=n)>Wire.MaxBodies)return "Постройка превышает лимит физических тел";
        }
        return null;
    }
    class Endpoint {public int index;public string path;}
    class Edge {public int kind;public Endpoint from,to;public Guid other;public Vector2 a,b,visual;public float length,width;public Color32 color;public bool hidden;public float strength;public byte slack;}
    static T Field<T>(MonoBehaviourPrototype c,string name,T fallback){
        var fields=(System.Collections.IDictionary)HarmonyLib.AccessTools.Field(typeof(MonoBehaviourPrototype),"storedFields").GetValue(c);
        return fields!=null && fields[name] is T?(T)fields[name]:fallback;
    }
    static void CaptureComponents(int i,string path,MonoBehaviourPrototype[] components,Dictionary<Guid,Endpoint> ids,List<Edge> edges){
        if(components==null)return;
        var point=new Endpoint{index=i,path=path};
        foreach(var c in components){
            if(c.Type==typeof(SerialisableIdentity)){ids[Field(c,"UniqueIdentity",Guid.Empty)]=point;continue;}
            if(!typeof(WireBehaviour).IsAssignableFrom(c.Type) && !typeof(LinkDeviceBehaviour).IsAssignableFrom(c.Type))continue;
            var refs=(System.Collections.IDictionary)HarmonyLib.AccessTools.Field(typeof(MonoBehaviourPrototype),"storedReferenceFields").GetValue(c);
            var reference=refs==null?null:refs["otherPhysicalBehaviour"]??refs["Other"];
            Guid id=reference==null?Guid.Empty:(Guid)HarmonyLib.AccessTools.Field(reference.GetType(),"UniqueIdentity").GetValue(reference);
            int k=Array.IndexOf(savedKinds,c.Type);
            if(c.Type==typeof(UseWireBehaviour))k=(Field(c,"CanBreak",false)?12:9)+Field(c,"Channel",(ushort)0);
            if(c.Type==typeof(SpringCableBehaviour))k=Field(c,"WireMaterialName","")=="DestructibleSpringCable"?15:Field(c,"SpringStrength",2f)>2?8:7;
            if(k<0)continue;
            edges.Add(new Edge{strength=Field(c,"SpringStrength",-1f),slack=(byte)(Field(c,"currentMaxDistanceOnly",false)?1:Field(c,"currentMaxDistanceOnly",true)?2:0),color=Field(c,"WireColor",Color.white),hidden=Field(c,"Invisible",false),from=point,other=id,kind=k,a=Field(c,k>=22?"LocalOffset":"currentAnchor",Vector2.zero),
                b=Field(c,k>=22?"OtherLocalOffset":"currentConnectedAnchor",Vector2.zero),
                visual=Field(c,"localRenderEndpoint",Vector2.zero),length=Field(c,"currentDistance",Field(c,"targetDistance",0f)),width=Field(c,"WireWidth",0f)});
        }
    }
    static readonly Type[] savedKinds={typeof(CableBehaviour),typeof(RigidWireBehaviour),typeof(CopperWireBehaviour),typeof(EnergyWireBehaviour),
        typeof(BloodWireBehaviour),typeof(ChainBehaviour),typeof(FixedCableBehaviour),typeof(SpringCableBehaviour),null,typeof(UseWireBehaviour),
        null,null,null,null,null,null,typeof(HeatPipeBehaviour),typeof(RopeBehaviour),typeof(WoodStrutBehaviour),typeof(SteelBindingBehaviour),
        typeof(WoodenBindingBehaviour),typeof(AppliedBandageBehaviour),typeof(ActivationLinkBehaviour),typeof(PhaseLinkBehaviour)};
    static void WriteTransform(BinaryWriter w,TransformPrototype t){
        WritePos(w,t.RelativePosition);WritePos(w,t.LocalScale);w.Write(t.RelativeRotation);
    }
    void ReadBuild(Peer p,BinaryReader r){
        int offset=r.ReadInt32(),length=r.ReadInt32(),raw=r.ReadInt32();
        if(!p.spawn || length<1 || length>saveLimit || raw<0 || raw>saveLimit || (raw!=0 && raw<=length))return;
        if(offset==0){
            p.build=null;
            if(Now<p.nextBuild){Send(p,Op.Feedback,w=>w.Write("Подождите перед следующей вставкой"));return;}
            p.nextBuild=Now+2;p.build=new Build{buffer=new byte[length],raw=raw};
        }
        var plan=p.build;
        if(plan==null)return;
        if(plan.raw!=raw || plan.buffer.Length!=length || offset!=plan.used){p.build=null;return;}
        int n=(int)(r.BaseStream.Length-r.BaseStream.Position);
        if(n!=Math.Min(1040,length-offset)){p.build=null;return;}
        plan.expires=Now+15;r.Read(plan.buffer,offset,n);plan.used+=n;
        if(plan.used!=length)return;
        p.build=null;
        try{
        if(raw>0)using(var compressed=new BinaryReader(new MemoryStream(plan.buffer)))plan.buffer=Wire.Expand(compressed,raw,Wire.MaxBuildBytes);
        using(var input=new BinaryReader(new MemoryStream(plan.buffer))){
            plan.digest=Wire.Str(input,64);plan.fileLength=input.ReadInt64();plan.pos=ReadPos(input);plan.flip=input.ReadBoolean();plan.total=input.ReadInt32();
            if(!HasSpace(p,plan.total)){Send(p,Op.Feedback,w=>w.Write("Лимит предметов игрока"));return;}
            if(plan.total<1 || plan.total>Wire.MaxObjects-world.Count){Send(p,Op.Feedback,w=>w.Write("На карте недостаточно места для постройки"));return;}
            int settings=Wire.MaxBodies*8,paths=32768;
            for(int i=0;i<plan.total;i++){
                var piece=new Piece{name=Wire.Str(input,200),pos=ReadPos(input),size=ReadPos(input),rotation=Wire.Number(input,1000000)};
                var asset=Allowed(piece.name,true);if(!asset)throw new InvalidDataException("Unknown item");
                var prefab=asset.Prefab.transform;
                var state=piece.state=new ObjectState(piece.name,new TransformPrototype(piece.pos,piece.rotation,new Vector3(piece.size.x,piece.size.y,1)),piece.children);
                state.RootComponentData=ReadSettings(input,prefab,"",ref settings);
                int parts=input.ReadInt32();if(parts<0 || parts>1024 || (paths-=parts)<0)throw new InvalidDataException();
                for(int j=0;j<parts;j++){
                    var path=Wire.Str(input,512);
                    var cs=ReadSettings(input,prefab,path,ref settings);
                    if(cs.Length!=0)state.ChildComponentData.Add(path,cs);
                }
                int children=input.ReadInt32();if(children<0 || children>1024)throw new InvalidDataException();
                for(int j=0;j<children;j++){
                    var path=Wire.Str(input,512);var pos=ReadPos(input);var size=ReadPos(input);
                    if(Mathf.Abs(size.x)>1000 || Mathf.Abs(size.y)>1000)return;
                    state.Children[path]=new TransformPrototype(pos,Wire.Number(input,1000000),new Vector3(size.x,size.y,1));
                }
                plan.pieces.Add(piece);
            }
            int edges=input.ReadInt32();if(edges<0 || edges>MaxCables+MaxLinks)throw new InvalidDataException();
            for(int i=0;i<edges;i++){
                var e=new Edge{kind=input.ReadInt32(),from=new Endpoint{index=input.ReadInt32(),path=Wire.Str(input,512)},
                    to=new Endpoint{index=input.ReadInt32(),path=Wire.Str(input,512)},a=ReadPos(input),b=ReadPos(input),visual=ReadPos(input),
                    length=Wire.Number(input,20000),width=Wire.Number(input,100),color=new Color32(input.ReadByte(),input.ReadByte(),input.ReadByte(),input.ReadByte()),hidden=input.ReadBoolean(),strength=Wire.Number(input,10000),slack=input.ReadByte()};
                if((uint)e.kind>=24 || (uint)e.from.index>=plan.total || e.to.index< -1 || e.to.index>=plan.total)return;
                plan.edges.Add(e);
            }
        }
            string result=Place(plan);
            Trace("blueprint parts="+plan.total+" result="+(result??"ok"));
            if(result!=null)Send(p,Op.Feedback,w=>w.Write(result));
        }catch(Exception e){Logger.LogWarning(e);Send(p,Op.Feedback,w=>w.Write("Ошибка загрузки постройки"));}
    }
    string Place(Build b){
        if(world.Count+b.total>Wire.MaxObjects)return "Лимит объектов";
        if(!Fits(b.edges))return "Недостаточно места для соединений";
        var error=CheckBuild(b.pieces.Select(x=>x.name));if(error!=null)return error;
        foreach(var piece in b.pieces){
            var delta=piece.pos;if(b.flip)delta.x=-delta.x;
            if(Mathf.Abs(piece.size.x)>1000 || Mathf.Abs(piece.size.y)>1000 || !Valid(delta+b.pos) || piece.size.x==0 || piece.size.y==0)return "Некорректное положение или размер детали";
        }
        AnnounceBuild(b.total);
        // Never deserialize objects, paths or component types supplied by a peer.
        if(b.digest.Length==64){
            foreach(var button in CatalogBehaviour.Main.Contraptions){
                if(!button || button.Local==null || FileLength(button.Local)!=b.fileLength || Digest(button.Local)!=b.digest)continue;
                var saved=ContraptionSerialiser.LoadContraption(button.Local);
                if(saved==null || !saved.ObjectStates.Select(o=>o.SpawnableAssetName).SequenceEqual(b.pieces.Select(x=>x.name)))break;
                var local=ObjectStateConverter.Convert(saved.ObjectStates,b.pos,b.flip);
                if(local.Length!=b.total)return "Игра не восстановила все детали";
                RegisterBuild(local,b);return null;
            }
        }
        var states=b.pieces.Select(x=>x.state).ToArray();
        var roots=ConvertLayout(states,b);
        if(roots.Length!=states.Length)return "Игра не восстановила все детали";
        for(int i=0;i<roots.Length;i++){
            if(!InitialiseMod(roots[i],Allowed(b.pieces[i].name,true))){
                foreach(var root in roots)if(root){CatalogBehaviour.SpawnedGameObjects.Remove(root);Destroy(root);}
                return "Ошибка мода при вставке постройки";
            }
        }
        int skipped=0;
        foreach(var edge in b.edges){
            var first=EndpointBody(roots,edge.from);var other=EndpointBody(roots,edge.to);
            if(!first || (!other && edge.to.index>=0)){skipped++;continue;}
            var end=edge.b;
            if(!other)end=first.transform.root.TransformPoint(edge.b);
            if(edge.kind>=22){
                if(!other){skipped++;continue;}
                var link=(LinkDeviceBehaviour)first.gameObject.AddComponent(savedKinds[edge.kind]);
                link.Other=other.GetComponent<PhysicalBehaviour>();link.LocalOffset=edge.a;link.OtherLocalOffset=end;
            }else{
                var wire=BuildWire(edge.kind,first,other,edge.a,end,Mathf.Max(0,edge.length),true);
                if(wire is FixedJointWireBehaviour)((FixedJointWireBehaviour)wire).localRenderEndpoint=edge.visual;
                if(!wire)skipped++;
                else{
                    if(edge.width>0)wire.WireWidth=edge.width;
                    wire.WireColor=edge.color;wire.Invisible=edge.hidden;
                    var spring=wire as SpringCableBehaviour;
                    if(spring && edge.strength>=0)spring.SpringStrength=edge.strength;
                    var distance=wire.untypedJoint as DistanceJoint2D;
                    if(distance && edge.slack<2)distance.maxDistanceOnly=edge.slack==1;
                }
            }
        }
        RegisterBuild(roots,b);
        return skipped==0?null:"Не удалось восстановить связей: "+skipped;
    }
    // Layout-only states contain no component references. Restore all cross-group
    // connections afterwards, then register one undo action for the whole paste.
    GameObject[] ConvertLayout(ObjectState[] states,Build b){
        const int group=128;
        if(states.Length<=group)return ObjectStateConverter.Convert(states,b.pos,b.flip);
        var roots=new List<GameObject>(states.Length);
        try{
            for(int i=0;i<states.Length;i+=group){
                var slice=new ObjectState[Math.Min(group,states.Length-i)];
                Array.Copy(states,i,slice,0,slice.Length);
                var part=ObjectStateConverter.Convert(slice,b.pos,b.flip);
                roots.AddRange(part);
                if(part.Length!=slice.Length || part.Any(x=>!x))throw new InvalidDataException("Incomplete native paste");
            }
            return roots.ToArray();
        }catch{
            foreach(var root in roots)if(root){CatalogBehaviour.SpawnedGameObjects.Remove(root);Destroy(root);}
            throw;
        }
    }
    void RegisterBuild(GameObject[] roots,Build plan){Bulk(()=>RegisterRecords(roots,plan));}
    void RegisterRecords(GameObject[] roots,Build plan){
        UndoControllerBehaviour.RegisterAction(new PasteLoadAction(roots,"Постройка"));
        All(Op.Blueprint,w=>w.Write(true));
        try{
            for(int i=0;i<roots.Length && i<plan.total;i++){
                var root=roots[i];
                if(root && !tracked.Contains(root))Track(root,plan.pieces[i].name,++serial);
            }
        }finally{All(Op.Blueprint,w=>w.Write(false));}
        PublishCables();
    }
    static Rigidbody2D EndpointBody(GameObject[] roots,Endpoint e){
        if(e.index<0 || !roots[e.index])return null;
        var t=roots[e.index].transform;
        if(e.path.Length>0)t=t.Find(e.path);
        return t && t.GetComponent<PhysicalBehaviour>()?t.GetComponent<Rigidbody2D>():null;
    }
}
}
