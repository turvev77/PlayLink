using System;
using System.Runtime.InteropServices;
using Steamworks;
using Steamworks.Data;
namespace PPGO {
// Flat API from the game's steam_api64.dll. Read only the fixed message header.
internal static class SteamPipe {
    const string Lib="steam_api64";
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]
    static extern IntPtr SteamAPI_SteamNetworkingMessages_SteamAPI_v002();
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]
    static extern int SteamAPI_ISteamNetworkingMessages_SendMessageToUser(IntPtr api,ref NetIdentity who,byte[] buffer,uint size,int flags,int channel);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]
    static extern int SteamAPI_ISteamNetworkingMessages_ReceiveMessagesOnChannel(IntPtr api,int channel,out IntPtr msg,int limit);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]
    static extern void SteamAPI_SteamNetworkingMessage_t_Release(IntPtr msg);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]
    static extern ulong SteamAPI_SteamNetworkingIdentity_GetSteamID64(IntPtr identity);
    [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]
    static extern byte SteamAPI_ISteamNetworkingMessages_CloseChannelWithUser(IntPtr api,ref NetIdentity who,int channel);
    static IntPtr Api {
        get{var a=SteamAPI_SteamNetworkingMessages_SteamAPI_v002();if(a==IntPtr.Zero)throw new InvalidOperationException("Steam Networking Messages unavailable");return a;}
    }
    public static int Send(ulong id,byte[] bytes,bool fast){
        NetIdentity who=(SteamId)id;
        // Reliable control traffic, discard stale snapshots under congestion. Restart failed sessions on handshake.
        return SteamAPI_ISteamNetworkingMessages_SendMessageToUser(Api,ref who,bytes,(uint)bytes.Length,fast?5:40,Wire.Channel);
    }
    public static void Close(ulong id){
        NetIdentity who=(SteamId)id;
        SteamAPI_ISteamNetworkingMessages_CloseChannelWithUser(Api,ref who,Wire.Channel);
    }
    public static bool Next(out ulong id,out byte[] bytes){
        id=0;bytes=null;IntPtr msg;
        int n=SteamAPI_ISteamNetworkingMessages_ReceiveMessagesOnChannel(Api,Wire.Channel,out msg,1);
        if(n<=0)return false;
        try{
            int size=Marshal.ReadInt32(msg,IntPtr.Size);
            if(size<12 || size>Wire.MaxPacket)return true;
            id=SteamAPI_SteamNetworkingIdentity_GetSteamID64(IntPtr.Add(msg,IntPtr.Size+8));
            bytes=new byte[size];Marshal.Copy(Marshal.ReadIntPtr(msg),bytes,0,size);return true;
        }finally{SteamAPI_SteamNetworkingMessage_t_Release(msg);}
    }
}
}
