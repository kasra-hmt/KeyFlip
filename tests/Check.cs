using System;
using System.Text;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace KeyFlip {
internal static class Check {
    const string PersianDraft="برو برام اطلاعتشو رو درار و دخفثس رو هم پیدا کن";
    const string PersianResult="برو برام اطلاعتشو رو درار و notes رو هم پیدا کن";
    static int count,fail;
    static void Eq(string expected,string actual,string message) {
        count++;if(expected!=actual){fail++;Console.WriteLine("FAIL "+message+" (expected "+Codes(expected)+" got "+Codes(actual)+")");}
    }
    static string Codes(string s){var b=new StringBuilder();foreach(char c in s)b.Append(((int)c).ToString("X4")+" ");return b.ToString();}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern IntPtr LoadLibrary(string path);
    [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)] static extern IntPtr GetProcAddress(IntPtr m,string s);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate IntPtr Descriptor();
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr CreateWindowStation(string n,uint f,uint a,IntPtr sa);
    [DllImport("user32.dll",SetLastError=true)]static extern bool SetProcessWindowStation(IntPtr h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr CreateDesktop(string n,IntPtr dev,IntPtr dm,uint f,uint a,IntPtr sa);
    [DllImport("user32.dll",SetLastError=true)]static extern bool SetThreadDesktop(IntPtr h);
    [DllImport("user32.dll",EntryPoint="GetUserObjectInformationW")]static extern bool ObjectFlags(IntPtr h,int index,[Out] int[] flags,uint bytes,out uint needed);
    [DllImport("user32.dll")]static extern int CountClipboardFormats();
    [DllImport("user32.dll",SetLastError=true)]static extern bool OpenClipboard(IntPtr w);
    [DllImport("user32.dll")]static extern bool CloseClipboard();
    [DllImport("user32.dll")]static extern uint EnumClipboardFormats(uint f);
    [DllImport("user32.dll")]static extern IntPtr GetClipboardData(uint f);
    [DllImport("kernel32.dll")]static extern UIntPtr GlobalSize(IntPtr h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClipboardFormatName(uint f,StringBuilder s,int n);
    static bool EmptyTestClipboard(){
        if(!OpenClipboard(IntPtr.Zero)){Console.WriteLine("Cannot open isolated clipboard: "+Marshal.GetLastWin32Error());return false;}
        try{uint f=0;while((f=EnumClipboardFormats(f))!=0){var b=new StringBuilder(160);GetClipboardFormatName(f,b,160);if(b.ToString()!="DataObject" && b.ToString()!="Ole Private Data")return false;}return true;}finally{CloseClipboard();}
    }
    [DllImport("user32.dll")]static extern IntPtr GetProcessWindowStation();
    [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="GetUserObjectInformationW")]static extern bool ObjectName(IntPtr h,int index,StringBuilder name,int bytes,out uint needed);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Startup {public int cb;public string reserved,desktop,title;public int x,y,cx,cy,cols,rows,attrs,flags;public short show,cb2;public IntPtr res,inH,outH,errH;}
    [StructLayout(LayoutKind.Sequential)]struct Proc {public IntPtr handle,thread;public uint pid,tid;}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool CreateProcess(string app,StringBuilder cmd,IntPtr psa,IntPtr tsa,bool inherit,uint flags,IntPtr env,string cwd,ref Startup si,out Proc pi);
    [DllImport("kernel32.dll")]static extern uint WaitForSingleObject(IntPtr h,uint ms);
    [DllImport("kernel32.dll")]static extern bool GetExitCodeProcess(IntPtr h,out uint code);
    [DllImport("user32.dll")]static extern bool PostMessage(IntPtr w,int msg,IntPtr wp,IntPtr lp);
    [DllImport("user32.dll")]static extern IntPtr SendMessageW(IntPtr w,int msg,IntPtr wp,IntPtr lp);
    static void VerifyWindowsTables(bool standard){
        string dll=standard?"kbdfar.dll":"kbdfa.dll";
        IntPtr m=LoadLibrary(Path.Combine(Environment.SystemDirectory,dll));
        if(m==IntPtr.Zero)throw new Exception("Missing "+dll);
        var desc=(Descriptor)Marshal.GetDelegateForFunctionPointer(GetProcAddress(m,"KbdLayerDescriptor"),typeof(Descriptor));
        IntPtr tables=desc(), table=Marshal.ReadIntPtr(tables,IntPtr.Size);
        var layout=new Layout(standard);
        string lo="`1234567890-=qwertyuiop[]asdfghjkl;'\\zxcvbnm,./";
        string hi="~!@#$%^&*()_+QWERTYUIOP{}ASDFGHJKL:\"|ZXCVBNM<>?";
        string vk="\u00c01234567890\u00bd\u00bbQWERTYUIOP\u00db\u00ddASDFGHJKL\u00ba\u00de\u00dcZXCVBNM\u00bc\u00be\u00bf";
        int checkedKeys=0;
        for(int ti=0;ti<40;ti++,table=IntPtr.Add(table,2*IntPtr.Size)){
            IntPtr row=Marshal.ReadIntPtr(table);if(row==IntPtr.Zero)break;
            int size=Marshal.ReadByte(table,IntPtr.Size+1);
            while(Marshal.ReadByte(row)!=0) {
                int key=Marshal.ReadByte(row),idx=vk.IndexOf((char)key);
                if(idx>=0)for(int j=0;j<2;j++){
                    char c=(char)Marshal.ReadInt16(row,2+2*j),source=j==0?lo[idx]:hi[idx];
                    string expected=c.ToString();
                    if(c==0xf002) {
                        // KBDTABLES has 7 pointers (with bMaxVSC padded), then fLocaleFlags,
                        // nLgMax, cbLgEntry and the naturally aligned pLigature.
                        int flagOff=10*IntPtr.Size;
                        int stride=Marshal.ReadByte(tables,flagOff+5), max=Marshal.ReadByte(tables,flagOff+4);
                        int ptrOff=((flagOff+6+IntPtr.Size-1)/IntPtr.Size)*IntPtr.Size;
                        IntPtr lig=Marshal.ReadIntPtr(tables,ptrOff);expected=null;
                        for(int n=0;lig!=IntPtr.Zero && n<32 && Marshal.ReadByte(lig)!=0;n++,lig=IntPtr.Add(lig,stride)){
                            if(Marshal.ReadByte(lig)==key && Marshal.ReadInt16(lig,2)==j){
                                var sb=new StringBuilder();for(int k=0;k<max;k++){char ch=(char)Marshal.ReadInt16(lig,4+k*2);if(ch!=0xf000&&ch!=0)sb.Append(ch);}expected=sb.ToString();break;
                            }
                        }
                        if(expected==null)throw new Exception("Ligature missing "+dll);
                    }
                    Eq(expected,layout.Convert(source.ToString(),false),dll+" "+source);
                    checkedKeys++;
                }
                row=IntPtr.Add(row,size);
            }
        }
        Eq("94",checkedKeys.ToString(),dll+" number of printable keys");
    }
    static void Examples() {
        foreach(bool std in new[]{false,true}){
            var m=new Layout(std);string a="sghl nkdh!\r\n;ghs\t🙂",p="سلام دنیا!\r\nکلاس\t🙂";
            Eq(p,m.Convert(a,false),"multiline");Eq(a,m.Convert(p,true),"reverse");
            Eq("hello world",m.Convert("اثممخ صخقمی",true),"English phrase");
            Eq("سلام",m.Convert("sghl",m.FromPersian("sghl",true)),"auto English");Eq("sghl",m.Convert("سلام",m.FromPersian("سلام",false)),"auto Persian");
            Eq("hello sghl",m.Convert("hello سلام",true),"existing Latin letters preserved");
            Eq("آژ؟",m.Convert("HC?",false),"Shift");
            bool reverse;
            string cases=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"automatic.tsv");
            foreach(var line in File.ReadAllLines(cases,Encoding.UTF8)){
                var pair=line.Split('\t');
                if(pair.Length!=2)throw new InvalidDataException("Invalid automatic.tsv row");
                foreach(bool fa in new[]{true,false}){
                    string result=m.ConvertTyped(pair[0],fa,false,out reverse);
                    Eq(pair[1],result,"shared automatic sample "+pair[0]);
                    Eq(pair[1],m.ConvertTyped(result,!reverse,false,out reverse),"repeat "+pair[0]);
                }
            }
            Eq("HC?",m.ConvertTyped("HC?",false,false,out reverse),"ambiguous acronym needs evidence");
            Eq("که",m.ConvertTyped(";I",false,true,out reverse),"Caps Lock on a short selection");
            Eq("سلام آب",m.ConvertTyped("SGHL hF",false,true,out reverse),"Shift pressed while Caps Lock is on");
            Eq("سلام",m.ConvertTyped("SGHL",false,false,out reverse),"Caps Lock released before conversion");
            Eq("hello",m.ConvertTyped("اثممخ",false,true,out reverse),"Persian input unaffected by Caps Lock");
            Eq("True",reverse.ToString(),"destination English");
            Eq(PersianResult,m.ConvertTyped(PersianDraft,true,false,out reverse),"Persian sentence with one English word");
            Eq("False",reverse.ToString(),"continue a Persian sentence in Persian");
            Eq(PersianResult,m.ConvertTyped(PersianResult,false,true,out reverse),"repeat shortcut preserves corrected sentence");
            Eq(PersianResult,m.ConvertTyped(m.Convert(PersianDraft,true),false,false,out reverse),"recover earlier whole-line conversion");
            Eq("سلام notes، خوبی؟",m.ConvertTyped("سلام دخفثس، خوبی؟",false,false,out reverse),"Persian punctuation");
            Eq("سلام خوب هستی و API",m.ConvertTyped("سلام O,F ISJD و API",true,true,out reverse),"Caps Lock in Persian context");
            Eq("فایل notes رو توی GitHub پیدا کن",m.ConvertTyped("فایل دخفثس رو توی GitHub پیدا کن",true,false,out reverse),"English name in a Persian draft");
            Eq("متن notes رو هم پیدا کن",m.ConvertTyped("متن دخفثس رو هم پیدا کن",false,false,out reverse),"web example");
            Eq("سلام،notes،خوبی؟",m.ConvertTyped("سلام،دخفثس،خوبی؟",true,false,out reverse),"no spaces around commas");
            Eq("و notes",m.ConvertTyped("و دخفثس",true,false,out reverse),"one-letter conjunction");
            Eq("اطلاعتشو درار notes",m.ConvertTyped("اطلاعتشو درار دخفثس",true,false,out reverse),"unlisted colloquial words");
            Eq("اطلاعتشو درار notes",m.ConvertTyped("اطلاعتشو درار notes",true,false,out reverse),"unlisted colloquial repeat");
            Eq("اطلاعتشو درار",m.ConvertTyped("اطلاعتشو درار",true,false,out reverse),"unknown Persian without English evidence");
            Eq("بعد notes بعد",m.ConvertTyped("بعد دخفثس بعد",true,false,out reverse),"ambiguous words in Persian context");
            Eq("بعد notes",m.ConvertTyped("بعد دخفثس",true,false,out reverse),"common Persian word or fun");
            if(std)Eq("فایل‌ها رو می‌خوانید؟",m.ConvertTyped("thdgBih v, ldBo,hkdn?",true,false,out reverse),"Shift+B in standard layout");
            Eq("فایل notes\u200c رو",m.ConvertTyped("فایل دخفثس\u200c رو",true,false,out reverse),"trailing zero width non-joiner");
            const string records="host1,192.0.2.1,Ubuntu,22\r\n198.51.100.10:8080\n";
            Eq(records+PersianResult,m.ConvertTyped(records+PersianDraft,true,false,out reverse),"network inventory");
            const string headers="گیت‌هاب:\nچک‌لیست 👨‍💻\nVMware vCenter Cluster\nhost\tip\tos\tnotes\n۱۹۲.۰.۲.۳۱\nIPv4 / CIDR\n";
            Eq(headers+PersianResult,m.ConvertTyped(headers+PersianDraft,true,false,out reverse),"unrelated headers and numbers");
            Eq("سلام '/var/lib/my app/cache'",m.ConvertTyped("sghl '/var/lib/my app/cache'",false,false,out reverse),"single quoted path");
            Eq("متن notes در من/دخفثس",m.ConvertTyped("متن دخفثس در من/دخفثس",true,false,out reverse),"relative Unicode path");
            const string options="ssh user@192.0.2.17 -p 2222 192.0.2.1/24 \"C:\\Program Files\\Demo\\app.exe\"";
            Eq("سلام "+options,m.ConvertTyped("sghl "+options,true,false,out reverse),"numeric arguments and quoted path");
            const string code="```txt\nsghl دخفثس\n```\n";
            Eq(code+PersianResult,m.ConvertTyped(code+PersianDraft,true,false,out reverse),"preserve fenced code");
            Eq("اینارو اطلاعاتشو در بیار سیستم عامل و همچنین notes رو برام در بیار",
                m.ConvertTyped("hdkhv, hxghuhja, nv fdhv sdsjl uhlg , il]kdk notes v, fvhl nv fdhv",false,false,out reverse),"recover converted notes sentence");
            Eq("فایل hello و notes رو پیدا کن",m.ConvertTyped("فایل اثممخ و دخفثس رو پیدا کن",true,false,out reverse),"two corrections in Persian");
            Eq("این متن درست است",m.ConvertTyped("این متن درست است",false,false,out reverse),"correct Persian unchanged");
            Eq("این متن درست است\r\nhello world\n"+PersianResult,m.ConvertTyped("این متن درست است\r\nاثممخ صخقمی\n"+PersianDraft,true,false,out reverse),"independent lines");
            Eq("این /tmp/دخفثس و `دخفثس` و notes",m.ConvertTyped("این /tmp/دخفثس و `دخفثس` و دخفثس",true,false,out reverse),"protect code and path");
            Eq("notes",m.ConvertTyped("دخفثس",true,false,out reverse),"direct individual word");
            Eq("hello world",m.ConvertTyped("اثممخ صخقمی",true,false,out reverse),"all words mistyped");
            foreach(string phrase in new[]{"this is a test","what is this","do you know the answer","how do I fix this"})
                Eq(phrase,m.ConvertTyped(m.Convert(phrase,false),true,false,out reverse),"short cross-language collision "+phrase);
            Eq("True",reverse.ToString(),"continue an English sentence in English");
            Eq("سلام systemctl status خوب هستی",m.ConvertTyped("sghl systemctl status o,f isjd",false,false,out reverse),"command embedded in Persian");
            Eq("False",reverse.ToString(),"mixed command leaves Persian active");
            Eq("سلام systemctl status",m.ConvertTyped("SGHL systemctl status",false,false,out reverse),"command excluded from Caps Lock detection");
            Eq("سلام Please check the server دنیا",m.ConvertTyped("sghl Please check the server nkdh",false,false,out reverse),"ordinary English phrase");
            Eq("سلام I need a new backup دنیا",m.ConvertTyped("sghl I need a new backup nkdh",false,false,out reverse),"one-letter English words");
            Eq("سلام `customtool --foo` دنیا",m.ConvertTyped("sghl `customtool --foo` nkdh",false,false,out reverse),"inline code");
            Eq("سلام من systemctl status خوب",m.ConvertTyped("سلام من systemctl status o,f",false,false,out reverse),"preserve correctly typed Persian");
            Eq("سلام خوب هستی",m.ConvertTyped("sghl o,f isjd",true,false,out reverse),"English source with Persian layout active");
            Eq("من چرا چک کنم",m.ConvertTyped("lk ]vh ]; ;kl",false,false,out reverse),"short words and punctuation keys");
            Eq("سلام git status\tDocker API\r\nدنیا",m.ConvertTyped("sghl git status\tDocker API\r\nnkdh",false,false,out reverse),"preserve case and spacing");
            Eq("سلام sudo journalctl -u nginx.service --no-pager خوب",m.ConvertTyped("sghl sudo journalctl -u nginx.service --no-pager o,f",false,false,out reverse),"options and unit names");
            Eq("سلام mytoolctl status خوب",m.ConvertTyped("sghl mytoolctl status o,f",false,false,out reverse),"unlisted control command");
            Eq("سلام (systemctl status), دنیا",m.ConvertTyped("sghl (systemctl status), nkdh",false,false,out reverse),"command punctuation");
            Eq("systemctl status",m.ConvertTyped("systemctl status",false,false,out reverse),"English command alone");
            Eq("systemctl",m.ConvertTyped("systemctl",false,false,out reverse),"single command");
            Eq("systemctl status hello",m.ConvertTyped("systemctl status اثممخ",false,false,out reverse),"command does not bias direction");
            Eq("True",reverse.ToString(),"mixed command leaves English active");
            Eq("سلام خوب هستی",m.ConvertTyped("sghl o,f isjd",false,false,out reverse),"Persian punctuation keys");
            foreach(string valid in new[]{"solo","سلام","hello","notes","بعد","سلام؟","Uptime OK","Use the GitHub CLI.","I've just arrived."})
                Eq(valid,m.ConvertTyped(valid,false,false,out reverse),"valid text unchanged");
            Eq("سلام Dockerfile خوب هستی دنیا",m.ConvertTyped("sghl Dockerfile o,f isjd nkdh",false,false,out reverse),"name amid several wrong words");
            Eq("سلام CLI",m.ConvertTyped("sghl CLI",false,false,out reverse),"unknown acronym");
            Eq("سلام🙂",m.ConvertTyped("sghl🙂",false,false,out reverse),"emoji");
            Eq("وقت دارید به این موضوع رسیدگی کنید",m.ConvertTyped(",rj nhvdn fi hdk l,q,u vsdn'd ;kdn",false,false,out reverse),"apostrophe as Persian letter");
            string question=(std?"ms":@"\s")+" ]vh lk systemctl status ldckl kldhvi ][,vd ]; ;kl";
            const string answer="پس چرا من systemctl status میزنم نمیاره چجوری چک کنم";
            Eq(answer,m.ConvertTyped(question,false,false,out reverse),"technical question");
            Eq(answer,m.ConvertTyped(question.ToUpperInvariant().Replace("SYSTEMCTL STATUS","systemctl status"),false,true,out reverse),"mixed Caps Lock question");
            var multi=new StringBuilder();var expected=new StringBuilder();
            for(int i=0;i<50;i++){multi.AppendLine(question);expected.AppendLine(answer);}
            Eq(expected.ToString(),m.ConvertTyped(multi.ToString(),false,false,out reverse),"50 technical lines");
            const string paths="/opt/sample/report.html\r\nC:\\demo\\test.txt https://example.org/a";
            Eq(paths+" سلام",m.ConvertTyped(paths+" SGHL",false,true,out reverse),"preserve locations");
            Eq(paths+" hello",m.ConvertTyped(paths+" اثممخ",false,true,out reverse),"locations do not decide direction");
            if(!std){
                Eq("سلام خوب هستی",m.ConvertTyped("ُۀآ» [وّ ]ُـِ",false,false,out reverse),"repair prior shifted output");
                Eq("False",reverse.ToString(),"repair leaves Persian typing active");
            }
            Eq(std?"پ":"ئ",m.Convert("m",false),"variant");
            Eq(std?"۱۲۳":"123",m.Convert("123",false),"digits");
            Eq("",m.Convert("",true),"empty");
            Eq("ک",m.Convert(";",m.FromPersian(";",true)),"punctuation-only English");
            Eq("?",m.Convert("؟",m.FromPersian("؟",false)),"punctuation-only Persian");
        }
    }
    static int Isolate(string child="--child") {
        IntPtr s=CreateWindowStation(null,0,0x12f,IntPtr.Zero);
        if(s==IntPtr.Zero){Console.WriteLine("CreateWindowStation "+Marshal.GetLastWin32Error());return 2;}
        var flags=new int[3];uint needed;
        if(!ObjectFlags(s,1,flags,12,out needed)||(flags[2]&1)!=0){Console.WriteLine("Refusing to use an interactive window station.");return 2;}
        if(!SetProcessWindowStation(s)){Console.WriteLine("SetProcessWindowStation "+Marshal.GetLastWin32Error());return 2;}
        string desk="Private"+Guid.NewGuid().ToString("N");
        IntPtr d=CreateDesktop(desk,IntPtr.Zero,IntPtr.Zero,0,0x000f01ff,IntPtr.Zero);
        if(d==IntPtr.Zero){Console.WriteLine("CreateDesktop "+Marshal.GetLastWin32Error());return 2;}
        var station=new StringBuilder(256);if(!ObjectName(s,2,station,512,out needed))return 2;
        var si=new Startup();si.cb=Marshal.SizeOf(si);si.desktop=station+"\\"+desk;
        string app=Process.GetCurrentProcess().MainModule.FileName;Proc pi;
        if(!CreateProcess(app,new StringBuilder("\""+app+"\" "+child),IntPtr.Zero,IntPtr.Zero,true,0,IntPtr.Zero,null,ref si,out pi)){Console.WriteLine("CreateProcess "+Marshal.GetLastWin32Error());return 2;}
        if(WaitForSingleObject(pi.handle,35000)!=0)return 3;uint code;GetExitCodeProcess(pi.handle,out code);return (int)code;
    }
    // Exercise editor navigation against local WinForms controls without
    // moving the user's focus or writing the real clipboard.
    sealed class KeyBox : IChatBox {
        internal readonly TextBoxBase Field;
        internal bool Reject, MissFirst;
        internal int Keys;
        internal KeyBox(TextBoxBase field){Field=field;}
        public Task Key(ChatKey key){
            Keys++;
            int p=Field.SelectionStart;
            int a=Field.Text.LastIndexOf('\n',Math.Max(0,p-1))+1;
            int b=Field.Text.IndexOfAny(Selection.Breaks,p);
            if(b<0)b=Field.Text.Length;
            if(key==ChatKey.Home)Field.Select(a,0);
            else if(key==ChatKey.End)Field.Select(b,0);
            else if(key==ChatKey.ShiftEnd){if(!MissFirst)Field.Select(p,b-p);}
            else if(key==ChatKey.ShiftHome)Field.Select(a,p-a);
            else throw new Exception("Unexpected action");
            return Task.FromResult(0);
        }
        public Task<bool> Precise(string s){throw new Exception("No precise selection");}
        public Task Move(bool right,bool shift,int count){throw new Exception("Unexpected move");}
        public Task<string> Read(){return Task.FromResult(Field.SelectedText);}
        public Task<string> ReplaceLine(string old,string val,bool fa,bool standard){
            if(Reject||old!=Field.SelectedText)return Task.FromResult(ChatLine.Changed);
            Field.SelectedText=val;return Task.FromResult<string>(null);
        }
        internal string Run(string initial){
            return ChatLine.Compatible(this,initial,new Layout(false),false).GetAwaiter().GetResult();
        }
    }
    static void Compatibility(){
        Eq("False",ActionEngine.CanNavigate(new Selection{Stop="protected",EditableFocus=true},true).ToString(),"blocked");
        Eq("False",ActionEngine.CanNavigate(new Selection(),false).ToString(),"unknown non-editor");
        Eq("True",ActionEngine.CanNavigate(new Selection(),true).ToString(),"system caret");
        Eq("True",ActionEngine.CanNavigate(new Selection{EditableFocus=true},false).ToString(),"editable without range");
        Eq("False",ActionEngine.CanNavigate(new Selection{BrowserProvider=true,CanAutoLine=true},true).ToString(),"browser page is not an edit");
        Eq("True",ActionEngine.CanNavigate(new Selection{BrowserProvider=true,EditableFocus=true},false).ToString(),"browser search field");
        foreach(bool rich in new[]{false,true}) using(var edit=rich?(TextBoxBase)new RichTextBox():new TextBox()){
            edit.Multiline=true;edit.WordWrap=false;
            string nl=rich?"\n":"\r\n";
            string before="top"+nl+"sghl o,f isjd"+nl+"bottom";
            var box=new KeyBox(edit);
            foreach(bool reverse in new[]{false,true}){
                edit.Text=before;edit.Select(8,0);box.MissFirst=reverse;
                Eq("",box.Run("")??"","line status");
                Eq("top"+nl+"سلام خوب هستی"+nl+"bottom",edit.Text,"preserve other lines");
            }
            edit.Text="abc اثممخ xyz";edit.Select(4,5);box.Keys=0;
            Eq("",box.Run(edit.SelectedText)??"","selected status");
            Eq("abc hello xyz",edit.Text,"preserve neighbours");
            Eq("0",box.Keys.ToString(),"no navigation for selection");
            foreach(bool standard in new[]{false,true}){
                var keyboard=new Layout(standard);
                string path="/opt/demo/releases/sample.html";
                string[] inputs={"SGHL O,F ISJD","LDO,HL ;I ISJD",path+" SGHL","SGHL",path,"sghl systemctl status o,f"};
                string[] results={"سلام خوب هستی","میخوام که هستی",path+" سلام","سلام",path,"سلام systemctl status خوب"};
                for(int n=0;n<inputs.Length;n++){
                    edit.Text="keep "+inputs[n]+" end";edit.Select(5,inputs[n].Length);
                    ChatLine.ConvertSelection(box,inputs[n],keyboard,false).GetAwaiter().GetResult();
                    Eq("keep "+results[n]+" end",edit.Text,"Caps Lock and protected path "+n);
                }
            }
            edit.Text="abc اثممخ xyz";edit.Select(4,5);
            edit.Text=before;edit.Select(8,0);box.Reject=true;
            Eq(ChatLine.Changed,box.Run(""),"changed selection");
            Eq(before,edit.Text,"failed verification does not write");
            box.Keys=0;
            Eq(ChatLine.Changed,box.Run(null),"unknown copy");
            Eq("0",box.Keys.ToString(),"no keys after unknown copy");
            string input="ab"+nl+"R"+nl+"cd";
            edit.Text=input;
            edit.MaxLength=input.Length;
            int at=2+nl.Length;
            edit.Select(at,1);
            foreach(bool standard in new[]{false,true}){
                var map=new Layout(standard);
                string rial=map.Convert(map.RialKey.ToString(),false);
                Eq("False",Win.FitsReplacement(edit.Handle,at,at+1,rial).ToString(),"reject truncated Rial");
            }
            Eq(input,edit.Text,"capacity check preserves all text");
            Eq("True",Win.FitsReplacement(edit.Handle,at,at+1,"ر").ToString(),"one character fits");
            edit.MaxLength=input.Length+3;
            Eq("True",Win.FitsReplacement(edit.Handle,at,at+1,"ریال").ToString(),"exact expanded limit");
        }
    }
    static void LineControls() {
        Application.OleRequired(); // Rich Edit uses OLE when retaining content for undo.
        foreach(bool rich in new[]{false,true}) using(var host=new Form())using(var edit=rich?(TextBoxBase)new RichTextBox():new TextBox()){
            host.Controls.Add(edit);IntPtr hostWindow=host.Handle;
            edit.Multiline=true;edit.WordWrap=true;edit.Size=new System.Drawing.Size(110,90);
            string nl=rich?"\n":"\r\n";
            string longLine="sghl nkdh sghl nkdh sghl nkdh sghl nkdh sghl nkdh sghl nkdh";
            IntPtr created=edit.Handle;
            edit.Text="a"+nl+longLine+nl+nl+"end"+nl; // seed a document in the editor
            int s=1+nl.Length,e=s+longLine.Length,empty=e+nl.Length;
            int[] carets={0,1,s,s+25,e,empty,empty+nl.Length+1,edit.TextLength};
            int[] starts={0,0,s,s,s,empty,empty+nl.Length,edit.TextLength};
            int[] ends={1,1,e,e,e,empty,empty+nl.Length+3,edit.TextLength};
            for(int i=0;i<carets.Length;i++){edit.Select(carets[i],0);int a,b;
                bool ok=Win.CaretLine(edit.Handle,carets[i],out a,out b);
                Eq("True",ok.ToString(),"line resolution "+rich+"/"+i);
                Eq(starts[i]+"/"+ends[i],a+"/"+b,"line bounds "+rich+"/"+i);
                if(ok && a!=b && !rich){
                    Win.SetRange(edit.Handle,a,b);
                    var m=new Layout(false);string expectedSource=edit.Text.Substring(starts[i],ends[i]-starts[i]);
                    Eq("True",Win.At(edit.Handle,starts[i],ends[i]).ToString(),"selection matches line "+rich+"/"+i);
                    string original=edit.Text,converted=m.Convert(expectedSource,false);
                    Win.Replace(edit.Handle,converted);Eq(original.Substring(0,starts[i])+converted+original.Substring(ends[i]),edit.Text,"replace preserves adjacent lines "+rich+"/"+i);
                    edit.Undo();
                    Eq(original,edit.Text,"undo restores line "+rich+"/"+i);
                    if(edit.Text!=original)edit.Text=original;
                }
            }
        }
    }
    // Exercise UI Automation ranges against a real provider, without relying on desktop focus.
    static void AccessibilityLines(){
        using(var form=new Form())using(var edit=new TextBox()){
            form.ShowInTaskbar=false;form.Opacity=0;form.StartPosition=FormStartPosition.Manual;form.Location=new System.Drawing.Point(-2500,-2500);
            edit.Multiline=true;edit.WordWrap=true;edit.Width=100;edit.Height=100;form.Controls.Add(edit);
            form.Shown+=(s,e)=>form.BeginInvoke((Action)(async()=>{
                try {
                    string longLine="sghl nkdh sghl nkdh sghl nkdh sghl nkdh";edit.Text="prev\r\n"+longLine+"\r\n\r\nسلام\r\n";
                    int end=6+longLine.Length;IntPtr field=edit.Handle;
                    int[] pos={6,13,end,end+2,end+4,end+6,edit.TextLength};
                    string[] expected={longLine,longLine,longLine,"","سلام","سلام",""};
                    for(int i=0;i<pos.Length;i++){
                        edit.Select(pos[i],0);
                        var line=await Task.Run(()=>Selection.Inspect(field).CurrentLine());
                        Eq("",line.Stop??"","UIA supported "+i);
                        Eq(expected[i],line.Text??"(null)","UIA resolved line "+i);
                        if(line.Stop==null&&line.Text!=""){
                            await Task.Run(()=>line.Range.Select());
                            Eq(expected[i],edit.SelectedText,"UIA selected range "+i);
                        }
                    }
                }catch(Exception ex){Console.WriteLine(ex);fail++;}
                finally{form.Close();}
            }));
            Application.Run(form);
        }
    }
    static void RegistrationChecks() {
        using(var blocker=new HotWindow(false))
        using(var registered=new HotWindow(false)){
            foreach(int occupied in new[]{HotWindow.Primary,HotWindow.Backup}){
                uint mods=occupied==HotWindow.Primary?0x4000u:0x4003u;
                Eq("True",Win.RegisterHotKey(blocker.Handle,occupied,mods,(uint)occupied).ToString(),"reserve one key");
                registered.Register();
                Eq(occupied==HotWindow.Primary?"Ctrl + Alt + K":"F10",registered.Shortcut,"other shortcut survives");
                Win.UnregisterHotKey(blocker.Handle,occupied);
                registered.Register();
                Eq(HotWindow.BothLabel,registered.Shortcut,"recover missing binding");
                using(var other=new HotWindow()){
                    Eq("",other.Shortcut,"both bindings owned simultaneously");
                    registered.Release();
                    other.Register();
                    Eq(HotWindow.BothLabel,other.Shortcut,"both released");
                }
            }
        }
    }
    static void WindowsChecks() {
        LineControls();
        using(var h=new HotWindow(false))using(var field=new TextBox()){field.Multiline=true;field.Text="first sghl last";
            field.Select(6,4);int a,b;Win.Range(field.Handle,out a,out b);
            Eq("6/10",a+"/"+b,"real EDIT selection");
            Win.Replace(field.Handle,new Layout(false).Convert(field.SelectedText,false));Eq("first سلام last",field.Text,"native selected-only replacement");
            field.Undo();Eq("first sghl last",field.Text,"native undo");
            int hits=0;h.Pressed+=()=>hits++;
            foreach(int id in new[]{1,2,3,4,5,(int)Keys.J,(int)Keys.F11})PostMessage(h.Handle,0x312,(IntPtr)id,IntPtr.Zero);
            Application.DoEvents();Eq("0",hits.ToString(),"legacy messages ignored");
            foreach(int key in new[]{HotWindow.Primary,HotWindow.Backup})PostMessage(h.Handle,0x312,(IntPtr)key,IntPtr.Zero);
            Application.DoEvents();Eq("2",hits.ToString(),"both shortcuts run automatic correction");
            var d=new DataObject();d.SetData(DataFormats.UnicodeText,"previous");d.SetData(DataFormats.Rtf,"{\\rtf1 previous}");Clipboard.SetDataObject(d,true);
            using(var clip=new Clip(h.Handle)){uint? own=null;clip.Publish("سلام",clip.Baseline,ref own);Eq("سلام",Clipboard.GetText(),"clipboard transfer");clip.Restore(own.Value);Eq("previous",Clipboard.GetText(),"restore text");Eq("{\\rtf1 previous}",(string)Clipboard.GetData(DataFormats.Rtf),"restore RTF");}
            using(var clip=new Clip(h.Handle)){uint? own=null;clip.Publish("temp",clip.Baseline,ref own);Clipboard.SetText("new copy");clip.Restore(own.Value);Eq("new copy",Clipboard.GetText(),"respect newer copy");}
            Clipboard.Clear(); using(var clip=new Clip(h.Handle)){uint? own=null;clip.Publish("temp",clip.Baseline,ref own);clip.Restore(own.Value);Eq("False",Clipboard.ContainsText().ToString(),"restore empty");}
            using(var form=new Form()){
                form.Controls.Add(field);field.Dock=DockStyle.Fill;
                form.Shown+=(s,e)=>form.BeginInvoke((Action)(async ()=>{
                    try{
                        form.Activate();field.Focus();field.Text="first sghl last";field.Select(6,4);await Task.Delay(60);
                        var t=new Target();
                        if(!t.Same() || t.Field!=field.Handle){Console.WriteLine("No foreground focus on this noninteractive desktop; skipping full hotkey handler.");return;}
                        string msg=await ActionEngine.Run(h.Handle,t);
                        Eq("",msg??"","full handler status");Eq("first سلام last",field.Text,"full selected edit");
                        field.Select(6,4);msg=await ActionEngine.Run(h.Handle,new Target());
                        Eq("",msg??"","reverse handler status");Eq("first سلام last",field.Text,"preserve recognized word");
                        field.Text="before\r\nsghl\r\nafter";field.Select(9,0);msg=await ActionEngine.Run(h.Handle,new Target());Eq("before\r\nسلام\r\nafter",field.Text,"no selection converts line");Eq("",msg??"","line status");
                    }catch(Exception ex){Console.WriteLine(ex);fail++;}
                    finally{form.Close();}
                }));
                Application.Run(form);
            }
        }
    }
    static async Task Pages(HotWindow h,TextBox edit){
        edit.MaxLength=1000000;
        edit.WordWrap=false;
        var map=new Layout(false);
        bool fromFa;
        foreach(string row in File.ReadAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"pages.tsv"))){
            var v=row.Split('\t');
            string s="",expected="";
            for(int i=0;i<int.Parse(v[0]);i++){s+=v[1]+"\r\n";expected+=v[2]+"\r\n";}
            Eq(expected,map.Page(s,false,false,out fromFa)??"","page conversion");
            Eq("",map.Page(expected,false,false,out fromFa)??"","stable corrected page");
            string mixed="Hello world\r\n"+s;
            Eq("",map.Page(mixed,false,false,out fromFa)??"","keep correct first line");
            edit.Text=s;edit.Select(s.Length,0);
            Eq("",await ActionEngine.Run(h.Handle,new Target(edit),false,HotWindow.Primary)??"","empty last line page");
            Eq(expected,edit.Text,"one F10 whole page");
            edit.Undo();Eq(s,edit.Text,"whole page undo");
            edit.Select(0,v[1].Length);
            Eq("",await ActionEngine.Run(h.Handle,new Target(edit),false,HotWindow.Backup)??"","selection wins");
            Eq(v[2]+s.Substring(v[1].Length),edit.Text,"leave unselected page alone");
            edit.Text=mixed;edit.Select(14,0);
            Eq("",await ActionEngine.Run(h.Handle,new Target(edit),false,HotWindow.Primary)??"","mixed page");
            Eq("Hello world\r\n"+v[2]+s.Substring(v[1].Length),edit.Text,"mixed page only current line");
        }
        edit.Text=new StringBuilder().Insert(0,"sghl ",6000).ToString();
        edit.Select(14000,0);
        string wanted=edit.Text.Replace("sghl","سلام");
        Eq("",await ActionEngine.Run(h.Handle,new Target(edit),false,HotWindow.Primary)??"","30k line status");
        Eq("ok",wanted==edit.Text?"ok":"mismatch","30k line result");
        edit.WordWrap=true;
    }
    static async Task HeldKeyChecks(HotWindow h,TextBox field){
        foreach(int key in new[]{HotWindow.Primary,HotWindow.Backup})foreach(bool moved in new[]{true,false}){
            field.Text="first sghl last";
            field.Select(6,4);
            Win.FixtureTrigger=key;
            Task<string> pending;
            try{
                pending=ActionEngine.Run(h.Handle,new Target(field),true,Win.FixtureTrigger);
                await Task.Delay(75);
                Eq("False",pending.IsCompleted.ToString(),"wait for shortcut release");
                Eq("first sghl last",field.Text,"no edit on held shortcut");
                Eq("sghl",field.SelectedText,"no temporary selection on held shortcut");
                if(moved)field.Select(0,5);
            }finally{Win.FixtureTrigger=0;}
            string message=await pending;
            Eq(moved?ChatLine.Changed:"",message??"","guard moved selection");
            Eq(moved?"first sghl last":"first سلام last",field.Text,"hold and release");
        }
        foreach(int trigger in new[]{HotWindow.Primary,HotWindow.Backup}){
            Win.FixtureTrigger=trigger;
            try{
                field.Text="sghl";field.Select(4,0);
                string message=await ActionEngine.Run(h.Handle,new Target(field),true,Win.FixtureTrigger);
                Eq("True",(!string.IsNullOrEmpty(message)).ToString(),"held key times out");
                Eq("sghl",field.Text,"timeout preserves text");
                Eq("",field.SelectedText,"timeout leaves caret collapsed");
            }finally{Win.FixtureTrigger=0;}
        }
    }
    static async Task BackupChecks(HotWindow h,TextBox field){
        string before=new string('x',3200)+"\r\nمتن درست ",after=" بقیه درست است\r\nkeep this";
        string saved="previous";
        Action<string> save=s=>saved=s;
        var target=new Target(field);
        field.Text="keep sghl unchanged";field.Select(6,0);
        await ActionEngine.SelectionOnly(h.Handle,target,save);
        Eq("keep sghl unchanged",field.Text,"backup must never fall back to a line");
        Eq("previous",saved,"no result without selection");
        string[] from={"اثممخ","sghl o,f isjd","sghl\r\nnkdh","SGHL O,F ISJD","sghl systemctl status o,f",PersianDraft},
                 to={"hello","سلام خوب هستی","سلام\r\nدنیا","سلام خوب هستی","سلام systemctl status خوب",PersianResult};
        for(int i=0;i<from.Length;i++){
            field.Text=before+from[i]+after;field.Select(before.Length,from[i].Length);
            Eq("",await ActionEngine.SelectionOnly(h.Handle,target,save)??"","backup status");
            Eq("True",(field.Text==before+to[i]+after).ToString(),"replace just selected fragment");
            Eq(to[i],saved,"result retained for manual paste");
            field.Undo();
            Eq("True",(field.Text==before+from[i]+after).ToString(),"one undo restores only this edit");
        }
        field.Text="abc sghl def";field.Select(4,4);
        await ActionEngine.SelectionOnly(h.Handle,target,s=>{throw new InvalidOperationException("clipboard unavailable");});
        Eq("abc سلام def",field.Text,"native selection can be replaced when clipboard is unavailable");
        field.Text="abc sghl def";field.Select(4,4);
        await ActionEngine.SelectionOnly(h.Handle,target,s=>field.Select(0,3));
        Eq("abc sghl def",field.Text,"do not write to a moved selection");
        field.Text="keep sghl unchanged";field.Select(5,4);field.ReadOnly=true;saved="untouched";
        await ActionEngine.SelectionOnly(h.Handle,target,save);
        Eq("keep sghl unchanged",field.Text,"respect read-only field");
        Eq("untouched",saved,"no result for read-only edit");
        field.ReadOnly=false;
    }
    [STAThread] public static int Main(string[] args) {
        Console.OutputEncoding=Encoding.UTF8;
        if(args.Length==1&&args[0]=="--updates")return UpdateChecks.Run();
        if(args.Length==1&&args[0]=="--update-live")return UpdateChecks.Live();
        if(args.Length==1&&args[0]=="--update-restart")return Isolate("--restart-child");
        // A held mouse button on the interactive desktop must not interrupt these fixtures.
        if(args.Length==1&&(args[0]=="--fixture"||args[0]=="--smart-native"))
            return Isolate(args[0]+" --isolated");
        if(args.Length==1&&args[0]=="--restart-child"){
            var flags=new int[3];uint needed;
            if(!ObjectFlags(GetProcessWindowStation(),1,flags,12,out needed)||(flags[2]&1)!=0)return 2;
            return UpdateChecks.Restart();
        }
        if(args.Length==1&&args[0]=="--compat"){Compatibility();Console.WriteLine(count+" compatibility checks; "+fail+" failures.");return fail==0?0:1;}
        if(args.Length==1&&args[0]=="--keyboard")return KeyboardChecks.SelectionRules();
        if(args.Length==1&&args[0]=="--keyboard-window")return KeyboardChecks.Run(false);
        if(args.Length==1&&args[0]=="--keyboard-installed")return KeyboardChecks.Run(true);
        if(args.Length==1&&args[0]=="--keyboard-interactive")return KeyboardChecks.Run(true,true);
        if(args.Length>0&&args[0]=="--smart")return SmartChecks.Run();
        if(args.Length>0&&args[0]=="--smart-native")return SmartChecks.Native();
        if(args.Length==3&&args[0]=="--smart-provider")return LiveComposer.Test(uint.Parse(args[1]),args[2],true,true);
        if(args.Length>0&&args[0]=="--chat-bridge")return ChromiumBridge.Test();
        if(args.Length==3&&(args[0]=="--chat-win"||args[0]=="--chat-uia"))return LiveComposer.Test(uint.Parse(args[1]),args[2],args[0]=="--chat-uia");
        if(args.Length>0&&args[0]=="--line-controls"){LineControls();Console.WriteLine(count+" native line checks; "+fail+" failures.");return fail==0?0:1;}
        if(args.Length>0&&args[0]=="--accessibility-lines"){AccessibilityLines();Console.WriteLine(count+" accessibility checks; "+fail+" failures.");return fail==0?0:1;}
        if(args.Length>0&&args[0]=="--rich-test")return Isolate("--rich-child");
        if(args.Length>0&&(args[0]=="--rich-child"||args[0]=="--rich-local")){
            var flags=new int[3];uint needed;
            if(args[0]=="--rich-child"&&(!ObjectFlags(GetProcessWindowStation(),1,flags,12,out needed)||(flags[2]&1)!=0))return 2;
            Application.OleRequired();
            using(var h=new HotWindow(false))using(var host=new Form())using(var edit=new RichTextBox()){
                host.Controls.Add(edit);
                IntPtr parent=host.Handle,created=edit.Handle;
                foreach(string s in new[]{"sghl","a","اثممخ"}){
                    string pattern="before\n"+s+"\nafter";
                    edit.Text=pattern;edit.Select(8,0);Application.DoEvents();int a,b;
                    if(!Win.CaretLine(edit.Handle,8,out a,out b)||!Win.SetRange(edit.Handle,a,b))return 2;
                    Eq(s,edit.SelectedText,"Rich Edit range before paste");
                    string value=new Layout(false).Convert(s,s=="اثممخ");
                    using(var clip=new Clip(h.Handle)){uint? owned=null;try{clip.Publish(value,clip.Baseline,ref owned);Win.Paste(edit.Handle);}finally{if(owned.HasValue)clip.Restore(owned.Value);}}
                    Eq("before\n"+value+"\nafter",edit.Text,"Rich Edit pasted line");
                    Application.DoEvents();
                    edit.Undo();
                    Eq(pattern,edit.Text,"Rich Edit single undo");
                    edit.Select(7,s.Length);
                    Eq("True",Win.Replace(edit.Handle,value).ToString(),"direct rich replacement");
                    Eq("before\n"+value+"\nafter",edit.Text,"direct rich contents");
                    edit.Undo();Eq(pattern,edit.Text,"direct rich single undo");
                }
            }
            Console.WriteLine(count+" Rich Edit checks; "+fail+" failures.");return fail==0?0:1;
        }
        if(args.Length>0 && (args[0]=="--focus-test"||args[0]=="--fixture")){
            bool fixture=args[0]=="--fixture";
            using(var h=new HotWindow(false))using(var form=new Form())using(var edit=new TextBox()){
                form.Text="KeyFlip • Windows selection test";form.StartPosition=FormStartPosition.CenterScreen;form.TopMost=true;
                if(fixture){form.Opacity=0;form.ShowInTaskbar=false;form.TopMost=false;}
                edit.Dock=DockStyle.Fill;edit.Multiline=true;edit.Text="first sghl last";form.Controls.Add(edit);
                var done=new TaskCompletionSource<string>();
                h.Pressed+=async ()=>{
                    var target=fixture?new Target(edit):new Target();
                    if(!target.Same()||target.Field!=edit.Handle){done.TrySetResult("Test window does not have focus");return;}
                    try{done.TrySetResult(await ActionEngine.Run(h.Handle,target,false,h.Trigger));}catch(Exception ex){done.TrySetResult(ex.ToString());}
                };
                form.Shown+=(s,e)=>form.BeginInvoke((Action)(async ()=>{
                    try{
                        form.Activate();edit.Focus();await Task.Delay(180);
                        if(fixture){
                            try{await Pages(h,edit);await HeldKeyChecks(h,edit);await BackupChecks(h,edit);}
                            catch(Exception error){Console.WriteLine("Backup checks failed "+error.Message);fail++;}
                            string question=(Options.Standard(new Target(edit).HKL)?"ms":@"\s")+" ]vh lk systemctl status ldckl kldhvi ][,vd ]; ;kl";
                            foreach(int trigger in new[]{HotWindow.Primary,HotWindow.Backup})
                            foreach(string source in new[]{question,PersianDraft,PersianResult})
                            foreach(bool select in new[]{true,false}){
                                string result=source==question?"پس چرا من systemctl status میزنم نمیاره چجوری چک کنم":PersianResult;
                                edit.Text="before\r\n"+source+"\r\nafter";
                                edit.Select(8,select?source.Length:0);
                                done=new TaskCompletionSource<string>();
                                PostMessage(h.Handle,0x312,(IntPtr)trigger,IntPtr.Zero);
                                if(await Task.WhenAny(done.Task,Task.Delay(4000))!=done.Task){fail++;return;}
                                Eq("",await done.Task??"","technical shortcut response");
                                Eq("before\r\n"+result+"\r\nafter",edit.Text,"shortcut selection="+select);
                                if(source!=result)edit.Undo();
                                Eq("before\r\n"+source+"\r\nafter",edit.Text,"undo or repeated shortcut");
                            }
                        }
                        string wrapped=string.Join(" ",new string[]{"sghl","sghl","sghl","sghl","sghl","sghl","sghl","sghl","sghl","sghl","sghl","sghl","sghl","sghl"});
                        string[] inputs={"first sghl last","first سلام last","one\r\nsghl\r\nthree","one\r\nاثممخ\r\nthree","sghl\r\nnext","prev\r\nsghl","prev\r\n\r\nnext","prev\r\n","", "pre\r\n"+wrapped+"\r\npost","AA sghl\r\nnkdh BB","solo"};
                        string[] outputs={"first سلام last","first سلام last","one\r\nسلام\r\nthree","one\r\nhello\r\nthree","سلام\r\nnext","prev\r\nسلام","prev\r\n\r\nnext","prev\r\n","","pre\r\n"+wrapped.Replace("sghl","سلام")+"\r\npost","AA سلام\r\nدنیا BB","solo"};
                        int[] offsets={6,6,7,5,4,10,6,6,0,31,3,2},lens={4,4,0,0,0,0,0,0,0,0,10,0};
                        edit.Width=125;edit.WordWrap=true;
                        for(int i=0;i<inputs.Length;i++){
                            if(!fixture&&Win.GetForegroundWindow()!=form.Handle){Console.WriteLine("Test window lost focus. Aborted.");fail++;break;}
                            edit.Multiline=i!=inputs.Length-1;edit.Text=inputs[i];edit.Focus();
                            edit.Select(offsets[i],lens[i]); done=new TaskCompletionSource<string>();
                            PostMessage(h.Handle,0x312,(IntPtr)(i%2==0?HotWindow.Primary:HotWindow.Backup),IntPtr.Zero);
                            if(await Task.WhenAny(done.Task,Task.Delay(4000))!=done.Task){Console.WriteLine("Timeout in handler");fail++;break;}
                            string msg=await done.Task;
                            Eq("",msg??"","handler response "+i);
                            Eq(outputs[i],edit.Text,"edit "+i);
                            if(inputs[i]!=outputs[i]){edit.Undo();Eq(inputs[i],edit.Text,"undo "+i);}
                        }
                    }finally{form.Close();}
                }));
                Application.Run(form);
            }
            Console.WriteLine(count+" live-window checks; "+fail+" failures.");return fail==0?0:1;
        }
        if(args.Length==1&&args[0]=="--alternate-registration"){
            RegistrationChecks();Console.WriteLine(count+" registration checks; "+fail+" failures.");return fail==0?0:1;
        }
        if(args.Length==1&&args[0]=="--tray-preview")return Isolate("--tray-child");
        if(args.Length==1&&args[0]=="--tray-child"){
            var flags=new int[3];uint needed;
            if(!ObjectFlags(GetProcessWindowStation(),1,flags,12,out needed)||(flags[2]&1)!=0)return 2;
            Application.EnableVisualStyles();
            foreach(float scale in new[]{1f,1.5f}){
                using(var menu=Tray.CreateMenu(scale)){
                    ((TrayRow)menu.Items[0]).Shortcut=HotWindow.BothLabel;
                    ((TrayRow)menu.Items[1]).Checked=true;
                    menu.Show(0,0);Application.DoEvents();
                    using(var image=new System.Drawing.Bitmap(menu.Width,menu.Height)){
                        menu.DrawToBitmap(image,menu.ClientRectangle);
                        image.Save(Path.Combine(Path.GetTempPath(),"KeyFlip-menu-"+(int)(scale*100)+".png"),System.Drawing.Imaging.ImageFormat.Png);
                    }
                    Console.WriteLine("Menu "+menu.Size+" items="+menu.Items.Count);
                    foreach(ToolStripItem row in menu.Items){
                        Console.WriteLine(row.Bounds);
                        if(!menu.ClientRectangle.Contains(row.Bounds))fail++;
                    }
                    menu.Close();
                }
            }
            return fail==0?0:1;
        }
        if(args.Length>0 && args[0]=="--hotkey"){using(var h=new HotWindow()){
            Console.WriteLine("Registered "+h.Shortcut);
            return h.Complete?0:1;
        }}
        if(args.Length>0 && args[0]=="--windows")return Isolate();
        if(args.Length>0 && args[0]=="--child") {
            var flags=new int[3];uint needed;
            if(!ObjectFlags(GetProcessWindowStation(),1,flags,12,out needed)||(flags[2]&1)!=0){Console.WriteLine("Not an isolated station");return 2;}
            if(!EmptyTestClipboard()){Console.WriteLine("Existing non-test data, skipping");return 2;}
            WindowsChecks();
        }else {VerifyWindowsTables(false);VerifyWindowsTables(true);Examples();}
        Console.WriteLine(count+" checks; "+fail+" failures.");return fail==0?0:1;
    }
}
}
