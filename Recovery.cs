using Steamworks;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    void MarkClosed(){
        if(!host || !room.HasValue || !SteamClient.IsValid)return;
        try{
            var l=room.Value;
            if(l.Owner.Id.Value!=SteamClient.SteamId.Value)return;
            l.SetData("closed","1");l.SetJoinable(false);
            l.SetData("access","closed");
            SteamFriends.SetRichPresence("connect","");
        }catch(System.Exception ex){Logger.LogWarning(ex.Message);}
    }
    // Both vanilla Play and double-click commit the selection through ClearMap(mask,true).
    static bool NativeMap(Global __instance,bool __1){
        if(!__1 || !self || !self.Active || __instance!=self.scene)return true;
        var target=MapLoaderBehaviour.CurrentMap;
        if(!target || target!=MapLoaderBehaviour.SelectedMap)return true;
        if(self.loading!=null){MapLoaderBehaviour.CurrentMap=self.pendingMap;return false;}
        if(!self.host || !MapReady(LoadedMap) || string.IsNullOrEmpty(target.UniqueIdentity)){
            MapLoaderBehaviour.CurrentMap=LoadedMap;MapLoaderBehaviour.SelectedMap=LoadedMap;
            self.Log(self.host?"Map unavailable":"Only the host can choose a map");
            return false;
        }
        self.FollowMap(target);return false;
    }
    void FollowMap(Map target){
        if(!target || loading!=null)return;
        CloseNetwork();
        pendingMap=target;Travel();
    }
}
}
