using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
namespace PPGO {
public sealed partial class Link {
    const int BackupLimit=32*1024*1024;
    int autoMinutes=5;
    float nextBackup;
    string backupRoot=null;
    static long BackupStamp(string path){
        if(!File.Exists(path))return 0;
        try{
            using(var reader=new BinaryReader(File.OpenRead(path))){
                if(reader.ReadInt32()!=0x50474F31)return 0;
                long stamp=reader.ReadInt64();
                return stamp>0 && stamp<=DateTime.MaxValue.Ticks?stamp:0;
            }
        }catch(IOException){return 0;}
    }
    string[] BackupNames(){
        string key=MapKey(LoadedMap);if(key.Length!=64)throw new IOException("Нет карты");
        string folder=backupRoot??Path.Combine(BepInEx.Paths.BepInExRootPath,"PPGO-Autosaves");
        Directory.CreateDirectory(folder);
        return Enumerable.Range(1,3).Select(i=>Path.Combine(folder,key+"-"+i+".ppgo")).OrderByDescending(BackupStamp).ToArray();
    }
    void BackupPage(){
        Choice(T("autosave: ")+(autoMinutes==0?T("off"):autoMinutes+" min"),()=>{
            autoMinutes=autoMinutes==5?10:autoMinutes==10?0:autoMinutes==0?3:5;
            nextBackup=0;PlayerPrefs.SetInt("PPGO.Autosave",autoMinutes);BuildPage();
        });
        Choice(T("save now"),()=>{Backup(true);BuildPage();});
        try{
            foreach(var name in BackupNames().Where(File.Exists)){
                string path=name;
                Choice(T("restore ")+new DateTime(BackupStamp(path),DateTimeKind.Utc).ToLocalTime().ToString("dd MMM HH:mm:ss"),()=>RestoreBackup(path));
            }
        }catch(IOException){Log("Нет доступа к автосохранениям");}
        BackRow();
    }
    void BackupTick(){
        if(!host || !scene || autoMinutes==0 || loading!=null || pendingMap || !LoadedMap){nextBackup=0;return;}
        if(nextBackup==0)nextBackup=Now+autoMinutes*60;
        if(Now<nextBackup || building || peers.Any(p=>p.build!=null || p.collect!=null))return;
        nextBackup=Now+autoMinutes*60;
        if(world.Count>0)Backup(false);
    }
    void Backup(bool manual){
        if(!host || !scene || !LoadedMap || loading!=null)return;
        try{
            Scan();
            var objects=world.Values.Where(x=>x.root && !x.asset.StartsWith("@",StringComparison.Ordinal)).Select(x=>x.root).ToArray();
            if(objects.Length==0){if(manual)Log("Нет предметов для сохранения");return;}
            var states=ObjectStateConverter.Convert(objects,Vector3.zero);
            if(states.Length!=objects.Length)throw new InvalidDataException("Неполная копия");
            var data=EncodeSave(states,new ContraptionOutline(new RotatedRectangle[0]),BackupLimit);
            var slots=BackupNames();long stamp=Math.Max(DateTime.UtcNow.Ticks,BackupStamp(slots[0])+1);
            string path=slots.Last(),temp=path+".tmp";
            var map=MapConfig.Instance;
            var settings=map && map.Settings!=null?map.Settings:new EnvironmentalSettings();
            using(var output=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None))
            using(var w=new BinaryWriter(output)){
                w.Write(0x50474F31);w.Write(stamp);w.Write(MapKey(LoadedMap));w.Write((byte)Conditions(settings));
                w.Write(settings.Gravity);w.Write(settings.Ambient_temperature);w.Write(settings.Lightning_chance);
                w.Write(data.Length);w.Write(data);w.Flush();output.Flush(true);
            }
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            Trace("autosave objects="+states.Length+" bytes="+data.Length);
            if(manual)Log("Сохранено предметов · "+states.Length);
        }catch(Exception e){Logger.LogWarning(e);Log("Ошибка автосохранения");}
    }
    void RestoreBackup(string path){
        if(!host || !scene || !LoadedMap || loading!=null)return;
        Scan();
        if(world.Count>0 || CatalogBehaviour.SpawnedGameObjects.Any(x=>x)){Log("Для восстановления нужна пустая карта");return;}
        try{
            Clipboard clip;EnvironmentalSettings settings;
            using(var r=new BinaryReader(File.OpenRead(path))){
                if(r.BaseStream.Length>BackupLimit+256 || r.ReadInt32()!=0x50474F31 || r.ReadInt64()<=0 || Wire.Str(r,64)!=MapKey(LoadedMap))throw new InvalidDataException();
                int bits=r.ReadByte();
                settings=new EnvironmentalSettings{Floodlights=(bits&1)!=0,Rain=(bits&2)!=0,Snow=(bits&4)!=0,Fog=(bits&8)!=0,
                    Gravity=Wire.Number(r,10000),Ambient_temperature=Wire.Number(r,1e6f),Lightning_chance=Wire.Number(r,100)};
                int n=r.ReadInt32();if(n<1 || n>BackupLimit || n!=r.BaseStream.Length-r.BaseStream.Position)throw new InvalidDataException();
                clip=DecodeSave(r.ReadBytes(n));
            }
            var error=CheckBuild(clip.States.Select(x=>x.SpawnableAssetName));
            if(error!=null){Log(error);return;}
            AnnounceBuild(clip.States.Length);
            var roots=ObjectStateConverter.Convert(clip.States,Vector3.zero,false);
            if(roots.Length!=clip.States.Length){foreach(var o in roots)if(o){CatalogBehaviour.SpawnedGameObjects.Remove(o);Destroy(o);}throw new InvalidDataException();}
            var plan=new Build{total=roots.Length};
            foreach(var state in clip.States)plan.pieces.Add(new Piece{name=state.SpawnableAssetName});
            RegisterBuild(roots,plan);
            if(MapConfig.Instance)MapConfig.Instance.ApplySettings(settings);
            BroadcastClock();nextBackup=0;Log("Восстановлено предметов · "+roots.Length);
        }catch(Exception e){Logger.LogWarning(e);Log("Ошибка восстановления");}
    }
}
}
