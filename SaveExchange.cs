using System;
using System.IO;
using System.Linq;
using System.Globalization;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    class Parcel {
        public byte[] bytes;
        public ulong address;
        public int offset;
        public float expires;
        public long token;
        public string title;
    }
    Parcel inbox;
    string inboxFrom;
    void SavePage(){
        Choice(T("interface"),()=>Go(16));
        if(host)Choice(T("world backups"),()=>Go(15));
        if(host)Choice(T("change map"),()=>{mapPage=0;Go(11);});
        Choice(T("diagnostics"),Diagnostics);
        if(host)Choice(T("save limit: ")+(saveLimit/1024)+" KiB",ChangeSaveLimit);
        Choice(T("share selection"),ShareSelection);
        if(offered!=null)Choice(T("copy shared build"),AcceptSelection);
        var catalog=CatalogBehaviour.Main;
        if(inbox!=null){
            Choice(T("from ")+Wire.Clean(inboxFrom,18),null);
            Choice(T("save ")+inbox.title,AcceptParcel);
            Choice(T("decline"),()=>{inbox=null;BuildPage();});
        }
        if(catalog && catalog.SelectedContraption!=null && catalog.SelectedContraptionMetaData!=null){
            Choice(T("send ")+Wire.Clean(catalog.SelectedContraptionMetaData.Name,26),()=>Go(10));
        }
        BackRow();
    }
    void ChooseRecipient(){
            foreach(var member in peers.Where(x=>x.ready).Concat(otherPlayers.Values.Where(x=>Now-x.lastPointer<2)).Take(7)){
                var person=member;Choice(Wire.Clean(person.name,24),()=>SendSave(person));
            }
        BackRow();
    }
    void SendSave(Peer recipient){
        var catalog=CatalogBehaviour.Main;
        if(!catalog || catalog.SelectedContraption==null || catalog.SelectedContraptionMetaData==null || !Active)return;
        var target=host?recipient:peers[0];
        if(!peers.Contains(target) || !target.ready || target.outgoing!=null || target.waitingToken!=0){Log("Получатель недоступен или передача занята");return;}
        if(!host && target.spectating){Log("Наблюдатели не могут отправлять сохранения");return;}
        var meta=catalog.SelectedContraptionMetaData;
        try{
            var outline=File.Exists(meta.PathToOutlineFile)?ContraptionOutlineSerialiser.LoadOutline(meta.PathToOutlineFile):default(ContraptionOutline);
            var bytes=EncodeSave(catalog.SelectedContraption.ObjectStates,outline,saveLimit);
            QueueSave(target,host?0:recipient.id,Wire.Clean(meta.Name,32),bytes);
            Log("Передача постройки · "+recipient.name);CloseNetwork();
        }catch(Exception e){Logger.LogWarning(e.Message);Log("Проверьте размер и формат сохранения");}
    }
    void QueueSave(Peer target,ulong address,string title,byte[] bytes){
        target.returnPeer=null;
        target.outgoing=new Parcel{address=address,title=title,bytes=bytes,token=Token(),expires=Now+120};
    }
    void Receipt(Peer p,long key,bool ok){
        Send(p,Op.SaveReceipt,w=>{w.Write(key);w.Write(ok);});
    }
    void FinishParcel(Peer p,long key,bool ok){
        if(key==0 || p.waitingToken!=key)return;
        p.waitingToken=0;p.outgoing=null;
        if(p.returnPeer!=null){
            if(peers.Contains(p.returnPeer) && p.returnPeer.ready)Receipt(p.returnPeer,p.returnKey,ok);
            p.returnPeer=null;
        }else Log(ok?"Постройка доставлена":"Доставка не подтверждена");
    }
    void PumpSave(Peer p){
        if(p.waitingToken!=0 && Now>p.receiptUntil)FinishParcel(p,p.waitingToken,false);
        if(p.partialSave!=null && p.partialSave.expires<Now)p.partialSave=null;
        var file=p.outgoing;if(file==null)return;
        if(file.expires<Now || file.bytes.Length>saveLimit || !p.ready){p.outgoing=null;return;}
        for(int i=0;i<4 && p.backlog.Count==0;i++){
            int n=Math.Min(944,file.bytes.Length-file.offset);
            if(!Send(p,Op.SavePart,w=>{
                w.Write(file.token);w.Write(file.address);w.Write(file.bytes.Length);w.Write(file.offset);
                if(file.offset==0)w.Write(file.title);w.Write(file.bytes,file.offset,n);
            })){p.outgoing=null;Log("Передача прервана");return;}
            file.offset+=n;
            if(file.offset==file.bytes.Length){p.outgoing=null;p.waitingToken=file.token;p.receiptUntil=Now+135;return;}
        }
    }
    void ReadSave(Peer p,BinaryReader r){
        if(host && p.spectating)return;
        long key=r.ReadInt64();ulong address=r.ReadUInt64();int length=r.ReadInt32(),offset=r.ReadInt32();
        if(length<=0 || length>saveLimit || offset<0 || offset>=length)return;
        if(offset==0){
            string title=Wire.Clean(Wire.Str(r,32),32);
            if(Now<p.nextParcel || p.partialSave!=null){
                if(Now>=p.nextReceipt){p.nextReceipt=Now+1;Receipt(p,key,false);}
                return;
            }
            p.nextParcel=Now+5;
            p.partialSave=new Parcel{title=title,token=key,address=address,bytes=new byte[length]};
        }
        var file=p.partialSave;
        if(file==null || key!=file.token || length!=file.bytes.Length || address!=file.address || offset!=file.offset)return;
        int n=Math.Min(944,length-offset);
        if(r.BaseStream.Length-r.BaseStream.Position!=n || r.Read(file.bytes,offset,n)!=n){p.partialSave=null;return;}
        file.expires=Now+15;file.offset+=n;if(file.offset<length)return;
        p.partialSave=null;
        if(host && address!=Steamworks.SteamClient.SteamId.Value && address!=0){
            var target=peers.Find(x=>x!=p && x.ready && x.id==address);
            if(target==null || target.outgoing!=null || target.waitingToken!=0){Receipt(p,key,false);return;}
            QueueSave(target,p.id,file.title,file.bytes);target.returnPeer=p;target.returnKey=key;return;
        }
        if(inbox!=null){Receipt(p,key,false);return;}
        Peer origin=null;if(!host && address!=0)otherPlayers.TryGetValue(address,out origin);
        inboxFrom=origin!=null?origin.name:(!host && address!=0?"player":p.name);
        inbox=file;Receipt(p,key,true);Log("Постройка от "+inboxFrom+" · multiplayer → settings");
        if(open)BuildPage();
    }
    static string LocalSaveName(string title){
        string prefix=new string((title??"").Where(c=>char.IsLetterOrDigit(c) || c==' ' || c=='-').Take(18).ToArray()).Trim();
        return "Shared "+prefix+" "+Guid.NewGuid().ToString("N").Substring(0,12);
    }
    ContraptionMetaData ImportParcel(Parcel file){
        var copy=DecodeSave(file.bytes);
        string name=LocalSaveName(file.title);
        var meta=ContraptionSerialiser.SaveContraption(name,copy.States);
        using(var output=File.CreateText(meta.PathToOutlineFile)){
            output.WriteLine(GameInfo.Version);
            foreach(var rect in copy.Outline.Rectangles)output.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "{0} {1} {2} {3} {4}",rect.Center.x,rect.Center.y,rect.Size.x,rect.Size.y,rect.AngleDegrees));
        }
        ContraptionSerialiser.SaveThumbnail(meta,copy.States);
        CatalogBehaviour.Main.CreateItemButtons();
        return meta;
    }
    void AcceptParcel(){
        var file=inbox;if(file==null || DialogBox.IsAnyDialogboxOpen)return;
        DialogBoxManager.Dialog(T("Save a local copy with objects and connections?"),new DialogButton(T("cancel"),true),
            new DialogButton(T("save"),true,()=>{
                if(file!=inbox || !Active || !scene)return;
                try{var meta=ImportParcel(file);inbox=null;Log("Сохранено · "+meta.Name);CloseNetwork();}
                catch(Exception e){Logger.LogWarning(e);Log("Ошибка импорта · "+Wire.Clean(e.Message,80));}
            }));
    }
}
}
