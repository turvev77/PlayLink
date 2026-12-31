using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    bool multiplayerEnabled=true;
    class RegistryEntry:IModLoader,IModInfo {
        readonly Link plugin;
        readonly Mod entry;
        Sprite icon;
        public RegistryEntry(Link owner){
            plugin=owner;
            entry=new Mod(this,this,null,new FileInfo(typeof(Link).Assembly.Location));
        }
        public string Name {get{return "PPGO";}}
        public string Identifier {get{return "ppgo.ppg.coop";}}
        public string[] Authors {get{return new[]{"turvev77"};}}
        public string Summary {get{return "Multiplayer via Steam · "+Version+" · BepInEx";}}
        public string Version {get{return plugin.Info.Metadata.Version.ToString();}}
        public string GameVersion {get{return GameInfo.Version.ToString();}}
        public string[] Tags {get{return new[]{"Multiplayer"};}}
        public string[] Dependencies {get{return new string[0];}}
        public string[] LoadBefore {get{return new string[0];}}
        public string[] LoadAfter {get{return new string[0];}}
        public IEnumerable<Mod> GetMods(){yield return entry;}
        public bool HasModWithId(string id){return id==Identifier;}
        public bool TryGetModById(string id,out Mod m){m=HasModWithId(id)?entry:null;return m!=null;}
        public Task<bool> TryLoadAsync(IModSource source,DirectoryInfo folder){return Task.FromResult(false);}
        public Sprite GetThumbnail(Mod m){
            if(!icon){
                if(!plugin.pointerIcon)plugin.pointerIcon=MakePointer();
                icon=Sprite.Create(plugin.pointerIcon,new Rect(0,0,44,64),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            }
            return icon;
        }
        public void Enable(Mod m){if(m==entry)plugin.SetMultiplayer(true);}
        public void Disable(Mod m){if(m==entry)plugin.SetMultiplayer(false);}
        public bool IsEnabled(Mod m){return m==entry && plugin.multiplayerEnabled;}
        public void Dispose(){if(icon)UnityEngine.Object.Destroy(icon);}
        public void Unload(Mod m){}
        public void Reload(Mod m){}
        public void OnLoadMap(Map map){}
        public void OnUpdate(){}
        public void OnCreateModEntryUi(Mod mod,ModEntryUiBehaviour ui){}
    }
    void SetMultiplayer(bool value){
        if(!value && (Active || request!=null || room.HasValue))return;
        multiplayerEnabled=value;
        Config.Bind("General","Enabled",true,"Show multiplayer").Value=value;
        if(!value){pickingMap=false;CloseNetwork();}
        if(network)network.gameObject.SetActive(value);
    }
    static bool MenuStopsTime(Global game){
        return game.GetPausedMenu() && !(self && self.Active && self.scene==game);
    }
    static IEnumerable<CodeInstruction> KeepSimulation(IEnumerable<CodeInstruction> source){
        var code=source.ToList();
        var menu=AccessTools.Method(typeof(Global),"GetPausedMenu");
        var scale=AccessTools.Field(typeof(Global),"timeScaleTarget");
        for(int i=0;i+3<code.Count;i++)if(code[i].Calls(menu) && code[i+3].LoadsField(scale)){
            code[i].opcode=OpCodes.Call;code[i].operand=AccessTools.Method(typeof(Link),"MenuStopsTime");break;
        }
        return code;
    }
}
}
