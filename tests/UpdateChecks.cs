using System;
using System.IO;
using System.Text;
using System.Reflection;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Threading;
using System.Diagnostics;

namespace KeyFlip {
internal static class UpdateChecks {
    static int checks;
    static void Check(bool success,string text){
        if(!success)throw new Exception(text);
        checks++;
    }
    static string Release(string version,string name="KeyFlip.exe"){
        return ("{'tag_name':'vVERSION','draft':false,'prerelease':false,'assets':["+
            "{'name':'FILE','state':'uploaded','size':1024,'digest':'sha256:"+new string('a',64)+"'}]}")
            .Replace("VERSION",version).Replace("FILE",name).Replace('\'','"');
    }
    static WindowsUpdate Find(params string[] items){
        return WindowsUpdate.Parse(Encoding.UTF8.GetBytes("["+string.Join(",",items)+"]"));
    }
    internal static int Live(){
        try{
            var u=WindowsUpdate.Latest();
            if(u==null)throw new Exception("No Windows asset");
            var bytes=u.Download();
            Console.WriteLine("Verified public Windows "+u.Version+" / "+bytes.Length+" bytes");
            return 0;
        }catch(Exception e){Console.WriteLine(e.GetType()+" "+e.Message);return 1;}
    }
    static void Reject(Action action,string name){
        try{action();}catch(InvalidDataException){Check(true,name);return;}
        throw new Exception(name);
    }
    static WindowsUpdate LocalRelease(byte[] bytes,string version){
        using(var sha=SHA256.Create()){
            string hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
            return Find(Release(version).Replace(new string('a',64),hash).Replace(":1024",":"+bytes.Length));
        }
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
    [DllImport("user32.dll")]
    static extern bool PostThreadMessage(uint thread,int message,IntPtr a,IntPtr b);
    internal static int Restart(){
        // Only called on a private, noninteractive window station. Never touch the installed app.
        var binary=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"..\KeyFlip.exe");
        var version=AssemblyName.GetAssemblyName(binary).Version;
        byte[] bytes=File.ReadAllBytes(binary);
        var update=LocalRelease(bytes,version.ToString(3));
        var dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"KeyFlipRestart-"+Guid.NewGuid().ToString("N")));
        string target=Path.Combine(dir.FullName,"KeyFlip.exe");
        File.Copy(Assembly.GetExecutingAssembly().Location,target);
        try{
            Check(update.Install(target,new Version(1,0,0,0),bytes,id=>WindowsUpdate.Start(target,id)),"ready signal from new build");
            update.Verify(File.ReadAllBytes(target));
            for(int i=0;i<30&&dir.GetFiles().Length!=1;i++)Thread.Sleep(100);
            Check(dir.GetFiles().Length==1,"old copy removed");
            IntPtr h=FindWindowEx(new IntPtr(-3),IntPtr.Zero,null,"KeyFlip Hotkey");
            uint pid;uint thread=Win.GetWindowThreadProcessId(h,out pid);
            Check(thread!=0,"new tray owns hotkey window");
            using(var child=Process.GetProcessById((int)pid)){
                Check(string.Equals(child.MainModule.FileName,target,StringComparison.OrdinalIgnoreCase),"exact test app path");
                Check(PostThreadMessage(thread,0x12,IntPtr.Zero,IntPtr.Zero)&&child.WaitForExit(5000),"clean fixture exit");
            }
            Console.WriteLine(checks+" restart checks passed.");return 0;
        }catch(Exception e){Console.WriteLine("FAIL "+e);return 1;}
        finally{
            if(File.Exists(target))try{File.Delete(target);}catch(IOException){}catch(UnauthorizedAccessException){}
            if(dir.GetFiles().Length==0)dir.Delete();
        }
    }
    static void Files(){
        var binary=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"..\KeyFlip.exe");
        var version=AssemblyName.GetAssemblyName(binary).Version;
        var old=new Version(1,0,0,0);
        var bytes=File.ReadAllBytes(binary);
        var u=LocalRelease(bytes,version.ToString(3));
        var dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"KeyFlipTest-"+Guid.NewGuid().ToString("N")));
        string path=Path.Combine(dir.FullName,"KeyFlip.exe");
        File.WriteAllText(path,"previous");
        try{
            Reject(()=>u.Install(path,version,bytes,id=>true),"same version cannot install");
            Reject(()=>LocalRelease(bytes,"4.0.0").Install(path,old,bytes,id=>true),"binary version mismatch");
            byte[] corrupt=(byte[])bytes.Clone();corrupt[500]^=1;
            Reject(()=>u.Install(path,old,corrupt,id=>true),"altered executable");
            Check(File.ReadAllText(path)=="previous","failed verification leaves original intact");
            // A running image can be renamed while still denying write access.
            using(var mapped=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
                Check(!u.Install(path,old,bytes,id=>false),"reject failed start");
            }
            Check(File.ReadAllText(path)=="previous","rollback after failed start");
            Check(dir.GetFiles().Length==1,"failed update leaves no staging files");
            Check(u.Install(path,old,bytes,id=>AssemblyName.GetAssemblyName(path).Version==version),"replace at original path");
            u.Verify(File.ReadAllBytes(path));
        }finally{
            foreach(var file in dir.GetFiles())file.Delete();
            dir.Delete();
        }
    }
    internal static int Run(){
        try{
            var best=Find(Release("1.8.1"),Release("1.10.0"),Release("1.9.9"),
                Release("2.0.0").Replace("\"draft\":false","\"draft\":true"),
                Release("2.1.0").Replace("\"prerelease\":false","\"prerelease\":true"),
                Release("2.2.0-beta"),Release("3.0.0","KeyFlip.zip"));
            Check(best!=null&&best.Version==new Version(1,10,0,0),"stable Windows release in numeric order");
            Check(best.IsNewer(new Version(1,9,9,0)),"newer version detected");
            Check(!best.IsNewer(new Version(1,10,0,0)),"same version ignored");
            Check(!best.IsNewer(new Version(1,11,0,0)),"never downgrade");
            Check(Find(Release("2.3.4/other"),Release("1.3.0","KeyFlip.exe.bak"))==null,"invalid assets ignored");
            Check(best.Address=="https://github.com/kasra-hmt/KeyFlip/releases/download/v1.10.0/KeyFlip.exe","download bound to repository");
            Reject(()=>best.Verify(new byte[1024]),"hash mismatch");
            Reject(()=>best.Verify(new byte[50]),"truncated asset");
            Check(!WindowsUpdate.Trusted(new Uri("http://github.com/x")),"reject HTTP");
            Check(!WindowsUpdate.Trusted(new Uri("https://github.com.example.org/x")),"reject alternate domain");
            Check(!WindowsUpdate.Trusted(new Uri("https://github.com@evil.example/")),"reject userinfo");
            Check(WindowsUpdate.Trusted(new Uri("https://release-assets.githubusercontent.com/download")),"asset host");
            Files();
            Console.WriteLine(checks+" update checks passed.");return 0;
        }catch(Exception ex){Console.WriteLine("FAIL "+ex);return 1;}
    }
}
}
