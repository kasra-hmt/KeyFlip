using System;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using System.Threading.Tasks;

[assembly:AssemblyTitle("KeyFlip")]
[assembly:AssemblyProduct("KeyFlip")]
[assembly:AssemblyDescription("Persian and US English keyboard layout converter for a selection or current line")]
[assembly:AssemblyVersion("1.6.0.0")]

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
    internal const int Primary=(int)Keys.F10, Backup=(int)Keys.K, Writer=(int)Keys.F11;
    internal const string BothLabel="F10    /    Ctrl + Alt + K";
    const uint NoRepeat=0x4000, ControlAlt=3;
    bool primary,backup;
    internal bool WritingKey {get;private set;}
    internal bool Complete {get{return primary&&backup;}}
    internal int Trigger {get; private set;}
    internal string Shortcut {get{return Complete?BothLabel:primary?"F10":backup?"Ctrl + Alt + K":"";}}
    readonly bool fixture;
    internal HotWindow(bool register=true) {
        CreateHandle(new CreateParams{Caption="KeyFlip Hotkey",Parent=new IntPtr(-3)});
        fixture=!register;
        if(register)Register();
    }
    internal void Register(){
        // Retry each binding independently so the other keeps working during a conflict.
        if(!primary)primary=Win.RegisterHotKey(Handle,Primary,NoRepeat,Primary);
        if(!backup)backup=Win.RegisterHotKey(Handle,Backup,NoRepeat|ControlAlt,Backup);
        if(!WritingKey)WritingKey=Win.RegisterHotKey(Handle,Writer,NoRepeat,Writer);
    }
    internal void Release(){
        if(WritingKey&&Win.UnregisterHotKey(Handle,Writer))WritingKey=false;
        if(primary&&Win.UnregisterHotKey(Handle,Primary))primary=false;
        if(backup&&Win.UnregisterHotKey(Handle,Backup))backup=false;
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312){
            int id=m.WParam.ToInt32();
            bool active=id==Primary?(primary||fixture):id==Writer?(WritingKey||fixture):id==Backup&&(backup||fixture);
            if(active&&Pressed!=null){Trigger=id;Pressed();}
            return;
        }
        base.WndProc(ref m);
    }
    public void Dispose(){if(Handle!=IntPtr.Zero){Release();DestroyHandle();}}
}

