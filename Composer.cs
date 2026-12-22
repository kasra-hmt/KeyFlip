using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace KeyFlip {
internal sealed class Composer:Form {
    readonly Color ink=Color.FromArgb(25,44,68), accent=Color.FromArgb(0,107,101);
    readonly TextBox source,preview,subject;
    readonly Label info;
    readonly CheckBox email;
    readonly RadioButton[] modes=new RadioButton[5];
    readonly Button apply;
    readonly Timer debounce=new Timer{Interval=280};
    SmartDraft draft;
    int index;
    readonly string[] edits=new string[10];
    int shown=-1;
    internal Composer(SmartDraft d,bool capture){
        draft=d;
        Text="KeyFlip   •   دستیار نگارش";
        StartPosition=FormStartPosition.CenterScreen;
        Font=new Font("Segoe UI",10);ForeColor=ink;BackColor=Color.FromArgb(245,248,251);
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(688,600);MinimumSize=new Size(540,500);
        MaximizeBox=true;ShowIcon=false;
        Caption("دستیار نگارش",346,11,318,32,true);
        var badge=Caption("KeyFlip   /   F11",24,11,200,32,true);
        badge.RightToLeft=RightToLeft.No;badge.ForeColor=accent;badge.Anchor=AnchorStyles.Top|AnchorStyles.Left;
        Caption(d==null?"متن اولیه":d.Whole?"پیش‌نویس کامل":"بخش انتخاب‌شده",24,47,640,26,false);
        source=Box(24,77,640,100,true,"متن اولیه");
        source.MaxLength=0;
        source.Text=d==null?"":Lines(d.Source);
        string[] labels={"ویرایش","رسمی","صمیمی","کوتاه","پیگیری"};
        var strip=new TableLayoutPanel{ColumnCount=5,RowCount=1,Bounds=new Rectangle(20,190,648,46),Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Right};
        Controls.Add(strip);
        for(int i=0;i<5;i++){
            int n=i;
            var tab=modes[i]=new RadioButton{Text=labels[i],Appearance=Appearance.Button,TextAlign=ContentAlignment.MiddleCenter,
                Dock=DockStyle.Fill,Margin=new Padding(4),FlatStyle=FlatStyle.Flat,BackColor=Color.White};
            tab.FlatAppearance.BorderColor=Color.FromArgb(201,214,223);
            tab.FlatAppearance.CheckedBackColor=accent;
            tab.CheckedChanged+=(s,e)=>{
                tab.ForeColor=tab.Checked?Color.White:ink;
                if(tab.Checked){index=n;RefreshDraft();}
            };
            strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,20));strip.Controls.Add(tab,4-i,0);
        }
        email=new CheckBox{Text="قالب ایمیل",RightToLeft=RightToLeft.Yes,Bounds=new Rectangle(24,243,130,29)};
        Controls.Add(email);
        Caption("پیشنهاد قابل ویرایش",180,243,484,27,false);
        preview=Box(24,277,640,152,true,"پیشنهاد قابل ویرایش");preview.Anchor|=AnchorStyles.Bottom;
        var title=Caption("موضوع",574,443,90,30,false);title.Anchor=AnchorStyles.Right|AnchorStyles.Bottom;
        subject=Box(127,443,445,30,false,"موضوع پیشنهادی");
        subject.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom;
        var copySubject=Action("کپی موضوع",24,441,96,false);copySubject.Anchor=AnchorStyles.Bottom|AnchorStyles.Left;
        copySubject.Click+=(s,e)=>Copy(subject.Text);
        info=Caption("",24,483,640,47,false);info.Anchor=subject.Anchor;info.ForeColor=accent;
        apply=Action("جایگزینی",524,539,140,true);
        apply.Click+=(s,e)=>{if(!debounce.Enabled)DialogResult=DialogResult.OK;};
        var copy=Action("کپی متن",383,539,130,false);copy.Click+=(s,e)=>Copy(preview.Text);
        var close=Action("انصراف",24,539,100,false);close.Anchor=AnchorStyles.Bottom|AnchorStyles.Left;
        close.DialogResult=DialogResult.Cancel;CancelButton=close;
        debounce.Tick+=(s,e)=>RefreshDraft();
        source.TextChanged+=(s,e)=>{debounce.Stop();debounce.Start();apply.Enabled=preview.Enabled=copy.Enabled=copySubject.Enabled=false;
            shown=-1;Array.Clear(edits,0,edits.Length);};
        preview.EnabledChanged+=(s,e)=>copy.Enabled=copySubject.Enabled=preview.Enabled;
        preview.TextChanged+=(s,e)=>{EnableApply();};
        email.CheckedChanged+=(s,e)=>RefreshDraft();
        modes[0].Checked=true;
        if(capture&&d==null)info.Text="کادر قابل ویرایش تشخیص داده نشد یا متن طولانی بود. متن را اینجا وارد کن.";
        Shown+=(s,e)=>{Activate();source.Select(0,0);source.Focus();};
    }
    static string Lines(string v){return v.Replace("\r\n","\n").Replace('\r','\n').Replace("\n","\r\n");}
    Label Caption(string label,int x,int y,int w,int h,bool bold){
        var c=new Label{Bounds=new Rectangle(x,y,w,h),Text=label,RightToLeft=RightToLeft.Yes,TextAlign=ContentAlignment.MiddleLeft,
            Anchor=bold?AnchorStyles.Top|AnchorStyles.Right:AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Right};
        if(bold)c.Font=new Font(Font.FontFamily,13,FontStyle.Bold);
        Controls.Add(c);return c;
    }
    TextBox Box(int x,int y,int w,int h,bool multi,string name){
        var c=new TextBox{Bounds=new Rectangle(x,y,w,h),Multiline=multi,ScrollBars=multi?ScrollBars.Vertical:ScrollBars.None,
            AcceptsReturn=multi,AccessibleName=name,Font=new Font(Font.FontFamily,11),BorderStyle=BorderStyle.FixedSingle,
            Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Right,ForeColor=ink};
        c.SetBounds(x,y,w,h);Controls.Add(c);return c;
    }
    Button Action(string label,int x,int y,int w,bool main){
        var c=new Button{Bounds=new Rectangle(x,y,w,38),Text=label,FlatStyle=FlatStyle.Flat,
            BackColor=main?accent:Color.White,ForeColor=main?Color.White:ink,Anchor=AnchorStyles.Bottom|AnchorStyles.Right};
        c.FlatAppearance.BorderColor=main?accent:Color.FromArgb(201,214,223);Controls.Add(c);return c;
    }
    void Copy(string text){
        if(string.IsNullOrWhiteSpace(text))return;
        try{Clipboard.SetText(text);info.Text="کپی شد.";}catch{info.Text="کپی انجام نشد. دوباره تلاش کن.";}
    }
    void EnableApply(){apply.Enabled=draft!=null&&!string.IsNullOrWhiteSpace(preview.Text)&&preview.Text!=Lines(draft.Source);}
    void RefreshDraft(){
        debounce.Stop();
        if(shown>=0)edits[shown]=preview.Text;
        shown=index+(email.Checked?5:0);
        try{
            string text=source.Text;
            if(text.Length>Writing.Limit){
                preview.Clear();subject.Clear();apply.Enabled=false;
                info.Text="حداکثر ۱۲٬۰۰۰ نویسه را انتخاب کن.";return;
            }
            var dir=Writing.Persian(text)||text.Length==0?RightToLeft.Yes:RightToLeft.No;
            if(source.RightToLeft!=dir){
                int a=source.SelectionStart,b=source.SelectionLength;
                source.RightToLeft=dir;source.Select(a,b);
            }
            preview.RightToLeft=subject.RightToLeft=dir;
            var proposal=Writing.Rewrite(text,Writing.Styles[index],email.Checked);
            preview.Text=edits[shown]??proposal;
            subject.Text=Writing.Subject(proposal);
            info.Text=text.Length>0&&text==proposal?"تغییری پیشنهاد نشد. لحن دیگری را امتحان کن یا پیشنهاد را ویرایش کن.":"پردازش آفلاین است. متن را پیش از استفاده بررسی کن.";
            EnableApply();
        }catch(Exception){preview.Clear();subject.Clear();apply.Enabled=false;info.Text="بخش کوتاه‌تری از متن را وارد کن.";}
        finally{preview.Enabled=true;}
    }
    internal async Task Run(){
        while(ShowDialog()==DialogResult.OK&&draft!=null){
            string error;
            try{error=await draft.Write(preview.Text);}catch(Exception){error=SmartDraft.Changed;}
            if(error==null)return;
            draft=null;apply.Enabled=false;
            info.Text="جایگزینی تأیید نشد. کادر اصلی را بررسی کن. پیشنهاد را می‌توانی کپی کنی.";
        }
    }
    protected override void Dispose(bool disposing){if(disposing)debounce.Dispose();base.Dispose(disposing);}
}
}
