using System;
using System.Collections;
using System.Collections.Generic;
using Steamworks;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace PPGO {
public sealed partial class Link {
    bool russian,hideOverlay,showAvatars;
    int cursorSize,cursorOpacity;
    readonly Dictionary<ulong,Texture2D> faces=new Dictionary<ulong,Texture2D>();
    readonly HashSet<ulong> fetchingFaces=new HashSet<ulong>();
    static readonly Dictionary<string,string> translations=new Dictionary<string,string>{
        {"multiplayer","сетевая игра"},
        {"host game","создать комнату"},
        {"join game","присоединиться"},
        {"public games","открытые комнаты"},
        {"friends only","только друзья"},
        {"public","для всех"},
        {"name: ","название: "},
        {"players: ","игроки: "},
        {"create game","создать игру"},
        {"back","назад"},
        {"cancel","отмена"},
        {"invite friends","пригласить друзей"},
        {"close game room","закрыть комнату"},
        {"disconnect","отключиться"},
        {"settings","настройки"},
        {"change map","сменить карту"},
        {"save limit: ","лимит сохранения: "},
        {"world backups","копии мира"},
        {"autosave: ","автосохранение: "},
        {"save now","сохранить сейчас"},
        {"diagnostics","диагностика"},
        {"restore ","восстановить "},
        {"refresh","обновить"},
        {"previous","назад по списку"},
        {"next","дальше"},
        {"more players","ещё игроки"},
        {"previous players","предыдущие игроки"},
        {"admin","админ"},
        {"host","хост"},
        {"you","вы"},
        {"admin: ","админ: "},
        {"spectator: ","наблюдатель: "},
        {"edit: ","изменение: "},
        {"spawn: ","создание: "},
        {"delete: ","удаление: "},
        {"clear: ","очистка: "},
        {"items: ","предметы: "},
        {"on","вкл"},
        {"off","выкл"},
        {"transfer host","передать комнату"},
        {"kick","исключить"},
        {"ban","заблокировать"},
        {"moderate","управление игроками"},
        {"resync","синхронизировать"},
        {"retry","повторить"},
        {"steam offline","Steam не в сети"},
        {"no games found","нет доступных игр"},
        {"no players","нет игроков"},
        {"required mods","нужные моды"},
        {"password required","требуется пароль"},
        {"creating game…","создание игры…"},
        {"joining game…","подключение…"},
        {"loading…","загрузка…"},
        {"unsaved changes will be lost","изменения будут потеряны"},
        {"share selection","поделиться выделением"},
        {"copy shared build","скопировать постройку"},
        {"from ","от "},
        {"save ","сохранить "},
        {"send ","отправить "},
        {"load ","загрузить "},
        {"decline","отклонить"},
        {"host: ","хост: "},
        {"join","войти"},
        {"join with password","войти с паролем"},
        {"room name","название комнаты"},
        {"room password","пароль комнаты"},
        {"interface","интерфейс"},
        {"cursor size","размер курсора"},
        {"opacity","непрозрачность"},
        {"show overlay","показывать интерфейс"},
        {"avatars","аватары"},
        {"language","язык"},
        {"copy log path","путь к журналу"},
        {"Ban this player for this room?","Заблокировать игрока в этой комнате?"},
        {"toggle spectator","режим наблюдателя"},
    };
    string T(string label){
        string result;
        return russian && translations.TryGetValue(label,out result)?result:label;
    }
    void LoadInterface(){
        russian=PlayerPrefs.GetInt("PPGO.Russian",Application.systemLanguage==SystemLanguage.Russian?1:0)!=0;
        hideOverlay=PlayerPrefs.GetInt("PPGO.HideOverlay",0)!=0;
        showAvatars=PlayerPrefs.GetInt("PPGO.Avatars",1)!=0;
        cursorSize=Mathf.Clamp(PlayerPrefs.GetInt("PPGO.CursorSize",100),50,200);
        cursorOpacity=Mathf.Clamp(PlayerPrefs.GetInt("PPGO.Opacity",100),25,100);
    }
    void SaveInterface(){
        PlayerPrefs.SetInt("PPGO.Russian",russian?1:0);
        PlayerPrefs.SetInt("PPGO.HideOverlay",hideOverlay?1:0);
        PlayerPrefs.SetInt("PPGO.Avatars",showAvatars?1:0);
        PlayerPrefs.SetInt("PPGO.CursorSize",cursorSize);
        PlayerPrefs.SetInt("PPGO.Opacity",cursorOpacity);
        PlayerPrefs.Save();
        if(network)network.GetComponent<TextMeshProUGUI>().text=T("multiplayer");
        BuildPage();
    }
    void InterfacePage(){
        Choice(T("language")+": "+(russian?"русский":"English"),()=>{russian=!russian;SaveInterface();});
        Choice(T("show overlay")+": "+T(hideOverlay?"off":"on"),()=>{hideOverlay=!hideOverlay;SaveInterface();});
        Choice(T("avatars")+": "+T(showAvatars?"on":"off"),()=>{showAvatars=!showAvatars;SaveInterface();});
        Choice(T("cursor size")+": "+cursorSize+"%",()=>{cursorSize=cursorSize>=200?50:cursorSize+25;SaveInterface();});
        Choice(T("opacity")+": "+cursorOpacity+"%",()=>{cursorOpacity=cursorOpacity<=25?100:cursorOpacity-25;SaveInterface();});
        BackRow();
    }
    void Face(Button row,ulong id){
        if(!showAvatars || !SteamClient.IsValid || id==0)return;
        var text=row.GetComponent<TextMeshProUGUI>();
        float size=text.fontSize;
        var margin=text.margin;
        var image=new GameObject("Steam avatar",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
        image.transform.SetParent(row.transform,false);image.raycastTarget=false;image.enabled=false;
        var r=image.rectTransform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,.5f);
        r.sizeDelta=Vector2.one*size;r.anchoredPosition=new Vector2(margin.x,0);
        margin.x+=size*1.25f;text.margin=margin;
        image.uvRect=new Rect(0,1,1,-1);
        StartCoroutine(FetchFace(id,image));
    }
    IEnumerator FetchFace(ulong id,RawImage image){
        while(fetchingFaces.Contains(id)){if(!image)yield break;yield return null;}
        Texture2D texture;
        if(!faces.TryGetValue(id,out texture)){
            if(fetchingFaces.Count>=12 || !SteamClient.IsValid)yield break;
            fetchingFaces.Add(id);
            try{
                var task=SteamFriends.GetSmallAvatarAsync(id);
                float until=Now+8;
                while(!task.IsCompleted && Now<until)yield return null;
                if(task.Status!=System.Threading.Tasks.TaskStatus.RanToCompletion || !task.Result.HasValue)yield break;
                var avatar=task.Result.Value;
                if(avatar.Width<1 || avatar.Width>128 || avatar.Height<1 || avatar.Height>128 ||
                    avatar.Data==null || avatar.Data.Length!=avatar.Width*avatar.Height*4)yield break;
                if(faces.Count>=32)ClearFaces();
                texture=new Texture2D((int)avatar.Width,(int)avatar.Height,TextureFormat.RGBA32,false);
                texture.LoadRawTextureData(avatar.Data);texture.Apply(false,true);faces[id]=texture;
            }finally{fetchingFaces.Remove(id);}
        }
        if(image && texture){image.texture=texture;image.enabled=true;}
    }
    void ClearFaces(){foreach(var texture in faces.Values)if(texture)Destroy(texture);faces.Clear();}
    float completedUntil;
    int WorldPercent(){
        if(!Guest)return -1;
        if(peers[0].snapshot==null)return completeScene && completedUntil>Now?100:-1;
        var p=peers[0];return (int)Math.Min(99,100L*p.progress/Math.Max(1,p.snapshot.Length));
    }
}
}
