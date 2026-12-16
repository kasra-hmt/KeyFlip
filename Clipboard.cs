using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace KeyFlip {
// Snapshot native formats as bytes or duplicated GDI handles. Never deserialize clipboard objects.
internal sealed class Clip : IDisposable {
    const uint Unicode=13;
    internal readonly IntPtr Window;
    internal uint Baseline;
    readonly List<Entry> items=new List<Entry>();
    sealed class Entry {internal uint format; internal byte[] bytes; internal IntPtr gdi;}
    [DllImport("user32.dll")] static extern bool OpenClipboard(IntPtr w);
    [DllImport("user32.dll")] static extern bool CloseClipboard();
    [DllImport("user32.dll")] static extern bool EmptyClipboard();
    [DllImport("user32.dll")] static extern uint EnumClipboardFormats(uint f);
    [DllImport("user32.dll")] static extern IntPtr GetClipboardData(uint f);
    [DllImport("user32.dll")] static extern IntPtr SetClipboardData(uint f,IntPtr h);
    [DllImport("user32.dll")] internal static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] internal static extern IntPtr GetClipboardOwner();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClipboardFormatName(uint f,StringBuilder b,int n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern uint RegisterClipboardFormat(string s);
    [DllImport("kernel32.dll")] static extern UIntPtr GlobalSize(IntPtr h);
    [DllImport("kernel32.dll")] static extern IntPtr GlobalAlloc(uint flags,UIntPtr size);
    [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr h);
    [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr h);
    [DllImport("kernel32.dll")] static extern IntPtr GlobalFree(IntPtr h);
    [DllImport("ole32.dll")] static extern IntPtr OleDuplicateData(IntPtr h,uint fmt,uint flags);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
    [DllImport("gdi32.dll")] static extern bool DeleteEnhMetaFile(IntPtr h);
    static Exception Busy(){return new InvalidOperationException("کلیپ‌بورد در دسترس نبود. دوباره F10 را بزن.");}
    static Exception FormatError(){return new InvalidOperationException("برای حفظ محتوای خاص کلیپ‌بورد، تبدیل متوقف شد. می‌توانی از پنجرهٔ تبدیل دستی استفاده کنی.");}
    void Open() { for(int i=0;i<24;i++){if(OpenClipboard(Window))return;Thread.Sleep(10);} throw Busy(); }
    static string Name(uint f) {var s=new StringBuilder(256);GetClipboardFormatName(f,s,256);return s.ToString();}
    static bool Bookkeeping(string s) {
        return s=="Ole Private Data"||s=="DataObject"||s=="ClipboardDataObjectInterface"||s=="Ole Clipboard Persist On Flush";
    }
    // Explicit backup command leaves a plain-text copy for manual paste.
    internal static void PutResult(IntPtr window,uint baseline,string value){
        using(var clip=new Clip(window)){
            uint? written=null;
            try{clip.Publish(value,baseline,ref written);}
            catch{if(written.HasValue)clip.Restore(written.Value);throw;}
        }
    }
    internal Clip(IntPtr w) {
        Window=w;Open();
        try {
            long total=0;uint f=0;
            while((f=EnumClipboardFormats(f))!=0) {
                string n=Name(f); if(Bookkeeping(n))continue;
                if(f==3||f==0x80||f==0x83||f>=0x200&&f<0x400||n=="FileContents"||n=="Embed Source"||n=="Embedded Object"||n=="Link Source")throw FormatError();
                IntPtr h=GetClipboardData(f); if(h==IntPtr.Zero) throw FormatError();
                var e=new Entry(); e.format=f;
                if(f==2||f==9||f==14||f==0x82||f==0x8e) {
                    e.gdi=OleDuplicateData(h,f,2); if(e.gdi==IntPtr.Zero)throw FormatError();
                } else {
                    ulong size=GlobalSize(h).ToUInt64();
                    if(size>64*1024*1024 || (total+=(long)size)>96*1024*1024)throw FormatError();
                    IntPtr p=GlobalLock(h); if(p==IntPtr.Zero)throw FormatError();
                    try{e.bytes=new byte[(int)size];Marshal.Copy(p,e.bytes,0,e.bytes.Length);}finally{GlobalUnlock(h);}
                }
                items.Add(e);
            }
            // An empty OLE clipboard can still advertise DataObject and Ole Private Data.
            Baseline=GetClipboardSequenceNumber();
        }catch{Dispose();throw;}finally{CloseClipboard();}
    }
    static IntPtr Allocate(byte[] data) {
        IntPtr h=GlobalAlloc(0x42,(UIntPtr)(uint)Math.Max(data.Length,1));
        if(h==IntPtr.Zero)throw new OutOfMemoryException();
        IntPtr p=GlobalLock(h); if(p==IntPtr.Zero){GlobalFree(h);throw Busy();}
        try{Marshal.Copy(data,0,p,data.Length);}finally{GlobalUnlock(h);}return h;
    }
    static void Give(uint f,byte[] data){IntPtr h=Allocate(data); if(SetClipboardData(f,h)==IntPtr.Zero){GlobalFree(h);throw Busy();}}
    internal string ReadCopy(Target target, out uint version, out bool lineCopy) {
        version=0;lineCopy=false;Open();
        try{
            uint owner; Win.GetWindowThreadProcessId(GetClipboardOwner(),out owner);
            if(owner==0||owner!=target.Pid&&owner!=target.FieldPid)return null;
            uint f=0;
            while((f=EnumClipboardFormats(f))!=0){
                string n=Name(f);
                    if(n=="MSDEVColumnSelect"){
                        lineCopy=true;version=GetClipboardSequenceNumber();return null;
                    }
                    if(n=="VisualStudioEditorOperationsLineCutCopyClipboardTag"||n=="MSDEVLineSelect")lineCopy=true;
            }
            IntPtr h=GetClipboardData(Unicode); version=GetClipboardSequenceNumber();
            if(h==IntPtr.Zero)return null;
            ulong size=GlobalSize(h).ToUInt64(); if(size<2||size>8*1024*1024)return null;
            IntPtr p=GlobalLock(h);if(p==IntPtr.Zero)return null;
            try {string s=Marshal.PtrToStringUni(p,(int)(size/2));int z=s.IndexOf('\0');return z<0?s:s.Substring(0,z);}finally{GlobalUnlock(h);}
        }finally{CloseClipboard();}
    }
    // expected and owned are sequence numbers; the check and write share a single clipboard lock.
    internal void Publish(string s,uint expected,ref uint? owned) {
        byte[] text=Encoding.Unicode.GetBytes(s+"\0");
        Open();try{
            if(GetClipboardSequenceNumber()!=expected)throw new InvalidOperationException("کلیپ‌بورد عوض شد. متن را دوباره انتخاب کن.");
            if(!EmptyClipboard())throw Busy();
            try {
                Give(RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing"),new byte[4]);
                Give(Unicode,text);
            }finally{owned=GetClipboardSequenceNumber();}
        }finally{CloseClipboard();}
        // Some window stations advance the sequence as the clipboard is closed.
        if(GetClipboardOwner()==Window)owned=GetClipboardSequenceNumber();
    }
    internal void Restore(uint expected) {
        Open();try{
            if(GetClipboardSequenceNumber()!=expected)return;
            if(!EmptyClipboard())throw Busy();
            foreach(var e in items) {
                if(e.gdi!=IntPtr.Zero) { if(SetClipboardData(e.format,e.gdi)==IntPtr.Zero)throw Busy();e.gdi=IntPtr.Zero; }
                else Give(e.format,e.bytes);
            }
        }finally{CloseClipboard();}
    }
    public void Dispose(){foreach(var e in items)if(e.gdi!=IntPtr.Zero){if(e.format==14||e.format==0x8e)DeleteEnhMetaFile(e.gdi);else DeleteObject(e.gdi);e.gdi=IntPtr.Zero;} items.Clear();}
}
}
