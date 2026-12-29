using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace PlayLink {
public sealed partial class Link {
    Button play,network;
    Button[] original,sub;
    bool pickingMap,submenu,ru;
    Button[] browser;
    void CloseList(){
        if(browser!=null)foreach(var b in browser)if(b)Destroy(b.gameObject);
        browser=null;
    }
    void RoomsList(int page){
        CloseList();Refresh();
        foreach(var b in sub)b.gameObject.SetActive(false);
        var available=friends.Where(f=>RoomId(f)!=0).GroupBy(f=>RoomId(f)).Select(g=>g.First()).ToArray();
        if(page*4>=available.Length)page=0;
        var list=new System.Collections.Generic.List<Button>();
        foreach(var f in available.Skip(page*4).Take(4)){
            ulong id=RoomId(f);
            string title=Wire.Clean(f.Name,24).Replace("<","").Replace(">","");
            list.Add(Choice(title,-50*list.Count,()=>{ShowNetwork(false);pickingMap=false;JoinRoom(id);open=true;}));
        }
        if(available.Length==0){
            var empty=Choice(ru?"Нет доступных комнат":"No games found",0,()=>{});empty.interactable=false;list.Add(empty);
        }
        if(page>0)list.Add(Choice(ru?"Предыдущая страница":"Previous page",-200,()=>RoomsList(page-1)));
        if((page+1)*4<available.Length)list.Add(Choice(ru?"Следующая страница":"Next page",-50*list.Count,()=>RoomsList(page+1)));
        list.Add(Choice(ru?"Обновить":"Refresh",-50*list.Count-25,()=>RoomsList(0)));
        list.Add(Choice(ru?"Назад":"Back",-50*list.Count-25,()=>ShowNetwork(true)));
        browser=list.ToArray();
    }
    float findMenuAt;
    Button Choice(string label,float y,UnityEngine.Events.UnityAction click){
        var b=Instantiate(play,play.transform.parent,false);
        b.gameObject.SetActive(true);b.name=label;b.transform.localPosition=play.transform.localPosition+Vector3.up*y;
        b.onClick=new Button.ButtonClickedEvent();b.onClick.AddListener(click);
        var text=b.GetComponent("TextMeshProUGUI");
        if(text)text.GetType().GetProperty("text").SetValue(text,label,null);
        var rect=(RectTransform)b.transform;
        float left=rect.localPosition.x-rect.rect.width*rect.pivot.x;
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,480);
        var location=rect.localPosition;location.x=left+480*rect.pivot.x;rect.localPosition=location;
        return b;
    }
    void ShowNetwork(bool show){
        CloseList();submenu=show;
        foreach(var b in original)if(b)b.gameObject.SetActive(!show);
        network.gameObject.SetActive(!show);
        foreach(var b in sub)b.gameObject.SetActive(show);
    }
    void MenuTick(){
        if(quitting)return;
        if(pickingMap && Global.main && CatalogBehaviour.Main && MapLoaderBehaviour.CurrentMap){
            pickingMap=false;open=true;tab=0;CreateRoom();
        }
        if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Menu")return;
        if(network){
            if(submenu && Input.GetKeyDown(KeyCode.Escape))ShowNetwork(browser!=null);
            return;
        }
        if(Now<findMenuAt)return;findMenuAt=Now+.5f;
        play=FindObjectsOfType<Button>().FirstOrDefault(b=>b.name=="Play" && b.transform.parent && b.transform.parent.name=="Menu");
        if(!play)return;
        browser=null;submenu=false;
        original=play.transform.parent.GetComponentsInChildren<Button>().Where(b=>b.transform.parent==play.transform.parent).ToArray();
        foreach(var b in original)b.transform.localPosition+=Vector3.up*(b==play?25:-25);
        var caption=play.GetComponent("TextMeshProUGUI");
        var label=caption?(string)caption.GetType().GetProperty("text").GetValue(caption,null):"";
        ru=string.IsNullOrEmpty(label)?Application.systemLanguage==SystemLanguage.Russian:label.Any(c=>c>='А' && c<='я');
        network=Choice(ru?"Сетевая игра":"Multiplayer",-50,()=>ShowNetwork(true));
        sub=new[]{
            Choice(ru?"Создать комнату":"Host game",0,()=>{ShowNetwork(false);play.onClick.Invoke();pickingMap=true;}),
            Choice(ru?"Присоединиться":"Join game",-50,()=>RoomsList(0)),
            Choice(ru?"Назад":"Back",-150,()=>ShowNetwork(false))
        };
        play.onClick.AddListener(()=>pickingMap=false);
        ShowNetwork(false);
    }
}
}
