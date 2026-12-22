using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;

namespace KeyFlip {
internal static class WritingChecks {
    static int total,fail;
    static void Check(bool ok,string label){
        total++;if(!ok){Console.WriteLine("FAIL "+label);fail++;}
    }
    static SmartDraft Capture(TextBoxBase box){return SmartDraft.Capture(IntPtr.Zero,new Target(box),true).GetAwaiter().GetResult();}
    static void Refuse(TextBoxBase box,string name){
        try{Capture(box);Check(false,name);}catch(InvalidOperationException){Check(true,name);}
    }
    internal static int Run(){
        Application.EnableVisualStyles();
        foreach(var line in File.ReadAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"writing.tsv"))){
            var f=line.Split('\t');Check(Writing.Rewrite(f[1],f[0],false)==f[2],line);
        }
        foreach(string style in Writing.Styles){
            string literal="https://example.org/teh pls@teh.net " + (char)96 + "pls teh"+ (char)96+" ABC-TEH-23 txn=pls 1.2.3\n> pls teh";
            Check(Writing.Rewrite(literal,style,false).Contains(literal),"protected "+style);
            Check(Writing.Rewrite("  لطفاً فایل را ارسال کنید. \n",style,false).EndsWith(" \n"),"suffix "+style);
            Check(!Writing.Rewrite("لطفاً",style,false).Contains("اًً"),"diacritics "+style);
            var body=Writing.Rewrite("لطفا گزارش رو بفرست.",style,true);
            Check(body==Writing.Rewrite(body,style,true),"idempotent "+style);
        }
        Check(Writing.Subject("Dear Mina,\nPlease check the file.\nBest regards,")=="Please check the file","recipient");
        Check(Writing.Rewrite("Hi Ali, can you help?","followup",false).StartsWith("Hi Ali,\n\nFollowing"),"inline greeting");
        Check(Writing.Rewrite("Dear Mina,\r\n\r\nCan you help?\r\n\r\nBest regards,\r\nBob","formal",true)
            =="Dear Mina,\r\n\r\nCould you please help?\r\n\r\nBest regards,\r\nBob","greeting and sign-off");
        Check(Writing.Rewrite("  ","formal",true)=="","empty input");
        foreach(bool rich in new[]{false,true})using(var host=new Form())using(var edit=rich?(TextBoxBase)new RichTextBox():new TextBox()){
            host.Controls.Add(edit);edit.Multiline=true;IntPtr handle=host.Handle,box=edit.Handle;
            const string part="لطفا گزارش رو بفرست.";
            string text="🌱 "+part+" 🌾";edit.Text=text;edit.Select(3,part.Length);
            var d=Capture(edit);
            Check(d.Source==part&&!d.Whole,"only selection");
            using(var editor=new Composer(d,true)){
                editor.Show();Application.DoEvents();
                var tabs=editor.Controls.OfType<TableLayoutPanel>().Single().Controls.OfType<RadioButton>().ToArray();
                tabs[1].Checked=true;Application.DoEvents();
                var preview=editor.Controls.OfType<TextBox>().ElementAt(1);
                Check(preview.Text=="لطفاً گزارش را ارسال کنید.","formal preview");
                if(!rich)using(var img=new Bitmap(editor.Width,editor.Height)){
                    editor.DrawToBitmap(img,new Rectangle(0,0,img.Width,img.Height));
                    img.Save(Path.Combine(Path.GetTempPath(),"KeyFlip-writing-preview.png"));
                }
                preview.Text="edited";tabs[2].Checked=true;tabs[1].Checked=true;
                Check(preview.Text=="edited","retain edit across tones");editor.Close();
            }
            Check(edit.Text==text,"cancel");
            Check(d.Write("OK").Result==null&&edit.Text=="🌱 OK 🌾","replace only selection "+rich);
            edit.Text=text;edit.Select(3,0);d=Capture(edit);edit.Select(4,0);
            Check(d.Write("NO").Result!=null&&edit.Text==text,"moved caret");
            edit.Select(3,0);d=Capture(edit);edit.Text="changed";
            Check(d.Write("NO").Result!=null&&edit.Text=="changed","stale text");
            edit.Select(0,0);d=Capture(edit);
            Check(d.Write("New\r\nText").Result==null&&edit.Text.Replace("\r","")=="New\nText","whole multiline "+rich);
            edit.Text=text;edit.Select(3,part.Length);var modal=Capture(edit);
            using(var editor=new Composer(modal,true)){
                editor.Shown+=(s,e)=>editor.BeginInvoke((Action)(()=>{
                    editor.Controls.OfType<TextBox>().ElementAt(1).Text="custom";
                    editor.Controls.OfType<Button>().Single(b=>b.Text=="جایگزینی").PerformClick();
                }));
                editor.Run().GetAwaiter().GetResult();
            }
            Check(edit.Text=="🌱 custom 🌾","approved modal custom result");
            edit.ReadOnly=true;Refuse(edit,"read-only");edit.ReadOnly=false;
            edit.Text=new string('x',12001);edit.Select(1,0);Refuse(edit,"size limit");
        }
        using(var host=new Form())using(var edit=new TextBox()){
            host.Controls.Add(edit);
            edit.Text="teh";edit.SelectAll();var d=Capture(edit);
            Check(d.Write("Hi\nThere").Result!=null&&edit.Text=="teh","single-line");
            edit.PasswordChar='*';Refuse(edit,"password");
        }
        Console.WriteLine(total+" writing checks, "+fail+" failures");return fail==0?0:1;
    }
}
}
