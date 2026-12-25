using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Threading;

// Never swallow input. Only right-button release queues work for the shell.
internal sealed class TaskbarVolume:IDisposable
{
    [StructLayout(LayoutKind.Sequential)] internal struct Pt {public int X,Y;}
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Pt point);
    [DllImport("user32.dll")] static extern nint GetAncestor(nint window,uint flag);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(nint window,StringBuilder name,int max);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int button);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Pt point);
    readonly Dispatcher ui=Dispatcher.CurrentDispatcher;
    readonly Timer sample;
    bool disposed;
    int generation,held;
    QuickPanel? panel;

    internal TaskbarVolume(){
        sample=new Timer(Sample,null,24,24);
    }
    sealed record Lookup(string Output,List<SessionMixer.Item> Selected);
    Task<Lookup?>? prepared;
    Pt pressed;
    long pressedAt;
    void Sample(object? state){
        int down=GetAsyncKeyState(2)<0?1:0;
        if(Interlocked.Exchange(ref held,down)==down)return;
        if(!GetCursorPos(out var p) || ui.HasShutdownStarted || !IsTaskbar(p))return;
        if(down!=0)Begin(p);
        else Released(p);
    }
    void Begin(Pt p){
        ui.InvokeAsync(()=>{
            if(disposed)return;
            pressed=p;
            pressedAt=Stopwatch.GetTimestamp();
            prepared=Task.Run(()=>LookupButton(p));
        });
    }
    void Released(Pt p){
        ui.InvokeAsync(()=>{
            var lookup=prepared;
            prepared=null;
            if(pressed.X!=p.X || pressed.Y!=p.Y || Stopwatch.GetElapsedTime(pressedAt).TotalMilliseconds>600)lookup=null;
            _=Open(p,lookup);
        });
    }
    static Lookup? LookupButton(Pt point){
        try{
            var target=Button(point);
            if(target==null)return null;
            var output=Stereo.DefaultOutput();
            if(output==null)return null;
            var selected=Resolve(target,SessionMixer.List(output));
            return selected.Count==0?null:new(output,selected);
        }catch(Exception e){Debug.WriteLine(e.Message);return null;}
    }
    internal static bool IsTaskbar(Pt p){
        var name=new StringBuilder(80);
        GetClassName(GetAncestor(WindowFromPoint(p),2),name,name.Capacity);
        return name.ToString() is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd";
    }
    internal record Target(string Name,string AppId);
    internal static Target? Button(Pt p){
        var root=GetAncestor(WindowFromPoint(p),2);
        if(root==0 || !IsTaskbar(p))return null;
        var found=Buttons(root).FirstOrDefault(b=>b.Bounds.Contains(p.X,p.Y)).Target;
        if(found!=null)return found;
        var a=AutomationElement.FromPoint(new Point(p.X,p.Y));
        for(int i=0;i<5 && a!=null;i++,a=TreeWalker.RawViewWalker.GetParent(a)){
            var id=a.Current.AutomationId??"";
            var cls=a.Current.ClassName??"";
            if(id.StartsWith("Appid:",StringComparison.OrdinalIgnoreCase) ||
                cls.Contains("TaskListButton",StringComparison.OrdinalIgnoreCase) ||
                cls=="MSTaskListWClass" && a.Current.ControlType==ControlType.Button)
                return new(a.Current.Name??"",id);
        }
        return null;
    }
    internal static IEnumerable<(Rect Bounds,Target Target)> Buttons(nint root){
        var bar=AutomationElement.FromHandle(root);
        var request=new CacheRequest();
        request.Add(AutomationElement.BoundingRectangleProperty);
        request.Add(AutomationElement.NameProperty);
        request.Add(AutomationElement.ClassNameProperty);
        request.Add(AutomationElement.AutomationIdProperty);
        var filter=new OrCondition(new PropertyCondition(AutomationElement.ClassNameProperty,"Taskbar.TaskListButtonAutomationPeer"),
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button));
        using(request.Activate()){
            foreach(AutomationElement el in bar.FindAll(TreeScope.Descendants,filter)){
                var id=el.Cached.AutomationId??"";
                if(id.StartsWith("Appid:",StringComparison.OrdinalIgnoreCase) || el.Cached.ClassName.Contains("TaskListButton",StringComparison.OrdinalIgnoreCase))
                    yield return (el.Cached.BoundingRectangle,new Target(el.Cached.Name??"",id));
            }
        }
    }
    static string Key(string value)=>new string(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    static string AppId(Target button)=>button.AppId.StartsWith("Appid:",StringComparison.OrdinalIgnoreCase)?button.AppId[6..].Trim():button.AppId;
    static string Label(Target button){
        var label=button.Name.Replace('\u00a0',' ').Replace('\u202f',' ').Trim();
        if(label.StartsWith("Приложение ",StringComparison.OrdinalIgnoreCase))label=label[11..];
        return label.Split(new[]{", "," - "," —"," –",": "," ("},StringSplitOptions.None)[0].Trim();
    }
    static string? KnownApp(Target button){
        var id=AppId(button);
        if(id.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
            return System.IO.Path.GetFileNameWithoutExtension(id).ToLowerInvariant();
        return id.ToLowerInvariant() switch{
            "com.squirrel.discord.discord" or "discord"=>"discord",
            "com.squirrel.discordcanary.discordcanary"=>"discordcanary",
            "com.squirrel.discordptb.discordptb"=>"discordptb",
            "valve.steam.client" or "steam"=>"steam",
            "chrome"=>"chrome",
            "msedge"=>"msedge",
            _=>null
        };
    }
    static string Family(string process)=>process.ToLowerInvariant() switch{
        "steamwebhelper"=>"steam",
        var value=>value
    };
    internal static bool Match(Target button,string process,string? description=null,string? product=null){
        var id=AppId(button);
        if(KnownApp(button) is string app)return Family(process)==Family(app);
        var key=Key(Label(button));
        if(key=="steam")return Family(process)=="steam";
        bool Same(string? s)=>!string.IsNullOrWhiteSpace(s) && Key(s)==key;
        if(Same(process)||Same(description)||Same(product))return true;
        if(id.Equals(process,StringComparison.OrdinalIgnoreCase) ||
           id.EndsWith("\\"+process+".exe",StringComparison.OrdinalIgnoreCase) ||
           id.Equals(process+".exe",StringComparison.OrdinalIgnoreCase))return true;
        return process.ToLowerInvariant() switch{
            "chrome"=>key=="googlechrome",
            "msedge"=>key=="microsoftedge",
            "firefox"=>key=="mozillafirefox",
            "telegram"=>key=="telegramdesktop",
            "spotify"=>key=="spotifypremium" || key=="spotifyfree",
            "vlc"=>key=="vlcmediaplayer" || key=="медиапроигрывательvlc",
            _=>false
        };
    }

    internal static List<SessionMixer.Item> Resolve(Target button,List<SessionMixer.Item> items){
        if(KnownApp(button) is string app)
            return items.Where(x=>x.Pid>0 && Family(x.Name)==Family(app)).ToList();
        var groups=items.Where(x=>x.Pid>0).GroupBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ToList();
        var matches=groups.Where(g=>Match(button,g.Key)).ToList();
        if(matches.Count==0)foreach(var group in groups){
            try{
                using var process=Process.GetProcessById(group.First().Pid);
                var version=process.MainModule?.FileVersionInfo;
                if(Match(button,group.Key,version?.FileDescription,version?.ProductName))matches.Add(group);
            }catch(Win32Exception){}catch(InvalidOperationException){}catch(ArgumentException){}
        }
        return matches.Count==1?matches[0].ToList():new();
    }

#if TD_CHECKS
    internal async Task<bool> Exercise(Pt point){
        var work=System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
        MenuAnchor.Mock=MenuAnchor.Simulate(new System.Drawing.Rectangle(work.Left+200,work.Bottom-280,296,270),work);
        var sw=Stopwatch.StartNew();
        await Open(point);
        Console.WriteLine($"Open {sw.ElapsedMilliseconds}ms");
        if(panel?.IsVisible!=true)return false;
        await Task.Delay(180);
        if(panel?.IsVisible!=true)return false;
        var lookup=Task.Run(()=>LookupButton(point));
        await Task.Delay(80);
        sw.Restart();
        await Open(point,lookup);
        Console.WriteLine($"Repeat after 80ms press: {sw.ElapsedMilliseconds}ms");
        if(panel?.IsVisible!=true)return false;
        MenuAnchor.Mock=null;
        await Task.Delay(1300);
        return panel==null;
    }
#endif
    async Task Open(Pt point,Task<Lookup?>? preparedLookup=null){
        if(disposed)return;
        int ticket=++generation;
        panel?.Close();
        try{
            if(!IsTaskbar(point))return;
            var started=Stopwatch.GetTimestamp();

            var lookup=preparedLookup??Task.Run(()=>LookupButton(point));
            MenuAnchor? anchor=null;
            for(int i=0;i<32 && ticket==generation;i++){
                if(lookup.IsCompletedSuccessfully && lookup.Result==null)return;
                var candidate=MenuAnchor.Find(point);
                if(candidate!=null){
                    await Task.Delay(14);
                    if(candidate.Visible()){anchor=candidate;break;}
                }else await Task.Delay(16);
            }
            var result=await lookup;
            if(result==null || ticket!=generation || Stopwatch.GetElapsedTime(started).TotalSeconds>2)return;
            if(anchor==null)return;
            if(ticket!=generation)return;
            var window=new QuickPanel(result.Output,result.Selected);
            panel=window;
            window.Closed+=(_,_)=>{if(panel==window)panel=null;};
            window.Pop(anchor);
        }catch(Exception e){Debug.WriteLine(e.Message);}
    }
    public void Dispose(){
        generation++;
        disposed=true;
        sample.Dispose();
        panel?.Close();
    }
}
