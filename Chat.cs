using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Steamworks;
using TMPro;
namespace PPGO {
public sealed partial class Link {
    TMP_InputField chatField;
    VerticalLayoutGroup feed;
    int oldPadding;
    bool typing,finishTyping,sendText;
    const string Separator=" · ";
    int chatClosedFrame=-1;
    static bool GameKey(){return !self || (!self.typing && self.chatClosedFrame!=Time.frameCount);}
    void PatchChatKeys(){
        foreach(var key in new[]{"Down","Held","Up"})Patch(typeof(InputSystem),key,"GameKey",new[]{typeof(string)});
        // These vanilla controls read Unity keys directly, bypassing the game's UI blocker.
        foreach(var target in new[]{"DrivableRawKey.get_IsPressed","DrivableRawKey.get_IsHeld","DrivableRawKey.get_IsReleased",
            "InvokeOnEscape.Update","PressureGridController.FixedUpdate","ResizeHandles.LateUpdate",
            "InputAction.IsHeld","InputAction.IsReleased","InputAction.IsPressed"}){
            var parts=target.Split('.');
            var type=typeof(Global).Assembly.GetType(parts[0]);
            if(type!=null && HarmonyLib.AccessTools.DeclaredMethod(type,parts[1],Type.EmptyTypes)!=null)
                Patch(type,parts[1],"GameKey",Type.EmptyTypes);
        }
    }
    static string ChatName(string s){
        var name=Wire.Clean(s,24).Replace(Separator," • ").Trim();
        return name.Length==0?"player":name;
    }
    readonly System.Collections.Generic.List<string> chatHistory=new System.Collections.Generic.List<string>();
    TextMeshProUGUI historyText;
    RectTransform historyPanel;
    int historyOffset;
    float wheelRemainder;
    AudioClip messageTick;
    void PlayMessageTick(UISoundBehaviour ui){
        if(!ui || !ui.AudioSource || !ui.UpClip)return;
        if(!messageTick){
            var original=ui.UpClip;
            var samples=new float[original.samples*original.channels];
            if(original.GetData(samples,0)){
                float peak=0;
                foreach(float v in samples)peak=Mathf.Max(peak,Mathf.Abs(v));
                if(peak>.0001f){
                    // Boost the quiet tail and limit the transient without touching shared UI audio.
                    float gain=2.2f/peak;
                    for(int i=0;i<samples.Length;i++)samples[i]=.94f*(float)Math.Tanh(samples[i]*gain);
                    var clip=AudioClip.Create("PPGO chat",original.samples,original.channels,original.frequency,false);
                    if(clip.SetData(samples,0))messageTick=clip;else Destroy(clip);
                }
            }
        }
        if(messageTick)ui.AudioSource.PlayOneShot(messageTick);
        else ui.AudioSource.PlayOneShot(ui.UpClip,3f);
    }
    void ShowMessage(string name,string text,bool incoming=false){
        text=Wire.Clean(text).Trim();
        if(text.Length==0 || !Global.main)return;
        var line="<"+ChatName(name)+"> "+text;
        chatHistory.Add(line);
        if(typing){
            if(historyOffset>0)historyOffset++;
            DrawHistory();
        }else if(!hideOverlay){
            string markup="<noparse>"+line+"</noparse>";
            NotificationControllerBehaviour.Show(markup);
            StartCoroutine(KeepCase(markup));
        }
        if(incoming)PlayMessageTick(UISoundBehaviour.Main);
    }
    System.Collections.IEnumerator KeepCase(string markup){
        var area=FindObjectOfType<NotificationControllerBehaviour>();
        for(int i=0;area && i<6;i++){
            foreach(var text in area.GetComponentsInChildren<TextMeshProUGUI>()){
                if(text.text!=markup || (text.fontStyle&FontStyles.UpperCase)==0)continue;
                text.fontStyle &= ~FontStyles.UpperCase;
                yield break;
            }
            yield return null;
        }
    }
    void OpenHistory(RectTransform rect){
        if(!historyPanel){
            var obj=new GameObject("Chat history",typeof(RectTransform),typeof(Image));
            historyPanel=(RectTransform)obj.transform;
            historyPanel.SetParent(rect.parent,false);
            historyPanel.anchorMin=historyPanel.anchorMax=historyPanel.pivot=Vector2.right;
            obj.GetComponent<Image>().color=new Color(0,0,0,.76f);
            historyText=new GameObject("Messages",typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            var rt=historyText.rectTransform;rt.SetParent(historyPanel,false);
            rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;
            rt.offsetMin=new Vector2(10,8);rt.offsetMax=new Vector2(-10,-8);
            historyText.font=chatField.textComponent.font;historyText.fontSize=chatField.textComponent.fontSize;
            historyText.alignment=TextAlignmentOptions.BottomLeft;historyText.richText=false;
            historyText.enableWordWrapping=true;historyText.raycastTarget=false;
            historyText.overflowMode=TextOverflowModes.Masking;
        }
        historyPanel.SetAsLastSibling();
        historyPanel.anchoredPosition=rect.anchoredPosition+Vector2.up*40;
        historyPanel.sizeDelta=new Vector2(rect.sizeDelta.x,Mathf.Min(285,((RectTransform)feed.transform).rect.height*.42f));
        historyOffset=0;wheelRemainder=0;DrawHistory();
    }
    void DrawHistory(){
        if(!historyPanel)return;
        int n=chatHistory.Count;
        historyPanel.gameObject.SetActive(n>0);
        if(n==0)return;
        // Render only the visible page. Long sessions never exceed a TMP mesh's vertex limit.
        int last=n-1-Mathf.Clamp(historyOffset,0,n-1),first=last;
        float width=historyPanel.sizeDelta.x-20,limit=historyPanel.sizeDelta.y-16;
        string lines=chatHistory[last];
        while(first>0 && last-first<32){
            string more=chatHistory[first-1]+"\n"+lines;
            if(historyText.GetPreferredValues(more,width,10000).y>limit)break;
            first--;lines=more;
        }
        historyText.text=lines;
        feed.padding.bottom=oldPadding+44+Mathf.CeilToInt(historyPanel.sizeDelta.y);
        LayoutRebuilder.MarkLayoutForRebuild((RectTransform)feed.transform);
    }
    void ScrollHistory(float wheel){
        wheelRemainder+=wheel;
        int delta=(int)wheelRemainder;
        if(delta==0)return;
        wheelRemainder-=delta;
        historyOffset=Mathf.Clamp(historyOffset+delta,0,Math.Max(0,chatHistory.Count-1));
        DrawHistory();
    }
    void ReceiveChat(Peer sender,string message){
        if(!host){
            int pos=message.IndexOf(Separator,StringComparison.Ordinal);
            if(pos>=0 && pos<=24)ShowMessage(message.Substring(0,pos),message.Substring(pos+Separator.Length),true);
            else ShowMessage(sender.name,message,true);
            return;
        }
        string body=Wire.Clean(message).Trim();
        if(body.Length==0)return;
        var name=ChatName(sender.name);
        ShowMessage(name,body,true);
        foreach(var p in peers)if(p.ready && p!=sender)Send(p,Op.Chat,w=>w.Write(name+Separator+body));
    }
    void ChatTick(){
        bool enter=Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter);
        bool escape=Input.GetKeyDown(KeyCode.Escape);
        ChatKeys(enter,escape);
    }
    void ChatKeys(bool enter,bool escape){
        if(!typing && !enter)return;
        if(!Active || !scene || scene!=Global.main || open || scene.GetPausedMenu() || loadingScene || pendingMap ||
            DialogBox.IsAnyDialogboxOpen || (Guest && !peers[0].ready)){
            if(typing)CloseChat();
            return;
        }
        if(typing){
            if(!chatField || !feed){CloseChat();return;}
            ScrollHistory(Input.mouseScrollDelta.y);
            if(escape || enter){finishTyping=true;sendText=enter && !escape;}
            else if(!chatField.isFocused)chatField.ActivateInputField();
            return;
        }
        if(escape || TriggerEditorBehaviour.IsBeingEdited || Global.ActiveUiBlock || !EventSystem.current)return;
        var selected=EventSystem.current.currentSelectedGameObject;
        if(selected && (selected.GetComponent<InputField>() || selected.GetComponent<TMP_InputField>()))return;
        var panel=FindObjectOfType<NotificationControllerBehaviour>();
        if(!panel)return;
        feed=panel.GetComponent<VerticalLayoutGroup>();
        var label=panel.GetComponentInChildren<TextMeshProUGUI>(true);
        if(!feed || !label)return;
        oldPadding=feed.padding.bottom;
        if(!chatField)CreateChatField(label);
        typing=true;Block(true);
        var rect=(RectTransform)chatField.transform;
        rect.anchoredPosition=new Vector2(-feed.padding.right,oldPadding);
        rect.sizeDelta=new Vector2(Mathf.Min(440,((RectTransform)feed.transform).rect.width-feed.padding.horizontal),36);
        feed.padding.bottom=oldPadding+40;
        LayoutRebuilder.MarkLayoutForRebuild((RectTransform)feed.transform);
        OpenHistory(rect);
        chatField.gameObject.SetActive(true);
        chatField.transform.SetAsLastSibling();
        chatField.text="";
        chatField.Select();chatField.ActivateInputField();
    }
    void CreateChatField(TextMeshProUGUI source){
        var root=new GameObject("Chat input",typeof(RectTransform),typeof(Image));
        root.SetActive(false);
        var rt=(RectTransform)root.transform;
        rt.SetParent(feed.transform.parent,false);
        rt.anchorMin=rt.anchorMax=rt.pivot=Vector2.right;
        var image=root.GetComponent<Image>();image.color=new Color(0,0,0,.84f);
        var view=(RectTransform)new GameObject("Viewport",typeof(RectTransform),typeof(RectMask2D)).transform;
        view.SetParent(rt,false);view.anchorMin=Vector2.zero;view.anchorMax=Vector2.one;
        view.offsetMin=new Vector2(9,2);view.offsetMax=new Vector2(-9,-2);
        var text=new GameObject("Text",typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        var tr=text.rectTransform;tr.SetParent(view,false);tr.anchorMin=Vector2.zero;tr.anchorMax=Vector2.one;
        tr.offsetMin=tr.offsetMax=Vector2.zero;tr.pivot=new Vector2(0,.5f);
        text.font=source.font;text.fontSize=source.fontSize;text.color=Color.white;
        text.alignment=TextAlignmentOptions.MidlineLeft;text.enableWordWrapping=false;text.richText=false;
        chatField=root.AddComponent<TMP_InputField>();
        chatField.textViewport=view;chatField.textComponent=text;chatField.targetGraphic=image;
        chatField.richText=false;chatField.characterLimit=100;chatField.lineType=TMP_InputField.LineType.SingleLine;
        chatField.transition=Selectable.Transition.None;
        chatField.navigation=new Navigation{mode=Navigation.Mode.None};
    }
    void FinishChatFrame(){
        if(!typing || !finishTyping)return;
        string body=sendText && chatField?Wire.Clean(chatField.text).Trim():"";
        CloseChat();
        if(!Active || body.Length==0)return;
        var name=ChatName(SteamClient.Name);
        All(Op.Chat,w=>w.Write(host?name+Separator+body:body));
        ShowMessage(name,body);
    }
    void CloseChat(){
        if(!typing)return;
        chatClosedFrame=Time.frameCount;
        typing=finishTyping=sendText=false;
        Block(false);
        if(feed){
            feed.padding.bottom=oldPadding;
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)feed.transform);
        }
        if(historyPanel)historyPanel.gameObject.SetActive(false);
        if(chatField){
            chatField.DeactivateInputField();
            if(EventSystem.current && EventSystem.current.currentSelectedGameObject==chatField.gameObject)
                EventSystem.current.SetSelectedGameObject(null);
            chatField.gameObject.SetActive(false);
            chatField.text="";
        }
    }
    void OnApplicationFocus(bool focused){if(!focused)CloseChat();}
}
}
