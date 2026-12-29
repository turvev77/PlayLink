using System;
using System.Linq;
using System.Collections.Generic;
using Steamworks;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace PlayLink {
public sealed partial class Link {
    Button play,network;
    GameObject[] originals;
    readonly List<Button> rows=new List<Button>();
    bool pickingMap,inPause;
    int tab,backFrame=-1,listPage;
    float findMenuAt,nextMenuCheck;
    string lastMenuState;
    Peer selectedPeer;
    Button Choice(string label,Action action){
        var b=Instantiate(play,play.transform.parent,false);
        b.name=label;b.gameObject.SetActive(true);
        var page=b.GetComponent<PageSwitchButtonBehaviour>();if(page)Destroy(page);
        var hint=b.GetComponent<HasTooltipBehaviour>();if(hint)Destroy(hint);
        var text=b.GetComponent<TextMeshProUGUI>();
        text.richText=false;text.enableWordWrapping=false;
        text.text=label;text.enableAutoSizing=true;text.fontSizeMax=play.GetComponent<TextMeshProUGUI>().fontSize;
        text.fontSizeMin=Mathf.Min(17,text.fontSizeMax);text.overflowMode=TextOverflowModes.Ellipsis;
        b.onClick=new Button.ButtonClickedEvent();
        if(action!=null)b.onClick.AddListener(()=>{if(b && b.gameObject.activeInHierarchy)action();});
        else b.interactable=false;
        rows.Add(b);return b;
    }
    readonly Dictionary<Peer,TextMeshProUGUI> roster=new Dictionary<Peer,TextMeshProUGUI>();
    string PlayerLabel(Peer p){return Wire.Clean(p.name,18)+" · "+(p.ready?p.rtt+" ms":"…");}
    void PlayerRow(Peer p,Action action){
        roster[p]=Choice(PlayerLabel(p),action).GetComponent<TextMeshProUGUI>();
    }
    void ResetRows(){
        roster.Clear();
        foreach(var b in rows)if(b){b.gameObject.SetActive(false);Destroy(b.gameObject);}
        rows.Clear();
    }
    void CloseNetwork(){
        ResetRows();open=false;tab=0;selectedPeer=null;
        if(originals!=null)foreach(var o in originals)if(o)o.SetActive(true);
        originals=null;
        if(network)network.gameObject.SetActive(true);
    }
    void ShowNetwork(){
        if(!network)return;
        if(originals==null){
            originals=play.transform.parent.Cast<Transform>().Where(t=>t.gameObject.activeSelf && t!=network.transform).Select(t=>t.gameObject).ToArray();
            foreach(var o in originals)o.SetActive(false);
            network.gameObject.SetActive(false);
        }
        open=true;tab=0;BuildPage();
    }
    void Go(int page){tab=page;listPage=0;BuildPage();}
    void Back(){
        if(backFrame==Time.frameCount)return;
        backFrame=Time.frameCount;
        if(request!=null){CancelRequest("Cancelled");ShowNetwork();return;}
        if(pendingMap && !loadingScene){Stop();ShowNetwork();return;}
        if(tab!=0)Go(0);else CloseNetwork();
    }
    bool loadingScene {get{return startingScene || loading!=null;}}
    static bool ResumeInput(){
        if(!self || !self.inPause)return true;
        if(self.backFrame==Time.frameCount)return false;
        if(!self.open)return true;
        self.Back();return false;
    }
    string MenuState(){
        return (request!=null)+"|"+Active+"|"+status+"|"+peers.Count+"|"+string.Join(",",peers.Select(x=>x.id.ToString()+x.ready).ToArray());
    }
    void BuildPage(){
        if(!network || !open)return;
        ResetRows();lastMenuState=MenuState();
        if(request!=null){
            Choice(creating?"creating game…":"joining game…",null);
            Choice("cancel",Back);return;
        }
        if(pendingMap && !loadingScene){
            Choice("unsaved changes will be lost",null);
            Choice("change map",()=>{CloseNetwork();Travel();});
            Choice("cancel",Back);return;
        }
        if(loadingScene){Choice("loading…",null);return;}
        if(!SteamClient.IsValid || !SteamClient.IsLoggedOn){
            Choice("steam offline",null);Choice("retry",BuildPage);Choice("back",Back);return;
        }
        if(tab==1){RoomsList();return;}
        if(!Active){
            Choice("host game",()=>{
                if(inPause){CreateRoom();BuildPage();}
                else{CloseNetwork();play.onClick.Invoke();pickingMap=true;}
            });
            Choice("join game",()=>Go(1));Choice("back",Back);return;
        }
        if(tab==3 && !peers.Contains(selectedPeer)){tab=0;selectedPeer=null;}
        if(tab==3 && host && peers.Contains(selectedPeer)){
            var p=selectedPeer;
            PlayerRow(p,null);
            Choice("edit: "+(p.edit?"on":"off"),()=>{p.edit=!p.edit;Permissions(p);BuildPage();});
            Choice("spawn: "+(p.spawn?"on":"off"),()=>{p.spawn=!p.spawn;Permissions(p);BuildPage();});
            Choice("delete: "+(p.delete && p.edit?"on":"off"),p.edit?(Action)(()=>{p.delete=!p.delete;Permissions(p);BuildPage();}):null);
            Choice("kick",()=>{excluded.Add(p.id);Remove(p,"Player removed");Go(0);});
            Choice("back",Back);return;
        }
        if(host){
            Choice("invite friends",()=>{if(room.HasValue)SteamFriends.OpenGameInviteOverlay(room.Value.Id);});
            Choice(Wire.Clean(SteamClient.Name,18)+" · host",null);
            foreach(var p in peers.ToArray()){
                var player=p;
                PlayerRow(player,()=>{selectedPeer=player;Go(3);});
            }
        }else if(Guest){
            var p=peers[0];
            PlayerRow(p,null);
            Choice("resync",()=>{if(p.ready && Now>=p.nextSync){p.nextSync=Now+3;Send(p,Op.Sync);}});
        }
        Choice("diagnostics",Diagnostics);
        Choice(host?"close game room":"disconnect",()=>{Stop();CloseNetwork();});
        Choice("back",Back);
    }
    void RoomsList(){
        Refresh();
        var list=friends.Where(f=>RoomId(f)!=0).GroupBy(RoomId).Select(g=>g.First()).ToArray();
        if(listPage*4>=list.Length)listPage=0;
        foreach(var friend in list.Skip(listPage*4).Take(4)){
            var f=friend;ulong id=RoomId(f);
            Choice(Wire.Clean(f.Name,24),()=>{
                if(id!=0){pickingMap=false;JoinRoom(id);BuildPage();}
            });
        }
        if(list.Length==0)Choice("no games found",null);
        if(listPage>0)Choice("previous",()=>{listPage--;BuildPage();});
        if((listPage+1)*4<list.Length)Choice("next",()=>{listPage++;BuildPage();});
        Choice("refresh",BuildPage);Choice("back",Back);
    }
    void Diagnostics(){
        var info=string.Join("\n",peers.Select(p=>Wire.Clean(p.name,18)+"   "+p.rtt+" ms   "+p.drops+" dropped").ToArray());
        DialogBoxManager.Dialog("Steam Relay   "+SteamNetworkingUtils.Status+"\n"+count+" bodies\n"+info,
            new DialogButton("copy log path",true,()=>GUIUtility.systemCopyBuffer=System.IO.Path.Combine(BepInEx.Paths.BepInExRootPath,"PlayLink.log")),
            new DialogButton("back",true));
    }
    void MenuTick(){
        if(quitting)return;
        if(pickingMap && Global.main && CatalogBehaviour.Main && MapLoaderBehaviour.CurrentMap){
            pickingMap=false;CreateRoom();
        }
        bool main=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Menu";
        if(!network || inPause==main){
            if(Now<findMenuAt)return;findMenuAt=Now+.25f;
            Button source=null;
            if(main)source=FindObjectsOfType<Button>().FirstOrDefault(b=>b.name=="Play" && b.transform.parent && b.transform.parent.name=="Menu");
            else if(Global.main && Global.main.PauseMenu)source=Global.main.PauseMenu.GetComponentsInChildren<Button>(true).FirstOrDefault(b=>b.name=="Resume");
            if(!source)return;
            CloseNetwork();play=source;inPause=!main;
            network=Choice("multiplayer",ShowNetwork);rows.Clear();
            network.transform.SetSiblingIndex(play.transform.GetSiblingIndex()+1);
            if(main)play.onClick.AddListener(()=>pickingMap=false);
        }
        if(inPause && !Global.main)return;
        if(pendingMap && !loadingScene && Guest && !open && inPause){
            Global.main.OpenPauseMenu();ShowNetwork();
        }
        if(!open)return;
        if(inPause && !Global.main.GetPausedMenu()){CloseNetwork();return;}
        if(Input.GetKeyDown(KeyCode.Escape) && !DialogBox.IsAnyDialogboxOpen){Back();return;}
        if(Now>=nextMenuCheck){
            nextMenuCheck=Now+.2f;
            if(lastMenuState!=MenuState())BuildPage();
            else foreach(var row in roster)if(row.Value)row.Value.text=PlayerLabel(row.Key);
        }
    }
}
}
