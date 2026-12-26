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
    static readonly Regex Token=new Regex(@"`[^`\r\n]+`|(?<quote>[""'])(?:[a-zA-Z]:[\\/]|/|\\\\)[^\r\n]*?\k<quote>|\S+",RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
    static readonly Regex Technical=new Regex(
        @"^(?:--?[a-zA-Z][\w.-]*(?:=\S+)?|[a-zA-Z][\w]*[.@_/-][\w.@+/-]+|[\w.+-]+@[\w.-]+\.[a-zA-Z]+|[a-zA-Z]+\d+[\w.-]*)$",
        RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
    static readonly char[] Edges=".,;:!?(){}[]<>\"'«»،؛؟".ToCharArray();
    static bool Literal(string token){
        if(token.Length>160)return true;
        if(Location.IsMatch(token))return true;
        if(token.Length>2&&(token[0]=='"'||token[0]=='\'')&&token[token.Length-1]==token[0]&&Location.IsMatch(token.Substring(1)))return true;
        // Keep identifiers, addresses, ports and numeric arguments byte-for-byte.
        foreach(char c in token)if(char.IsDigit(c)||c=='\u200d')return true;
        if(token.Length>1&&token[0]=='`'&&token[token.Length-1]=='`')return true;
        string word=token.Trim(Edges);
        if(word.IndexOf('/')>=0&&word.Length>1)return true;
        return word.Length!=0&&(WordBook.Command(word)||Technical.IsMatch(word));
    }
    bool KeepToken(string token){
        if(Literal(token))return true;
        string word=token.Trim(Edges);
        if(word.Length==0)return false;
        if(word.Length>80)return false;
        var book=WordBook.Instance.Value;
        if(word.Length>=4){
            for(int i=1;i<word.Length;i++){
                if(!char.IsUpper(word[i])||!char.IsLower(word[i-1]))continue;
                // Shift+B is the standard Persian half-space, often after می or before ها.
                if(Standard&&word[i]=='B'&&(word.StartsWith("ldB",StringComparison.Ordinal)||
                    word.StartsWith("kldB",StringComparison.Ordinal)||book.PlausibleSource(Convert(word,false),true)))continue;
                return true;
            }
        }
        // Preserve likely product names even when several neighboring words need repair.
        if(word.Length>=4&&(char.IsUpper(word[0])||word.Length>=9||char.IsSurrogate(word[0]))&&
           Regex.IsMatch(word,@"^[a-zA-Z\uD800-\uDFFF]+$")&&
           !book.PlausibleSource(Convert(word.ToLowerInvariant(),false),true)&&
           !book.PlausibleSource(Convert(word,false),true))return true;
        int quote=word.IndexOfAny(new[]{'\'','’'});
        if(quote>0&&(word[0]=='I'&&quote==1||book.LikelyEnglish(word.Substring(0,quote))||word.Substring(0,quote).Equals("can",StringComparison.OrdinalIgnoreCase))&&
           Regex.IsMatch(word.Substring(quote+1),@"^(?:s|ll|re|ve|d|t|m)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))return true;
        if(!book.LikelyEnglish(word))return false;
        // A leading bracket or semicolon can be a letter on the Persian keyboard.
        if(word!=token&&book.Rank(Convert(token.ToLowerInvariant(),false),true)>0)return false;
        return true;
    }
    static bool EnglishNeighbor(MatchCollection words,int index){
        if(index<0||index>=words.Count)return false;
        string word=words[index].Value.Trim(Edges);
        if(word.IndexOfAny(new[]{'\'','’'})>0)return true;
        return word.Length>=2&&word.Length<=80&&WordBook.Instance.Value.LikelyEnglish(word);
    }
    static void Letters(string text,out int en,out int fa){
        en=fa=0;
        foreach(char c in text){
            if(c>='a'&&c<='z'||c>='A'&&c<='Z')en++;
            else if(c>=0x600&&c<=0x6ff&&char.IsLetter(c))fa++;
        }
    }
    // Never broaden a selection. The caller must have verified a collapsed caret.
    internal string Page(string text,bool activeFa,bool caps,out bool fromFa){
        fromFa=activeFa;
        if(text==null||text.Length<80||text.Length>250000||text.IndexOfAny(Selection.Breaks)<0||
            (text.IndexOf('\uFFFC')>=0||text.IndexOf('\uFFFD')>=0))return null;
        var rows=text.Split(Selection.Breaks);
        int lines=0,total=0;
        bool toFa=false;
        foreach(string row in rows){
            if(string.IsNullOrWhiteSpace(row))continue;
            int en,fa;Letters(row,out en,out fa);
            if(lines++==0)toFa=en>fa;
            if(en+fa==0||(toFa?en:fa)*10<(en+fa)*7)return null;
            total+=en+fa;
        }
        if(lines<2||total<80)return null;
        string value=ConvertTyped(text,activeFa,caps,out fromFa);
        if(fromFa==toFa||value==text)return null;
        var result=value.Split(Selection.Breaks);
        if(result.Length!=rows.Length)return null;
        for(int i=0;i<rows.Length;i++){
            if(string.IsNullOrWhiteSpace(rows[i])){if(rows[i]!=result[i])return null;continue;}
            int en,fa,nextEn,nextFa;
            Letters(rows[i],out en,out fa);Letters(result[i],out nextEn,out nextFa);
            int moved=toFa?Math.Min(en-nextEn,nextFa-fa):Math.Min(fa-nextFa,nextEn-en);
            if(moved*10<(en+fa)*7)return null;
        }
        return value;
    }
    internal string ConvertTyped(string text,bool currentIsFa,bool capsLock,out bool fromFa){
        if(text.IndexOfAny(Selection.Breaks)<0&&!Fence(text))
            return ConvertLine(text,currentIsFa,capsLock,out fromFa);
        // A selected draft can contain independent languages on adjacent lines.
        var result=new StringBuilder(text.Length);
        fromFa=currentIsFa;
        string fence=null;
        // Repeated rows are common in long drafts. Never cache across shortcuts.
        var cache=new Dictionary<string,Tuple<string,bool>>(StringComparer.Ordinal);
        for(int start=0;start<text.Length;){
            int end=text.IndexOfAny(Selection.Breaks,start);
            if(end<0)end=text.Length;
            if(end>start){
                string line=text.Substring(start,end-start);
                if(fence!=null||Fence(line)){
                    string trimmed=line.TrimStart();
                    if(fence==null)fence=trimmed.Substring(0,3);
                    else if(trimmed.StartsWith(fence,StringComparison.Ordinal))fence=null;
                    result.Append(line);
                }else{
                    bool direction;
                    Tuple<string,bool> hit;
                    string converted;
                    if(cache.TryGetValue(line,out hit)){
                        converted=hit.Item1;direction=hit.Item2;
                    }else{
                        converted=ConvertLine(line,currentIsFa,capsLock,out direction);
                        if(cache.Count<128&&line.Length<=4096)cache[line]=Tuple.Create(converted,direction);
                    }
                    if(converted!=line)fromFa=direction;
                    result.Append(converted);
                }
            }
            if(end<text.Length)result.Append(text[end]);
            start=end+1;
        }
        return result.ToString();
    }
    static bool Fence(string line){
        string s=line.TrimStart();
        return s.StartsWith("```",StringComparison.Ordinal)||s.StartsWith("~~~",StringComparison.Ordinal);
    }
    bool PersianContext(MatchCollection words){
        int count=0,persian=0,english=0;
        bool common=false;
        foreach(Match token in words){
            string value=token.Value;
            if(Literal(value))continue;
            for(int i=0;i<value.Length;){
                if(!WordBook.Persian(value[i])){
                    i++;
                    continue;
                }
                int start=i++;
                while(i<value.Length&&WordBook.Persian(value[i]))i++;
                if(i-start>80)continue;
                string word=value.Substring(start,i-start);
                string normal=WordBook.Normal(word,true);
                if(normal.Length==0||normal.Length==1&&word.Length!=1)continue;
                count++;
                var book=WordBook.Instance.Value;
                if((normal.Length>=2||word=="و")&&book.PlausibleSource(normal,true)){
                    persian++;
                    int rank=book.Rank(normal,true);
                    if(normal.Length>=3&&rank>0&&rank<=3000)common=true;
                }
                string alt=Convert(word,true);
                if(alt=="a"||alt=="I"||alt=="i"||book.LikelyEnglish(alt))english++;
            }
        }
        if(count==0)return false;
        if(count==1)return persian>0;
        if(count==2&&common)return true;
        // A whole English sentence can contain accidental short Persian words.
        if(english>=2&&english>persian&&persian*2<=count&&english*4>=count*3)return false;
        return persian>0||count>=2;
    }
    string CorrectPhrase(string line,MatchCollection words){
        // Unrecognized spellings in otherwise valid prose are not proof of a layout error.
        // Use the same high-confidence changes as the review preview, preserving offsets.
        char[] probe=null;
        foreach(Match token in words){
            string value=token.Value;
            bool literal=Literal(value);
            if(!literal){
                if(value.Length<3||value.Length>80||value!=value.ToUpperInvariant()||
                   value==value.ToLowerInvariant()||KeepToken(value))continue;
                string lower=value.ToLowerInvariant();
                if(WordBook.Instance.Value.Rank(Convert(lower,false),true)==0)continue;
                value=lower;
            }
            if(probe==null)probe=line.ToCharArray();
            for(int i=0;i<value.Length;i++)probe[token.Index+i]=literal?' ':value[i];
        }
        if(probe==null)return SmartWords.Scan(line,this).Apply();
        // Only use the probe for detection. Copy unchanged spans from the original.
        var result=new WordReport(line);
        result.Changes.AddRange(SmartWords.Scan(new string(probe),this).Changes);
        return result.Apply();
    }
    string ConvertLine(string text,bool currentIsFa,bool capsLock,out bool fromFa){
        var keep=new List<Match>();
        var words=Token.Matches(text);
        if(PersianContext(words)){
            fromFa=false;
            return CorrectPhrase(text,words);
        }
        var undecided=new StringBuilder(text.Length);
        for(int i=0;i<words.Count;i++){
            Match token=words[i];
            bool single=(token.Value=="I"||token.Value=="a")&&
                (EnglishNeighbor(words,i-1)||EnglishNeighbor(words,i+1));
            if(single||KeepToken(token.Value))keep.Add(token);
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
        if(!repair){
            // A selection may include unrelated headings and table columns. Avoid
            // flipping an entire row without any recognizable destination word.
            int evidence=0,unknown=0;
            bool standardSpace=false;
            foreach(Match token in Token.Matches(prose)){
                string candidate=translate(token.Value).Trim(Edges);
                if(Standard&&!reverse&&candidate.IndexOf('\u200c')>0)standardSpace=true;
                if(candidate.Length>=2&&candidate.Length<=80&&WordBook.Instance.Value.PlausibleSource(candidate,!reverse)){
                    evidence++;
                }else unknown++;
            }
            if(evidence==0||(!standardSpace&&!reverse&&evidence<=3&&unknown>0)){
                // Punctuation or an attached emoji can hide a recoverable word.
                // Keep unrecognized input intact when neither pass has evidence.
                return CorrectPhrase(text,words);
            }
        }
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
    internal static bool Standard(IntPtr hkl) {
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
