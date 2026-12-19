using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace KeyFlip {
internal sealed class Layout {
    internal readonly Dictionary<char,string> Forward = new Dictionary<char,string>();
    internal readonly Dictionary<char,string> Reverse = new Dictionary<char,string>();
    internal readonly string Rial;
    internal readonly char RialKey;
    internal readonly bool Standard;
    internal Layout(bool standard) {
        Standard=standard;
        Rial = standard ? "ریال" : "ريال";
        RialKey = standard ? '$' : 'R';
        Add("`1234567890-=", standard ? "\u200d۱۲۳۴۵۶۷۸۹۰-=" : "÷1234567890-=");
        Add("qwertyuiop[]", "ضصثقفغعهخحجچ");
        Add("asdfghjkl;'\\", standard ? "شسیبلاتنمکگ\\" : "شسیبلاتنمکگپ");
        Add("zxcvbnm,./", standard ? "ظطزرذدپو./" : "ظطزرذدئو./");
        Add("~!@#$%^&*()_+", standard ? "\u200d!٬٫\uffff٪×،*)(ـ+" : "×!@#$%^&*)(_+");
        Add("QWERTYUIOP{}", standard ? "ًٌٍَُِّْ][}{" : "ًٌٍ\uffff،؛,][\\}{");
        Add("ASDFGHJKL:\"|", standard ? "ؤئيإأآة»«:؛|" : "َُِّۀآـ«»:\"|");
        Add("ZXCVBNM<>?", standard ? "كطژٰ\u200cٔء><؟" : "ةيژؤإأء<>؟");
        Forward[RialKey] = Rial;
    }
    void Add(string en,string fa) {
        if (en.Length != fa.Length) throw new InvalidOperationException("Bad keyboard row");
        for(int i=0;i<en.Length;i++) {
            if(fa[i]=='\uffff') continue;
            Forward.Add(en[i], fa[i].ToString());
            if(!Reverse.ContainsKey(fa[i])) Reverse.Add(fa[i],en[i].ToString());
        }
    }
    internal bool FromPersian(string s,bool currentIsFa) {
        int fa=0,en=0,faSymbols=0,enSymbols=0;
        foreach(char c in s) {
            if(c>='a'&&c<='z'||c>='A'&&c<='Z') en++;
            else if(c>=0x600 && c<=0x6ff) fa++;
            else if(Forward.ContainsKey(c)&&!Reverse.ContainsKey(c)) enSymbols++;
            else if(Reverse.ContainsKey(c)&&!Forward.ContainsKey(c)) faSymbols++;
        }
        if(fa!=en)return fa>en;
        return faSymbols==enSymbols ? currentIsFa : faSymbols>enSymbols;
    }
    // Keep file locations and links out of both direction detection and conversion.
    static readonly Regex Location=new Regex(
        @"(?<!\S)(?:https?://|www\.|[a-z]:[\\/]|\\\\|(?:\.{1,2}|~)?/)\S+",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
    static readonly Regex Token=new Regex(@"`[^`\r\n]+`|\S+",RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
    static readonly Regex Technical=new Regex(
        @"^(?:--?[a-zA-Z][\w.-]*(?:=\S+)?|[a-zA-Z][\w]*[.@_/-][\w.@+/-]+|[\w.+-]+@[\w.-]+\.[a-zA-Z]+|[a-zA-Z]+\d+[\w.-]*)$",
        RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
    static readonly char[] Edges=".,;:!?(){}[]<>\"'«»،؛؟".ToCharArray();
    bool KeepToken(string token,bool phrase,bool mixed){
        if(Location.IsMatch(token))return true;
        if(token.Length>1&&token[0]=='`'&&token[token.Length-1]=='`')return true;
        string word=token.Trim(Edges);
        if(word.Length==0)return false;
        if(WordBook.Command(word)||Technical.IsMatch(word))return true;
        // A single selection remains a direct conversion, including ambiguous words.
        if(!phrase||word.Length>80)return false;
        var book=WordBook.Instance.Value;
        if(mixed&&WordBook.Persian(word[0]))return book.PlausibleSource(word,true);
        if(!book.LikelyEnglish(word))return false;
        // A leading bracket or semicolon can be a letter on the Persian keyboard.
        if(word!=token&&book.Rank(Convert(token.ToLowerInvariant(),false),true)>0)return false;
        return true;
    }
    static bool EnglishNeighbor(MatchCollection words,int index){
        if(index<0||index>=words.Count)return false;
        string word=words[index].Value.Trim(Edges);
        return word.Length>=2&&word.Length<=80&&WordBook.Instance.Value.LikelyEnglish(word);
    }
    internal string ConvertTyped(string text,bool currentIsFa,bool capsLock,out bool fromFa){
        var keep=new List<Match>();
        var words=Token.Matches(text);
        bool latin=false,persian=false;
        foreach(char c in text){
            latin|=WordBook.Latin(c);persian|=WordBook.Persian(c);
            if(latin&&persian)break;
        }
        var undecided=new StringBuilder(text.Length);
        for(int i=0;i<words.Count;i++){
            Match token=words[i];
            bool single=(token.Value=="I"||token.Value=="a")&&
                (EnglishNeighbor(words,i-1)||EnglishNeighbor(words,i+1));
            if(single||KeepToken(token.Value,words.Count>1,latin&&persian))keep.Add(token);
            else undecided.Append(token.Value).Append(' ');
        }
        string prose=keep.Count==0?text:undecided.ToString().TrimEnd();
        fromFa=FromPersian(prose,currentIsFa);
        bool repair=false;
        if(fromFa){
            // Older versions interpreted a run of capital letters as shifted Persian keys.
            int unusual=0;
            foreach(char c in prose)if(c=='ـ'||c=='«'||c=='»'||(c>='\u064b'&&c<='\u065f'))unusual++;
            if(unusual>=3&&unusual*6>=prose.Length){
                string keys=Convert(prose,true);
                int upper=0,lower=0;
                foreach(char c in keys){
                    if(c>='A'&&c<='Z')upper++;
                    if(c>='a'&&c<='z')lower++;
                }
                if(upper>=4&&lower==0){
                    string candidate=Convert(keys.ToLowerInvariant(),false);
                    foreach(string part in candidate.Split((char[])null,StringSplitOptions.RemoveEmptyEntries)){
                        if(part.Length>=3&&part.Length<=80&&WordBook.Instance.Value.Rank(part,true)>0){
                            repair=true;fromFa=false;break;
                        }
                    }
                }
            }
        }
        string keysOnly=repair?Convert(prose,true):prose;
        int capitals=0,small=0;
        if(!fromFa)foreach(char c in keysOnly){
            if(c>='A'&&c<='Z')capitals++;
            if(c>='a'&&c<='z')small++;
        }
        // A whole uppercase phrase is still recognizable after Caps Lock is switched off.
        // With no such evidence, preserve intentional Shift mappings, e.g. H for alef-madda.
        bool fold=repair||(small==0&&capitals>=3)||(capsLock&&capitals>small*2);
        bool reverse=fromFa;
        Func<string,string> translate=part=>{
            if(repair)part=Convert(part,true);
            if(fold){
                var keys=part.ToCharArray();
                for(int i=0;i<keys.Length;i++){
                    char c=keys[i];
                    if(c>='A'&&c<='Z')keys[i]=char.ToLowerInvariant(c);
                    else if(c>='a'&&c<='z')keys[i]=char.ToUpperInvariant(c);
                }
                part=new string(keys);
            }
            return Convert(part,reverse);
        };
        if(keep.Count==0)return translate(text);
        var result=new StringBuilder(text.Length);int index=0;
        foreach(Match token in keep){
            result.Append(translate(text.Substring(index,token.Index-index)));
            result.Append(token.Value);index=token.Index+token.Length;
        }
        result.Append(translate(text.Substring(index)));return result.ToString();
    }
    internal string Convert(string s,bool fromFa) {
        var b=new StringBuilder(s.Length);
        var map=fromFa?Reverse:Forward;
        for(int i=0;i<s.Length;i++) {
            // A sequence emitted by one Shift key can also be typed as four letters.
            if(fromFa && s[i]==Rial[0] && i+Rial.Length<=s.Length &&
                string.CompareOrdinal(s,i,Rial,0,Rial.Length)==0) {
                b.Append(RialKey); i+=Rial.Length-1; continue;
            }
            string v;
            if(map.TryGetValue(s[i],out v)) b.Append(v); else b.Append(s[i]);
        }
        return b.ToString();
    }
}
internal static class Options {
    internal static int DisabledKeys {
        get { using(var k=Registry.CurrentUser.OpenSubKey(Key)) return k==null?0:(k.GetValue("DisabledKeys") as int? ?? 0)&HotWindow.All; }
        set { using(var k=Registry.CurrentUser.CreateSubKey(Key)) k.SetValue("DisabledKeys",value); }
    }
    const string Key=@"Software\KeyFlipFA";
    internal static string Mode {
        get { using(var k=Registry.CurrentUser.OpenSubKey(Key)) return k==null?"Auto":k.GetValue("Layout","Auto").ToString(); }
        set { using(var k=Registry.CurrentUser.CreateSubKey(Key)) k.SetValue("Layout",value); }
    }
    internal static bool Standard(IntPtr hkl) {
        string mode=Mode;
        if(mode!="Auto") return mode=="Standard";
        uint h=unchecked((uint)hkl.ToInt64());
        if((h&0xffff)==0x0429) {
            if((h>>16)==0xf03a || (h>>16)==0x0005) return true;
            if((h>>16)==0x0429) return false;
        }
        using(var sub=Registry.CurrentUser.OpenSubKey(@"Keyboard Layout\Substitutes"))
        using(var k=Registry.CurrentUser.OpenSubKey(@"Keyboard Layout\Preload")) {
            if(k!=null) for(int i=1;i<=128;i++) {
                var name=k.GetValue(i.ToString()) as string;
                if(name==null) break;
                string id=sub==null?name:sub.GetValue(name,name).ToString();
                if(id=="00050429") return true;
                if(id=="00000429") return false;
            }
        }
        return false;
    }
    static string Command { get { return "\""+System.Windows.Forms.Application.ExecutablePath+"\""; } }
    const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
    internal static bool Startup {
        get { using(var k=Registry.CurrentUser.OpenSubKey(Run)) return k!=null && string.Equals((string)k.GetValue("KeyFlipFA"),Command,StringComparison.OrdinalIgnoreCase); }
        set { using(var k=Registry.CurrentUser.CreateSubKey(Run)) {
            if(value) k.SetValue("KeyFlipFA",Command); else k.DeleteValue("KeyFlipFA",false);
        } }
    }
}
}
