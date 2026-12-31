using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.IO.Compression;
using System.Reflection;
public static partial class Package {
    public static string Release;
    public class Asset {public string name,digest,browser_download_url; public long size;}
    public class Info {public string tag_name; public bool draft,prerelease; public Asset[] assets;}
    static byte[] Fetch(string url,int limit){
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.UserAgent="PPGO-Windows/1.0";req.Timeout=30000;req.ReadWriteTimeout=30000;
        req.MaximumAutomaticRedirections=4;
        using(var res=(HttpWebResponse)req.GetResponse())
        using(var input=res.GetResponseStream())
        using(var ms=new MemoryStream()){
            Require(res.ResponseUri.Scheme=="https" && res.ContentLength<=limit,"Недопустимый ответ GitHub");
            var buf=new byte[16384];int n;
            while((n=input.Read(buf,0,buf.Length))>0){Require(ms.Length+n<=limit,"Ответ слишком большой");ms.Write(buf,0,n);}
            return ms.ToArray();
        }
    }
    static bool Owned(string path){
        string h=Hash(path);
        if(h=="1425C4E68B9439C12199BDD9F01CE647BB55CEC6B76B3E1738EA1F67CF80CDD8" || h=="2EA51AF2DC6EE448FF174EC2214205982C275E190132F7E9D876D1B8FC81F140")return true;
        try{return AssemblyName.GetAssemblyName(path).Name=="PPGO";}catch{return false;}
    }
    static MemoryStream Bundle(bool remove){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        var ms=new MemoryStream();
        using(var input=typeof(Package).Assembly.GetManifestResourceStream("loader.zip"))input.CopyTo(ms);
        if(!remove){
            Info info;
            try{info=new JavaScriptSerializer().Deserialize<Info>(Encoding.UTF8.GetString(Fetch("https://api.github.com/repositories/1513743378/releases/latest",1048576)));}
            catch(WebException error){
                var response=error.Response as HttpWebResponse;
                if(response==null || ((int)response.StatusCode!=403 && (int)response.StatusCode!=429))throw;
                response.Close();
                // Only accept the exact tested DLL if GitHub limits the metadata request.
                // A different latest build fails verification instead of downgrading the client.
                info=new Info{tag_name="v0.6.7",assets=new[]{new Asset{
                    name="PPGO.dll",size=280064,digest="sha256:4f2aacc227b2162443770bbbe0ae8227e0697ce86d531454d2b06fb4e6989fa5",
                    browser_download_url="https://github.com/turvev77/PlayLink/releases/latest/download/PPGO.dll"
                }}};
            }
            Version remote;
            var floor=typeof(Package).Assembly.GetName().Version;
            bool pinned=info==null || !Version.TryParse((info.tag_name??"").TrimStart('v').Split('-')[0],out remote) ||
                remote<new Version(floor.Major,floor.Minor,floor.Build) || info.assets==null ||
                info.assets.Any(x=>x.browser_download_url!=null && x.browser_download_url.Contains("/latest/download/"));
            byte[] bytes;
            if(pinned){
                var archive=Fetch("https://raw.githubusercontent.com/turvev77/PlayLink/main/dist/PPGO-0.6.7-PPG-1.28.81.zip",8388608);
                Require(Hash(new MemoryStream(archive))=="5A3EA2CF5847E348159C47CBA0EE741E40E5DD3B47F7253BEB6869C0B93F2C7E","Контрольная сумма архива не совпадает.");
                using(var bundle=new ZipArchive(new MemoryStream(archive),ZipArchiveMode.Read))
                using(var input=bundle.GetEntry("PPGO/PPGO.dll").Open())
                using(var copy=new MemoryStream()){input.CopyTo(copy);bytes=copy.ToArray();}
                Require(Hash(new MemoryStream(bytes))=="4F2AACC227B2162443770BBBE0AE8227E0697CE86D531454D2B06FB4E6989FA5","Контрольная сумма PPGO.dll не совпадает.");
                Release="v0.6.7";
            }else{
            Require(!info.draft && !info.prerelease && info.assets!=null,"Нет опубликованного релиза.");
            Asset a=info.assets.SingleOrDefault(x=>x.name=="PPGO.dll");
            Require(a!=null && a.size>0 && a.size<=8388608 && System.Text.RegularExpressions.Regex.IsMatch(a.browser_download_url,@"^https://github\.com/turvev77/[A-Za-z0-9._-]+/releases/(?:download/[^/]+|latest/download)/PPGO\.dll$"),"Нет подходящего PPGO.dll");
            bytes=Fetch(a.browser_download_url,8388608);
            Require(bytes.Length==a.size && String.Equals(a.digest,"sha256:"+Hash(new MemoryStream(bytes)),StringComparison.OrdinalIgnoreCase),"Проверка SHA-256 не пройдена. Изменений нет.");
            Release=info.tag_name;}
            ms.Position=0;
            using(var zip=new ZipArchive(ms,ZipArchiveMode.Update,true))
            using(var dst=zip.CreateEntry(Mod.Replace('\\','/')).Open())dst.Write(bytes,0,bytes.Length);
        }
        ms.Position=0;return ms;
    }
}
