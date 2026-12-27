using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Win32;

[assembly: AssemblyTitle("PlayLink • GitHub Releases")]
[assembly: AssemblyProduct("PlayLink")]
[assembly: AssemblyVersion("0.3.0.0")]
public static partial class Package {
    public const string Game="People Playground", Mod=@"BepInEx\plugins\PlayLink.dll", Docs=@"BepInEx\PlayLink-Licenses\";
    const string GameHash="D27C34AE29805CD1EBC4419F8C6BA3621357C7BA38FF16706FB6E85674DD1D97";
    public static string Find(){
        var paths=new List<string>();
        foreach(string key in new[]{@"HKEY_CURRENT_USER\Software\Valve\Steam",@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam",@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam"}){
            try{var s=Registry.GetValue(key,key.StartsWith("HKEY_CURRENT")?"SteamPath":"InstallPath",null) as string;
            if(!String.IsNullOrEmpty(s))paths.Add(s);}catch{}
        }
        paths.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam"));
        foreach(var root in paths.ToArray()){
            try{foreach(var line in File.ReadLines(Path.Combine(root,@"steamapps\libraryfolders.vdf"))){
                var fields=line.Split('"');
                if(fields.Length>3 && fields[1]=="path")paths.Add(fields[3].Replace(@"\\",@"\"));
            }}catch{}
        }
        foreach(var root in paths.Distinct()){
            try{var path=Path.GetFullPath(Path.Combine(root,@"steamapps\common",Game));
                if(File.Exists(Path.Combine(path,Game+".exe")))return path;}catch{}
        }
        return "";
    }
    static string Hash(Stream stream){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");}
    static string Hash(string path){using(var f=File.OpenRead(path))return Hash(f);}
    static void Require(bool ok,string message){if(!ok)throw new IOException(message);}
    static string FileAt(string root,string local){
        string path=root;
        foreach(var part in local.Split('\\')){
            Require(part.Length>0 && part!="." && part!=".." && !part.Contains(":"),"Неверное имя файла.");
            path=Path.Combine(path,part);
            if(File.Exists(path)||Directory.Exists(path))Require((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,"Обнаружена ссылка. Проверьте путь "+path);
        }
        return path;
    }
    public static string Run(string folder,bool remove){
        Require(Path.IsPathRooted(folder),"Выберите папку игры.");
        string root=Path.GetFullPath(folder);
        string exe=FileAt(root,Game+".exe");
        Require(File.Exists(exe),"Выберите папку с People Playground.exe.");
        foreach(var proc in Process.GetProcessesByName(Game))using(proc){
            string path=null;
            try{path=proc.MainModule.FileName;}catch{}
            Require(path!=null && !String.Equals(path,exe,StringComparison.OrdinalIgnoreCase),"Закройте People Playground и повторите попытку.");
        }
        using(var stream=Bundle(remove))
        using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
            var entries=zip.Entries.Where(x=>x.Name.Length!=0).ToDictionary(x=>x.FullName.Replace('/','\\'),x=>x);
            var modPath=FileAt(root,Mod);
            if(remove){
                Require(File.Exists(modPath),"PlayLink.dll не найден в этой папке.");
                Require(Owned(modPath),"Неизвестная DLL. Удаление отменено.");
                File.Delete(modPath);
                return "PlayLink удалён. BepInEx и документация сохранены.";
            }
            string gameDll=FileAt(root,@"People Playground_Data\Managed\Assembly-CSharp.dll");
            Require(File.Exists(gameDll)&&Hash(gameDll)==GameHash,"Нужна сборка People Playground 1.28.81 для Windows из комплекта Steam 27681857. Файлы этой игры отличаются.");
            bool existing=File.Exists(FileAt(root,@"BepInEx\core\BepInEx.dll"));
            if(existing){
                Require(FileVersionInfo.GetVersionInfo(FileAt(root,@"BepInEx\core\BepInEx.dll")).FileVersion=="5.4.23.6" &&
                    File.Exists(FileAt(root,@"BepInEx\core\0Harmony.dll")) && File.Exists(FileAt(root,@"BepInEx\core\BepInEx.Preloader.dll")) &&
                    File.Exists(FileAt(root,"winhttp.dll")) && File.Exists(FileAt(root,"doorstop_config.ini")) &&
                    Regex.IsMatch(File.ReadAllText(FileAt(root,"doorstop_config.ini")),@"(?im)^\s*enabled\s*=\s*true\s*$"),
                    "Уже есть другой или неполный загрузчик. Нужен активный BepInEx 5.4.23.6 x64. Файлы не заменены.");
            }else{
                Require(!Directory.Exists(FileAt(root,"BepInEx")) && !Directory.Exists(FileAt(root,"MelonLoader")) &&
                    !File.Exists(FileAt(root,"winhttp.dll")) && !File.Exists(FileAt(root,"doorstop_config.ini")),
                    "В папке уже есть файлы другого загрузчика. Установка отменена без замены файлов.");
            }
            bool upgrade=false;var plan=new List<string>();
            foreach(var pair in entries){
                var key=pair.Key;
                if(existing && key!=Mod && !key.StartsWith(Docs))continue;
                string path=FileAt(root,key);
                Require(!Directory.Exists(path),"Вместо файла найдена папка "+path);
                if(key==Mod && File.Exists(path)){using(var b=pair.Value.Open()){if(Hash(path)==Hash(b))continue;}Require(Owned(path),"Обнаружена неизвестная DLL. Замена отменена.");upgrade=true;plan.Add(key);continue;}
                if(File.Exists(path)){
                    using(var input=pair.Value.Open())Require(Hash(path)==Hash(input),"Обнаружен другой файл "+key+". Установка отменена без перезаписи.");
                }else plan.Add(key);
            }
            if(plan.Count==0)return "PlayLink "+Release+" уже установлен. Откройте карту и нажмите F8.";
            var created=new List<string>();
            var dirs=new Stack<string>();
            try{
                foreach(var key in plan.OrderBy(k=>k=="winhttp.dll"?2:k==Mod?1:0)){
                    string path=FileAt(root,key);
                    var needed=new Stack<string>();
                    for(string dir=Path.GetDirectoryName(path);!Directory.Exists(dir);dir=Path.GetDirectoryName(dir))needed.Push(dir);
                    foreach(var dir in needed){Directory.CreateDirectory(dir);dirs.Push(dir);}
                    if(upgrade && key==Mod)path+="."+Guid.NewGuid().ToString("N")+".tmp";
                    using(var src=entries[key].Open())
                    using(var dst=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        created.Add(path);src.CopyTo(dst);
                    }
                    using(var src=entries[key].Open())Require(Hash(path)==Hash(src),"Ошибка проверки "+key);
                    if(upgrade && key==Mod)File.Replace(path,modPath,null);
                }
            }catch{
                foreach(var path in created.AsEnumerable().Reverse())try{File.Delete(path);}catch{}
                foreach(var dir in dirs)try{Directory.Delete(dir,false);}catch{}
                throw;
            }
            return Release+"  "+(existing?"PlayLink установлен. Существующий BepInEx сохранён.":"PlayLink и BepInEx установлены.")+" Запустите игру, откройте карту и нажмите F8.";
        }
    }
}



