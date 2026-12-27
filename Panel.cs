using System;
using System.Collections.Generic;
using System.Linq;
using Steamworks;
using UnityEngine;
namespace PlayLink {
public sealed partial class Link {
    readonly Queue<string> lines=new Queue<string>();
    string draft="",search="";
    Friend[] friends=new Friend[0];
    Vector2 scroll;
    float lastLine;
    void Log(string s){lines.Enqueue(Wire.Clean(s,150));while(lines.Count>5)lines.Dequeue();lastLine=Now;}
    void Refresh(){
        friends=SteamClient.IsValid ? SteamFriends.GetFriends().Where(f=>f.IsOnline).OrderByDescending(f=>f.IsPlayingThisGame).ToArray():new Friend[0];
    }
    void OnGUI(){
        GUI.depth=-100;
        if(Active && scene && scene.camera){
            foreach(var p in peers)if(p.ready && Now-p.lastPointer<1){
                var v=scene.camera.WorldToScreenPoint(p.pointer);
                GUI.color=Color.cyan;
                GUI.Label(new Rect(v.x-6,Screen.height-v.y-11,200,25),"+  "+p.name);
                GUI.color=Color.white;
            }
            if(!open){
                GUI.Box(new Rect(12,12,270,26),"PLAYLINK    /    "+(host?"Хост":"Гость")+"    ·    "+peers.Count(p=>p.ready)+" в сети    ·    F8");
                if(Now-lastLine<6 && lines.Count>0)GUI.Box(new Rect(12,42,520,45),lines.Last());
            }
        }
        if(!open)return;
        var old=GUI.matrix;
        float z=Mathf.Min(Screen.width/760f,Screen.height/555f,1.4f);
        GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-720*z)/2,(Screen.height-524*z)/2,0),Quaternion.identity,new Vector3(z,z,1));
        Box(0,0,720,524,new Color(.057f,.081f,.12f,.99f));
        Box(0,0,720,4,mint);
        TextAt(24,15,280,"PLAYLINK   /   0.3",21,true);
        TextAt(322,16,315,host?"Хост   ·   друзья Steam":Guest?"Гость   ·   Steam":"People Playground   /   "+GameInfo.Version,14,false);
        if(Btn(636,16,62,"F8   ×",false))open=false;
        string[] tabs={"Комната","Друзья","Чат","Диагностика"};
        for(int i=0;i<4;i++)if(Btn(24+i*170,67,162,tabs[i],tab==i)){tab=i;if(i==1)Refresh();}
        Box(24,116,672,1,slate);
        if(!installed || !SteamClient.IsValid || !SteamClient.IsLoggedOn)TextAt(24,145,670,"Проверьте подключение к Steam и журнал загрузки.",16,false);
        else if(loading!=null || startingScene || request!=null)TextAt(24,150,670,status,17,true);
        else if(pendingMap && Guest){
            TextAt(24,145,660,"Переход на карту "+pendingMap.name,20,true);
            TextAt(24,195,660,"Несохранённые объекты текущей карты будут потеряны.",15,false);
            if(Btn(24,254,220,"Перейти без сохранения",true))Travel();
            if(Btn(255,254,130,"Отмена",false))Stop();
        }else if(tab==0)Session();
        else if(tab==1)FriendsPage();
        else if(tab==2)ChatPage();
        else Stats();
        Box(0,470,720,54,slate);
        TextAt(22,478,675,status,14,false);
        GUI.matrix=old;
    }
    int tab;
    Color mint=new Color(.33f,.92f,.78f),slate=new Color(.12f,.17f,.23f);
    void Box(float x,float y,float w,float h,Color c){
        GUI.color=c;GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);GUI.color=Color.white;
    }
    GUIStyle Style(int size,bool bold){
        var s=new GUIStyle(GUI.skin.label);s.fontSize=size;s.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
        s.normal.textColor=bold?Color.white:new Color(.8f,.85f,.92f);s.alignment=TextAnchor.MiddleLeft;
        s.richText=false;s.clipping=TextClipping.Clip;s.wordWrap=false;return s;
    }
    void TextAt(float x,float y,float w,string value,int size,bool bold){GUI.Label(new Rect(x,y,w,38),value,Style(size,bold));}
    bool Btn(float x,float y,float w,string label,bool hot){
        Rect r=new Rect(x,y,w,36);bool hover=r.Contains(Event.current.mousePosition);
        Box(x,y,w,36,hot?(hover?Color.white:mint):(hover?new Color(.22f,.31f,.4f):slate));
        var style=Style(14,true);style.alignment=TextAnchor.MiddleCenter;style.normal.textColor=hot?Color.black:Color.white;
        GUI.Label(r,label,style);return GUI.Button(r,"",GUIStyle.none);
    }
    void Session(){
        if(!Active){
            TextAt(24,138,670,"Совместная игра",23,true);
            TextAt(24,186,670,"До четырёх игроков   ·   Доступ для друзей хоста",16,false);
            if(Global.main && MapLoaderBehaviour.CurrentMap && CatalogBehaviour.Main){
                if(Btn(24,247,320,"Создать комнату",true))CreateRoom();
            }else TextAt(24,247,320,"Для создания откройте карту",14,false);
            if(Btn(362,247,334,"Подключиться к игре",false)){Refresh();tab=1;}
            TextAt(24,333,668,"Приглашение можно принять в Steam. Карта хоста загрузится автоматически.",15,false);
            return;
        }
        TextAt(24,128,490,(MapLoaderBehaviour.CurrentMap?MapLoaderBehaviour.CurrentMap.name:"Карта")+"   /   "+world.Count+" объектов   ·   "+count+" тел",17,true);
        if(Btn(550,130,146,"Отключиться",false)){Stop();status="Сеанс закрыт";return;}
        int y=185;
        foreach(var p in peers.ToArray()){
            TextAt(24,y,220,(p.ready?"●  ":"…  ")+p.name,15,true);
            TextAt(246,y,85,p.rtt+" мс",13,false);
            if(host){
                if(Btn(330,y,100,"Действия",p.edit))p.edit=!p.edit;
                if(Btn(438,y,80,"Спавн",p.spawn))p.spawn=!p.spawn;
                if(Btn(526,y,108,"Удаление",p.delete && p.edit))p.delete=!p.delete;
                if(Btn(642,y,54,"×",false)){excluded.Add(p.id);Remove(p,"Игрок отключён");}
            }
            y+=48;
        }
        if(host){
            TextAt(24,337,668,"Зелёным отмечены доступные игроку действия.",14,false);
            if(Btn(24,395,260,"Пригласить через Steam",true) && room.HasValue)SteamFriends.OpenGameInviteOverlay(room.Value.Id);
            if(Btn(295,395,190,"Список друзей",false)){Refresh();tab=1;}
        }else{
            TextAt(24,267,670,"Закройте меню через F8. Выберите предмет и нажмите Q или E.",15,false);
            TextAt(24,309,670,"ЛКМ — тянуть     F — активировать     X — закрепить     Delete — удалить",14,false);
            if(Btn(24,395,205,"Обновить мир",true) && peers[0].ready)Send(peers[0],Op.Sync);
        }
    }
    void FriendsPage(){
        TextAt(24,126,220,"Друзья онлайн",17,true);
        search=GUI.TextField(new Rect(244,132,298,28),search,40);
        if(Btn(554,127,142,"Обновить",false))Refresh();
        var list=friends.Where(f=>f.Name.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0).OrderByDescending(f=>RoomId(f)!=0).ToArray();
        scroll=GUI.BeginScrollView(new Rect(24,178,672,276),scroll,new Rect(0,0,646,Math.Max(270,list.Length*48)));
        if(list.Length==0)TextAt(5,10,620,"Нет друзей онлайн по этому запросу",15,false);
        int y=0;
        foreach(var f in list){
            ulong id=RoomId(f);
            TextAt(0,y,255,Wire.Clean(f.Name,30),15,true);
            TextAt(255,y,150,id!=0?"В комнате":f.IsPlayingThisGame?"В игре":"В сети",14,false);
            if(host && room.HasValue){
                if(Btn(419,y,220,"Пригласить",false)){
                    excluded.Remove(f.Id.Value);
                    status=room.Value.InviteFriend(f.Id)?"Приглашение отправлено":"Steam не отправил приглашение";
                    Trace(status);
                }
            }else if(!Active && id!=0 && Btn(419,y,220,"Подключиться к игре",true))JoinRoom(id);
            y+=48;
        }
        GUI.EndScrollView();
    }
    void ChatPage(){
        int y=135;foreach(var line in lines){TextAt(24,y,672,line,15,false);y+=44;}
        if(!Active){TextAt(24,400,670,"Чат доступен в комнате",15,false);return;}
        draft=GUI.TextField(new Rect(24,398,512,34),draft,100);
        if(Btn(548,397,148,"Отправить",true)&&draft.Trim().Length>0){
            string msg=Wire.Clean(draft);if(host)msg=Wire.Clean(SteamClient.Name,24)+" · "+msg;
            All(Op.Chat,w=>w.Write(msg));Log("Вы · "+draft);draft="";
        }
    }
    void Stats(){
        TextAt(24,132,670,"Steam Relay   /   "+SteamNetworkingUtils.Status+"      ·      Тела   "+count+"/256",17,true);
        int y=186;foreach(var p in peers){
            TextAt(24,y,670,p.name+"    "+p.rtt+" мс    ↑ "+p.sent+"    ↓ "+p.received+"    Пропущено "+p.drops+"    Ошибок "+p.errors,14,false);
            y+=51;
        }
        TextAt(24,350,670,"Журнал сеанса   ·   BepInEx/PlayLink.log",15,false);
        if(Btn(24,401,235,"Скопировать путь",false)){
            GUIUtility.systemCopyBuffer=System.IO.Path.Combine(BepInEx.Paths.BepInExRootPath,"PlayLink.log");status="Путь скопирован";
        }
    }
}
}


