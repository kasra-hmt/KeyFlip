using System;
using System.Text;
using System.Threading.Tasks;
namespace KeyFlip {
// Test adapter. Keys and selections are supplied by an isolated real Chromium page.
internal sealed class ChromiumBridge:IChatBox {
    static string Pack(string s){return s==null?"-":Convert.ToBase64String(Encoding.UTF8.GetBytes(s));}
    static string Unpack(string s){return s=="-"?null:Encoding.UTF8.GetString(Convert.FromBase64String(s));}
    string Ask(string command){Console.WriteLine(command);Console.Out.Flush();return Console.ReadLine();}
    public Task Key(ChatKey k){if(Ask("key "+k)!="ok")throw new Exception("key failed");return Task.FromResult(0);}
    public Task<bool> Precise(string s){return Task.FromResult(Ask("precise "+Pack(s))=="ok");}
    public Task Move(bool right,bool shift,int n){if(Ask("move "+(right?1:0)+" "+(shift?1:0)+" "+n)!="ok")throw new Exception("move failed");return Task.FromResult(0);}
    public Task<string> Read(){return Task.FromResult(Unpack(Ask("read")));}
    public Task<string> ReplaceLine(string old, string val, bool fromPersian, bool standard) {
        return Task.FromResult(Ask("put "+Pack(old)+" "+Pack(val))=="ok" ? null : ChatLine.Changed);
    }
    internal static int Test(){
        var h=new ChatHint{Left=Unpack(Console.ReadLine()),Right=Unpack(Console.ReadLine()),Whole=Unpack(Console.ReadLine())};
        string mode=Console.ReadLine();
        var box=new ChromiumBridge();var map=new Layout(false);
        string status=(mode=="2"?ChatLine.SelectionOnly(box,null,map,false):
            ChatLine.Run(box,h,mode=="1",map,false)).GetAwaiter().GetResult();
        Console.WriteLine("done "+Pack(status));return status==null?0:1;
    }
}
}
