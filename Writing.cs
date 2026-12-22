using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace KeyFlip {
// Data-only rules. Never send, log or persist drafts.
internal static class Writing {
    internal const int Limit=12000;
    internal static readonly string[] Styles={"polish","formal","friendly","concise","followup"};
    sealed class Rule {
        internal Regex Match;
        internal string Value;
        internal string Replace(Match m){
            if(Value=="~")return "";
            if(Value=="ASAP"||Value=="I"||Value.StartsWith("I ")||Value.StartsWith("I'"))return Value;
            if(char.IsUpper(m.Value[0]))return char.ToUpperInvariant(Value[0])+Value.Substring(1);
            return char.ToLowerInvariant(Value[0])+Value.Substring(1);
        }
    }
    static readonly Dictionary<string,List<Rule>> Rules=new Dictionary<string,List<Rule>>();
    static Writing(){
        foreach(string style in Styles)Rules.Add(style,new List<Rule>());
        using(var input=new StreamReader(typeof(Writing).Assembly.GetManifestResourceStream("KeyFlip.writing"))){
            string row;
            while((row=input.ReadLine())!=null){
                if(row.Length==0||row.StartsWith("#"))continue;
                string[] cells=row.Split('\t');
                var pattern=@"(?<![\w\u200c])"+Regex.Escape(cells[2])+@"(?![\w\u200c])";
                Rules[cells[1]].Add(new Rule{Value=cells[3],Match=new Regex(pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)});
            }
        }
    }
    internal static bool Persian(string value){
        int n=0;
        foreach(char c in value)if(char.IsLetter(c))n+=c>=0x600&&c<=0x6ff?1:-1;
        return n>0;
    }
    static readonly Regex Literals=new Regex(@"^[ \t]*>[^\r\n]*|(?<!\S)[^\s\x60]*[@_/\\=#\d][^\s\x60]*|"+SmartWords.Protected.ToString(),
        SmartWords.Protected.Options|RegexOptions.Multiline,TimeSpan.FromSeconds(2));
    const string Greeting=@"^(?:سلام|با سلام|درود|hi|hello|dear|hey|good (?:morning|afternoon|evening))\b";
    const string Closing=@"(?:^|\n)[ \t]*(?:با احترام|با تشکر|ارادتمند|سپاسگزارم|ممنونم?|سپاس|مرسی|(?:best |kind |warm )?regards|best|sincerely|thank you|thanks|cheers)[,.،! ]*(?:\n[^\n]*){0,2}$";
    static bool Has(string v,string p){return Regex.IsMatch(v,p,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);}
    static string Edit(string part,string style){
        if(part.Length==0)return part;
        foreach(var rule in Rules["polish"])part=rule.Match.Replace(part,rule.Replace);
        if(style=="followup")foreach(var rule in Rules["formal"])part=rule.Match.Replace(part,rule.Replace);
        if(style!="polish")foreach(var rule in Rules[style])part=rule.Match.Replace(part,rule.Replace);
        return part;
    }
    internal static string Rewrite(string source,string style,bool email){
        if(string.IsNullOrWhiteSpace(source))return "";
        if(source.Length>Limit)throw new ArgumentOutOfRangeException("source");
        string left=source.Substring(0,source.Length-source.TrimStart().Length),right=source.Substring(source.TrimEnd().Length);
        string nl=source.Contains("\r\n")?"\r\n":"\n";
        string s=source.Replace("\r\n","\n").Replace('\r','\n').Trim();
        // Apply rules to prose only. Keep delimiters and literal spans byte for byte.
        if(s.IndexOf('\0')>=0)throw new ArgumentException("Invalid draft");
        var saved=new Queue<string>();
        string prose=Literals.Replace(s,m=>{saved.Enqueue(m.Value);return "\0";});
        bool fa=Persian(prose),friendly=style=="friendly";
        prose=Regex.Replace(prose,@"(?<=\S) +([!?,.;:،؛؟])","$1");
        prose=Regex.Replace(prose,@"([!?,;:،؛؟])(?=\p{L})","$1 ");
        prose=Edit(prose,style);
        prose=Regex.Replace(prose,@"(?<=\S) {2,}(?=\S)"," ");
        if(style=="concise")prose=Regex.Replace(prose,@"(?m)^ (?=\S)","");
        prose=Regex.Replace(prose,@"(?m)(^|[.!?] )([a-z])(?=[a-z]+\b)",m=>m.Value.ToUpperInvariant());
        string v=Regex.Replace(prose,"\0",m=>saved.Dequeue()).Trim();
        if(v.Length==0)v=s;
        if(style=="followup"&&!Has(v,@"(?:پیرو پیام قبلی|following up on my previous message)")){
            int i=GreetingLength(v);
            string intro=fa?"پیرو پیام قبلی،":"Following up on my previous message,";
            v=(i>0?v.Substring(0,i).TrimEnd()+"\n\n":"")+intro+"\n"+v.Substring(i).TrimStart();
        }
        if(email){
            if(!Has(v,Greeting))v=(fa?(friendly?"سلام":"با سلام و احترام"):(friendly?"Hi,":"Hello,"))+"\n\n"+v;
            if(!Has(v,Closing))v+="\n\n"+(fa?(friendly?"با تشکر":"با احترام"):(friendly?"Best,":"Best regards,"));
        }
        return left+v.Replace("\n",nl)+right;
    }
    static int GreetingLength(string s){
        var m=Regex.Match(s,Greeting,RegexOptions.IgnoreCase);
        if(!m.Success)return 0;
        int n=s.IndexOfAny(new[]{',','،','!','\n'});
        if(n>=0&&n<=45)return n+1;
        if(s.Length<24&&s.IndexOf('\n')<0)return s.Length;
        return m.Length;
    }
    internal static string Subject(string body){
        foreach(var line in body.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
            string s=line.Trim();
            if(s.StartsWith(">")||Has(s,Closing)||Has(s,@"^(پیرو پیام قبلی|following up on my previous message)"))continue;
            if(Has(s,Greeting))s=s.Substring(GreetingLength(s)).Trim();
            if(s.Length==0)continue;
            int cut=Math.Min(64,s.Length);
            if(cut<s.Length&&char.IsHighSurrogate(s[cut-1]))cut--;
            return s.Substring(0,cut).TrimEnd('.','،',',',' ')+(cut<s.Length?"…":"");
        }
        return "";
    }
}
}
