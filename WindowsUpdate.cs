using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;

namespace KeyFlip {
internal sealed class WindowsUpdate {
    const string Repository="kasra-hmt/KeyFlip";
    const int MaxBytes=32*1024*1024;
    [DataContract] sealed class Release {
        [DataMember(Name="tag_name",IsRequired=true)] public string Tag {get;set;}
        [DataMember(Name="draft",IsRequired=true)] public bool Draft {get;set;}
        [DataMember(Name="prerelease",IsRequired=true)] public bool Preview {get;set;}
        [DataMember(Name="assets",IsRequired=true)] public Asset[] Assets {get;set;}
    }
    [DataContract] sealed class Asset {
        [DataMember(Name="name")] public string Name {get;set;}
        [DataMember(Name="state")] public string State {get;set;}
        [DataMember(Name="size")] public long Size {get;set;}
        [DataMember(Name="digest")] public string Digest {get;set;}
    }
    Asset executable;
    internal Version Version {get; private set;}
    internal string Address {get; private set;}
    internal bool IsNewer(Version current){return Version>current;}
    internal static WindowsUpdate Parse(byte[] data){
        Release[] releases;
        using(var stream=new MemoryStream(data))
            releases=(Release[])new DataContractJsonSerializer(typeof(Release[])).ReadObject(stream);
        WindowsUpdate best=null;
        foreach(var release in releases){
            if(release.Draft||release.Preview||release.Assets==null||release.Tag==null||
                !Regex.IsMatch(release.Tag,@"\Av[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z"))continue;
            Version v=new Version(release.Tag.Substring(1)+".0");
            if(best!=null&&v<=best.Version)continue;
            foreach(var asset in release.Assets){
                if(asset.Name!="KeyFlip.exe"||asset.State!="uploaded")continue;
                best=new WindowsUpdate{Version=v,executable=asset,
                    Address="https://github.com/"+Repository+"/releases/download/"+release.Tag+"/KeyFlip.exe"};
                break;
            }
        }
        return best;
    }
    internal static bool Trusted(Uri uri){
        return uri.Scheme=="https"&&uri.IsDefaultPort&&uri.UserInfo==""&&
            (uri.Host=="api.github.com"||uri.Host=="github.com"||
             uri.Host=="release-assets.githubusercontent.com"||uri.Host=="objects.githubusercontent.com");
    }
    static byte[] Fetch(string address,int limit){
        var uri=new Uri(address);
        for(int hop=0;hop<=4&&Trusted(uri);hop++){
            var request=(HttpWebRequest)WebRequest.Create(uri);
            request.UserAgent="KeyFlip/"+Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
            request.Timeout=15000;request.ReadWriteTimeout=15000;
            request.AllowAutoRedirect=false;
            request.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            using(var response=(HttpWebResponse)request.GetResponse()){
                int status=(int)response.StatusCode;
                if(status==301||status==302||status==303||status==307||status==308){
                    uri=new Uri(uri,response.Headers["Location"]);continue;
                }
                if(status!=200||response.ContentLength>limit)throw new InvalidDataException();
                using(var input=response.GetResponseStream())
                using(var bytes=new MemoryStream()){
                    byte[] buffer=new byte[32768];int n;
                    while((n=input.Read(buffer,0,buffer.Length))>0){
                        if(bytes.Length+n>limit)throw new InvalidDataException();
                        bytes.Write(buffer,0,n);
                    }
                    return bytes.ToArray();
                }
            }
        }
        throw new InvalidDataException();
    }
    internal static WindowsUpdate Latest(){
        // The global latest release may contain only a Mac or Linux package.
        ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
        return Parse(Fetch("https://api.github.com/repos/"+Repository+"/releases?per_page=100",4*1024*1024));
    }
    internal void Verify(byte[] data){
        if(data.Length!=executable.Size||data.Length==0||data.Length>MaxBytes)throw new InvalidDataException();
        using(var sha=SHA256.Create()){
            string digest="sha256:"+BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");
            if(!string.Equals(digest,executable.Digest,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
        }
    }
    internal byte[] Download(){
        if(executable.Size<=0||executable.Size>MaxBytes||string.IsNullOrEmpty(executable.Digest))throw new InvalidDataException();
        var data=Fetch(Address+"?download=1",(int)executable.Size);
        Verify(data);return data;
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool MoveFileEx(string from,string to,int flags);
    internal bool Install(string path,Version current,byte[] data,Func<Guid,bool> restart){
        if(!IsNewer(current))throw new InvalidDataException();
        Verify(data);
        Guid id=Guid.NewGuid();
        string pending=path+"."+id.ToString("N")+".tmp",previous=Backup(path,id);
        using(var file=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            try{file.Write(data,0,data.Length);file.Flush(true);}
            catch{file.Close();File.Delete(pending);throw;}
        }
        try{
            var name=AssemblyName.GetAssemblyName(pending);
            if(name.Name!="KeyFlip"||name.Version!=Version)throw new InvalidDataException();
            Verify(File.ReadAllBytes(pending));
            // Same-volume replacement keeps the Start menu and login command valid.
            File.Replace(pending,path,previous);
            bool ready=false;
            try{
                ready=restart(id);
                return ready;
            }finally{
                // ReplaceFile needs write access to its source, which is still
                // our mapped executable. Rename it back on the same volume.
                if(!ready&&!MoveFileEx(previous,path,1|8))
                    throw new IOException("Rollback failed",new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()));
            }
        }finally{if(File.Exists(pending))File.Delete(pending);}
    }
    static string Backup(string path,Guid id){return path+"."+id.ToString("N")+".previous";}
    static string Signal(Guid id){return @"Local\KeyFlip.Ready."+id.ToString("N");}
    internal static bool Start(string path,Guid id){
        using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,Signal(id))){
            var start=new ProcessStartInfo(path,"--updated "+id.ToString("N")){
                UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(path),CreateNoWindow=true
            };
            using(var child=Process.Start(start)){
                var elapsed=Stopwatch.StartNew();
                while(!child.HasExited&&elapsed.ElapsedMilliseconds<20000){
                    if(ready.WaitOne(100))return !child.HasExited;
                }
                if(!child.HasExited){
                    if(ready.WaitOne(0))return true;
                    child.Kill();child.WaitForExit(3000);
                }
                return false;
            }
        }
    }
    internal static EventWaitHandle Pending(string[] args,out Guid id){
        id=Guid.Empty;
        if(args.Length!=2||args[0]!="--updated"||!Guid.TryParseExact(args[1],"N",out id))return null;
        try{return EventWaitHandle.OpenExisting(Signal(id));}
        catch(WaitHandleCannotBeOpenedException){return null;}
    }
    internal static async Task RemoveBackup(string path,Guid id){
        string previous=Backup(path,id);
        for(int i=0;i<20;i++){
            await Task.Delay(500);
            try{File.Delete(previous);return;}
            catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}
}
