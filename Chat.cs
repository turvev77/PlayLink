using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Steamworks;
using TMPro;
namespace PlayLink {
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
    static void ShowMessage(string name,string text){
        text=Wire.Clean(text).Trim();
        if(text.Length>0 && Global.main)
            NotificationControllerBehaviour.Show("<noparse><"+ChatName(name)+"> "+text+"</noparse>");
    }
    void ReceiveChat(Peer sender,string message){
        if(!host){
            int pos=message.IndexOf(Separator,StringComparison.Ordinal);
            if(pos>=0 && pos<=24)ShowMessage(message.Substring(0,pos),message.Substring(pos+Separator.Length));
            else ShowMessage(sender.name,message);
            return;
        }
        string body=Wire.Clean(message).Trim();
        if(body.Length==0)return;
        var name=ChatName(sender.name);
        ShowMessage(name,body);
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
