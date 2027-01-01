using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using UnityEngine;
using Steamworks;
using Steamworks.Data;
using TMPro;
namespace PPGO {
public sealed partial class Link {
    string roomTitle="";
    int seats=Capacity;
    bool entering;
    Lobby selectedRoom;
    byte[] roomKey;
    void LoadOptions(){
        roomTitle=PlayerPrefs.GetString("PPGO.Title","");
        seats=Mathf.Clamp(PlayerPrefs.GetInt("PPGO.Seats",Capacity),2,Capacity);
        discoverable=PlayerPrefs.GetInt("PPGO.Public",0)==1;
    }
    void StoreOptions(){
        PlayerPrefs.SetString("PPGO.Title",roomTitle);
        PlayerPrefs.SetInt("PPGO.Seats",seats);
        PlayerPrefs.SetInt("PPGO.Public",discoverable?1:0);
        PlayerPrefs.Save();
    }
    void Prompt(string title,string initial,int length,bool secret,Action<string> done,Action cancel=null){
        if(DialogBox.IsAnyDialogboxOpen)return;
        DialogBox box=null;
        box=DialogBoxManager.TextEntry(title,"",new DialogButton(T("cancel"),true,()=>{if(cancel!=null)cancel();}),
            new DialogButton(T("ok"),true,()=>{var value=box.EnteredText??"";if(secret)box.EnteredText="";done(secret?value:Wire.Clean(value,length).Trim());}));
        box.InputField.characterLimit=length;
        if(secret){box.InputField.contentType=TMP_InputField.ContentType.Password;box.InputField.asteriskChar='*';}
        box.EnteredText=initial;
    }
    void HostPage(){
        Choice(T("name: ")+roomTitle,()=>Prompt(T("room name"),roomTitle,36,false,x=>{roomTitle=x;BuildPage();}));
        Choice(T("players: ")+seats,()=>{seats=seats==Capacity?2:seats+1;BuildPage();});
        Choice(T(discoverable?"public":"friends only"),()=>{discoverable=!discoverable;BuildPage();});
        SeparateRoster();Choice(T("create game"),()=>{StoreOptions();StartRoom(discoverable);});BackRow();
    }
    static string Label(Lobby l){
        var name=l.GetData("name");
        return Wire.Clean(string.IsNullOrEmpty(name)?l.Owner.Name:name,36);
    }
    static int Limit(Lobby l){int n;return int.TryParse(l.GetData("seats"),out n)?Mathf.Clamp(n,2,Capacity):Capacity;}
    static bool Locked(Lobby l){return l.GetData("locked")=="1";}
    const int VisibleRooms=7;
    void ScrollRooms(){
        float wheel=Input.mouseScrollDelta.y;
        int direction=wheel<0 || Input.GetKeyDown(KeyCode.DownArrow)?1:
            wheel>0 || Input.GetKeyDown(KeyCode.UpArrow)?-1:0;
        int offset=Mathf.Clamp(listPage+direction,0,Math.Max(0,servers.Length-VisibleRooms));
        if(offset!=listPage){listPage=offset;BuildPage();}
    }
    void ServerPage(){
        foreach(var lobby in servers.Skip(listPage).Take(VisibleRooms)){
            var pick=lobby;
            Choice((Locked(pick)?"* ":"")+Label(pick)+" · "+pick.MemberCount+"/"+Limit(pick),()=>{selectedRoom=pick;tab=13;BuildPage();});
        }
        Choice(T("refresh"),Browse);
    }
    void RoomInfo(){
        var l=selectedRoom;
        Choice(Label(l),null);Choice(T("host: ")+Wire.Clean(l.Owner.Name,24),null);
        Choice(Wire.Clean(l.GetData("title"),30)+" · "+l.MemberCount+"/"+Limit(l),null);
        var about=Wire.Clean(l.GetData("about")??"",96);
        for(int i=0;i<about.Length;i+=32)Choice(about.Substring(i,Math.Min(32,about.Length-i)),null);
        Choice(Locked(l)?"join with password":"join",()=>{JoinRoom(l.Id.Value);BuildPage();});BackRow();
    }
    static byte[] KeyFor(string secret,ulong id){
        if(secret.Length==0)return null;
        using(var derive=new Rfc2898DeriveBytes(secret,BitConverter.GetBytes(id),100000))return derive.GetBytes(32);
    }
    static byte[] Proof(byte[] key,long nonce,long challenge,ulong id){
        using(var mac=new HMACSHA256(key))return mac.ComputeHash(BitConverter.GetBytes(nonce).Concat(BitConverter.GetBytes(challenge)).Concat(BitConverter.GetBytes(id)).ToArray());
    }
    void ContinueJoin(Lobby l){
        entering=false;
        if(!Global.main){startingScene=true;loadStart=Now;status="Загрузка карты…";}
        else{Add(l.Owner);JoinMap(FindMap(l.GetData("map")));}
    }
    void BeginJoin(Lobby l){
        roomKey=null;
        if(!Locked(l)){ContinueJoin(l);return;}
        if(DialogBox.IsAnyDialogboxOpen){LeaveRoom();return;}
        entering=true;
        Prompt(T("room password"),"",48,true,x=>{
            if(!room.HasValue || room.Value.Id.Value!=l.Id.Value)return;
            if(x.Length==0){LeaveRoom();return;}
            roomKey=KeyFor(x,l.Id.Value);ContinueJoin(l);
        },LeaveRoom);
    }
    bool Admit(Peer p,long c,BinaryReader reader){
        if(roomKey==null)return true;
        long nonce=reader.ReadInt64();
        if(nonce==0 || p.nonce==0 || nonce!=p.nonce || p.login!=c){
            p.nonce=Token();p.login=c;p.nextGreeting=Now+.1f;
            Send(p,Op.Access,w=>{w.Write(c);w.Write(p.nonce);});return false;
        }
        var expected=Proof(roomKey,p.nonce,c,p.id);p.nonce=0;
        var response=reader.ReadBytes(32);if(response.Length!=32)return false;
        int diff=0;for(int j=0;j<32;j++)diff|=response[j]^expected[j];
        if(diff==0)return true;
        Send(p,Op.Access,w=>{w.Write(c);w.Write(0L);});p.nextGreeting=Now+3;return false;
    }
    void AccessReply(Peer p,BinaryReader r){
        if(p.ready || host || r.ReadInt64()!=p.challenge)return;
        p.nonce=r.ReadInt64();
        if(roomKey==null || p.nonce==0){Remove(p,"Неверный пароль комнаты",false);return;}
        p.nextHello=Now+.2f;
    }
}
}

