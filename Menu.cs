using System;
using System.Linq;
using System.Collections.Generic;
using Steamworks;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace PPGO {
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
        text.enableAutoSizing=false;text.fontSize=play.GetComponent<TextMeshProUGUI>().fontSize;
        text.text=label;text.overflowMode=TextOverflowModes.Ellipsis;
        // Keep the native layout width so the left edge stays aligned with Play.
        var margin=text.margin;
        margin.z-=Mathf.Clamp(((RectTransform)play.transform.parent.GetComponentInParent<Canvas>().rootCanvas.transform).rect.width-260,0,240);
        text.margin=margin;
        b.onClick=new Button.ButtonClickedEvent();
        if(action!=null)b.onClick.AddListener(()=>{
            if(!b || !b.gameObject.activeInHierarchy)return;
            var sound=UISoundBehaviour.Main;if(sound)sound.Blip();
            action();
        });
        else b.interactable=false;
        rows.Add(b);return b;
    }
    readonly Dictionary<Peer,TextMeshProUGUI> roster=new Dictionary<Peer,TextMeshProUGUI>();
    string PlayerLabel(Peer p){return Wire.Clean(p.name,18)+" · "+(p.ready?p.rtt+" ms":"…");}
    void TintRow(Button row,byte tint){
        var color=palette[tint%palette.Length];
        var text=row.GetComponent<TextMeshProUGUI>();
        var colors=row.colors;
        colors.normalColor=colors.disabledColor=colors.selectedColor=Color.white;
        row.colors=colors;text.color=Color.white;
        var margin=text.margin;
        float size=text.fontSize;
        margin.x+=size; text.margin=margin;
        if(!pointerIcon)pointerIcon=MakePointer();
        var icon=new GameObject("Cursor",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
        icon.transform.SetParent(row.transform,false);icon.texture=pointerIcon;icon.color=color;
        var r=icon.rectTransform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,.5f);
        r.sizeDelta=new Vector2(size*.58f,size*.84f);r.anchoredPosition=new Vector2(margin.x-size,0);
        text.richText=true;
    }
    string ColoredName(string name,byte tint,string detail){
        var clean=Wire.Clean(name??"",18).Replace("<","‹").Replace(">","›");
        return "<color=#"+ColorUtility.ToHtmlStringRGB(palette[tint%palette.Length])+">"+clean+"</color><color=#929292> · "+detail+"</color>";
    }
    void PlayerRow(Peer p,Action action){
        var row=Choice(PlayerLabel(p),action);TintRow(row,p.tint);Face(row,p.id);
        roster[p]=row.GetComponent<TextMeshProUGUI>();UpdatePlayer(p,roster[p]);
    }
    void UpdatePlayer(Peer p,TextMeshProUGUI text){
        text.text=ColoredName(p.name,p.tint,Guest && peers[0]==p?T("host")+" · "+p.rtt+" ms":p.admin?T("admin"):p.ready?p.rtt+" ms":"…");
        var child=text.transform.Find("Cursor");var icon=child?child.GetComponent<RawImage>():null;if(icon)icon.color=palette[p.tint%palette.Length];
    }
    void OwnRow(){
        var row=Choice(T("you"),()=>{myColor=(byte)((myColor+1)%palette.Length);BuildPage();});
        TintRow(row,myColor);Face(row,SteamClient.SteamId.Value);
        row.GetComponent<TextMeshProUGUI>().text=ColoredName(SteamClient.Name,myColor,T(host?"host":Guest && peers[0].admin?"admin":"you"));
    }
    RectTransform rosterGap,backGap;
    void BackRow(){
        backGap=Gap("Back spacing",1f);
        Choice(T("back"),Back);
    }
    void SeparateRoster(){
        rosterGap=Gap("Roster spacing",.42f);
    }
    RectTransform Gap(string title,float fraction){
        var gap=(RectTransform)new GameObject(title,typeof(RectTransform),typeof(LayoutElement)).transform;
        gap.SetParent(play.transform.parent,false);
        float height=((RectTransform)play.transform).rect.height*fraction;
        gap.sizeDelta=new Vector2(1,height);
        var layout=gap.GetComponent<LayoutElement>();
        layout.minHeight=layout.preferredHeight=height;
        return gap;
    }
    void ResetRows(){
        if(backGap){backGap.gameObject.SetActive(false);Destroy(backGap.gameObject);backGap=null;}
        if(rosterGap){rosterGap.gameObject.SetActive(false);Destroy(rosterGap.gameObject);rosterGap=null;}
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
        if(tab==16)Go(Active?9:0);else if(tab==15)Go(9);else if(tab==13){tab=5;BuildPage();}else if(tab==11)Go(9);else if(tab==12)Go(11);else if(tab==10)Go(9);else if(tab!=0)Go(0);else CloseNetwork();
    }
    bool loadingScene {get{return startingScene || loading!=null;}}
    static bool ResumeInput(){
        if(!self || !self.inPause)return true;
        if(self.backFrame==Time.frameCount)return false;
        if(!self.open)return true;
        self.Back();return false;
    }
    string MenuState(){
        return (request!=null)+"|"+Active+"|"+status+"|"+otherPlayers.Count+"|"+peers.Count+"|"+string.Join(",",peers.Select(x=>x.id.ToString()+x.ready+x.admin).ToArray());
    }
    void BuildPage(){
        if(!network || !open)return;
        ResetRows();lastMenuState=MenuState();
        if(entering){Choice(T("password required"),null);return;}
        if(request!=null){
            Choice(T(creating?"creating game…":"joining game…"),null);
            Choice(T("cancel"),Back);return;
        }
        if(pendingMap && !loadingScene){
            Choice(T("unsaved changes will be lost"),null);
            Choice(T("change map"),()=>{CloseNetwork();Travel();});
            Choice(T("cancel"),Back);return;
        }
        if(loadingScene){Choice(T("loading…"),null);return;}
        if(tab==16){InterfacePage();return;}
        if(!SteamClient.IsValid || !SteamClient.IsLoggedOn){
            Choice(T("steam offline"),null);Choice(T("interface"),()=>Go(16));Choice(T("retry"),BuildPage);BackRow();return;
        }
        RoomPage();
    }
    void RoomPage(){
        if(tab==1){RoomsList();return;}
        if(!Active){
            if(tab==4){RequiredMods();return;}
            if(tab==0 && conflicts.Count>0)Choice(T("required mods"),()=>Go(4));
            if(tab==5){ServerPage();return;}
            if(tab==13){RoomInfo();return;}
            if(tab==6){HostPage();return;}
            Choice(T("host game"),()=>{LoadOptions();Go(6);});
            Choice(T("join game"),()=>Go(1));
            Choice(T("public games"),Browse);Choice(T("interface"),()=>Go(16));BackRow();return;
        }
        if(Guest && peers[0].admin && tab==14){AdminPage();return;}
        if(host && tab==15){BackupPage();return;}
        if(host && (tab==11 || tab==12)){MapPage();return;}
        if(tab==9){SavePage();return;}
        if(tab==10){ChooseRecipient();return;}
        if(tab==3 && !peers.Contains(selectedPeer)){tab=0;selectedPeer=null;}
        if(tab==3 && host && peers.Contains(selectedPeer)){
            ManagePlayer(selectedPeer);return;
        }
        if(host){
            OwnRow();
            if(listPage*4>=peers.Count)listPage=0;
            foreach(var p in peers.Skip(listPage*4).Take(4).ToArray()){
                var player=p;
                PlayerRow(player,()=>{selectedPeer=player;Go(3);});
            }
            if(peers.Count>4)Choice(T(listPage==0?"more players":"previous players"),()=>{listPage=1-listPage;BuildPage();});
            Choice(T("invite friends"),()=>{if(room.HasValue)SteamFriends.OpenGameInviteOverlay(room.Value.Id);});
        }else if(Guest){
            var p=peers[0];
            PlayerRow(p,null);OwnRow();
            foreach(var q in otherPlayers.Values.Where(x=>Now-x.lastPointer<2).Take(6))PlayerRow(q,null);
            if(p.admin)Choice(T("moderate"),()=>Go(14));
            Choice(T("resync"),()=>{if(p.ready && Now>=p.nextSync){p.nextSync=Now+3;Send(p,Op.Sync);}});
        }
        SeparateRoster();
        Choice(T(host?"close game room":"disconnect"),()=>{Stop();CloseNetwork();});
        Choice(T("settings"),()=>Go(9));
        BackRow();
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
        if(list.Length==0)Choice(T("no games found"),null);
        if(listPage>0)Choice(T("previous"),()=>{listPage--;BuildPage();});
        if((listPage+1)*4<list.Length)Choice(T("next"),()=>{listPage++;BuildPage();});
        Choice(T("refresh"),BuildPage);BackRow();
    }
    void Diagnostics(){
        var info=string.Join("\n",peers.Select(p=>Wire.Clean(p.name,18)+"   "+p.rtt+(russian?" мс   разброс ":" ms   jitter ")+p.jitter.ToString("F0")+(russian?" мс   потери ":" ms   ping loss ")+(p.probes==0?"—":(100f*(p.probes-p.answers)/p.probes).ToString("F1")+"%")).ToArray());
        DialogBoxManager.Dialog(fps.ToString("F0")+" FPS   "+count+(russian?" тел\nSteam Relay   ":" bodies\nSteam Relay   ")+SteamNetworkingUtils.Status+"\n"+info,
            new DialogButton(T("copy log path"),true,()=>GUIUtility.systemCopyBuffer=System.IO.Path.Combine(BepInEx.Paths.BepInExRootPath,"PPGO.log")),
            new DialogButton(T("back"),true));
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
            network=Choice(T("multiplayer"),ShowNetwork);rows.Clear();
            network.transform.SetSiblingIndex(play.transform.GetSiblingIndex()+1);
            if(main)play.onClick.AddListener(()=>pickingMap=false);
        }
        if(main && pickingMap && play && play.gameObject.activeInHierarchy && play.transform.lossyScale.x>.01f){
            pickingMap=false;ShowNetwork();Go(6);return;
        }
        if(inPause && !Global.main)return;
        if(pendingMap && !loadingScene && Guest && !open && inPause){
            Global.main.OpenPauseMenu();ShowNetwork();
        }
        if(!open)return;
        if(inPause && !Global.main.GetPausedMenu()){CloseNetwork();return;}
        if(Input.GetKeyDown(KeyCode.Escape) && !DialogBox.IsAnyDialogboxOpen){Back();return;}
        if(tab==5 && !Active && request==null && !DialogBox.IsAnyDialogboxOpen)ScrollRooms();
        if(Now>=nextMenuCheck){
            nextMenuCheck=Now+.2f;
            if(lastMenuState!=MenuState())BuildPage();
            else foreach(var row in roster)if(row.Value)UpdatePlayer(row.Key,row.Value);
        }
    }
}
}

