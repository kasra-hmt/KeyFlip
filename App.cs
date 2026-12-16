using System;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using System.Threading.Tasks;

[assembly:AssemblyTitle("KeyFlip")]
[assembly:AssemblyProduct("KeyFlip")]
[assembly:AssemblyDescription("Persian and US English keyboard layout converter for a selection or current line")]
[assembly:AssemblyVersion("1.4.6.0")]

namespace KeyFlip {
internal static class Program {
    internal static readonly Version Version=Assembly.GetExecutingAssembly().GetName().Version;
    [STAThread] static void Main(string[] args) {
        bool first;Guid transaction;
        using(var ready=WindowsUpdate.Pending(args,out transaction))
        using(var mutex=new Mutex(true,@"Local\KeyFlipFA.v1",out first)) {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if(!first&&ready==null){Show("یک نسخه از KeyFlip کنار ساعت فعال است. برای اجرای نسخهٔ تازه، از منوی نسخهٔ قبلی «خروج» را بزن.");return;}
            try{
                using(var tray=new Tray(ready!=null)){
                    if(ready!=null){
                        EventHandler loaded=null;
                        loaded=(s,e)=>{
                            Application.Idle-=loaded;
                            ready.Set();
                            var cleanup=WindowsUpdate.RemoveBackup(Application.ExecutablePath,transaction);
                        };
                        Application.Idle+=loaded;
                    }
                    Application.Run(tray);
                }
            }catch(Exception e){if(ready==null)Show(e.Message);}
        }
    }
    internal static void Show(string msg){MessageBox.Show(msg,"KeyFlip",MessageBoxButtons.OK,MessageBoxIcon.Information,MessageBoxDefaultButton.Button1,MessageBoxOptions.RtlReading|MessageBoxOptions.RightAlign);}
}
internal sealed class HotWindow:NativeWindow,IDisposable {
    internal event Action Pressed;
    internal event Action SmartPressed;
    internal static readonly string[] Names={"F10","Ctrl+F10","Ctrl+Alt+Space","Ctrl+Alt+K","Ctrl+Alt+J"};
    internal static readonly int All=(1<<Names.Length)-1;
    static readonly uint[] Mods={0x4000,0x4002,0x4003,0x4003,0x4003},Keys={0x79,0x79,0x20,0x4b,0x4a};
    readonly bool fixture;
    internal int Active { get; private set; }
    internal int Disabled,LastId;
    internal HotWindow(bool register=true) {
        CreateHandle(new CreateParams{Caption="KeyFlip Hotkey",Parent=new IntPtr(-3)});
        fixture=!register;
        if(register){Disabled=Options.DisabledKeys;RefreshKeys();}
    }
    internal void RefreshKeys(){
        for(int i=0;i<Names.Length;i++){
            int bit=1<<i;
            if((Disabled&bit)!=0){
                if((Active&bit)!=0&&Win.UnregisterHotKey(Handle,i+1))Active&=~bit;
            }else if((Active&bit)==0&&Win.RegisterHotKey(Handle,i+1,Mods[i],Keys[i]))Active|=bit;
        }
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312){
            int id=m.WParam.ToInt32();
            if(id<1||id>Names.Length||(!fixture&&(Active&(1<<(id-1)))==0))return;
            LastId=id;
            if((id==1||id==4||id==5)&&Pressed!=null){Pressed();return;}
            if((id==2||id==3)&&SmartPressed!=null){SmartPressed();return;}
        }
        base.WndProc(ref m);
    }
    public void Dispose(){if(Handle!=IntPtr.Zero){
        for(int i=0;i<Names.Length;i++)if((Active&(1<<i))!=0)Win.UnregisterHotKey(Handle,i+1);
        DestroyHandle();
    }}
}
internal sealed class Tray:ApplicationContext {
    readonly HotWindow win;
    readonly NotifyIcon icon;
    readonly ContextMenuStrip menu;
    readonly Icon art;
    readonly ToolStripMenuItem start,exit,profiles;
    const string UpdateLabel="بررسی و نصب به‌روزرسانی از GitHub";
    readonly ToolStripMenuItem update=new ToolStripMenuItem(UpdateLabel);
    bool updating,installing;
    readonly ToolStripMenuItem[] shortcuts=new ToolStripMenuItem[HotWindow.Names.Length];
    readonly ToolStripMenuItem last=new ToolStripMenuItem("هنوز میان‌بری دریافت نشده"){Enabled=false};
    readonly System.Windows.Forms.Timer retry=new System.Windows.Forms.Timer{Interval=15000};
    bool busy=false;
    Manual manual;
    internal Tray(bool updated=false){
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        win=new HotWindow();win.Pressed+=OnHotkey;win.SmartPressed+=OnSmart;
        menu=new ContextMenuStrip{RightToLeft=RightToLeft.Yes,ShowImageMargin=false,ShowCheckMargin=true};
        var title=new ToolStripMenuItem("KeyFlip "+Program.Version.ToString(3)){Enabled=false};
        menu.Items.Add(title);menu.Items.Add(new ToolStripSeparator());
        foreach(int i in new[]{0,3,4,1,2}){
            int bit=1<<i;
            var item=shortcuts[i]=new ToolStripMenuItem();
            item.Click+=(s,e)=>Safe(()=>{Options.DisabledKeys=win.Disabled^bit;win.Disabled^=bit;UpdateKeys();});
            menu.Items.Add(item);
        }
        menu.Items.Add(last);menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("تبدیل دستی و آزمایش…",null,(s,e)=>ManualWindow());
        menu.Items.Add("آزمایش اصلاح هوشمند…",null,(s,e)=>{ManualWindow();manual.SmartMode();});
        menu.Items.Add("اصلاح هوشمند تا ۴ ثانیه دیگر — داخل کادر کلیک کن",null,async (s,e)=>{
            if(busy)return;
            busy=true;
            try{await System.Threading.Tasks.Task.Delay(4000);await ReviewActiveDraft();}
            finally{busy=false;}
        });
        menu.Items.Add("دربارهٔ واژه‌نامه‌ها",null,(s,e)=>Program.Show("فهرست‌های فارسی و انگلیسی از پروژهٔ FrequencyWords اثر Hermit Dave هستند و از OpenSubtitles2018 در OPUS تهیه شده‌اند. فایل‌ها بدون تغییر همراه برنامه‌اند.\n\nhttps://github.com/hermitdave/FrequencyWords\nhttps://creativecommons.org/licenses/by-sa/4.0/\n\nتشخیص آفلاین است و هیچ متنی به این منابع فرستاده نمی‌شود."));
        profiles=new ToolStripMenuItem("چیدمان فارسی");
        string[] labels={"تشخیص از ویندوز","فارسی","فارسی استاندارد"};string[] ids={"Auto","Persian","Standard"};
        for(int i=0;i<ids.Length;i++){string key=ids[i];var item=new ToolStripMenuItem(labels[i]){Tag=key};item.Click+=(s,e)=>Safe(()=>Options.Mode=key);profiles.DropDownItems.Add(item);}
        menu.Items.Add(profiles);
        start=new ToolStripMenuItem("اجرا با ورود به ویندوز"); start.Click+=(s,e)=>Safe(()=>Options.Startup=!Options.Startup);menu.Items.Add(start);
        update.Click+=(s,e)=>CheckForUpdates();menu.Items.Add(update);
        menu.Items.Add(new ToolStripSeparator());
        exit=new ToolStripMenuItem("خروج"); exit.Click+=(s,e)=>{if(!busy&&!installing)ExitThread();};menu.Items.Add(exit);
        menu.Opening+=(s,e)=>{e.Cancel=installing;start.Checked=Options.Startup;exit.Enabled=!busy&&!installing;update.Enabled=!busy&&!updating;foreach(ToolStripMenuItem i in profiles.DropDownItems)i.Checked=(string)i.Tag==Options.Mode;};
        art=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        icon=new NotifyIcon{Icon=art??SystemIcons.Application,ContextMenuStrip=menu,Visible=true};
        icon.DoubleClick+=(s,e)=>{if(!installing)ManualWindow();};
        UpdateKeys();
        retry.Tick+=(s,e)=>{if((win.Active|win.Disabled)!=HotWindow.All)UpdateKeys();};retry.Start();
        if(updated)Tip("نسخهٔ "+Program.Version.ToString(3)+" نصب شد و آمادهٔ استفاده است.");
        else if((win.Active&9)!=0)Tip(icon.Text+"\nبرای تنظیم میان‌برها روی آیکون کنار ساعت راست‌کلیک کن.");
        else if((win.Disabled&9)!=9)Tip("میان‌بر تبدیل آزاد نیست. هر ۱۵ ثانیه دوباره امتحان می‌کنم.");
    }
    void UpdateKeys(){
        win.RefreshKeys();
        string direct="";
        for(int i=0;i<shortcuts.Length;i++){
            bool ok=(win.Active&(1<<i))!=0,line=i==0||i==3;
            shortcuts[i].Checked=ok;
            shortcuts[i].Text=(i==4?"فقط متن انتخاب‌شده    ":line?"تبدیل متن    ":"اصلاح هوشمند    ")+"‎"+HotWindow.Names[i]+"‎"+
                (ok?"":(win.Disabled&(1<<i))!=0?"    (خاموش)":"    (در دسترس نیست)");
            if(ok&&line)direct+=(direct.Length==0?"":" / ")+HotWindow.Names[i];
        }
        icon.Text="KeyFlip "+Program.Version.ToString(3)+" | "+(direct==""?"میان‌بر تبدیل غیرفعال است":direct)+((win.Active&16)!=0?" | Ctrl+Alt+J":"");
    }
    bool ReadyToUpdate(){
        if(!busy&&(manual==null||manual.IsDisposed))return true;
        Program.Show("برای حفظ نوشته‌ها، ابتدا تبدیل جاری را تمام کن و پنجرهٔ تبدیل دستی را ببند. سپس دوباره به‌روزرسانی را بزن.");
        return false;
    }
    async void CheckForUpdates(){
        if(updating||!ReadyToUpdate())return;
        updating=true;update.Enabled=false;
        bool finished=false;int savedKeys=0;
        try{
            update.Text="در حال بررسی GitHub…";Tip(update.Text);
            var latest=await Task.Run((Func<WindowsUpdate>)WindowsUpdate.Latest);
            if(IsDisposed)return;
            if(latest==null){Program.Show("نسخهٔ پایدار ویندوز در GitHub پیدا نشد.");return;}
            if(!latest.IsNewer(Program.Version)){
                Program.Show("نسخهٔ "+Program.Version.ToString(3)+" روی سیستم تو به‌روز است.");return;
            }
            if(!ReadyToUpdate())return;
            update.Text="در حال دریافت نسخهٔ "+latest.Version.ToString(3)+"…";Tip(update.Text);
            byte[] data=await Task.Run((Func<byte[]>)latest.Download);
            if(IsDisposed||!ReadyToUpdate())return;
            string path=Application.ExecutablePath;
            savedKeys=win.Disabled;installing=true;busy=true;
            win.Disabled=HotWindow.All;win.RefreshKeys();
            finished=await Task.Run(()=>latest.Install(path,Program.Version,data,id=>WindowsUpdate.Start(path,id)));
            if(finished)ExitThread();
            else Program.Show("نسخهٔ تازه اجرا نشد. نسخهٔ قبلی بازگردانده شد.");
        }catch(System.Net.WebException){Program.Show("ارتباط با GitHub برقرار نشد. اینترنت را بررسی کن و کمی بعد دوباره امتحان کن.");}
        catch(System.IO.InvalidDataException){Program.Show("اعتبار فایل یا شمارهٔ نسخه تأیید نشد. فایل دانلودشده اجرا نشد.");}
        catch(UnauthorizedAccessException){Program.Show("اجازهٔ جایگزینی فایل در این پوشه وجود ندارد. از پوشهٔ برنامه‌های حساب کاربری خودت استفاده کن.");}
        catch(Exception){Program.Show("به‌روزرسانی کامل نشد. نسخهٔ فعال را بررسی کن و دوباره امتحان کن.");}
        finally{
            if(!finished&&!IsDisposed){
                if(installing){win.Disabled=savedKeys;UpdateKeys();installing=false;busy=false;}
                updating=false;update.Text=UpdateLabel;update.Enabled=true;
            }
        }
    }
    void Received(){
        last.Text="آخرین میان‌بر دریافتی    ‎"+HotWindow.Names[win.LastId-1]+"    "+DateTime.Now.ToString("HH:mm:ss");
    }
    void ManualWindow(){if(manual==null||manual.IsDisposed)manual=new Manual();manual.Show();if(manual.WindowState==FormWindowState.Minimized)manual.WindowState=FormWindowState.Normal;manual.Activate();}
    void Safe(Action act){try{act();}catch(Exception){Tip("ویندوز اجازهٔ ذخیرهٔ این تنظیم را نداد.");}}
    void Tip(string text){icon.ShowBalloonTip(3000,"KeyFlip",text,ToolTipIcon.Info);}
    async void OnHotkey(){
        Received();
        if(busy)return;busy=true;
        try{var t=new Target();string msg=await ActionEngine.Shortcut(win.Handle,t,win.LastId);if(msg!=null)Tip(msg);}
        catch(InvalidOperationException ex){Tip(ex.Message);}
        catch(Exception){Tip("تبدیل در این برنامه انجام نشد. از منوی کنار ساعت، تبدیل دستی را باز کن.");}
        finally{busy=false;}
    }
    async void OnSmart(){
        Received();
        if(busy){
            foreach(Form form in Application.OpenForms){
                if(form is SmartReview){form.WindowState=FormWindowState.Normal;form.Activate();break;}
            }
            return;
        }
        busy=true;
        try{await ReviewActiveDraft();}
        finally{busy=false;}
    }
    static void SmartNotice(string message){
        MessageBox.Show(message,"KeyFlip | اصلاح هوشمند",MessageBoxButtons.OK,MessageBoxIcon.Information,MessageBoxDefaultButton.Button1,
            MessageBoxOptions.RightAlign|MessageBoxOptions.RtlReading|(MessageBoxOptions)0x10000); // MB_SETFOREGROUND
    }
    async System.Threading.Tasks.Task ReviewActiveDraft(){
        try{
            var t=new Target();var draft=await SmartDraft.Capture(win.Handle,t);
            if(string.IsNullOrWhiteSpace(draft.Source)){SmartNotice("کادر نوشتن خالی است. متن را در کادر وارد کن و دوباره میان‌بر را بزن.");return;}
            var map=new Layout(Options.Standard(t.HKL));
            var r=await System.Threading.Tasks.Task.Run(()=>SmartWords.Scan(draft.Source,map));
            if(r.Changes.Count==0){SmartNotice("متن بررسی شد. پیشنهادی برای اصلاح چیدمان پیدا نشد.");return;}
            if(!t.Same())throw new InvalidOperationException(SmartDraft.Changed);
            using(var f=new SmartReview(r,(draft.Whole?"بررسی کل کادر نوشتن":"بررسی بخش انتخاب‌شده")+(t.Native?"":"  •  جایگزینی به‌صورت متن ساده"),false)){
                if(f.ShowDialog()!=DialogResult.OK)return;
            }
            string message;try{message=await draft.Commit(r);}
            catch(InvalidOperationException ex){message=ex.Message;}
            catch(Exception){message="ثبت تغییرها کامل نشد. متن اصلی را بررسی کن یا نتیجه را کپی کن.";}
            if(message!=null){using(var f=new SmartReview(r,message,true))f.ShowDialog();}
        }catch(InvalidOperationException ex){SmartNotice(ex.Message);}
        catch(Exception){SmartNotice("خواندن یا بررسی پیش‌نویس کامل نشد. از منوی کنار ساعت «آزمایش اصلاح هوشمند» را باز کن و متن را در آن بچسبان.");}
    }
    bool IsDisposed;
    protected override void Dispose(bool disposing){
        IsDisposed=true;
        if(disposing){retry.Dispose();icon.Visible=false;icon.Dispose();win.Dispose();menu.Dispose();if(art!=null)art.Dispose();if(manual!=null)manual.Dispose();}
        base.Dispose(disposing);
    }
}
internal sealed class Manual:Form {
    TextBox input,output;
    ComboBox dir;
    Label status;
    internal Manual(){
        Text="KeyFlip  |  تبدیل دستی";StartPosition=FormStartPosition.CenterScreen;
        Font=new Font("Segoe UI",10);MinimumSize=new Size(435,395);ClientSize=new Size(520,434);
        AutoScaleMode=AutoScaleMode.Dpi; RightToLeft=RightToLeft.Yes;RightToLeftLayout=true;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        var panel=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(16),ColumnCount=1,RowCount=8};
        foreach(var r in new float[]{32,28,0,40,28,0,44,28})panel.RowStyles.Add(r==0?new RowStyle(SizeType.Percent,50):new RowStyle(SizeType.Absolute,r));
        Controls.Add(panel);
        panel.Controls.Add(LabelFor("برای تبدیل متن انتخاب‌شده یا خط جاری، F10 را بزن."),0,0);
        panel.Controls.Add(LabelFor("متن اشتباه"),0,1);
        input=Box(false);panel.Controls.Add(input,0,2);
        var row=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};
        dir=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=167};dir.Items.AddRange(new string[]{"تشخیص خودکار جهت","انگلیسی به فارسی","فارسی به انگلیسی","هوشمند (واژه‌به‌واژه)"});dir.SelectedIndex=0;
        var flip=new Button{Text="تبدیل",AutoSize=true};
        flip.Click+=(s,e)=>{IntPtr h=InputLanguage.CurrentInputLanguage.Handle;var m=new Layout(Options.Standard(h));
            if(dir.SelectedIndex==3){try{
                var r=SmartWords.Scan(input.Text,m);if(r.Changes.Count==0){output.Text=input.Text;status.Text="پیشنهاد قابل اتکایی پیدا نشد.";return;}
                using(var f=new SmartReview(r,"بررسی متن واردشده در کادر آزمایش",false)){var result=f.ShowDialog(this);if(result==DialogResult.OK||f.Copied){output.Text=r.Apply();status.Text=f.Copied?"نتیجه کپی شد.":"نتیجه آماده است.";}}
            }catch(Exception){status.Text="بررسی انجام نشد. متن را در چند بخش امتحان کن.";}return;}
            bool rev=dir.SelectedIndex==2;
            output.Text=dir.SelectedIndex==0?m.ConvertTyped(input.Text,(h.ToInt64()&65535)==0x429,Win.CapsLock,out rev):m.Convert(input.Text,rev);
            output.RightToLeft=rev?RightToLeft.No:RightToLeft.Yes;status.Text="";};
        var example=new Button{Text="نمونه",AutoSize=true};example.Click+=(s,e)=>{
            if(input.TextLength!=0){status.Text="برای دیدن نمونه، ابتدا کادر ورودی را خالی کن.";return;}
            SmartMode();input.Text="این خط کاملاً درست است.\r\nلطفاً اثممخ را بنویس.\r\nPlease type sghl here.\r\nمن از Python استفاده می‌کنم.";};
        row.Controls.Add(dir);row.Controls.Add(flip);row.Controls.Add(example);panel.Controls.Add(row,0,3);
        panel.Controls.Add(LabelFor("نتیجه"),0,4);output=Box(true);panel.Controls.Add(output,0,5);
        var copy=new Button{Text="کپی نتیجه",AutoSize=true,Anchor=AnchorStyles.Right};copy.Click+=(s,e)=>{try{if(output.TextLength>0){Clipboard.SetText(output.Text);status.Text="نتیجه کپی شد.";}}catch(Exception){status.Text="کلیپ‌بورد مشغول است.";}};panel.Controls.Add(copy,0,6);
        status=LabelFor("");panel.Controls.Add(status,0,7);
        Shown+=(s,e)=>input.Focus();
    }
    static Label LabelFor(string s){return new Label{Text=s,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};}
    internal void SmartMode(){dir.SelectedIndex=3;input.Focus();}
    static TextBox Box(bool read){return new TextBox{Multiline=true,ReadOnly=read,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical,MaxLength=2000000,AcceptsReturn=true,Font=new Font("Segoe UI",12)};}
}
}
