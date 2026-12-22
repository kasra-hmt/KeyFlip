using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace KeyFlip {
internal sealed class Finding {
    internal int Start,Line,Rank;
    internal string Original,Replacement;
    internal bool FromFa,Strong,Use;
}
internal sealed class WordReport {
    internal readonly string Source;
    internal readonly List<Finding> Changes=new List<Finding>();
    internal WordReport(string s){Source=s;}
    internal string Apply(){
        var b=new StringBuilder(Source.Length);int i=0;
        foreach(var c in Changes)if(c.Use){
            b.Append(Source,i,c.Start-i);b.Append(c.Replacement);i=c.Start+c.Original.Length;
        }
        b.Append(Source,i,Source.Length-i);return b.ToString();
    }
    internal string Context(Finding f){
        int a=f.Start,b=a+f.Original.Length;
        for(int i=0;i<34&&a>0&&Array.IndexOf(Selection.Breaks,Source[a-1])<0;i++)a--;
        for(int i=0;i<34&&b<Source.Length&&Array.IndexOf(Selection.Breaks,Source[b])<0;i++)b++;
        return Source.Substring(a,b-a);
    }
}
internal sealed class WordBook {
    // Supplement the general word lists with commands and package names.
    static readonly HashSet<string> Tools=new HashSet<string>(
        ("sudo systemctl journalctl systemd service restart reload enable disable status "+
         "apt apt-get dpkg dnf yum pacman snap rpm bash zsh ssh sshd scp sftp curl wget "+
         "git nginx apache2 httpd ufw iptables nft netstat ip ping dig nslookup traceroute "+
         "ls cd pwd chmod chown grep awk sed cat tail head mkdir touch find ps top htop "+
         "docker podman compose kubectl helm ansible terraform npm pip python3 node "+
         "mysql mariadb postgres postgresql redis openssl powershell winget cmd os cidr vmware vcenter cli dns wsl rsync").Split(' '),
        StringComparer.OrdinalIgnoreCase);
    internal static bool Command(string s){
        return Tools.Contains(s)||s.Length>3&&s.EndsWith("ctl",StringComparison.OrdinalIgnoreCase)&&Word(s,false);
    }
    internal bool LikelyEnglish(string s){
        if(Command(s))return true;
        if(s.Length<2)return false;
        // The frequency list also includes rare two-letter abbreviations, e.g. lk (من).
        if(s.Length==2){int rank=Rank(s,false);return rank>0&&rank<=3000;}
        return PlausibleSource(s,false);
    }
    internal static readonly Lazy<WordBook> Instance=new Lazy<WordBook>(()=>new WordBook());
    readonly Dictionary<string,int> en=new Dictionary<string,int>(StringComparer.Ordinal),fa=new Dictionary<string,int>(StringComparer.Ordinal);
    internal static bool Latin(char c){return c>='a'&&c<='z'||c>='A'&&c<='Z';}
    internal static bool Persian(char c){
        return c>=0x600&&c<=0x6ff&&(char.IsLetter(c)||CharUnicodeInfo.GetUnicodeCategory(c)==UnicodeCategory.NonSpacingMark)||c=='\u200c';
    }
    internal static string Normal(string text,bool persian){
        if(!persian)return text.ToLowerInvariant().Replace('’','\'');
        var b=new StringBuilder(text.Length);
        foreach(char c in text){
            if(c=='\u200c'||c=='\u0640'||CharUnicodeInfo.GetUnicodeCategory(c)==UnicodeCategory.NonSpacingMark)continue;
            b.Append(c=='ي'||c=='ى'?'ی':c=='ك'?'ک':c);
        }
        return b.ToString();
    }
    static bool Word(string s,bool persian){
        if(s.Length<1||s.Length>80)return false;bool letters=false;
        foreach(char c in s){
            if(persian?Persian(c):Latin(c)){if(char.IsLetter(c))letters=true;continue;}
            if(!persian&&c=='\'')continue;return false;
        }
        return letters;
    }
    void Read(string resource,bool persian){
        var d=persian?fa:en;
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
        using(var r=new StreamReader(stream,Encoding.UTF8)){
            string s;int rank=0;
            while((s=r.ReadLine())!=null){rank++;int i=s.LastIndexOf(' ');if(i<1)continue;
                string w=Normal(s.Substring(0,i),persian);if(Word(w,persian)&&!d.ContainsKey(w))d.Add(w,rank);
            }
        }
    }
    void Add(bool persian,string words){var d=persian?fa:en;foreach(string w in words.Split(' '))d[Normal(w,persian)]=1;}
    WordBook(){
        Read("KeyFlip.en",false);Read("KeyFlip.fa",true);
        foreach(string tool in Tools)en[tool]=1;
        Add(false,"hello world browser internet email website download upload file folder password keyboard language layout windows office word excel powerpoint outlook chrome firefox edge notepad click copy paste undo select text message chat code coding coder desktop laptop software hardware network database server client login logout username github gitlab python javascript typescript java kotlin dotnet linux android ios iphone ipad macos ubuntu vscode docker kubernetes react nodejs sql api http https html css json xml yaml csv pdf zip utf unicode url usb vpn wifi bluetooth ram cpu gpu ssd npm pip openai chatgpt codex keyflip langover telegram whatsapp instagram youtube google microsoft photoshop figma spotify slack discord backend frontend debug debugger variable function script scripts plugin plugins screenshot screenshots install update backup settings profile app account link token prompt model");
        Add(true,"سلام دنیا خوبی چطوری کیبورد صفحه‌کلید ویندوز کامپیوتر رایانه برنامه نرم‌افزار سخت‌افزار تایپ فارسی انگلیسی چیدمان پیش‌نویس نیم‌فاصله راست‌چین چپ‌چین برنامه‌نویسی مرورگر پیامک پیام‌رسان نوت‌پد تلگرام واتساپ اینستاگرام اکسل ورد پاورپوینت فتوشاپ پایتون جاوا اسکریپت چت‌جی‌پی‌تی کدکس پوشه فایل اینترنت دانلود آپلود کپی پیست لینک رمز عبور کلیک دکمه ذخیره ویرایش ایمیل دیتابیس الگوریتم اپلیکیشن اسکرین‌شات آنلاین آفلاین مرسی ممنونم میخوام می‌خوام میخواستم نمیخوام میشه نمیشه اینجا اونجا می‌نویسم مینویسم نوشتم می‌تونی میتونی درسته باشه اوکی خب");
    }
    int Raw(string s,bool p){int rank;return (p?fa:en).TryGetValue(s,out rank)?rank:0;}
    internal int Rank(string text,bool p){
        string s=Normal(text,p);return Word(s,p)?Raw(s,p):0;
    }
    internal bool PlausibleSource(string text,bool p){
        string s=Normal(text,p);if(Raw(s,p)>0)return true;
        if(p){
            foreach(var pre in new[]{"نمی","می"})if(s.StartsWith(pre,StringComparison.Ordinal)&&s.Length>=pre.Length+3&&Raw(s.Substring(pre.Length),p)>0)return true;
            foreach(var suf in new[]{"هایمان","هایتان","هایشان","هایم","هایت","هایش","هایی","های","ها","ترین","تر","مان","تان","شان","ام","ات","اش"})
                if(s.EndsWith(suf,StringComparison.Ordinal)&&s.Length>=suf.Length+3&&Raw(s.Substring(0,s.Length-suf.Length),p)>0)return true;
        }else{
            foreach(var suf in new[]{"ing","ers","ed","es","ly","s","'s"})if(s.EndsWith(suf,StringComparison.Ordinal)&&s.Length>=suf.Length+3){
                string stem=s.Substring(0,s.Length-suf.Length);
                if(Raw(stem,false)>0||Raw(stem+"e",false)>0||stem.Length>3&&stem[stem.Length-1]==stem[stem.Length-2]&&Raw(stem.Substring(0,stem.Length-1),false)>0)return true;
            }
        }
        return false;
    }
}
internal static class SmartWords {
    // Shift can produce Latin punctuation even when the Persian layout is active.
    // Match complete physical spellings for common mixed-case product and protocol names.
    static readonly string[] Names=("Python JavaScript TypeScript ChatGPT OpenAI GitHub GitLab Windows PowerPoint Excel Word Chrome Firefox Outlook Microsoft Linux Android Telegram WhatsApp YouTube Photoshop VSCode API HTTP HTTPS USB SQL JSON HTML CSS PDF UTF VPN WiFi Bluetooth Docker Google").Split(' ');
    static Dictionary<string,string> Aliases(Layout layout){
        var d=new Dictionary<string,string>(StringComparer.Ordinal);foreach(string n in Names){string typed=layout.Convert(n,false);
            if(typed!=n&&!d.ContainsKey(typed))d.Add(typed,n);
        }return d;
    }
    // Code, addresses, identifiers and numeric tokens have their own spelling rules.
    internal static readonly Regex Protected=new Regex(
        @"(?m)(?:`{3}[^\r\n]*(?:\r?\n|\r)[\s\S]*?(?:`{3}|\z)|~~~[^\r\n]*(?:\r?\n|\r)[\s\S]*?(?:~~~|\z)|`[^`\r\n]*`|(?:https?://|ftp://|www\.)\S+|(?<![\w.%+\-])[\w.%+\-]+@[\w.\-]+\.[A-Za-z]{2,}|(?:[A-Za-z]:[\\/]|\\\\)[^\s]+|(?<![\w.\-])(?:[A-Za-z0-9_\-]+\.)+[a-z]{2,}(?:/\S*)?|[@#][\w\u200c]+|(?<![\p{L}\p{M}\d_])[\p{L}\p{M}\d_]*[\d_][\p{L}\p{M}\d_]*|(?<![A-Za-z0-9_])[A-Za-z0-9_]+(?:/[\w.\-]+)+)",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromSeconds(2));
    const string Keys=";,'[]\\";
    static bool Key(char c){return Keys.IndexOf(c)>=0;}
    static bool Identifier(string s){
        if(s.Length<2)return false;bool small=false,cap=false;
        for(int i=0;i<s.Length;i++){char c=s[i];if(c>='A'&&c<='Z'){cap=true;if(i>0&&small)return true;}if(c>='a'&&c<='z')small=true;}
        return cap&&!small;
    }
    static Finding Candidate(string raw,int start,int line,bool fa,Layout layout,WordBook book){
        if(raw.Length<2||raw.Length>64||(!fa&&Identifier(raw))||
           (fa?book.PlausibleSource(raw,true):book.LikelyEnglish(raw)))return null;
        string alt=layout.Convert(raw,fa);
        if(alt==raw)return null;int rank=book.Rank(alt,!fa);
        if(rank==0 || WordBook.Normal(alt,!fa).Length<2)return null;
        // A more obscure candidate or a short collision always needs explicit review.
        bool strong=(raw.Length>=4&&rank<=12000)||(raw.Length==3&&rank<=300);
        return new Finding{Original=raw,Replacement=alt,Start=start,Line=line,FromFa=fa,Rank=rank,Strong=strong,Use=strong};
    }
    static void AnalyzeRun(WordReport report,int a,int end,int line,bool fa,Layout m,WordBook b){
        if(fa){
            while(a<end&&report.Source[a]=='\u200c')a++;
            while(end>a&&report.Source[end-1]=='\u200c')end--;
        }
        if(end<=a)return;string raw=report.Source.Substring(a,end-a);
        if(fa){var f=Candidate(raw,a,line,true,m,b);if(f!=null)report.Changes.Add(f);return;}
        int l=a,r=end;while(l<r&&Key(report.Source[l]))l++;while(r>l&&Key(report.Source[r-1]))r--;
        if(r<=l){
            // Some Persian words consist entirely of punctuation keys, e.g. ]; (چک).
            var punctuation=Candidate(raw,a,line,false,m,b);
            if(punctuation!=null)report.Changes.Add(punctuation);
            return;
        }
        string core=report.Source.Substring(l,r-l);
        if(b.LikelyEnglish(core)||Identifier(core))return;
        Finding best=null;
        // A key such as ';' may be Persian kaf or real punctuation. Compare edge interpretations.
        int[] starts={a,l};int[] ends={end,r};
        foreach(int i in starts)foreach(int j in ends){if(j<=i)continue;
            var f=Candidate(report.Source.Substring(i,j-i),i,line,false,m,b);
            if(f!=null&&(best==null||f.Rank<best.Rank))best=f;
        }
        if(best!=null){report.Changes.Add(best);return;}
        // Preserve ordinary commas between words even without a following space.
        int x=l;while(x<r){while(x<r&&Key(report.Source[x]))x++;int y=x;while(y<r&&!Key(report.Source[y]))y++;
            if(y>x&&(x!=l||y!=r)){var f=Candidate(report.Source.Substring(x,y-x),x,line,false,m,b);if(f!=null)report.Changes.Add(f);}x=y;
        }
    }
    internal static WordReport Scan(string text,Layout map){
        if(text==null)throw new ArgumentNullException("text");
        var report=new WordReport(text);var book=WordBook.Instance.Value;var names=Aliases(map);
        var skip=Protected.Match(text);int line=1,i=0;
        while(i<text.Length){
            if(skip.Success&&i==skip.Index){int end=i+skip.Length;while(i<end)CountLine(text,ref i,ref line);skip=skip.NextMatch();continue;}
            int limit=skip.Success?skip.Index:text.Length;char c=text[i];
            if((i==0||!char.IsLetterOrDigit(text[i-1])&&!WordBook.Persian(text[i-1]))&&!char.IsWhiteSpace(c)){
                bool matched=false;int hi=i;while(hi<limit&&hi-i<17&&!char.IsWhiteSpace(text[hi]))hi++;
                for(int n=hi-i;n>=3;n--){
                    if(i+n<text.Length&&(char.IsLetterOrDigit(text[i+n])||WordBook.Persian(text[i+n])))continue;
                    string alias,source=text.Substring(i,n);if(!names.TryGetValue(source,out alias)||book.PlausibleSource(source,true))continue;
                    report.Changes.Add(new Finding{Start=i,Line=line,Original=source,Replacement=alias,Rank=1,FromFa=true,Strong=n>=4,Use=n>=4});
                    i+=n;matched=true;break;
                }
                if(matched)continue;
            }
            bool fa=WordBook.Persian(c),en=WordBook.Latin(c)||Key(c);
            if(!fa&&!en){CountLine(text,ref i,ref line);continue;}
            int a=i++;while(i<limit&&(fa?WordBook.Persian(text[i]):WordBook.Latin(text[i])||Key(text[i])))i++;
            AnalyzeRun(report,a,i,line,fa,map,book);
        }
        // Supporting evidence from an adjacent wrong-layout word can resolve a short unknown token.
        for(int k=0;k<report.Changes.Count;k++){var c=report.Changes[k];if(c.Strong||c.Rank>1500)continue;
            if(k>0&&Neighbor(text,report.Changes[k-1],c)&&report.Changes[k-1].Strong ||
               k+1<report.Changes.Count&&Neighbor(text,c,report.Changes[k+1])&&report.Changes[k+1].Strong)c.Use=true;
        }
        return report;
    }
    static bool Neighbor(string text,Finding a,Finding b){
        if(a.Line!=b.Line||a.FromFa!=b.FromFa)return false;int i=a.Start+a.Original.Length;
        if(b.Start-i>4||b.Start<=i)return false;while(i<b.Start)if(!char.IsWhiteSpace(text[i++]))return false;return true;
    }
    static void CountLine(string s,ref int i,ref int n){char c=s[i++];if(c=='\r'){if(i<s.Length&&s[i]=='\n')i++;n++;}else if(c=='\n'||c=='\u2028'||c=='\u2029'||c=='\v')n++;}
}
}
