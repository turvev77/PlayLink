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
    readonly Dictionary<ulong,Peer> otherPlayers=new Dictionary<ulong,Peer>();
    void SharePointers(){
        foreach(var viewer in peers)if(viewer.ready){
            var others=peers.Where(p=>p!=viewer && p.ready && p.cursorSeq!=0 && Now-p.lastPointer<1).Take(2).ToArray();
            if(others.Length==0)continue;
            Send(viewer,Op.Pointers,w=>{
                w.Write((byte)others.Length);
                foreach(var other in others){
                    w.Write(other.id);w.Write(other.name);w.Write(other.cursorSeq);WritePos(w,other.pointer);
                }
            },true);
        }
    }
    void ReceivePointers(System.IO.BinaryReader r){
        foreach(var key in otherPlayers.Where(x=>Now-x.Value.lastPointer>1).Select(x=>x.Key).ToArray())otherPlayers.Remove(key);
        int n=r.ReadByte();if(n>2)return;
        for(int i=0;i<n;i++){
            ulong id=r.ReadUInt64();string name=Wire.Clean(Wire.Str(r,24),24);
            uint seq=r.ReadUInt32();var pos=ReadPos(r);Peer p;
            if(!otherPlayers.TryGetValue(id,out p)){
                if(otherPlayers.Count>=2)continue;
                otherPlayers[id]=p=new Peer{id=id,name=name};
            }
            if(!Wire.Newer(p.cursorSeq,seq))continue;
            p.origin=p.cursorSeq==0?pos:CursorAt(p);
            p.blendTime=Mathf.Clamp(Now-p.lastPointer,.02f,.08f);
            p.pointer=pos;p.lastPointer=Now;p.cursorSeq=seq;
        }
    }
    void DrawPointer(Peer p,Color color){
        if(p.cursorSeq==0 || Now-p.lastPointer>=1)return;
        var v=scene.camera.WorldToScreenPoint(CursorAt(p));
        GUI.color=color;
        GUI.Label(new Rect(v.x-6,Screen.height-v.y-11,230,25),"+  "+p.name);
        GUI.color=Color.white;
    }
    int tab;
    readonly Color mint=new Color32(178,177,255,255),paper=new Color32(248,248,250,255),
        ink=new Color32(13,14,17,255),muted=new Color32(174,176,190,255),rule=new Color(1,1,1,.11f);
    readonly string[] pages={"Комната","Друзья","Чат","Диагностика"};
    readonly Dictionary<int,GUIStyle> typography=new Dictionary<int,GUIStyle>();
    Texture2D backdrop,chain;
    GUIStyle input;
    float openedAt,tabAt;
    bool visible;
    static Texture2D Art(int width,int height,Func<float,float,Color> sample){
        var pixels=new Color32[width*height];
        for(int y=0;y<height;y++)for(int x=0;x<width;x++)
            pixels[(height-1-y)*width+x]=sample(x,y);
        var tex=new Texture2D(width,height,TextureFormat.RGBA32,false);
        tex.hideFlags=HideFlags.HideAndDontSave;tex.wrapMode=TextureWrapMode.Clamp;
        tex.SetPixels32(pixels);tex.Apply(false,true);return tex;
    }
    void Prepare(){
        if(backdrop)return;
        backdrop=Art(760,530,(x,y)=>{
            float dx=(x-587)/252,dy=(y-225)/222;
            float a=Mathf.Exp(-dx*dx-dy*dy);
            float dot=x%20==10 && y%20==10?.105f:0;
            return new Color(.034f+.097f*a+dot,.038f+.092f*a+dot,.044f+.197f*a+dot);
        });
        chain=Art(600,520,(x,y)=>{
            float u=(x-300)*.91f-(y-260)*.415f,v=(x-300)*.415f+(y-260)*.91f;
            float front=-999;Color pixel=Color.clear;
            for(int sign=-1;sign<=1;sign+=2){
                float dx=u-sign*89,dy=v*.88f;
                float r=Mathf.Sqrt(dx*dx+dy*dy);
                float t=(r-117)/29;
                if(Mathf.Abs(t)>1)continue;
                float z=Mathf.Sqrt(1-t*t),depth=z*29+sign*v*.49f;
                if(depth<=front)continue;
                front=depth;
                float light=(-.52f*dx-.84f*dy)/r;
                float reflection=.5f+.5f*Mathf.Cos(8*t+2*light+.6f*sign);
                float shine=Mathf.Pow(Mathf.Max(0,light*t+.53f*z),5);
                float glint=Mathf.Pow(1-z,2);
                float shade=.12f+.4f*z+.25f*light+.21f*reflection+.55f*shine+.62f*glint;
                if(sign*v<0 && Mathf.Abs(u)<70)shade*=1-.42f*(1-Mathf.Abs(u)/70)*Mathf.Clamp01(Mathf.Abs(v)/57);
                var baseColor=sign<0?new Color(.72f,.73f,1):new Color(.97f,.98f,1);
                pixel=baseColor*shade+new Color(.06f,.055f,.14f)*reflection;
                pixel.a=Mathf.Clamp01((1-Mathf.Abs(t))*29);
            }
            return pixel;
        });
    }
    void Round(Rect rect,Color color,float radius=0,float stroke=0){
        GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,color,stroke,radius);
    }
    GUIStyle TypeStyle(int size,bool bold,TextAnchor align){
        int key=size*100+(bold?10:0)+(int)align;
        GUIStyle style;
        if(!typography.TryGetValue(key,out style)){
            style=new GUIStyle(GUIStyle.none){font=GUI.skin.label.font,fontSize=size,fontStyle=bold?FontStyle.Bold:FontStyle.Normal,
                alignment=align,richText=false,clipping=TextClipping.Clip,wordWrap=false};
            typography[key]=style;
        }
        return style;
    }
    void Label(Rect rect,string text,int size,Color color,bool bold=false,TextAnchor align=TextAnchor.MiddleLeft){
        var style=TypeStyle(size,bold,align);style.normal.textColor=color;GUI.Label(rect,text,style);
    }
    void TextAt(float x,float y,float w,string value,int size,bool bold){
        Label(new Rect(x,y,w,38),value,size,bold?paper:muted,bold);
    }
    bool Pill(Rect rect,string label,bool hot,bool nav=false,int size=14){
        bool over=GUI.enabled && rect.Contains(Event.current.mousePosition);
        bool down=over && Input.GetMouseButton(0);
        Rect surface=rect;
        if(down){surface.x+=1;surface.width-=2;surface.y+=1;surface.height-=2;}
        var fill=hot?(over?(Color)new Color32(214,213,255,255):paper):new Color(1,1,1,over?.145f:nav?0:.062f);
        Round(surface,fill,surface.height*.5f);
        if(!hot && !nav)Round(surface,over?new Color(1,1,1,.25f):rule,surface.height*.5f,1);
        Label(surface,label,size,hot?ink:over?Color.white:GUI.enabled?paper:muted,hot,TextAnchor.MiddleCenter);
        return GUI.Button(rect,GUIContent.none,GUIStyle.none);
    }
    bool Btn(float x,float y,float w,string label,bool hot){return Pill(new Rect(x,y,w,36),label,hot);}
    string Field(Rect rect,string text,int limit,string hint,string name){
        if(input==null){
            input=new GUIStyle(GUIStyle.none){font=GUI.skin.label.font,fontSize=15,alignment=TextAnchor.MiddleLeft,
                padding=new RectOffset(15,15,0,0),richText=false,clipping=TextClipping.Clip};
            input.normal.textColor=input.focused.textColor=input.hover.textColor=input.active.textColor=paper;
        }
        bool focused=GUI.GetNameOfFocusedControl()==name;
        Round(rect,new Color(0,0,0,.4f),18);Round(rect,focused?mint:rule,18,1);
        if(text.Length==0 && !focused)TextAt(rect.x+15,rect.y-1,rect.width-28,hint,14,false);
        GUI.SetNextControlName(name);return GUI.TextField(rect,text,limit,input);
    }
    void Page(int index){
        if(index==tab)return;
        tab=index;tabAt=Now;GUI.FocusControl(null);
        if(tab==1)Refresh();
    }
    void OnGUI(){
        GUI.depth=-100;
        if(Active && scene && scene.camera && !open){
            int colorIndex=0;
            foreach(var p in peers)if(p.ready)DrawPointer(p,colorIndex++==0?Color.cyan:colorIndex==2?mint:new Color(1,.77f,.35f));
            foreach(var p in otherPlayers.Values)DrawPointer(p,colorIndex++==1?mint:new Color(1,.77f,.35f));
            int online=1+peers.Count(p=>p.ready)+otherPlayers.Values.Count(p=>Now-p.lastPointer<1);
            Round(new Rect(14,14,215,34),new Color(.035f,.04f,.05f,.91f),17);
            Round(new Rect(28,28,7,7),mint,4);
            Label(new Rect(45,14,175,34),"PlayLink     "+(host?"Хост":"Гость")+"    "+online+"/4     F8",14,paper,true);
            if(Now-lastLine<6 && lines.Count>0){
                string note=lines.Last();float w=Mathf.Min(Screen.width-30,Mathf.Max(130,TypeStyle(14,false,TextAnchor.MiddleLeft).CalcSize(new GUIContent(note)).x+32));
                Round(new Rect(14,54,w,34),new Color(.035f,.04f,.05f,.9f),17);
                Label(new Rect(29,54,w-28,34),note,14,paper);
            }
        }
        if(!open){visible=false;return;}
        Prepare();
        if(!visible){openedAt=tabAt=Now;visible=true;}
        float ease=1-Mathf.Pow(1-Mathf.Clamp01((Now-openedAt)*5),3);
        float z=Mathf.Min(Screen.width/795f,Screen.height/568f,1.55f);
        var old=GUI.matrix;var oldColor=GUI.color;
        Round(new Rect(0,0,Screen.width,Screen.height),new Color(0,0,0,.42f*ease));
        GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-760*z)/2,(Screen.height-530*z)/2+12*(1-ease),0),Quaternion.identity,new Vector3(z,z,1));
        try{
            Round(new Rect(-5,5,770,534),new Color(0,0,0,.21f),31);
            GUI.DrawTexture(new Rect(0,0,760,530),backdrop,ScaleMode.StretchToFill,true,0,Color.white,0,26);
            Round(new Rect(0,0,760,530),new Color(1,1,1,.16f),26,1);
            GUI.DrawTexture(new Rect(23,15,46,40),chain);
            Label(new Rect(71,15,110,40),"PlayLink",21,paper,true);
            Round(new Rect(185,13,418,44),new Color(0,0,0,.24f),22);
            Round(new Rect(185,13,418,44),rule,22,1);
            float x=190;
            for(int i=0;i<4;i++){
                float width=i==2?71:i==3?129:104;
                if(Pill(new Rect(x,18,width,34),pages[i],i==tab,true,14))Page(i);
                x+=width;
            }
            if(Btn(658,17,76,"F8   ×",false))open=false;
            Round(new Rect(26,70,708,1),rule);
            GUI.BeginGroup(new Rect(20,-12+6*Mathf.Exp(-20*(Now-tabAt)),720,478));
            try{
                if(!installed || !SteamClient.IsValid || !SteamClient.IsLoggedOn){
                    TextAt(24,152,660,"Нет связи со Steam",29,true);
                    TextAt(24,203,660,"Проверьте подключение и журнал загрузки PlayLink.",16,false);
                }else if(loading!=null || startingScene || request!=null)TextAt(24,201,670,status,21,true);
                else if(pendingMap && Guest){
                    TextAt(24,145,660,"Переход на карту "+pendingMap.name,25,true);
                    TextAt(24,195,660,"Несохранённые объекты текущей карты будут потеряны.",15,false);
                    if(Btn(24,254,220,"Перейти без сохранения",true))Travel();
                    if(Btn(255,254,130,"Отмена",false))Stop();
                }else if(tab==0)Session();
                else if(tab==1)FriendsPage();
                else if(tab==2)ChatPage();
                else Stats();
            }finally{GUI.EndGroup();}
            Round(new Rect(26,470,708,1),rule);
            Round(new Rect(34,497,7,7),SteamClient.IsValid && SteamClient.IsLoggedOn?new Color(.58f,.91f,.74f):muted,4);
            Label(new Rect(52,480,505,40),!SteamClient.IsValid || !SteamClient.IsLoggedOn?"Steam недоступен":!Active && status.StartsWith("Steam")?"Steam":status,13,muted);
            Label(new Rect(561,480,164,40),"0.1.10   /   ALPHA",12,muted,true,TextAnchor.MiddleRight);
        }finally{GUI.matrix=old;GUI.color=oldColor;}
    }
    void Session(){
        if(!Active){
            bool ready=Global.main && MapLoaderBehaviour.CurrentMap && CatalogBehaviour.Main;
            float bob=4*Mathf.Sin(Now*1.35f);
            GUI.DrawTexture(new Rect(386,127+bob,330,286),chain);
            Label(new Rect(26,125,380,28),"PEOPLE PLAYGROUND    /    CO-OP",12,mint,true);
            Label(new Rect(22,157,389,80),"Играйте",62,paper,true);
            Label(new Rect(22,219,389,80),"вместе.",62,paper,true);
            TextAt(26,302,415,"До четырёх игроков в комнате Steam",17,false);
            if(ready){
                if(Pill(new Rect(24,365,183,46),"Создать комнату",true,false,16))CreateRoom();
            }else TextAt(24,370,210,"Откройте карту для хоста",14,false);
            if(Pill(new Rect(ready?219:238,365,177,46),"Подключиться",!ready,false,16))Page(1);
            return;
        }
        TextAt(24,128,490,(MapLoaderBehaviour.CurrentMap?MapLoaderBehaviour.CurrentMap.name:"Карта")+"   /   "+world.Count+"/1024 объектов   ·   "+count+" тел",17,true);
        if(Btn(550,130,146,"Отключиться",false)){Stop();status="Сеанс закрыт";return;}
        int y=185;
        foreach(var p in peers.ToArray()){
            TextAt(24,y,220,(p.ready?"●  ":"…  ")+p.name,15,true);
            TextAt(246,y,85,p.rtt+" мс",13,false);
            if(host){
                if(Btn(330,y,100,"Действия",p.edit)){p.edit=!p.edit;Permissions(p);}
                if(Btn(438,y,80,"Спавн",p.spawn)){p.spawn=!p.spawn;Permissions(p);}
                GUI.enabled=p.edit;
                if(Btn(526,y,108,"Удаление",p.delete && p.edit)){p.delete=!p.delete;Permissions(p);}
                GUI.enabled=true;
                if(Btn(642,y,54,"×",false)){excluded.Add(p.id);Remove(p,"Игрок отключён");}
            }
            y+=48;
        }
        if(host){
            if(peers.Count==0)TextAt(24,206,670,"Пригласите друзей в комнату через Steam",18,false);
            if(Btn(24,395,260,"Пригласить через Steam",true) && room.HasValue)SteamFriends.OpenGameInviteOverlay(room.Value.Id);
            if(Btn(295,395,190,"Список друзей",false))Page(1);
        }else{
            foreach(var member in otherPlayers.Values)if(Now-member.lastPointer<1){
                TextAt(24,y,390,"●  "+member.name,15,true);TextAt(430,y,180,"Гость",14,false);y+=44;
            }
            var guest=peers[0];
            TextAt(24,320,670,guest.ready?("Действия "+(guest.edit?"✓":"–")+"     Спавн "+(guest.spawn?"✓":"–")+"     Удаление "+(guest.edit&&guest.delete?"✓":"–")):"Ожидание хоста…",15,false);
            if(Btn(24,395,205,Now<guest.nextSync?"Обновление…":"Обновить мир",Now>=guest.nextSync) && guest.ready && Now>=guest.nextSync){
                guest.nextSync=Now+3;Send(guest,Op.Sync);
            }
        }
    }
    void FriendsPage(){
        TextAt(24,126,220,"Друзья онлайн",17,true);
        search=Field(new Rect(244,126,298,36),search,40,"Поиск друга","PlayLinkSearch");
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
        if(lines.Count==0)TextAt(24,135,672,"Здесь появятся сообщения комнаты",18,true);
        int y=135;foreach(var line in lines){TextAt(24,y,672,line,15,false);y+=44;}
        if(!Active){TextAt(24,400,670,"Чат доступен в комнате",15,false);return;}
        draft=Field(new Rect(24,397,512,36),draft,100,"Сообщение","PlayLinkChat");
        bool enter=GUI.GetNameOfFocusedControl()=="PlayLinkChat" && Event.current.type==EventType.KeyDown &&
            (Event.current.keyCode==KeyCode.Return || Event.current.keyCode==KeyCode.KeypadEnter);
        if(enter)Event.current.Use();
        if((Btn(548,397,148,"Отправить",true)||enter) && Wire.Clean(draft).Trim().Length>0){
            string msg=Wire.Clean(draft);if(host)msg=Wire.Clean(SteamClient.Name,24)+" · "+msg;
            All(Op.Chat,w=>w.Write(msg));Log("Вы · "+draft);draft="";GUI.FocusControl("PlayLinkChat");
        }
    }
    void Stats(){
        TextAt(24,132,670,"Steam Relay   /   "+SteamNetworkingUtils.Status+"      ·      Тела   "+count+"/1536",17,true);
        int y=186;foreach(var p in peers){
            TextAt(24,y,205,p.name,14,true);
            TextAt(232,y,82,p.rtt+" мс",14,false);
            TextAt(316,y,240,"↑ "+p.upRate.ToString("0.#")+"   ↓ "+p.downRate.ToString("0.#")+" КБ/с",14,false);
            TextAt(554,y,145,"Ошибок "+p.errors,14,false);
            y+=51;
        }
        if(Guest)TextAt(24,273,670,"Кадры физики   ·   восстановлено "+recoveredTicks+"   ·   пропущено "+skippedTicks,15,false);
        TextAt(24,310,670,"Очередь Steam   "+peers.Sum(p=>p.backlog.Count)+"     ·     Пропущено пакетов   "+peers.Sum(p=>p.drops),15,false);
        TextAt(24,350,670,"Журнал сеанса   ·   BepInEx/PlayLink.log",15,false);
        if(Btn(24,401,235,"Скопировать путь",false)){
            GUIUtility.systemCopyBuffer=System.IO.Path.Combine(BepInEx.Paths.BepInExRootPath,"PlayLink.log");status="Путь скопирован";
        }
    }
}
}
