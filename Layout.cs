using System;
using System.Collections.Generic;
using System.Text;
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
