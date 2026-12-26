using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace KeyFlip {
internal sealed class Selection {
    internal string Text,Stop;
    internal bool Collapsed, CanAutoLine, EditableFocus, BrowserProvider,PatternIsEditor;
    internal TextPattern Pattern;
    internal AutomationElement Element;
    internal TextPatternRange Range;
    const int Limit=2000000;
    internal static readonly char[] Breaks={'\r','\n','\v','\u0085','\u2028','\u2029'};
    internal const string NeedSelection="این برنامه محدودهٔ خط را مشخص نکرد. بخش اشتباه را انتخاب کن و میان‌بر را بزن.";
    internal static Selection Inspect() {return Inspect(IntPtr.Zero);}
    internal static Selection Inspect(IntPtr nativeField) {
        try{return InspectElement(nativeField==IntPtr.Zero?AutomationElement.FocusedElement:AutomationElement.FromHandle(nativeField));}
        catch(System.Runtime.InteropServices.COMException){return new Selection();}
        catch(ElementNotAvailableException){return new Selection();}
    }
    internal static Selection InspectElement(AutomationElement focused) {
        var s=new Selection();
        try {
            var e=focused;
            s.Element=e;
            for(int i=0;i<5 && e!=null;i++,e=TreeWalker.ControlViewWalker.GetParent(e)) {
                if(e.Current.IsPassword){s.Stop="این کادر برای رمز عبور است.";return s;}
                if(e.Current.ControlType==ControlType.Window||e==AutomationElement.RootElement)break;
                object obj;
                bool edit=e.Current.ControlType==ControlType.Edit;
                if(i==0)s.BrowserProvider=string.Equals(e.Current.FrameworkId,"Chrome",StringComparison.OrdinalIgnoreCase);
                if(s.BrowserProvider||i==0){
                    var role=AutomationProperty.LookupById(30101);
                    string aria=role==null?null:e.GetCurrentPropertyValue(role,true) as string;
                    string cls=" "+(e.Current.ClassName??"")+" ";
                    edit=edit||aria=="textbox"||aria=="searchbox"||cls.Contains(" ProseMirror ")||cls.Contains(" ql-editor ");
                    bool textInput=e.Current.ControlType==ControlType.ComboBox||aria=="combobox"||
                        (i==0&&s.BrowserProvider&&e.Current.ControlType==ControlType.Group&&e.TryGetCurrentPattern(TextPattern.Pattern,out obj));
                    if(!edit&&(textInput||!s.BrowserProvider&&e.Current.ControlType==ControlType.Document)&&
                            e.TryGetCurrentPattern(ValuePattern.Pattern,out obj)&&!((ValuePattern)obj).Current.IsReadOnly)edit=true;
                }
                if(edit){
                    if(e.TryGetCurrentPattern(ValuePattern.Pattern,out obj)&&((ValuePattern)obj).Current.IsReadOnly){s.Stop="این کادر فقط خواندنی است.";return s;}
                    s.EditableFocus=true;
                }
                if(!e.TryGetCurrentPattern(TextPattern.Pattern,out obj))continue;
                var p=(TextPattern)obj;
                if(p.SupportedTextSelection==SupportedTextSelection.None)continue;
                var ranges=p.GetSelection();
                if(ranges.Length==0&&s.EditableFocus)return s;
                if(ranges.Length!=1){s.Stop="یک بخش پیوسته از متن را انتخاب کن.";return s;}
                var r=ranges[0];
                var readOnly=r.GetAttributeValue(TextPattern.IsReadOnlyAttribute);
                if(object.Equals(readOnly,true)){
                    s.Stop="این متن فقط خواندنی است.";return s;
                }
                s.Range=r;
                s.Pattern=p;
                s.PatternIsEditor=edit;
                s.Collapsed=r.CompareEndpoints(TextPatternRangeEndpoint.Start,r,TextPatternRangeEndpoint.End)==0;
                s.CanAutoLine=object.Equals(readOnly,false)||e.Current.ControlType==ControlType.Edit;
                s.Text=r.GetText(Limit+1);
                if(s.Text!=null && s.Text.Length>Limit)s.Stop="انتخاب خیلی بزرگ است. آن را در چند بخش تبدیل کن.";
                return s;
            }
        }catch(System.Runtime.InteropServices.COMException){}catch(ElementNotAvailableException){}catch(InvalidOperationException){}catch(UnauthorizedAccessException){}
        return s;
    }
    internal bool SameElement(Selection b){try{return b!=null&&b.Stop==null&&Element!=null&&b.Element!=null&&Automation.Compare(Element,b.Element);}catch(Exception){return false;}}
    internal bool FocusStillHere(){
        try{var e=AutomationElement.FocusedElement;return Element!=null&&e!=null&&!e.Current.IsPassword&&Automation.Compare(Element,e);}
        catch(Exception){return false;}
    }
    internal ChatHint GetChatHint(){
        var hint=new ChatHint();
        if(!Collapsed||Range==null)return hint;
        try {
            object v;
            // Only inspect the value of the focused edit, never the outer browser document.
            if((Element.Current.ControlType==ControlType.Edit||Element.Current.ControlType==ControlType.ComboBox)&&
                Element.TryGetCurrentPattern(ValuePattern.Pattern,out v)){
                string text=((ValuePattern)v).Current.Value;
                // Chromium can expose part of the accessible label as a paragraph in an empty input.
                if(text==""){hint.Whole=hint.Left=hint.Right="";return hint;}
                if(text!=null&&text.Length<=Limit&&text.IndexOfAny(Breaks)<0)hint.Whole=text;
            }
        }catch(Exception){}
        try{
            var start=TextPatternRangeEndpoint.Start;var end=TextPatternRangeEndpoint.End;
            var block=Range.Clone();block.ExpandToEnclosingUnit(TextUnit.Paragraph);
            if(PatternIsEditor&&(block.CompareEndpoints(start,Range,start)>0||block.CompareEndpoints(end,Range,end)<0))
                block=Pattern.DocumentRange;
            if(block.CompareEndpoints(start,Range,start)>0||block.CompareEndpoints(end,Range,end)<0)return hint;
            var l=block.Clone();l.MoveEndpointByRange(end,Range,start);
            var r=block.Clone();r.MoveEndpointByRange(start,Range,end);
            string left=l.GetText(Limit+1),right=r.GetText(Limit+1);
            if(left==null||right==null||left.Length+right.Length>Limit)return hint;
            int j=right.IndexOfAny(Breaks);hint.Left=left.Substring(left.LastIndexOfAny(Breaks)+1);hint.Right=j<0?right:right.Substring(0,j);
        }catch(Exception){}
        return hint;
    }
    internal bool Same(Selection other) {
        try{
            if(Element!=null && (other.Element==null||!Automation.Compare(Element,other.Element)))return false;
            return other.Stop==null && (Range==null || other.Range!=null && Range.Compare(other.Range) && Text==other.Text);
        }catch(Exception){return false;}
    }
    // Work on cloned ranges until the user's current caret is checked again.
    // Providers can promote Paragraph to Document. Clip both sides at real separators.
    internal Selection CurrentLine(){
        var result=new Selection{Element=Element,Stop=NeedSelection};
        if(!Collapsed||!CanAutoLine||Range==null)return result;
        var start=TextPatternRangeEndpoint.Start;var end=TextPatternRangeEndpoint.End;
        var block=Range.Clone();block.ExpandToEnclosingUnit(TextUnit.Paragraph);
        if(block.CompareEndpoints(start,Range,start)>0||block.CompareEndpoints(end,Range,end)<0)return result;
        var left=block.Clone();left.MoveEndpointByRange(end,Range,start);
        var right=block.Clone();right.MoveEndpointByRange(start,Range,end);
        string l=left.GetText(Limit+1),r=right.GetText(Limit+1);
        if(l==null||r==null||l.Length>Limit||r.Length>Limit)return result;
        int li=l.LastIndexOfAny(Breaks),ri=r.IndexOfAny(Breaks);
        string prefix=l.Substring(li+1),suffix=ri<0?r:r.Substring(0,ri);
        if(prefix.Length+suffix.Length>Limit)return result;
        var line=Range.Clone();
        if(prefix.Length!=0){
            var p=li<0?left:left.FindText(prefix,true,false);
            if(p==null||p.CompareEndpoints(end,Range,start)!=0)return result;
            line.MoveEndpointByRange(start,p,start);
        }
        if(suffix.Length!=0){
            var p=ri<0?right:right.FindText(suffix,false,false);
            if(p==null||p.CompareEndpoints(start,Range,end)!=0)return result;
            line.MoveEndpointByRange(end,p,end);
        }
        string text=prefix+suffix;
        if(line.GetText(Limit+1)!=text||object.Equals(line.GetAttributeValue(TextPattern.IsReadOnlyAttribute),true))return result;
        result.Range=line;result.Text=text;result.Stop=null;return result;
    }
}
internal static class ActionEngine {
    internal const string SelectFirst="فقط قسمت اشتباه را انتخاب کن و میان‌بر را بزن.";
    internal const string PasteManually="نتیجه کپی شد. اگر متن عوض نشده، روی همان انتخاب Ctrl+V بزن.";
    internal static async Task<string> SelectionOnly(IntPtr w,Target t,Action<string> save){
        if(!t.Same()||t.IsShell())return SelectFirst;
        int a=0,b=0;
        Selection field=null;
        uint baseline=Clip.GetClipboardSequenceNumber();
        if(t.Native){
            if((Win.GetWindowLongW(t.Field,-16)&(0x20|0x800))!=0)return "این کادر رمز عبور یا فقط خواندنی است.";
            if(!Win.Range(t.Field,out a,out b)||b<=a)return SelectFirst;
        }else{
            field=await Probe((Func<Selection>)Selection.Inspect);
            if(field.Stop!=null)return field.Stop;
            if(field.Element==null||!field.EditableFocus&&!field.CanAutoLine||
                !field.EditableFocus&&(field.BrowserProvider||t.Chromium()))return SelectFirst;
        }
        for(int i=0;Win.Modifiers()||Win.GetAsyncKeyState(74)<0;i++){
            if(i>=100||!t.Same()||Win.GetAsyncKeyState(1)<0||Win.GetAsyncKeyState(2)<0)return ChatLine.Changed;
            await Task.Delay(15);
        }
        if(!t.Same()||baseline!=Clip.GetClipboardSequenceNumber())return ChatLine.Changed;
        var map=new Layout(Options.Standard(t.HKL));
        bool fa=KeyboardLanguage.IsPersian(t.HKL);
        if(!t.Native){
            if(!await Probe(()=>field.Same(Selection.Inspect())))return ChatLine.Changed;
            using(var port=new WindowsChat(w,t,field)){
                return await port.SelectionOnly(map,fa,baseline);
            }
        }
        // Native EDIT exposes exact offsets even when its accessibility provider is unavailable.
        if(!Win.At(t.Field,a,b))return ChatLine.Changed;
        var draft=await SmartDraft.Capture(w,t);
        if(draft.Whole||string.IsNullOrEmpty(draft.Source)||!Win.At(t.Field,a,b))return SelectFirst;
        bool reverse;
        string value=map.ConvertTyped(draft.Source,fa,Win.CapsLock,out reverse);
        if(value==draft.Source)return "متن انتخاب‌شده نیازی به تبدیل نداشت.";
        if(!Win.FitsReplacement(t.Field,a,b,value))return Win.TooLong;
        if(!t.Same()||Win.Modifiers()||!Win.At(t.Field,a,b))return ChatLine.Changed;
        bool copied=true;
        try{if(save!=null)save(value);else Clip.PutResult(w,baseline,value);}
        catch(InvalidOperationException){copied=false;}
        if(!t.Same()||Win.Modifiers()||!Win.At(t.Field,a,b))return ChatLine.Changed;
        if(!Win.Replace(t.Field,value))return copied?PasteManually:ChatLine.Changed;
        int x,y;
        if(!Win.Range(t.Field,out x,out y)||x!=y||x<=a)return copied?PasteManually:ChatLine.Changed;
        string notice=await KeyboardLanguage.AfterEdit(t,reverse,map.Standard);
        return notice??(copied?null:"انتخاب تبدیل شد. کلیپ‌بورد در دسترس نبود.");
    }
    internal static bool CanNavigate(Selection field,bool hasCaret){
        return field!=null&&field.Stop==null&&(field.EditableFocus||!field.BrowserProvider&&(field.CanAutoLine||hasCaret));
    }
    static async Task<string> Compatible(IntPtr w,Target t,Selection field){
        if(!t.Same()||Win.Modifiers()||field.Element==null||!CanNavigate(field,Win.HasCaret(t.Field)))
            return Selection.NeedSelection;
        using(var port=new WindowsChat(w,t,field)){
            var map=new Layout(Options.Standard(t.HKL));
            string current=await port.Initial();
            if(field.Collapsed&&current!="")return ChatLine.Changed;
            return await ChatLine.Compatible(port,current,map,KeyboardLanguage.IsPersian(t.HKL));
        }
    }
    static int probing;
    static async Task<T> Probe<T>(Func<T> query) {
        if(Interlocked.CompareExchange(ref probing,1,0)!=0)throw new InvalidOperationException("کادر نوشتن هنوز پاسخ نداده است. دوباره امتحان کن.");
        var job=Task.Run(()=>{try{return query();}finally{Interlocked.Exchange(ref probing,0);}});
        if(await Task.WhenAny(job,Task.Delay(3500))!=job)throw new InvalidOperationException("پاسخ کادر نوشتن طول کشید. دوباره امتحان کن.");
        return await job;
    }
    internal static async Task<string> Run(IntPtr w,Target t,bool allowClipboard=true,int trigger=0) {
        if(!t.Same()||t.IsShell())return "یک کادر نوشتن متن را انتخاب کن.";
        Selection first=null;
        if(trigger!=0||Win.F10Down){
            int start=0,end=0;
            if(t.Native&&!Win.Range(t.Field,out start,out end))return Selection.NeedSelection;
            // Browser inputs can share one HWND. Pin the focused UIA element before waiting.
            first=t.Native?null:await Probe((Func<Selection>)Selection.Inspect);
            for(int i=0;Win.Modifiers()||(trigger!=0&&Win.TriggerDown(trigger));i++){
                if(!t.Same()||Win.GetAsyncKeyState(1)<0||Win.GetAsyncKeyState(2)<0)return ChatLine.Changed;
                if(i>=100)return "کلیدهای میان‌بر را رها کن و دوباره امتحان کن.";
                await Task.Delay(15);
            }
            if(first!=null&&first.Stop!=null)return first.Stop;
            if(!t.Same()||Win.Modifiers()||(t.Native&&!Win.At(t.Field,start,end)))return ChatLine.Changed;
        }
        int a=0,b=0,caret=-1;
        if(t.Native) {
            if((Win.GetWindowLongW(t.Field,-16)&(0x20|0x800))!=0)return "این کادر رمز عبور یا فقط خواندنی است.";
            if(!Win.Range(t.Field,out a,out b))return Selection.NeedSelection;
            if(a==b){
                caret=a;
                if((Win.GetWindowLongW(t.Field,-16)&4)!=0){
                    string full=Win.ReadEdit(t.Field);
                    bool fromFa;
                    var map=new Layout(Options.Standard(t.HKL));
                    string result=map.Page(full,KeyboardLanguage.IsPersian(t.HKL),Win.CapsLock,out fromFa);
                    if(result!=null){
                        int end=Win.Rich(t.Field)?full.Replace("\r\n","\n").Length:full.Length;
                        if(!Win.FitsReplacement(t.Field,0,end,result))return Win.TooLong;
                        if(!t.Same()||Win.Modifiers()||!Win.At(t.Field,caret,caret)||Win.ReadEdit(t.Field)!=full)return ChatLine.Changed;
                        try{
                            if(!Win.SetRange(t.Field,0,end)||!t.Same()||Win.Modifiers()||Win.ReadEdit(t.Field)!=full||
                                !Win.At(t.Field,0,end)||!Win.Replace(t.Field,result))return ChatLine.Changed;
                            if(ChatLine.Canonical(Win.ReadEdit(t.Field))!=ChatLine.Canonical(result))return ChatLine.Changed;
                        }finally{
                            if(t.Same()&&Win.At(t.Field,0,end)&&Win.ReadEdit(t.Field)==full)Win.SetRange(t.Field,caret,caret);
                        }
                        return await KeyboardLanguage.AfterEdit(t,fromFa,map.Standard);
                    }
                }
                if(!Win.CaretLine(t.Field,caret,out a,out b))return Selection.NeedSelection;
                if(a==b)return null;
                if(!t.Same()||Win.Modifiers()||!Win.At(t.Field,caret,caret)||!Win.SetRange(t.Field,a,b))return Selection.NeedSelection;
            }
        }
        try {return await ConvertRange(w,t,allowClipboard,a,b,caret>=0,first);}
        finally {
            // On a no-op or failure, undo only our own temporary selection.
            if(caret>=0&&t.Same()&&Win.At(t.Field,a,b))Win.SetRange(t.Field,caret,caret);
        }
    }
    // Only read the document of the focused editor, never a containing web page.
    static string PageSource(Selection pre){
        try{
            if(!pre.Collapsed||!pre.EditableFocus||!pre.PatternIsEditor||pre.Range==null)return null;
            var doc=pre.Pattern.DocumentRange;
            if(doc.CompareEndpoints(TextPatternRangeEndpoint.Start,pre.Range,TextPatternRangeEndpoint.Start)>0||
               doc.CompareEndpoints(TextPatternRangeEndpoint.End,pre.Range,TextPatternRangeEndpoint.End)<0)return null;
            string source=doc.GetText(250001);
            return source!=null&&source.Length<=250000?source:null;
        }catch(Exception){return null;}
    }
    static async Task<string> ApplyPage(IntPtr w,Target t,Selection pre,string source,string result,bool fromFa,bool standard){
        if(!t.Same()||Win.Modifiers()||!await Probe(()=>pre.Same(Selection.Inspect())&&PageSource(pre)==source))return ChatLine.Changed;
        using(var port=new WindowsChat(w,t,pre)){
            string status;
            try{
                status=await port.Precise(source)?await port.ReplaceLine(source,result,fromFa,standard):ChatLine.Changed;
            }catch(Exception){status=ChatLine.Changed;}
            await port.RestoreTemporarySelection();
            return status;
        }
    }
    static async Task<string> ConvertRange(IntPtr w,Target t,bool allowClipboard,int a,int b,bool nativeAuto,Selection first) {
        Func<Selection> inspect=()=>Selection.Inspect(t.Native?t.Field:IntPtr.Zero);
        Selection pre=await Probe(inspect);
        if(pre.Stop!=null)return pre.Stop;
        if(first!=null&&!await Probe(()=>first.Same(pre)))return ChatLine.Changed;
        if(!t.Same())return "پنجره عوض شد. متن را دوباره انتخاب کن.";
        if(!t.Native&&allowClipboard&&pre.Collapsed&&pre.EditableFocus&&pre.PatternIsEditor){
            string page=await Probe(()=>PageSource(pre));
            if(page!=null){
                bool reverse;
                var pageMap=new Layout(Options.Standard(t.HKL));
                string result=pageMap.Page(page,KeyboardLanguage.IsPersian(t.HKL),Win.CapsLock,out reverse);
                if(result!=null)return await ApplyPage(w,t,pre,page,result,reverse,pageMap.Standard);
            }
        }
        if(!t.Native && (pre.BrowserProvider||t.Chromium())){
            if(!pre.EditableFocus||pre.Element==null)return "نشانگر را داخل کادر نوشتن بگذار و دوباره میان‌بر را بزن.";
            if(!allowClipboard)return Selection.NeedSelection;
            var hint=new ChatHint();
            if(pre.Collapsed&&pre.PatternIsEditor)hint=await Probe(pre.GetChatHint);
            using(var port=new WindowsChat(w,t,pre)){
                var map=new Layout(Options.Standard(t.HKL));bool fa=KeyboardLanguage.IsPersian(t.HKL);
                if(pre.Range!=null&&!pre.Collapsed){
                    if(!await Probe(()=>pre.Same(inspect())))return ChatLine.Changed;
                    string s=pre.Text;if(string.IsNullOrEmpty(s))return ChatLine.Changed;
                    return await ChatLine.ConvertSelection(port, s, map, fa);
                }
                if(pre.Collapsed&&!await Probe(()=>pre.Same(inspect())))return ChatLine.Changed;
                string result;
                try{result=await ChatLine.Run(port,hint,!pre.Collapsed,map,fa);}
                catch(InvalidOperationException ex){result=ex.Message;}
                await port.RestoreTemporarySelection();
                return result;
            }
        }
        bool alternate=!t.Native&&allowClipboard&&pre.Element!=null&&CanNavigate(pre,Win.HasCaret(t.Field));
        if(alternate&&pre.Range==null)return await Compatible(w,t,pre);
        Selection caret=null;
        if(!t.Native&&pre.Collapsed){
            caret=pre;
            pre=await Probe(()=>{
                try{return caret.CurrentLine();}
                catch(System.Runtime.InteropServices.COMException){return new Selection{Stop=Selection.NeedSelection};}
                catch(InvalidOperationException){return new Selection{Stop=Selection.NeedSelection};}
                catch(NotSupportedException){return new Selection{Stop=Selection.NeedSelection};}
            });
            if(pre.Stop==Selection.NeedSelection&&alternate&&await Probe(()=>caret.Same(inspect())))
                return await Compatible(w,t,caret);
            if(pre.Stop!=null)return pre.Stop;
            if(string.IsNullOrEmpty(pre.Text))return null;
        }
        string selected=pre.Text;
        Clip clip=null; uint? owned=null;
        try{
            if(string.IsNullOrEmpty(selected)) {
                if(!allowClipboard)return "Clipboard fallback disabled for this test.";
                // Custom editors without a UI Automation text provider: accept only a fresh copy from the target.
                clip=new Clip(w);
                if(!t.Same()||!(t.Native?Win.CopySelection(t.Field):Win.Chord('C')))return "دسترسی به کادر نوشتن ممکن نشد.";
                for(int i=0;i<80;i++) {
                    await Task.Delay(18);
                    if(Clip.GetClipboardSequenceNumber()!=clip.Baseline){
                        uint v;bool line;selected=clip.ReadCopy(t,out v,out line);
                        if(v!=0)owned=v;
                        if(line || !t.Native && selected!=null && (selected.EndsWith("\r")||selected.EndsWith("\n")))
                            return "انتخاب متن قابل تأیید نبود. متن را بدون خط خالی انتهایی انتخاب کن.";
                        if(v!=0||!t.Same())break;
                    }
                    if(!t.Same())break;
                }
                if(string.IsNullOrEmpty(selected))return "متن انتخاب‌شده پیدا نشد.";
            }
            if(nativeAuto && selected.IndexOfAny(Selection.Breaks)>=0)return Selection.NeedSelection;
            var layout=new Layout(Options.Standard(t.HKL));
            bool fromPersian;
            string value=layout.ConvertTyped(selected,KeyboardLanguage.IsPersian(t.HKL),Win.CapsLock,out fromPersian);
            if(value==selected)return null;
            if(!t.Same())return "پنجره عوض شد. متن دست‌نخورده ماند.";
            if(pre.Element!=null) {
                bool same=await Probe(()=>(caret??pre).Same(inspect()));
                if(!same)return "انتخاب عوض شد. دوباره میان‌بر را بزن.";
            }
            if(!t.Same()||Win.Modifiers())return "انتخاب عوض شد. دوباره میان‌بر را بزن.";
            if(t.Native) {
                int nowA,nowB;
                if(!Win.Range(t.Field,out nowA,out nowB)||a!=nowA||b!=nowB)return "محدودهٔ انتخاب عوض شد.";
                if(!Win.FitsReplacement(t.Field,a,b,value))return Win.TooLong;
                bool rich=Win.Rich(t.Field);
                if(rich&&allowClipboard&&clip==null){
                    // Some applications keep a nonportable clipboard. Native edits still work there.
                    try{clip=new Clip(w);}catch(InvalidOperationException){}
                }
                if(rich&&allowClipboard&&clip!=null){
                    clip.Publish(value,owned??clip.Baseline,ref owned);
                    if(!t.Same()||!Win.At(t.Field,a,b)||Clip.GetClipboardOwner()!=w||Clip.GetClipboardSequenceNumber()!=owned||!Win.Paste(t.Field))return "ویندوز اجازهٔ جایگزینی متن را نداد.";
                }else if(!t.Same()||!Win.At(t.Field,a,b)||!Win.Replace(t.Field,value))return "ویندوز اجازهٔ جایگزینی متن را نداد.";
                int start, end;
                if (!Win.Range(t.Field, out start, out end) || start != end || start <= a)
                    return "جایگزینی متن تأیید نشد. زبان کیبورد را بررسی کن.";
                return await KeyboardLanguage.AfterEdit(t, fromPersian, layout.Standard);
            }else{
                if(!allowClipboard)return "Clipboard paste disabled for this test.";
                if(clip==null){
                    try{clip=new Clip(w);}
                    catch(InvalidOperationException){
                        if(!alternate||pre.Range==null)throw;
                    }
                }
                if(!t.Same())return "پنجره عوض شد. متن دست‌نخورده ماند.";
                if(caret!=null){
                    bool autoSelected=await Task.Run(()=>{
                        if(!caret.Same(Selection.Inspect())||!t.Same()||Win.Modifiers())return false;
                        try{pre.Range.Select();return true;}
                        catch(System.Runtime.InteropServices.COMException){return false;}
                        catch(InvalidOperationException){return false;}
                        catch(NotSupportedException){return false;}
                    });
                    if(!autoSelected||!await Probe(()=>pre.Same(Selection.Inspect()))||!t.Same()){
                        if(alternate&&t.Same()&&await Probe(()=>caret.Same(inspect())))
                            return await Compatible(w,t,caret);
                        return Selection.NeedSelection;
                    }
                }
                if(clip==null){
                    if(!await Probe(()=>pre.Same(inspect()))||!t.Same()||!Win.TypePlain(value))return Selection.NeedSelection;
                    return await KeyboardLanguage.AfterPaste(t,pre,fromPersian,layout.Standard);
                }
                clip.Publish(value,owned??clip.Baseline,ref owned);
                if(!t.Same()||Clip.GetClipboardSequenceNumber()!=owned||Clip.GetClipboardOwner()!=w||!Win.Chord('V'))return "امکان چسباندن متن به انتخاب قبلی نبود.";
                var hold = Task.Delay(1200);
                string message = await KeyboardLanguage.AfterPaste(t, pre, fromPersian, layout.Standard);
                await hold;
                return message;
            }
        } finally {
            if(clip!=null) {try{if(owned.HasValue)clip.Restore(owned.Value);}finally{clip.Dispose();}}
        }
    }
}
}
