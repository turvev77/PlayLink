using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
namespace PPGO {
public sealed partial class Link {
    readonly Dictionary<ulong,string> admins=new Dictionary<ulong,string>();
    void PublishRoster(){
        if(!host)return;
        foreach(var p in peers)if(p.ready && p.admin){
            var others=peers.Where(q=>q.ready && !q.admin).ToArray();
            Send(p,Op.Admin,w=>{
                w.Write((byte)others.Length);
                foreach(var q in others){w.Write(q.id);w.Write(Wire.Clean(q.name,22));}
            });
        }
    }
    void AdminPacket(Peer p,BinaryReader r){
        if(!p.admin)return;
        if(host){
            if(++p.actions>64 || p.spectating)return;
            ulong id=r.ReadUInt64();int op=r.ReadByte();
            var target=peers.FirstOrDefault(q=>q.ready && !q.admin && q.id==id);
            if(target==null || op>2)return;
            if(op==2)ToggleSpectator(target);else Moderate(target,op==1);
            PublishRoster();return;
        }
        int n=r.ReadByte();if(n>=Capacity)return;
        var list=new Dictionary<ulong,string>();
        for(int i=0;i<n;i++)list[r.ReadUInt64()]=Wire.Clean(Wire.Str(r,22),22);
        if(list.Count==admins.Count && list.All(x=>admins.ContainsKey(x.Key) && admins[x.Key]==x.Value))return;
        admins.Clear();foreach(var pair in list)admins[pair.Key]=pair.Value;
        if(open && tab==14)BuildPage();
    }
    void AdminPage(){
        if(admins.Count==0)Choice(T("no players"),null);
        foreach(var entry in admins){
            var id=entry.Key;var name=entry.Value;
            Action<byte> send=action=>{if(Guest && peers[0].admin)Send(peers[0],Op.Admin,w=>{w.Write(id);w.Write(action);});};
            Choice(name,()=>DialogBoxManager.Dialog(name,new DialogButton(T("cancel"),true),
                new DialogButton(T("toggle spectator"),true,()=>send(2)),new DialogButton(T("kick"),true,()=>send(0)),new DialogButton(T("ban"),true,()=>send(1))));
        }
        BackRow();
    }
}
}
