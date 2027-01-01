using System;
using System.Collections;
using System.Collections.Generic;
using Steamworks;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace PPGO {
public sealed partial class Link {
    readonly Dictionary<ulong,Texture2D> faces=new Dictionary<ulong,Texture2D>();
    readonly HashSet<ulong> fetchingFaces=new HashSet<ulong>();
    void Face(Button row,ulong id){
        var text=row.GetComponent<TextMeshProUGUI>();text.richText=true;
        var colors=row.colors;
        colors.normalColor=colors.disabledColor=colors.selectedColor=Color.white;
        row.colors=colors;text.color=Color.white;
        if(!SteamClient.IsValid || id==0)return;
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
