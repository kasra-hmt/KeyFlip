using System;
using System.Threading.Tasks;
using System.Windows.Automation.Text;

namespace KeyFlip {
// Clipboard-independent edit path for multiline browser textboxes. All offsets are
// checked against the text of the verified editor before a word may be replaced.
internal static class SmartRanges {
    static string Norm(string s){return s.Replace("\r\n","\n").Replace('\r','\n');}
    static bool Matches(string current,string expected){
        if(current==null)return false;string c=Norm(current),e=Norm(expected);
        return c==e;
    }
    // Clip a manually selected review to its verified document offsets before the
    // first edit destroys the selection. Unticked/outside words never enter this list.
    internal static WordReport Expand(WordReport source,TextPatternRange doc,TextPatternRange selection){
        if(doc==null||selection==null)return null;
        var s=TextPatternRangeEndpoint.Start;var e=TextPatternRangeEndpoint.End;
        if(doc.CompareEndpoints(s,selection,s)>0||doc.CompareEndpoints(e,selection,e)<0)return null;
        string full=doc.GetText(300001);if(full.Length>300000||selection.GetText(300001)!=source.Source)return null;
        var prefix=doc.Clone();prefix.MoveEndpointByRange(e,selection,s);
        int at=prefix.GetText(300001).Length;
        if(at+source.Source.Length>full.Length||string.CompareOrdinal(full,at,source.Source,0,source.Source.Length)!=0)return null;
        var scope=new WordReport(full);
        foreach(var f in source.Changes)if(f.Use)scope.Changes.Add(new Finding{Start=at+f.Start,Original=f.Original,Replacement=f.Replacement,Use=true});
        return scope;
    }
    internal static TextPatternRange Find(TextPatternRange field,string expected,Finding f){
        if(field==null||!Matches(field.GetText(300010),expected))return null;
        var area=field.Clone();int wanted=Norm(expected.Substring(0,f.Start)).Length;
        // Some Chromium providers do not implement FindText across paragraph nodes.
        // UIA character units and UTF-16 offsets may differ at newlines or emoji.
        var start=TextPatternRangeEndpoint.Start;var end=TextPatternRangeEndpoint.End;
        try{
            int lo=0,hi=Math.Min(600024,expected.Length*2+8),guess=wanted;
            while(lo<=hi){
                var prefix=field.Clone();prefix.MoveEndpointByRange(end,prefix,start);
                int moved=guess==0?0:prefix.MoveEndpointByUnit(end,TextUnit.Character,guess);
                int at=Norm(prefix.GetText(300010)).Length;
                if(at==wanted){
                    var pos=prefix.Clone();pos.MoveEndpointByRange(start,pos,end);
                    pos.MoveEndpointByUnit(end,TextUnit.Character,f.Original.Length);
                    if(pos.GetText(256)==f.Original)return pos;
                    Trace("pos word size "+pos.GetText(256).Length+" expected size "+f.Original.Length);
                    break;
                }
                if(at<wanted){if(moved<guess)break;lo=guess+1;}else hi=guess-1;
                guess=lo+(hi-lo)/2;
            }
        }catch(InvalidOperationException){}
        for(int i=0;i<10000;i++){
            var hit=area.FindText(f.Original,true,false);if(hit==null||hit.GetText(256)!=f.Original){Trace("missing "+wanted);return null;}
            var prefix=field.Clone();prefix.MoveEndpointByRange(TextPatternRangeEndpoint.End,hit,TextPatternRangeEndpoint.Start);
            int at=Norm(prefix.GetText(300010)).Length;
            if(at==wanted)return hit;if(at<wanted){Trace("prefix "+at+" wanted "+wanted);return null;}
            if(area.CompareEndpoints(TextPatternRangeEndpoint.End,hit,TextPatternRangeEndpoint.Start)<=0)return null;
            area.MoveEndpointByRange(TextPatternRangeEndpoint.End,hit,TextPatternRangeEndpoint.Start);
        }
        return null;
    }
    internal static async Task<string> Apply(WordReport report,Func<Task<TextPatternRange>> bounds,
        Func<TextPatternRange,Finding,Task<bool>> put){
        int count=0;string state=report.Source;bool attempted=false;
        try{
            for(int i=report.Changes.Count-1;i>=0;i--){
                var f=report.Changes[i];if(!f.Use)continue;
                TextPatternRange hit=null;
                for(int attempt=0;attempt<5&&hit==null;attempt++){
                    if(attempt>0)await Task.Delay(45*attempt);
                    var b=await bounds();hit=await Task.Run(()=>Find(b,state,f));
                }
                if(hit==null)throw new InvalidOperationException();
                attempted=true;if(!await put(hit,f))throw new InvalidOperationException();
                state=state.Remove(f.Start,f.Original.Length).Insert(f.Start,f.Replacement);count++;attempted=false;
            }
            bool verified=false;for(int i=0;i<5&&!verified;i++){if(i>0)await Task.Delay(45*i);var final=await bounds();verified=final!=null&&await Task.Run(()=>Matches(final.GetText(300010),state));}
            if(!verified)throw new InvalidOperationException();
            return null;
        }catch(Exception ex){
            Trace(ex.GetType().Name+" "+ex.Message);
            return count==0&&!attempted?"محدودهٔ واژه در کادر فعلی تأیید نشد. متن تغییر نکرد.":
                "ویرایش متوقف شد. "+count+" جایگزینی انجام شده است؛ نتیجه را در کادر نوشتن بررسی کن.";
        }
    }
    [System.Diagnostics.Conditional("KEYFLIP_TESTS")]
    static void Trace(string message){if(Environment.GetEnvironmentVariable("KEYFLIP_SMART_TRACE")=="1")Console.Error.WriteLine(message);}
}
}
