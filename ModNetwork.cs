using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Steamworks.Data;
namespace PPGO {
public sealed partial class Link {
    // Localized names and long non-ASCII map identifiers must not change the handshake.
    static string MapKey(Map map){
        if(!map || string.IsNullOrEmpty(map.UniqueIdentity))return "";
        using(var sha=System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(map.UniqueIdentity))).Replace("-","");
    }
    static Map FindMap(string key){
        if(string.IsNullOrEmpty(key))return null;
        return MapRegistry.GetAllMaps().FirstOrDefault(map=>map && MapKey(map)==key);
    }
    class Requirement {
        public string id,name,version;
        public ulong workshop;
    }
    readonly List<Requirement> conflicts=new List<Requirement>();
    static Requirement[] Requirements(){
        var result=new Dictionary<string,Requirement>(StringComparer.Ordinal);
        foreach(var mod in ModLoaderRegistry.Mods){
            if(mod.Loader is RegistryEntry || !mod.IsEnabled || mod.HasErrors || mod.Info==null || string.IsNullOrEmpty(mod.Info.Identifier))continue;
            var info=mod.Info;ulong workshop=0;
            if(mod.File!=null){
                for(var folder=mod.File.Directory;folder!=null && folder.Parent!=null;folder=folder.Parent){
                    if(folder.Parent.Name=="1118200" && folder.Parent.Parent!=null && folder.Parent.Parent.Name=="content"){
                        ulong.TryParse(folder.Name,out workshop);break;
                    }
                }
            }
            result[info.Identifier]=new Requirement{id=info.Identifier,name=Wire.Clean(info.Name??info.Identifier,70),version=info.Version??"",workshop=workshop};
        }
        return result.Values.OrderBy(x=>x.id,StringComparer.Ordinal).ToArray();
    }
    static string EncodeRequirements(Requirement[] mods){
        using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
            w.Write(mods.Length);
            foreach(var m in mods){w.Write(m.id);w.Write(m.name);w.Write(m.version);w.Write(m.workshop);}
            return Convert.ToBase64String(stream.ToArray());
        }
    }
    static bool PublishMods(Lobby l){
        var mods=Requirements();var data=EncodeRequirements(mods);
        if(mods.Length>512 || data.Length>96000)return false;
        int n=(data.Length+2999)/3000;
        for(int i=0;i<n;i++)if(!l.SetData("mods"+i,data.Substring(i*3000,Math.Min(3000,data.Length-i*3000))))return false;
        return l.SetData("modcount",n.ToString());
    }
    bool CompareMods(string data,Requirement[] local){
        conflicts.Clear();
        var index=local.ToDictionary(x=>x.id,StringComparer.Ordinal);
        using(var r=new BinaryReader(new MemoryStream(Convert.FromBase64String(data)))){
            int count=r.ReadInt32();if(count<0 || count>512)throw new InvalidDataException();
            for(int i=0;i<count;i++){
                string id=Wire.Str(r,512),name=Wire.Clean(Wire.Str(r,320),48),version=Wire.Str(r,256);
                ulong file=r.ReadUInt64();Requirement found;
                if(!index.TryGetValue(id,out found) || found.version!=version){
                    conflicts.Add(new Requirement{name=(found==null?"missing · ":"version · ")+name+" "+Wire.Clean(version,50),workshop=file});
                }
                index.Remove(id);
            }
            if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException();
        }
        foreach(var extra in index.Values)conflicts.Add(new Requirement{name="extra · "+extra.name+" "+extra.version});
        return conflicts.Count==0;
    }
    bool CheckMods(Lobby l){
        conflicts.Clear();
        try{
            int n;if(!int.TryParse(l.GetData("modcount"),out n)||n<1||n>32)throw new InvalidDataException();
            string data="";
            for(int i=0;i<n;i++){
                var chunk=l.GetData("mods"+i);if(string.IsNullOrEmpty(chunk)||chunk.Length>3000)throw new InvalidDataException();
                data+=chunk;
            }
            if(CompareMods(data,Requirements()))return true;
            RoomFailure("Разные моды · multiplayer → required mods");
        }catch(Exception e){conflicts.Clear();Trace("mod list "+e.Message);RoomFailure("Не удалось прочитать список модов");}
        return false;
    }
    void RequiredMods(){
        foreach(var m in conflicts.Skip(listPage*5).Take(5)){
            ulong id=m.workshop;
            Choice(Wire.Clean(m.name,48),id==0?null:(Action)(()=>Application.OpenURL("https://steamcommunity.com/sharedfiles/filedetails/?id="+id)));
        }
        if(listPage>0)Choice(T("previous"),()=>{listPage--;BuildPage();});
        if((listPage+1)*5<conflicts.Count)Choice(T("next"),()=>{listPage++;BuildPage();});
        BackRow();
    }
    public static event Action<ulong,string,byte[]> ModMessage;
    public static bool IsHost {get{return self && self.host;}}
    public static bool IsConnected {get{return self && (self.host || self.Guest && self.peers[0].ready);}}
    float modWindow;int modCount;
    static bool ValidChannel(string key){
        return !string.IsNullOrEmpty(key) && key.Length<=64 && key.All(x=>x>32 && x<127);
    }
    public static bool SendModMessage(string channel,byte[] payload){
        if(!IsConnected || !ValidChannel(channel) || payload==null || payload.Length>768)return false;
        if(self.Now-self.modWindow>=1){self.modWindow=self.Now;self.modCount=0;}
        if(++self.modCount>16)return false;
        bool sent=false;
        foreach(var p in self.peers.ToArray())if(p.ready)sent|=self.Send(p,Op.ModEvent,w=>{w.Write(channel);w.Write((ushort)payload.Length);w.Write(payload);});
        return sent;
    }
    void ReadModMessage(Peer p,BinaryReader r){
        if(host && !p.edit)return;
        if(Now-p.modWindow>=1){p.modWindow=Now;p.modCount=0;}
        if(++p.modCount>16)return;
        string key=Wire.Str(r,64);int n=r.ReadUInt16();
        if(!ValidChannel(key)||n>768||r.BaseStream.Length-r.BaseStream.Position!=n)return;
        var payload=r.ReadBytes(n);var handlers=ModMessage;
        if(handlers!=null)foreach(Action<ulong,string,byte[]> handler in handlers.GetInvocationList()){
            try{handler(p.id,key,(byte[])payload.Clone());}catch(Exception e){Logger.LogWarning(e.Message);}
        }
    }
}
}
