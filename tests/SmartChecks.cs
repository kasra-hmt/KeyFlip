using System;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Forms;
namespace KeyFlip {
internal static class SmartChecks {
    static int checks,errors;
    static void Check(bool ok,string name){checks++;if(!ok){errors++;Console.WriteLine("FAIL "+name);}}
    static T Get<T>(Control root) where T:Control{foreach(Control c in root.Controls){var hit=c as T??Get<T>(c);if(hit!=null)return hit;}return null;}
    internal static int Native(){
        foreach(bool rich in new[]{false,true})using(var form=new Form())using(var edit=rich?(TextBoxBase)new RichTextBox():new TextBox()){
            form.Controls.Add(edit);edit.Multiline=true;IntPtr host=form.Handle,handle=edit.Handle;
            string nl=rich?"\n":"\r\n";string a="خط درست است."+nl,b="Please type sghl here.",c=nl+"این اثممخ و Windows را نگه دار.";
            edit.Text=a+b+c;edit.Select(a.Length+3,0);
            var target=new Target(edit);var d=SmartDraft.Capture(IntPtr.Zero,target).GetAwaiter().GetResult();
            Check(d.Whole,"whole draft");var r=SmartWords.Scan(d.Source,new Layout(false));
            Check(r.Changes.Count==2,"two suggestions in real editor");
            string msg=d.Commit(r).GetAwaiter().GetResult();
            Check(msg==null&&edit.Text==a+b.Replace("sghl","سلام")+c.Replace("اثممخ","hello"),"whole commit "+rich+" "+msg);
            edit.Text=a+b+c;edit.Select(a.Length,b.Length);
            d=SmartDraft.Capture(IntPtr.Zero,target).GetAwaiter().GetResult();Check(!d.Whole&&d.Source==b,"only explicit selection "+rich);
            r=SmartWords.Scan(d.Source,new Layout(false));msg=d.Commit(r).GetAwaiter().GetResult();
            Check(msg==null&&edit.Text==a+b.Replace("sghl","سلام")+c,"do not edit outside selection "+rich+" "+msg);
            edit.Text="sghl";edit.Select(2,0);d=SmartDraft.Capture(IntPtr.Zero,target).GetAwaiter().GetResult();
            r=SmartWords.Scan(d.Source,new Layout(false));edit.Text="user typed more";msg=d.Commit(r).GetAwaiter().GetResult();
            Check(msg!=null&&edit.Text=="user typed more","refuse stale draft "+rich);
        }
        var rr=SmartWords.Scan("sghl\r\nاثممخ\r\nsghl",new Layout(false));
        using(var view=new SmartReview(rr,"fixture",false)){
            var g=Get<DataGridView>(view);var output=Get<TextBox>(view);IntPtr gridHandle=g.Handle;
            Check(g.RowCount==3&&output.Text=="سلام\r\nhello\r\nسلام","real review preview");
            g[0,0].Value=false;
            Check(!rr.Changes[0].Use&&rr.Changes[2].Use&&output.Text=="sghl\r\nhello\r\nسلام","one unchecked occurrence updates real preview");
        }
        Console.WriteLine(checks+" native smart capture/commit/preview checks, "+errors+" failures.");return errors==0?0:1;
    }
    internal static int Run(){
        var sw=Stopwatch.StartNew();
        foreach(bool std in new[]{false,true}){
            var m=new Layout(std);Func<string,WordReport> scan=s=>SmartWords.Scan(s,m);
            Action<string,string,string> fix=(s,w,n)=>{var r=scan(s);Check(r.Apply()==w,n+" | "+r.Apply());};
            fix("سلام، لطفاً اثممخ را بنویس.","سلام، لطفاً hello را بنویس.","isolated English word");
            fix("Please type sghl here.","Please type سلام here.","isolated Persian word");
            fix("این جمله درست است. Python و Windows هم درست هستند.","این جمله درست است. Python و Windows هم درست هستند.","correct mixed text");
            fix("این hello و test و API درست است.","این hello و test و API درست است.","correct English embedded in Persian");
            fix("sghl nkdh!","سلام دنیا!","wrong block");
            fix((std?"ms":@"\s")+" ]vh lk systemctl status ldckl kldhvi ][,vd ]; ;kl",
                         "پس چرا من systemctl status میزنم نمیاره چجوری چک کنم","mixed technical question");
            fix("sudo systemctl status nginx.service --no-pager","sudo systemctl status nginx.service --no-pager","command unchanged");
            fix("lk ];","lk ];","ambiguous keys need context");
            fix("اثممخ صخقمی","hello world","other direction");
            fix("باید "+m.Convert("keyboard",false)+" را بزنم.","باید keyboard را بزنم.","tech word");
            foreach(var name in new[]{"Python","ChatGPT","JavaScript","PowerPoint","Windows","GitHub"})
                fix("من "+m.Convert(name,false)+" را نوشتم.","من "+name+" را نوشتم.","mixed case "+name);
            fix("متن ;ghs و o,f","متن کلاس و خوب","punctuation as keyboard keys");
            fix("سلام 🙂 sghl,","سلام 🙂 سلام,","emoji and punctuation");
            string protectedText="https://example.com/sghl?x=اثممخ  user+sghl@example.org C:\\sghl\\اثممخ.txt `sghl` @sghl #اثممخ id_sghl42\r\n```txt\r\nsghl اثممخ\r\n```";
            fix(protectedText,protectedText,"structured text");
            string clean="برنامه‌های من در GitHub هستند. سلام به دوستان، خوبید؟   ۱۲۳۴۵";
            fix(clean,clean,"Persian inflections");
            var longText=new StringBuilder();var expect=new StringBuilder();
            for(int i=1;i<=60;i++){
                string source=(i%3==0?"این اثممخ باید انگلیسی باشد.":i%3==1?"خط درست است.":"Type sghl here. ");longText.Append(source+"\r\n");
                expect.Append(source.Replace("اثممخ","hello").Replace("sghl","سلام")+"\r\n");
            }
            var rr=scan(longText.ToString());
            Check(rr.Changes.Count==40&&rr.Apply()==expect.ToString(),"60-line mixed draft");
            Check(rr.Changes[0].Line==2&&rr.Changes[1].Line==3,"line numbers");
            rr.Changes[0].Use=false;Check(rr.Apply().StartsWith("خط درست است.\r\nType sghl here."),"per occurrence deselect");
            var ambiguous=scan("اث");Check(ambiguous.Apply()=="اث","short token not forced");
            var neither=scan("qzxvqzxv");Check(neither.Changes.Count==0,"neither form is known");
            string sample=System.IO.File.ReadAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"..\KeyFlip-Sample.txt"));
            Check(scan(sample).Apply()==sample.Replace("sghl","سلام").Replace("nkdh","دنیا").Replace("اثممخ","hello"),"shipped sample");
            var unchanged=scan("");Check(unchanged.Changes.Count==0&&unchanged.Apply()=="","empty draft");
            foreach(var c in rr.Changes)Check(rr.Source.Substring(c.Start,c.Original.Length)==c.Original,"stable offset");
        }
        Console.WriteLine(checks+" smart checks, "+errors+" failures, "+sw.ElapsedMilliseconds+" ms");return errors==0?0:1;
    }
}
}
