using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace KeyFlip {
internal static class Win {
    internal static bool CapsLock { get {return Control.IsKeyLocked(Keys.CapsLock);} }
    [DllImport("user32.dll",SetLastError=true)] internal static extern bool RegisterHotKey(IntPtr w,int id,uint mods,uint vk);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr w,int id);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr w);
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr w,out uint pid);
    [DllImport("user32.dll")] internal static extern IntPtr GetKeyboardLayout(uint tid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr w,StringBuilder b,int n);
    [DllImport("user32.dll")] internal static extern int GetWindowLongW(IntPtr w,int n);
    [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint tid,ref GuiInfo i);
    [StructLayout(LayoutKind.Sequential)] struct GuiInfo { public int size,flags; public IntPtr active,focus,capture,menu,move,caret; public int l,t,r,b; }
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW")] static extern IntPtr SelectionMsg(IntPtr w,int msg,out int start,out int end,int flags,uint ms,out IntPtr res);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW")] static extern IntPtr TextMsg(IntPtr w,int msg,IntPtr wp,string val,int flags,uint ms,out IntPtr res);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="SendMessageTimeoutW")] static extern IntPtr GetTextMsg(IntPtr w,int msg,IntPtr wp,[Out] StringBuilder val,int flags,uint ms,out IntPtr res);
    [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW")] static extern IntPtr IntMsg(IntPtr w,int msg,IntPtr wp,IntPtr lp,int flags,uint ms,out IntPtr res);
    [StructLayout(LayoutKind.Sequential)] struct Input { public uint kind; public Union u; }
    [StructLayout(LayoutKind.Explicit)] struct Union { [FieldOffset(0)] public Keyboard key; [FieldOffset(0)] public Mouse mouse; }
    [StructLayout(LayoutKind.Sequential)] struct Keyboard { public ushort vk,scan; public uint flags,time; public UIntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] struct Mouse { public int x,y; public uint data,flags,time; public UIntPtr extra; }
    [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,Input[] events,int size);
    internal static string Class(IntPtr w) { var s=new StringBuilder(256); GetClassName(w,s,s.Capacity); return s.ToString(); }
    internal static IntPtr Focus(uint tid) { var i=new GuiInfo(); i.size=Marshal.SizeOf(i); return GetGUIThreadInfo(tid,ref i)?i.focus:IntPtr.Zero; }
    internal static bool HasCaret(IntPtr field) {
        uint pid;
        uint thread=GetWindowThreadProcessId(field,out pid);
        var i=new GuiInfo();i.size=Marshal.SizeOf(i);
        return thread!=0&&GetGUIThreadInfo(thread,ref i)&&i.focus==field&&i.caret==field;
    }
    #if KEYFLIP_TESTS
    internal static int FixtureTrigger;
    #endif
    internal static bool TriggerDown(int key){
        #if KEYFLIP_TESTS
        if(key==FixtureTrigger)return true;
        #endif
        return GetAsyncKeyState(key)<0;
    }
    internal static bool F10Down {
        get {
            return GetAsyncKeyState(0x79)<0;
        }
    }
    internal static bool Modifiers() {
        // Avoid overlapping injected Shift navigation with a held or repeated F10.
        if(F10Down)return true;
        foreach(int k in new int[]{16,17,18,91,92,1,2}) if(GetAsyncKeyState(k)<0) return true;
        return false;
    }
    internal static bool Chord(char letter) {
        if(Modifiers()) return false;
        Input[] evt=new Input[4];
        ushort[] keys={17,letter,letter,17};
        for(int i=0;i<4;i++){evt[i].kind=1;evt[i].u.key.vk=keys[i];evt[i].u.key.flags=i>=2?2u:0u;}
        uint n=SendInput(4,evt,Marshal.SizeOf(typeof(Input)));
        if(n>0&&n<4){var release=n==2?new Input[]{evt[2],evt[3]}:new Input[]{evt[3]};SendInput((uint)release.Length,release,Marshal.SizeOf(typeof(Input)));}
        return n==4;
    }
    internal static bool Key(ushort vk,ushort mod){
        if(Modifiers())return false;
        bool ext=vk>=0x23&&vk<=0x28;
        Input[] a=new Input[mod==0?2:4];int i=0;
        if(mod!=0){a[i].kind=1;a[i++].u.key.vk=mod;}
        a[i].kind=1;a[i].u.key.vk=vk;a[i++].u.key.flags=ext?1u:0u;
        a[i].kind=1;a[i].u.key.vk=vk;a[i++].u.key.flags=ext?3u:2u;
        if(mod!=0){a[i].kind=1;a[i].u.key.vk=mod;a[i].u.key.flags=2;}
        uint n=SendInput((uint)a.Length,a,Marshal.SizeOf(typeof(Input)));
        if(n>0&&n<a.Length){var ups=new System.Collections.Generic.List<Input>();int downs=mod==0?1:2;
            for(int j=Math.Max((int)n,downs);j<a.Length;j++)ups.Add(a[j]);
            if(ups.Count>0)SendInput((uint)ups.Count,ups.ToArray(),Marshal.SizeOf(typeof(Input)));
        }
        return n==a.Length;
    }
    // One batch of printable Unicode input. Never synthesize Enter, Tab or other commands.
    internal static bool TypePlain(string text){
        if(Modifiers()||string.IsNullOrEmpty(text)||text.Length>16000)return false;
        var a=new Input[text.Length*2];
        for(int i=0;i<text.Length;i++){
            char c=text[i];if(char.IsControl(c)||c=='\u2028'||c=='\u2029')return false;
            a[2*i].kind=a[2*i+1].kind=1;a[2*i].u.key.scan=a[2*i+1].u.key.scan=c;
            a[2*i].u.key.flags=4;a[2*i+1].u.key.flags=6;
        }
        return SendInput((uint)a.Length,a,Marshal.SizeOf(typeof(Input)))==a.Length;
    }
    internal static bool Arrows(bool right,bool shift,int count){
        if(count<1||count>256||Modifiers())return false;
        Input[] a=new Input[2*count+(shift?2:0)];int i=0;ushort k=(ushort)(right?0x27:0x25);
        if(shift){a[i].kind=1;a[i++].u.key.vk=16;}
        for(int j=0;j<count;j++){
            a[i].kind=1;a[i].u.key.vk=k;a[i++].u.key.flags=1;
            a[i].kind=1;a[i].u.key.vk=k;a[i++].u.key.flags=3;
        }
        if(shift){a[i].kind=1;a[i].u.key.vk=16;a[i].u.key.flags=2;}
        uint n=SendInput((uint)a.Length,a,Marshal.SizeOf(typeof(Input)));
        if(n!=0&&n<a.Length){
            var up=new Input();up.kind=1;up.u.key.vk=k;up.u.key.flags=3;
            var release=shift?new[]{up,a[a.Length-1]}:new[]{up};SendInput((uint)release.Length,release,Marshal.SizeOf(typeof(Input)));
        }
        return n==a.Length;
    }
    internal static bool Range(IntPtr w,out int a,out int b) { IntPtr r; return SelectionMsg(w,0xb0,out a,out b,2,350,out r)!=IntPtr.Zero; }
    static int Query(IntPtr w,int msg,int param) {
        IntPtr r;
        if(IntMsg(w,msg,(IntPtr)param,IntPtr.Zero,2,350,out r)==IntPtr.Zero)
            throw new InvalidOperationException("کادر نوشتن پاسخ نداد.");
        return unchecked((int)r.ToInt64());
    }
    internal static bool At(IntPtr w,int a,int b){int x,y;return Range(w,out x,out y)&&x==a&&y==b;}
    internal static bool SetRange(IntPtr w,int a,int b){IntPtr r;return IntMsg(w,0xb1,(IntPtr)a,(IntPtr)b,2,350,out r)!=IntPtr.Zero&&At(w,a,b);}
    internal const string TooLong="نتیجه از ظرفیت این کادر بیشتر است. متن اصلی حفظ شد.";
    internal static bool FitsReplacement(IntPtr w,int a,int b,string value){
        // A single key (R or $) may expand to four letters. EM_REPLACESEL can
        // silently truncate the result after deleting the complete selection.
        long limit=unchecked((uint)Query(w,0xd5,0)); // EM_GETLIMITTEXT
        int size=Query(w,14,0);
        if(a<0||b<a||size<b)return false;
        if((long)size-(b-a)+value.Length<=limit)return true;
        if(!Rich(w)||Class(w).Equals("RichEdit",StringComparison.OrdinalIgnoreCase))return false;
        // Rich Edit 2+ indexes CRLF as one character, unlike WM_GETTEXT.
        int count=ReadEdit(w).Replace("\r\n","\n").Length;
        return count>=b&&(long)count-(b-a)+value.Replace("\r\n","\n").Length<=limit;
    }
    // Wrapped display rows abut. A gap between successive rows is a real line delimiter.
    internal static bool CaretLine(IntPtr w,int caret,out int a,out int b) {
        a=b=caret;
        if(!At(w,caret,caret))return false;
        if(Rich(w)&&!Class(w).Equals("RichEdit",StringComparison.OrdinalIgnoreCase)){
            // After undo, Rich Edit can return stale EM_LINELENGTH results until
            // it repaints. Rich Edit 2+ indexes each CRLF as one character.
            string text=ReadEdit(w).Replace("\r\n","\n");
            if(caret<0||caret>text.Length)return false;
            a=caret==0?0:text.LastIndexOfAny(Selection.Breaks,caret-1)+1;
            b=text.IndexOfAny(Selection.Breaks,caret);
            if(b<0)b=text.Length;
            return At(w,caret,caret);
        }
        if((GetWindowLongW(w,-16)&4)==0){a=0;b=Query(w,0xc1,0);return b>=caret;}
        var clock=System.Diagnostics.Stopwatch.StartNew();
        int row=Query(w,0xc9,-1),rows=Query(w,0xba,0);
        if(row<0||row>=rows)return false;
        a=Query(w,0xbb,row);
        if(a<0)return false;
        b=checked(a+Query(w,0xc1,a));
        if(caret<a||caret>b)return false;
        for(int i=row-1;i>=0;i--){
            if(clock.ElapsedMilliseconds>650)return false;
            int s=Query(w,0xbb,i);
            if(s<0||s>=a)return false;
            if((long)s+Query(w,0xc1,s)!=a)break;
            a=s;
        }
        for(int i=row+1;i<rows;i++){
            if(clock.ElapsedMilliseconds>650)return false;
            int s=Query(w,0xbb,i);
            if(s!=b)break;
            int n=Query(w,0xc1,s);
            if(n<=0)break;
            b=checked(s+n);
        }
        return b-a<=2000000 && At(w,caret,caret);
    }
    static bool RichTransaction(IntPtr w,Func<bool> edit){
        // A first RTL insertion into an LTR Rich Edit document can otherwise
        // lose the deleted run on Undo. Change only SES_BIDI, then restore it.
        const int getStyle=0x400+205,setStyle=0x400+204;
        var bidi=(IntPtr)4096;
        IntPtr before,r;
        bool restore=Rich(w)&&IntMsg(w,getStyle,IntPtr.Zero,IntPtr.Zero,2,350,out before)!=IntPtr.Zero
            &&(before.ToInt64()&4096)==0&&IntMsg(w,setStyle,bidi,bidi,2,350,out r)!=IntPtr.Zero;
        try{return edit();}
        finally{if(restore)IntMsg(w,setStyle,IntPtr.Zero,bidi,2,350,out r);}
    }
    internal static bool Replace(IntPtr w,string value) {
        return RichTransaction(w,()=>{IntPtr r;return TextMsg(w,0xc2,(IntPtr)1,value,2,1200,out r)!=IntPtr.Zero;});
    }
    internal static string ReadEdit(IntPtr w){
        if((GetWindowLongW(w,-16)&(0x20|0x800))!=0)throw new InvalidOperationException("کادر رمز عبور یا فقط خواندنی است.");
        int size=Query(w,14,0);if(size<0||size>1000000)throw new InvalidOperationException("برای این متن بزرگ، آن را در چند بخش بررسی کن.");
        var buf=new StringBuilder(size+1);IntPtr result;
        if(GetTextMsg(w,13,(IntPtr)buf.Capacity,buf,2,1000,out result)==IntPtr.Zero||Query(w,14,0)!=size)throw new InvalidOperationException("خواندن کادر نوشتن ممکن نشد.");
        return buf.ToString();
    }
    internal static bool Rich(IntPtr w){return Class(w).IndexOf("richedit",StringComparison.OrdinalIgnoreCase)>=0;}
    internal static bool Paste(IntPtr w){
        return RichTransaction(w,()=>{IntPtr r;return IntMsg(w,0x302,IntPtr.Zero,IntPtr.Zero,2,1500,out r)!=IntPtr.Zero;});
    }
    internal static bool CopySelection(IntPtr w){IntPtr r;return TextMsg(w,0x301,IntPtr.Zero,null,2,800,out r)!=IntPtr.Zero;}
}
internal sealed class Target {
    internal readonly IntPtr Window,Field,HKL;
    internal readonly uint ThreadId,Pid,FieldPid;
    internal readonly bool Native;
#if KEYFLIP_TESTS
    bool fixture;
    internal Target(System.Windows.Forms.TextBoxBase box) {
        Field=box.Handle;Window=box.FindForm().Handle;ThreadId=Win.GetWindowThreadProcessId(Field,out FieldPid);
        Win.GetWindowThreadProcessId(Window,out Pid);HKL=Win.GetKeyboardLayout(ThreadId);Native=true;fixture=true;
    }
#endif
    internal Target() {
        Window=Win.GetForegroundWindow(); ThreadId=Win.GetWindowThreadProcessId(Window,out Pid);
        Field=Win.Focus(ThreadId);
        uint fieldThread=Win.GetWindowThreadProcessId(Field,out FieldPid);
        HKL=Win.GetKeyboardLayout(fieldThread==0?ThreadId:fieldThread);
        string c=Win.Class(Field).ToLowerInvariant();
        Native=c=="edit"||c.StartsWith("richedit")||c.StartsWith("windowsforms10.edit.")||c.StartsWith("windowsforms10.richedit");
    }
    internal bool Same() {
#if KEYFLIP_TESTS
        if(fixture)return System.Windows.Forms.Control.FromHandle(Field)!=null && FieldPid==(uint)System.Diagnostics.Process.GetCurrentProcess().Id;
#endif
        return Window!=IntPtr.Zero && Field!=IntPtr.Zero && Win.GetForegroundWindow()==Window && Win.Focus(ThreadId)==Field;
    }
    internal bool IsShell() {
        string c=Win.Class(Window);
        return c=="ConsoleWindowClass"||c=="CASCADIA_HOSTING_WINDOW_CLASS"||c=="VirtualConsoleClass"||c=="mintty"||c=="PuTTY"||c=="Progman"||c=="WorkerW"||c=="CabinetWClass"&&!Native;
    }
    internal bool Chromium(){return Win.Class(Window).StartsWith("Chrome_WidgetWin",StringComparison.Ordinal)||Win.Class(Field).StartsWith("Chrome_RenderWidgetHost",StringComparison.Ordinal);}
}
}
