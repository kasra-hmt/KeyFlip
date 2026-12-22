using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Automation.Text;

namespace KeyFlip {
internal sealed class SmartDraft {
    internal const string Changed="متن یا کادر نوشتن از زمان بررسی تغییر کرده است. دوباره میان‌بر را بزن.";
    internal string Source;
    internal bool Whole;
    Target target;IntPtr window;Selection initial;
    string full;int a,b,rawStart,rawEnd;bool rich;
    // Rich Edit uses one native character position for CRLF; string offsets stay UTF-16.
    static int[] Offsets(string text,bool rich){
        var p=new int[text.Length+1];int pos=0;
        for(int i=0;i<text.Length;i++){p[i]=pos;if(!(rich&&text[i]=='\r'&&i+1<text.Length&&text[i+1]=='\n'))pos++;}
        p[text.Length]=pos;return p;
    }
    static int Raw(int[] map,int pos){
        int i=Array.BinarySearch(map,pos);if(i<0)throw new InvalidOperationException(Changed);
        while(i>0&&map[i-1]==pos)i--;return i;
    }
    static async Task<T> ReadUI<T>(Func<T> f){
        var job=Task.Run(f);if(await Task.WhenAny(job,Task.Delay(3000))!=job)throw new InvalidOperationException("کادر نوشتن پاسخ نداد.");
        return await job;
    }
    static async Task Ready(Target t){
        for(int i=0;i<60&&Win.Modifiers();i++)await Task.Delay(25);
        if(!t.Same()||Win.Modifiers())throw new InvalidOperationException(Changed);
    }
    static string Canon(string s){return s==null?null:s.Replace("\r\n","\n").Replace('\r','\n');}
    internal static async Task<SmartDraft> Capture(IntPtr w,Target t,bool writing=false){
        if(writing)for(int i=0;i<60&&Win.GetAsyncKeyState(HotWindow.Writer)<0;i++)await Task.Delay(25);
        if(!t.Same()||t.IsShell())throw new InvalidOperationException("نشانگر را در کادر نوشتن بگذار.");
        await Ready(t);var d=new SmartDraft{target=t,window=w};
        if(t.Native){
            if(!Win.Range(t.Field,out d.a,out d.b))throw new InvalidOperationException(Changed);
            d.full=Win.ReadEdit(t.Field);d.Whole=d.a==d.b;d.rich=Win.Rich(t.Field);
            int[] map=Offsets(d.full,d.rich);d.rawStart=d.Whole?0:Raw(map,d.a);d.rawEnd=d.Whole?d.full.Length:Raw(map,d.b);
            d.Source=d.full.Substring(d.rawStart,d.rawEnd-d.rawStart);
        }else{
            var s=await ReadUI((Func<Selection>)Selection.Inspect);d.initial=s;
            if(writing&&(!s.EditableFocus||s.Range==null))throw new InvalidOperationException(Changed);
            if(s.Stop!=null)throw new InvalidOperationException(s.Stop);
            if(!t.Same()||s.Element==null||!s.EditableFocus&&(s.BrowserProvider||t.Chromium()||!s.CanAutoLine||s.Collapsed||s.Range==null))throw new InvalidOperationException("فقط متن داخل کادر نوشتن قابل بررسی است.");
            using(var port=new WindowsChat(w,t,s)){
                string text=await port.ReadExact();
                if(text==null)throw new InvalidOperationException("خواندن پیش‌نویس ممکن نشد. از پنجرهٔ آزمایش کنار ساعت استفاده کن.");
                if(text.Length==0){
                    if(!s.EditableFocus||s.Range!=null&&!s.Collapsed)throw new InvalidOperationException(Changed);
                    d.Whole=true;
                    if(!port.HasClipboard()&&s.PatternIsEditor&&s.Collapsed){
                        d.Source=await ReadUI(()=>s.Pattern.DocumentRange.GetText(300001));
                    }else{
                        await port.Key(ChatKey.All);
                        Exception err=null;try{d.Source=await port.ReadExact();}catch(Exception ex){err=ex;}
                        await d.Collapse(port);if(err!=null)throw err;
                    }
                }else{d.Whole=false;d.Source=text;}
            }
        }
        if(d.Source==null||!t.Same())throw new InvalidOperationException(Changed);
        if(writing&&d.Source.Length>Writing.Limit)throw new InvalidOperationException(Changed);
        if(d.Source.Length>300000)throw new InvalidOperationException("این متن بزرگ است. بخشی از آن را انتخاب کن و دوباره میان‌بر را بزن.");
        if(d.Source.IndexOf('\uFFFC')>=0&&!t.Native)throw new InvalidOperationException("انتخاب شامل یک شیء یا پیوست است. فقط بخش متنی را انتخاب کن.");
        return d;
    }
    async Task Collapse(WindowsChat port){
        if(!target.Same()||!await ReadUI(initial.FocusStillHere))return;
        if(initial.Range!=null&&initial.Collapsed){
            try{
                await Task.Run(()=>{if(target.Same()&&initial.FocusStillHere())initial.Range.Select();});
                var now=await ReadUI((Func<Selection>)Selection.Inspect);
                if(initial.SameElement(now)&&now.Collapsed)return;
            }catch(Exception){}
        }
        // Never leave an automatic Select All active after cancel or a failed paste.
        if(target.Same()&&await ReadUI(initial.FocusStillHere))await port.Move(true,false,1);
    }
    internal async Task<bool> ReturnToEditor(){
        if(!target.Same())Win.SetForegroundWindow(target.Window);
        for(int i=0;i<30&&!target.Same();i++)await Task.Delay(20);
        return target.Same();
    }
    internal async Task<string> Write(string value){
        if(string.IsNullOrWhiteSpace(value)||value.Length>Writing.Limit*2||value.IndexOf('\0')>=0)return Changed;
        if(target.Native&&(Win.GetWindowLongW(target.Field,-16)&4)==0&&value.IndexOfAny(Selection.Breaks)>=0)
            return "کادر تک‌خطی است. متن را کپی کن.";
        if(target.Native)value=Canon(value).Replace("\n","\r\n");
        if(Canon(value)==Canon(Source))return null;
        var report=new WordReport(Source);
        report.Changes.Add(new Finding{Start=0,Original=Source,Replacement=value,Use=true});
        return await Commit(report,true);
    }
    internal async Task<string> Commit(WordReport report,bool writing=false){
        if(report.Source!=Source)return Changed;
        string output=report.Apply();if(output==Source)return null;
        if(!await ReturnToEditor())return Changed;
        await Ready(target);
        if(target.Native){
            if(Win.ReadEdit(target.Field)!=full||(writing||!Whole)&&!Win.At(target.Field,a,b))return Changed;
            var map=Offsets(full,rich);
            if(!Win.FitsReplacement(target.Field,map[rawStart],map[rawEnd],output))return Win.TooLong;
            if(!rich){
                if(!target.Same()||!Win.SetRange(target.Field,map[rawStart],map[rawEnd])||!Win.Replace(target.Field,output))return Changed;
                string expected=full.Substring(0,rawStart)+output+full.Substring(rawEnd);
                return Win.ReadEdit(target.Field)==expected?null:"ویرایشگر نتیجه را به شکل مورد انتظار ثبت نکرد. متن را بررسی کن.";
            }
            // Only replace the approved word spans to preserve other rich-text runs.
            int done=0;string state=full;
            for(int i=report.Changes.Count-1;i>=0;i--){
                var f=report.Changes[i];if(!f.Use)continue;
                int start=rawStart+f.Start,end=start+f.Original.Length;
                if(!target.Same()||Win.ReadEdit(target.Field)!=state||!Win.SetRange(target.Field,map[start],map[end])||!Win.Replace(target.Field,f.Replacement))
                    return done==0?Changed:"ویرایش متوقف شد. تعداد تغییرهای اعمال‌شده "+done+" است؛ متن را بررسی کن.";
                done++;state=state.Remove(start,f.Original.Length).Insert(start,f.Replacement);
            }
            return Win.ReadEdit(target.Field)==state?null:"ویرایشگر نتیجه را به شکل مورد انتظار ثبت نکرد. متن را بررسی کن.";
        }
        if(!await ReadUI(initial.FocusStillHere))return Changed;
        if(writing&&!await ReadUI(()=>{
            var now=Selection.Inspect();
            return now.EditableFocus&&now.Collapsed==Whole&&initial.Same(now);
        }))return Changed;
        using(var port=new WindowsChat(window,target,initial)){
            bool selectedAll=false,applied=false;Exception err=null;
            try{
                if(!port.HasClipboard()&&initial.PatternIsEditor){
                    if(writing&&output.IndexOfAny(Selection.Breaks)>=0)return Changed;
                    WordReport plan=report;
                    if(!Whole){
                        plan=await ReadUI(()=>{
                            var current=Selection.Inspect();
                            if(!initial.Same(current)||current.Collapsed||!current.PatternIsEditor)return null;
                            return SmartRanges.Expand(report,current.Pattern.DocumentRange,current.Range);
                        });
                        if(plan==null)return Changed;
                    }
                    return await SmartRanges.Apply(plan,async ()=>{
                        if(!target.Same()||!await ReadUI(initial.FocusStillHere))return null;
                        return await ReadUI(()=>initial.Pattern.DocumentRange);
                    },async (hit,f)=>{
                        if(!target.Same()||Win.Modifiers()||!await ReadUI(initial.FocusStillHere))return false;
                        await Task.Run(()=>{if(target.Same()&&initial.FocusStillHere())hit.Select();});await Task.Delay(35);
                        var now=await ReadUI((Func<Selection>)Selection.Inspect);
                        if(!initial.SameElement(now)||now.Range==null||now.Collapsed||now.Text!=f.Original||
                            !await ReadUI(()=>now.Range.Compare(hit))||!target.Same()||!Win.TypePlain(f.Replacement))return false;
                        await Task.Delay(65);return true;
                    });
                }
                if(Whole){await port.Key(ChatKey.All);selectedAll=true;}
                else{
                    var now=await ReadUI((Func<Selection>)Selection.Inspect);
                    if(!initial.SameElement(now))return Changed;
                    if(initial.Range!=null&&!initial.Collapsed&&!await ReadUI(()=>initial.Same(now)))return Changed;
                }
                if(Canon(await port.ReadExact())==Canon(Source))applied=await port.Replace(Source,output);
            }catch(Exception ex){err=ex;}
            if(selectedAll&&!applied)await Collapse(port);
            if(err!=null)throw err;
            return applied?null:Changed;
        }
    }
}
}