// A non-interactive shortcut card, followed by four keyboard-accessible actions.
internal sealed class TrayRow:ToolStripMenuItem {
    internal enum Kind { Header, Writer, Startup, Update, Exit }
    readonly Kind kind;
    readonly float scale;
    internal string Shortcut="";
    internal TrayRow(Kind kind,string label,float scale):base(label){
        this.kind=kind;this.scale=scale;
        AutoSize=false;Margin=Padding.Empty;Padding=Padding.Empty;
        Size=new Size(Px(294),Px(kind==Kind.Header?108:44));
        if(kind==Kind.Header){Enabled=false;AccessibleRole=AccessibleRole.StaticText;}
    }
    int Px(int units){return (int)Math.Round(units*scale);}
    protected override void OnPaint(PaintEventArgs e){
        using(var gFont=new Font("Segoe UI",Px(15),FontStyle.Regular,GraphicsUnit.Pixel))
        using(var bold=new Font("Segoe UI",Px(16),FontStyle.Bold,GraphicsUnit.Pixel))
        using(var small=new Font("Segoe UI",Px(13),FontStyle.Regular,GraphicsUnit.Pixel)){
            PaintRow(e.Graphics,gFont,bold,small);
        }
    }
    void PaintRow(Graphics g,Font normal,Font bold,Font small){
        bool hc=SystemInformation.HighContrast;
        Color ink=hc?SystemColors.MenuText:Color.FromArgb(29,43,65);
        Color muted=hc?ink:Color.FromArgb(81,99,118);
        Color accent=hc?ink:Color.FromArgb(0,108,102);
        var align=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
        var rtl=align|TextFormatFlags.Right|TextFormatFlags.RightToLeft;
        int pad=Px(18);
        if(kind==Kind.Header){
            g.Clear(hc?SystemColors.Menu:Color.FromArgb(234,246,246));
            bool active=Shortcut.Length>0;
            TextRenderer.DrawText(g,"KeyFlip   "+Program.Version.ToString(3),bold,new Rectangle(pad,Px(8),Width/2,Px(24)),ink,align);
            TextRenderer.DrawText(g,active?"فعال":"در انتظار میان‌بر",normal,new Rectangle(Width/2,Px(8),Width/2-pad,Px(24)),active?accent:ink,rtl);
            TextRenderer.DrawText(g,active?Shortcut:"میان‌بر آزاد نیست",bold,new Rectangle(pad,Px(35),Width-2*pad,Px(31)),accent,align|TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g,active?"اصلاح خودکار انتخاب یا خط جاری":"هر ۱۵ ثانیه دوباره بررسی می‌شود",normal,new Rectangle(pad,Px(66),Width-2*pad,Px(31)),muted,align|TextFormatFlags.HorizontalCenter|TextFormatFlags.RightToLeft);
            return;
        }
        bool hover=Selected&&Enabled;
        g.Clear(hc?(hover?SystemColors.Highlight:SystemColors.Menu):hover?Color.FromArgb(238,243,250):Color.White);
        Color text=hc&&hover?SystemColors.HighlightText:!Enabled?SystemColors.GrayText:kind==Kind.Exit&&!hc?Color.FromArgb(166,49,61):ink;
        TextRenderer.DrawText(g,Text,normal,new Rectangle(pad,0,Width-pad*2,Height),text,rtl);
        if(kind==Kind.Writer)TextRenderer.DrawText(g,Shortcut,small,new Rectangle(pad,0,Px(80),Height),accent,align);
        if(kind==Kind.Startup)TextRenderer.DrawText(g,Checked?"روشن":"خاموش",small,new Rectangle(pad,0,Px(48),Height),hc?text:Checked?accent:muted,align|TextFormatFlags.RightToLeft|TextFormatFlags.Left);
        if(kind==Kind.Exit)g.DrawLine(SystemPens.ControlLight,pad,0,Width-pad,0);
    }
}
internal sealed class Tray:ApplicationContext {
    readonly HotWindow win;
    readonly NotifyIcon icon;
    readonly ContextMenuStrip menu;
    readonly Icon art;
    readonly TrayRow header,start,update,exit,writer;
    const string UpdateLabel="بررسی به‌روزرسانی";
    bool updating,installing,busy,IsDisposed;
    readonly System.Windows.Forms.Timer retry=new System.Windows.Forms.Timer{Interval=15000};
    internal static ContextMenuStrip CreateMenu(float scale){
        var menu=new ContextMenuStrip{RightToLeft=RightToLeft.Yes,ShowImageMargin=false,ShowCheckMargin=false,Padding=new Padding(1),BackColor=Color.White};
        menu.Items.Add(new TrayRow(TrayRow.Kind.Header,"KeyFlip",scale));
        menu.Items.Add(new TrayRow(TrayRow.Kind.Writer,"دستیار نگارش",scale){Shortcut="F11"});
        menu.Items.Add(new TrayRow(TrayRow.Kind.Startup,"اجرا با ورود به ویندوز",scale));
        menu.Items.Add(new TrayRow(TrayRow.Kind.Update,UpdateLabel,scale));
        menu.Items.Add(new TrayRow(TrayRow.Kind.Exit,"خروج",scale));
        menu.AutoSize=false;
        menu.Size=new Size(menu.Items[0].Width+2,menu.Items[0].Height+4*menu.Items[1].Height+4);
        return menu;
    }
    internal Tray(bool updated=false){
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        win=new HotWindow();win.Pressed+=OnHotkey;
        using(var g=Graphics.FromHwnd(IntPtr.Zero))menu=CreateMenu(g.DpiX/96f);
        header=(TrayRow)menu.Items[0];writer=(TrayRow)menu.Items[1];
        start=(TrayRow)menu.Items[2];update=(TrayRow)menu.Items[3];exit=(TrayRow)menu.Items[4];
        writer.Click+=(s,e)=>WriteDraft(false);
        start.Click+=(s,e)=>{try{Options.Startup=!Options.Startup;}catch{Tip("تنظیم اجرای خودکار ذخیره نشد.");}};
        update.Click+=(s,e)=>CheckForUpdates();
        exit.Click+=(s,e)=>{if(!busy&&!updating)ExitThread();};
        menu.Opening+=(s,e)=>{
            e.Cancel=installing;start.Checked=Options.Startup;
            writer.Enabled=!busy;
            exit.Enabled=update.Enabled=!busy&&!updating;
        };
        art=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        icon=new NotifyIcon{Icon=art??SystemIcons.Application,ContextMenuStrip=menu,Visible=true};
        icon.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left&&!installing)menu.Show(Cursor.Position,ToolStripDropDownDirection.AboveLeft);};
        UpdateKeys();
        retry.Tick+=(s,e)=>{if(!installing&&(!win.Complete||!win.WritingKey))UpdateKeys();};retry.Start();
        if(updated||!win.Complete)Tip(icon.Text);
    }
    void UpdateKeys(){
        win.Register();
        writer.Shortcut=win.WritingKey?"F11":"دستی";
        writer.AccessibleName=writer.Text+" "+writer.Shortcut;
        writer.Invalidate();
        header.Shortcut=win.Shortcut;
        header.AccessibleName=icon.Text="KeyFlip "+Program.Version.ToString(3)+"  |  "+(win.Shortcut.Length==0?"میان‌بر آزاد نیست":win.Shortcut);
        header.Invalidate();
    }
    bool ReadyToUpdate(){
        if(!busy)return true;
        Program.Show("پس از پایان اصلاح متن، دوباره به‌روزرسانی را بزن.");
        return false;
    }
    async void CheckForUpdates(){
        if(updating||!ReadyToUpdate())return;
        updating=true;update.Enabled=false;
        bool finished=false;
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
            installing=true;busy=true;
            win.Release();
            finished=await Task.Run(()=>latest.Install(path,Program.Version,data,id=>WindowsUpdate.Start(path,id)));
            if(finished)ExitThread();
            else Program.Show("نسخهٔ تازه اجرا نشد. نسخهٔ قبلی بازگردانده شد.");
        }catch(System.Net.WebException){Program.Show("ارتباط با GitHub برقرار نشد. اینترنت را بررسی کن و کمی بعد دوباره امتحان کن.");}
        catch(System.IO.InvalidDataException){Program.Show("اعتبار فایل یا شمارهٔ نسخه تأیید نشد. فایل دانلودشده اجرا نشد.");}
        catch(UnauthorizedAccessException){Program.Show("اجازهٔ جایگزینی فایل در این پوشه وجود ندارد. از پوشهٔ برنامه‌های حساب کاربری خودت استفاده کن.");}
        catch(Exception){Program.Show("به‌روزرسانی کامل نشد. نسخهٔ فعال را بررسی کن و دوباره امتحان کن.");}
        finally{
            if(!finished&&!IsDisposed){
                if(installing){UpdateKeys();installing=false;busy=false;}
                updating=false;update.Text=UpdateLabel;update.Enabled=true;
            }
        }
    }
    void Tip(string text){icon.ShowBalloonTip(3000,"KeyFlip",text,ToolTipIcon.Info);}
    async void WriteDraft(bool capture){
        if(busy||installing)return;
        busy=true;
        try{
            SmartDraft d=null;
            if(capture){
                try{d=await SmartDraft.Capture(win.Handle,new Target(),true);}
                catch(Exception){/* Switch to manual entry without touching the target. */}
            }
            using(var editor=new Composer(d,capture))await editor.Run();
        }catch(Exception){Tip("پنجرهٔ نگارش باز نشد.");}
        finally{busy=false;}
    }
    async void OnHotkey(){
        if(win.Trigger==HotWindow.Writer){WriteDraft(true);return;}
        if(busy||installing)return;
        busy=true;
        try{
            var t=new Target();
            string msg=await ActionEngine.Run(win.Handle,t,true,win.Trigger);
            if(msg!=null)Tip(msg);
        }catch(InvalidOperationException ex){Tip(ex.Message);}
        catch(Exception){Tip("تبدیل در این کادر انجام نشد.");}
        finally{busy=false;}
    }
    protected override void Dispose(bool disposing){
        IsDisposed=true;
        if(disposing){retry.Dispose();icon.Visible=false;icon.Dispose();win.Dispose();menu.Dispose();if(art!=null)art.Dispose();}
        base.Dispose(disposing);
    }
}
}
