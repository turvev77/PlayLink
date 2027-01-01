using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Steamworks;
using HarmonyLib;
namespace PPGO {
public sealed partial class Link {
    int saveLimit=Wire.MaxBuildBytes;
    readonly Dictionary<ulong,int> byPlayer=new Dictionary<ulong,int>();
    readonly Dictionary<ulong,float> kicked=new Dictionary<ulong,float>();
    bool clearing;
    bool HasSpace(Peer p,int amount){
        int used;byPlayer.TryGetValue(p.id,out used);
        return amount>=0 && used<=p.limit-amount;
    }
    void Attribute(Item item,ulong owner){
        item.owner=owner;if(owner==0)return;
        int n;byPlayer.TryGetValue(owner,out n);byPlayer[owner]=n+1;
    }
    void Uncount(Item item){
        int n;if(item.owner==0 || !byPlayer.TryGetValue(item.owner,out n))return;
        if(n<=1)byPlayer.Remove(item.owner);else byPlayer[item.owner]=n-1;
    }
    void Moderate(Peer p,bool ban){
        if(!host || !peers.Contains(p))return;
        if(ban){
            if(excluded.Count>=64){Log("Список блокировок заполнен");return;}
            excluded.Add(p.id);
            if(room.HasValue)room.Value.SetData("blocked",string.Join(",",excluded.Select(x=>x.ToString()).ToArray()));
        }else kicked[p.id]=Now+15;
        Remove(p,ban?"Player banned":"Player removed");Go(0);
    }
    bool CanJoin(ulong id){
        float until;return !excluded.Contains(id) && (!kicked.TryGetValue(id,out until) || until<=Now);
    }
    void LoadBans(string value){
        excluded.Clear();
        foreach(var part in (value??"").Split(',').Take(64)){ulong id;if(ulong.TryParse(part,out id))excluded.Add(id);}
    }
    void ToggleSpectator(Peer p){
        if(!p.spectating){
            p.savedEdit=p.edit;p.savedSpawn=p.spawn;p.savedDelete=p.delete;p.savedClear=p.clear;
            p.edit=p.spawn=p.delete=p.clear=false;
        }else{
            p.edit=p.savedEdit;p.spawn=p.savedSpawn;p.delete=p.savedDelete;p.clear=p.savedClear;
        }
        p.spectating=!p.spectating;Permissions(p);BuildPage();
    }
    void ManagePlayer(Peer p){
        PlayerRow(p,null);
        if(p.ready)Choice(T("admin: ")+(p.admin?T("on"):T("off")),()=>{p.admin=!p.admin;Permissions(p);PublishRoster();BuildPage();});
        Choice(T("spectator: ")+(p.spectating?T("on"):T("off")),()=>ToggleSpectator(p));
        if(!p.spectating){
            Choice(T("edit: ")+(p.edit?T("on"):T("off")),()=>{p.edit=!p.edit;Permissions(p);BuildPage();});
            Choice(T("spawn: ")+(p.spawn?T("on"):T("off")),()=>{p.spawn=!p.spawn;Permissions(p);BuildPage();});
            Choice(T("delete: ")+(p.delete && p.edit?T("on"):T("off")),p.edit?(Action)(()=>{p.delete=!p.delete;Permissions(p);BuildPage();}):null);
            Choice(T("clear: ")+(p.clear?T("on"):T("off")),()=>{p.clear=!p.clear;Permissions(p);BuildPage();});
            Choice(T("items: ")+p.limit,()=>{p.limit=p.limit==Wire.MaxObjects?50:p.limit==50?200:p.limit==200?1000:Wire.MaxObjects;PublishRights(p);BuildPage();});
        }
        if(p.ready && !p.spectating)Choice(T("transfer host"),()=>Transfer(p));
        Choice(T("kick"),()=>Moderate(p,false));
        Choice(T("ban"),()=>DialogBoxManager.Dialog(T("Ban this player for this room?"),new DialogButton(T("cancel"),true),new DialogButton(T("ban"),true,()=>Moderate(p,true))));
        BackRow();
    }
    void ChangeSaveLimit(){
        saveLimit=saveLimit==Wire.MaxBuildBytes?262144:saveLimit*2;
        foreach(var p in peers){p.build=null;Permissions(p);}
        BuildPage();
    }
    void ConfirmClear(ClearButtonBehaviour button){
        if(DialogBox.IsAnyDialogboxOpen || !scene)return;
        if(host){RunClear(button);return;}
        if(!Guest)return;
        var player=peers[0];
        if(!player.ready || !player.clear){Log("Очистка выключена хостом");return;}
        Send(player,Op.Clear);
    }
    void RunClear(ClearButtonBehaviour button){
        clearing=true;
        try{AccessTools.Method(typeof(ClearButtonBehaviour),"ClearEverything").Invoke(button,null);}
        finally{clearing=false;}
    }
}
}
