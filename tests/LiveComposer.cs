using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Automation;
namespace KeyFlip {
internal static class LiveComposer {
    delegate bool Each(IntPtr h,IntPtr data);
    [DllImport("user32.dll")]static extern bool EnumWindows(Each f,IntPtr arg);
    [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr w);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr w,StringBuilder b,int n);
    internal static int Test(uint pid,string tag,bool inspectOnly,bool smart=false){
        if(!tag.StartsWith("KeyFlipFixture-"))return 3;
        IntPtr win=IntPtr.Zero;EnumWindows((h,p)=>{uint id;Win.GetWindowThreadProcessId(h,out id);if(id!=pid)return true;
            var title=new StringBuilder(160);GetWindowText(h,title,160);if(!title.ToString().Contains(tag))return true;win=h;return false;},IntPtr.Zero);
        if(win==IntPtr.Zero){Console.WriteLine("No isolated fixture window.");return 3;}
        if(inspectOnly){
            var root=AutomationElement.FromHandle(win);
            var e=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,"KeyFlip local test input"));
            for(int i=0;e==null&&i<20;i++){Thread.Sleep(120);e=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,"KeyFlip local test input"));}
            if(e==null){
                Console.WriteLine("Fixture editor not exposed.");
                var nodes=root.FindAll(TreeScope.Descendants,Condition.TrueCondition);
                for(int i=0;i<Math.Min(120,nodes.Count);i++)Console.Error.WriteLine(nodes[i].Current.ControlType.ProgrammaticName+" "+nodes[i].Current.Name);
                return 3;
            }
            var s=Selection.InspectElement(e);
            if(smart){
                for(int attempt=0;attempt<10&&(s.Stop!=null||s.Pattern==null||!s.PatternIsEditor);attempt++){
                    Thread.Sleep(100);s=Selection.InspectElement(e);
                }
                if(s.Stop!=null||s.Pattern==null||!s.PatternIsEditor){Console.WriteLine("No editable text range from test editor.");return 2;}
                string text=s.Collapsed?s.Pattern.DocumentRange.GetText(300010):s.Text;var report=SmartWords.Scan(text,new Layout(false));
                Console.WriteLine("count "+report.Changes.Count);Console.Out.Flush();
                if(!s.Collapsed){report=SmartRanges.Expand(report,s.Pattern.DocumentRange,s.Range);if(report==null)return 3;}
                var res=SmartRanges.Apply(report,()=>Task.FromResult(s.Pattern.DocumentRange),(hit,f)=>{
                    hit.Select();
                    Console.WriteLine("word "+Convert.ToBase64String(Encoding.UTF8.GetBytes(f.Original))+" "+Convert.ToBase64String(Encoding.UTF8.GetBytes(f.Replacement)));Console.Out.Flush();
                    return Task.FromResult(Console.ReadLine()=="ok");
                }).GetAwaiter().GetResult();
                Console.WriteLine("result "+(res??"ok"));return res==null?0:1;
            }
            var hint=s.GetChatHint();
            Console.WriteLine("Chromium UIA: editable="+s.EditableFocus+" chrome="+s.BrowserProvider+" caret="+s.Collapsed+" allow="+s.CanAutoLine+
             " stop="+(s.Stop??"none")+" left="+hint.Left+" right="+hint.Right+" whole="+hint.Whole);
            Func<string,string> encode=x=>x==null?"-":Convert.ToBase64String(Encoding.UTF8.GetBytes(x));
            Console.WriteLine("HINT|"+encode(hint.Left)+"|"+encode(hint.Right)+"|"+encode(hint.Whole));
            return s.Stop==null&&(s.EditableFocus||s.CanAutoLine)?0:1;
        }
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());int code=3;
        if(Win.GetForegroundWindow()!=win){
            SetForegroundWindow(win);
            for(int i=0;i<20&&Win.GetForegroundWindow()!=win;i++)Thread.Sleep(50);
        }
        using(var h=new HotWindow(false)){
            SynchronizationContext.Current.Post(async _=>{
                try{var t=new Target();if(!t.Same()||t.Window!=win||t.Pid!=pid){Console.WriteLine("No interactive focus on fixture; no keys sent. Fixture active="+(t.Window==win)+" field on fixture="+(t.Window==win&&t.Field!=IntPtr.Zero));return;}
                    var s=await Task.Run((Func<Selection>)Selection.Inspect);
                    if(s.Element==null||s.Element.Current.Name!="KeyFlip local test input"){Console.WriteLine("Focus is outside fixture editor; no keys sent.");return;}
                    string message=await ActionEngine.Run(h.Handle,t);
                    if(!t.Same()){Console.WriteLine("Fixture lost focus");return;}
                    var current=new Target();
                    Console.WriteLine("Keyboard "+t.HKL.ToInt64().ToString("X8")+" -> "+current.HKL.ToInt64().ToString("X8"));
                    Console.WriteLine(KeyboardLanguage.IsPersian(current.HKL)?"typing-fa":"typing-other");
                    Console.WriteLine(message??"Converted");code=message==null?0:1;
                }finally{Application.ExitThread();}
            },null);
            Application.Run();
        }
        return code;
    }
}
}
