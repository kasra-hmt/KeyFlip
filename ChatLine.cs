using System;
using System.Threading.Tasks;

namespace KeyFlip {
internal sealed class ChatHint { internal string Whole,Left,Right; }
internal enum ChatKey { Home, End, ShiftHome, ShiftEnd, ShiftUp, ShiftDown, ShiftLeft, ShiftRight, All }
internal interface IChatBox {
    Task Key(ChatKey k);
    Task Move(bool right,bool shift,int count);
    Task<bool> Precise(string wanted);
    // null means the selection could not be verified; an empty string is a collapsed selection.
    Task<string> Read();
    Task<string> ReplaceLine(string original, string value, bool fromPersian, bool standard);
}
internal static class ChatLine {
    internal static string Canonical(string s){return s==null?null:s.Replace("\r\n","\n").Replace('\r','\n');}
    internal static async Task<string> SelectionOnly(IChatBox box,string reported,Layout map,bool fa){
        // A missing or changed selection must never trigger line navigation.
        string source=await box.Read();
        if(string.IsNullOrEmpty(source))return ActionEngine.SelectFirst;
        if(reported!=null&&Canonical(reported)!=Canonical(source))return Changed;
        if(Canonical(await box.Read())!=Canonical(source))return Changed;
        return await ConvertSelection(box,source,map,fa);
    }
    internal const string Changed="انتخاب کادر چت عوض شد. نشانگر را روی خط بگذار و دوباره F10 را بزن.";
    static bool Single(string s){return s!=null&&s.IndexOfAny(Selection.Breaks)<0;}
    static async Task<string> Visual(IChatBox box){
        await box.Key(ChatKey.Home);await box.Key(ChatKey.ShiftEnd);return await box.Read();
    }
    // A clipboard provider without TextPattern must still prove a selection.
    // A whole-line copy marker from an IDE is never a selection by itself.
    internal static async Task<string> Compatible(IChatBox box,string initial,Layout map,bool fa) {
        if(initial==null)return Changed;
        if(initial.Length!=0)return await ConvertSelection(box,initial,map,fa);
        string line=await Visual(box);
        if(line==""){await box.Key(ChatKey.End);await box.Key(ChatKey.ShiftHome);line=await box.Read();}
        if(!Single(line))return Changed;
        return await ConvertSelection(box,line,map,fa);
    }
    static bool Fits(string target,string part,bool back){
        return Single(part)&&(back?target.EndsWith(part,StringComparison.Ordinal):target.StartsWith(part,StringComparison.Ordinal));
    }
    // Move in whole text elements. Chrome can invert horizontal navigation in an RTL run.
    // Probe the direction and verify the actual selected string after each batch.
    static async Task<int> Extend(IChatBox box,string wanted,bool back){
        if(wanted.Length==0)return 0;
        int n=System.Globalization.StringInfo.ParseCombiningCharacters(wanted).Length;
        if(n>20000)return 0;
        bool right=!back;int probe=Math.Min(n,3);
        string s;
        await box.Move(right,true,probe);s=await box.Read();
        if(string.IsNullOrEmpty(s)||!Fits(wanted,s,back)){
            if(s==null)return 0;
            if(s.Length!=0){for(int j=0;j<probe+2&&s!="";j++){await box.Move(!right,true,1);s=await box.Read();if(s==null)return 0;}if(s!="")return 0;}
            right=!right;await box.Move(right,true,probe);s=await box.Read();
            if(string.IsNullOrEmpty(s)||!Fits(wanted,s,back))return 0;
        }
        for(int i=0;s!=wanted&&i<200;i++){
            int old=s.Length,left=n-System.Globalization.StringInfo.ParseCombiningCharacters(s).Length;
            await box.Move(right,true,Math.Min(256,Math.Max(1,left)));s=await box.Read();
            if(!Fits(wanted,s,back)||s.Length<=old)return 0;
        }
        return s!=wanted?0:(right?1:-1);
    }
    internal static async Task<string> Run(IChatBox box,ChatHint h,bool unknown,Layout map,bool fa) {
        string source=null;
        if(unknown){source=await box.Read();if(source==null)return Changed;}
        if(string.IsNullOrEmpty(source)){
            source=null;
            string wanted=h.Left==null||h.Right==null?null:h.Left+h.Right;
            if(wanted==""||h.Whole=="")return null;
            if(wanted!=null&&h.Whole!=null&&wanted!=h.Whole)return Changed;
            if(wanted==null&&h.Whole!=null){
                if(!await box.Precise(h.Whole))return Changed;
                source=h.Whole;
            }else if(wanted!=null){
                // Select only a verified editor range. Never send Select All for direct conversion.
                if(await box.Precise(wanted))source=wanted;
                else{
                    if(await box.Read()!="")return Changed;
                    if(h.Left.Length>0){
                        int d=await Extend(box,h.Left,true);if(d==0)return Changed;
                        if(h.Right.Length==0)source=wanted;
                        else{
                            bool collapseRight=d>0;
                            foreach(char ch in wanted){if(!char.IsLetter(ch))continue;collapseRight=ch>=0x590&&ch<=0x8ff;break;}
                            await box.Move(collapseRight,false,1);if(await box.Read()!="")return Changed;
                        }
                    }
                    if(source==null){
                        if(await Extend(box,wanted,false)==0)return Changed;
                        source=wanted;
                    }
                }
            }else{
                source=await Visual(box);
                if(source==""){await box.Key(ChatKey.End);await box.Key(ChatKey.ShiftHome);source=await box.Read();}
                if(!Single(source))return Changed;
            }
        }
        return await ConvertSelection(box, source, map, fa);
    }
    internal static async Task<string> ConvertSelection(IChatBox box, string source, Layout map, bool fa) {
        if (string.IsNullOrEmpty(source)) return null;
        bool fromPersian = map.FromPersian(source, fa);
        string value = map.Convert(source, fromPersian);
        if (value == source) return null;
        return await box.ReplaceLine(source, value, fromPersian, map.Standard);
    }
}
internal sealed class WindowsChat:IChatBox,IDisposable {
    readonly IntPtr owner;readonly Target target;readonly Selection field;
    Clip clip;uint? owned;bool tried;
    Selection temporary;
    bool pasted,navigated;
    internal WindowsChat(IntPtr owner,Target target,Selection field){this.owner=owner;this.target=target;this.field=field;}
    Clip Clipboard(){
        if(!tried){tried=true;try{clip=new Clip(owner);}catch(InvalidOperationException){}}
        return clip;
    }
    async Task Guard(){
        if(!target.Same()||Win.Modifiers())throw new InvalidOperationException(ChatLine.Changed);
        var q=Task.Run((Func<bool>)field.FocusStillHere);
        if(await Task.WhenAny(q,Task.Delay(2000))!=q||!await q||!target.Same()||Win.Modifiers())throw new InvalidOperationException(ChatLine.Changed);
    }
    public async Task Key(ChatKey k){
        await Guard();ushort vk=k==ChatKey.Home||k==ChatKey.ShiftHome?(ushort)0x24:k==ChatKey.End||k==ChatKey.ShiftEnd?(ushort)0x23:k==ChatKey.ShiftUp?(ushort)0x26:k==ChatKey.ShiftDown?(ushort)0x28:k==ChatKey.ShiftLeft?(ushort)0x25:k==ChatKey.ShiftRight?(ushort)0x27:(ushort)0x41;
        ushort mod=k==ChatKey.Home||k==ChatKey.End?(ushort)0:k==ChatKey.All?(ushort)17:(ushort)16;
        if(!Win.Key(vk,mod))throw new InvalidOperationException(ChatLine.Changed);
        navigated=true;
        await Task.Delay(28);
    }
    public async Task Move(bool right,bool shift,int count){
        await Guard();if(!Win.Arrows(right,shift,count))throw new InvalidOperationException(ChatLine.Changed);navigated=true;await Task.Delay(28);
    }
    public async Task<bool> Precise(string wanted){
        if(!field.PatternIsEditor||!field.Collapsed)return false;
        Selection line;
        try{var q=Task.Run(()=>{
            var doc=field.Pattern.DocumentRange;
            if(doc.GetText(wanted.Length+1)==wanted)return new Selection{Text=wanted,Range=doc};
            return field.CurrentLine();
        });if(await Task.WhenAny(q,Task.Delay(900))!=q)return false;line=await q;}
        catch(Exception){return false;}
        if(line.Stop!=null||line.Text!=wanted||line.Range==null)return false;
        await Guard();
        try{
            bool selected=await Task.Run(()=>{
                if(!field.Same(Selection.Inspect())||!target.Same()||Win.Modifiers())return false;
                line.Range.Select();return true;
            });
            if(!selected)throw new InvalidOperationException(ChatLine.Changed);
            navigated=true;
        }catch(NotSupportedException){return false;}catch(System.Runtime.InteropServices.COMException){return false;}
        await Task.Delay(28);
        return (await Read())==wanted;
    }
    internal async Task RestoreTemporarySelection(){
        if(pasted||temporary==null||!field.Collapsed||!target.Same()||Win.Modifiers())return;
        try{await Task.Run(()=>{
            if(temporary.Same(Selection.Inspect())&&field.FocusStillHere()&&target.Same()&&!Win.Modifiers())field.Range.Select();
        });}catch(Exception){}
    }
    bool selectionOnly;
    public Task<string> Read(){return Read(selectionOnly,selectionOnly);}
    internal Task<string> ReadExact(){return Read(true);}
    internal Task<string> Initial(){return Read(false,true);}
    internal bool HasClipboard(){return Clipboard()!=null;}
    async Task<string> Read(bool confirmCopy,bool initial=false){
        await Guard();
        var probe=Task.Run((Func<Selection>)Selection.Inspect);
        Selection seen=null;
        if(await Task.WhenAny(probe,Task.Delay(900))==probe)seen=await probe;
        if(seen!=null&&!field.SameElement(seen))return null;
        if(field.BrowserProvider&&(seen==null||!seen.EditableFocus))return null;
        if(!confirmCopy&&navigated&&seen!=null&&seen.Range!=null)temporary=seen;
        if(!confirmCopy&&seen!=null&&seen.Range!=null&&!seen.Collapsed&&!string.IsNullOrEmpty(seen.Text))return seen.Text;
        Clip c=Clipboard();
        if(c!=null){
            uint old=Clip.GetClipboardSequenceNumber();
            if(old!=(owned??c.Baseline)||!target.Same()||Win.Modifiers()||!Win.Chord('C'))return null;
            for(int i=0;i<24;i++){
                await Task.Delay(12);
                if(Clip.GetClipboardSequenceNumber()!=old){
                    uint seq;bool line;string s=c.ReadCopy(target,out seq,out line);
                    if(seq!=0)owned=seq;
                    if(initial&&target.Same()&&seq!=0&&s!=null&&line)return "";
                    if(initial&&seen!=null&&seen.Range==null&&s!=null&&
                            (s.EndsWith("\r")||s.EndsWith("\n")))return null;
                    return target.Same()&&seq!=0&&!line?s:null;
                }
                if(!target.Same())return null;
            }
        }
        if(c==null&&seen!=null&&seen.Range!=null)return seen.Collapsed?"":seen.Text;
        var task=Task.Run((Func<Selection>)Selection.Inspect);
        if(await Task.WhenAny(task,Task.Delay(2000))!=task)return null;
        var now=await task;
        if(!field.SameElement(now)||!target.Same())return null;
        if(now.Range!=null)return now.Collapsed?"":now.Text;
        // A copy in a verified editable browser textbox produced no new clipboard data.
        return c==null?null:"";
    }
    internal async Task<string> SelectionOnly(Layout map,bool fa,uint baseline){
        // Never navigate, select a line, or paste text from an earlier clipboard.
        var c=Clipboard();
        if(c!=null&&c.Baseline!=baseline)return ChangedClipboard;
        if(field.Collapsed)return ActionEngine.SelectFirst;
        if(c==null&&field.Range==null)return ActionEngine.SelectFirst;
        selectionOnly=true;
        return await ChatLine.SelectionOnly(this,field.Collapsed?null:field.Text,map,fa);
    }
    const string ChangedClipboard="کلیپ‌بورد تغییر کرد. متن را دوباره انتخاب کن.";
    async Task<string> PasteSelection(string value,bool reverse,bool standard){
        await Guard();
        if(field.Range!=null&&!field.Collapsed){
            var check=Task.Run(()=>field.Same(Selection.Inspect()));
            if(await Task.WhenAny(check,Task.Delay(900))!=check||!await check)return ChatLine.Changed;
        }
        if(!target.Same()||Win.Modifiers())return ChatLine.Changed;
        if(clip==null){
            if(!Win.TypePlain(value))return "کلیپ‌بورد در دسترس نبود. از تبدیل دستی کنار ساعت استفاده کن.";
            return await KeyboardLanguage.AfterPaste(target,field,reverse,standard)??"تبدیل انجام شد. کلیپ‌بورد در دسترس نبود.";
        }
        clip.Publish(value,owned??clip.Baseline,ref owned);
        uint? result=owned;owned=null;
        if(!target.Same()||Win.Modifiers()||Clip.GetClipboardSequenceNumber()!=result||Clip.GetClipboardOwner()!=owner)
            return ChatLine.Changed;
        if(!Win.Chord('V'))return ActionEngine.PasteManually;
        return await KeyboardLanguage.AfterPaste(target,field,reverse,standard);
    }
    async Task<bool> PasteChecked(string original,string value){
        string actual=await Read(true);
        if(actual==null||ChatLine.Canonical(actual)!=ChatLine.Canonical(original))return false;
        await Guard();
        Clip c=Clipboard();
        if(c==null)return Win.TypePlain(value);
        c.Publish(value,owned??c.Baseline,ref owned);
        if(!target.Same()||Clip.GetClipboardSequenceNumber()!=owned||Clip.GetClipboardOwner()!=owner||!Win.Chord('V'))return false;
        return true;
    }
    internal async Task<bool> Replace(string original, string value) {
        if (!await PasteChecked(original, value)) return false;
        if (clip != null) await Task.Delay(1000);
        return true;
    }
    public async Task<string> ReplaceLine(string original, string value, bool fromPersian, bool standard) {
        if(selectionOnly)return await PasteSelection(value,fromPersian,standard);
        if (!await PasteChecked(original, value)) return ChatLine.Changed;
        pasted=true;
        var hold = clip == null ? Task.FromResult(0) : Task.Delay(1000);
        string message = await KeyboardLanguage.AfterPaste(target, field, fromPersian, standard);
        await hold;
        return message;
    }
    public void Dispose(){if(clip!=null)try{if(owned.HasValue)clip.Restore(owned.Value);}finally{clip.Dispose();}}
}
}
