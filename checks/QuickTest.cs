using System;
using System.Windows;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Linq;
internal static class QuickTest
{
    internal static int Run(bool live){
        var work=new System.Drawing.Rectangle(0,0,1920,1032);
        foreach(var menu in new System.Drawing.Rectangle[]{new(700,800,312,220),new(700,1,312,200),new(100,0,312,1020),new(1500,0,316,1020)}){
            var rect=MenuAnchor.Place(menu,work,76);
            if(!work.Contains(rect)||menu.IntersectsWith(rect)||rect.Width!=menu.Width ||
                !(rect.Bottom==menu.Top||rect.Top==menu.Bottom||rect.Left==menu.Right||rect.Right==menu.Left))throw new Exception("Placement");
        }
        var items=new System.Collections.Generic.List<SessionMixer.Item>{new("1","chrome",54,false,1),new("2","chrome",33,true,1),new("3","spotify",86,false,2)};
        if(TaskbarVolume.Resolve(new("Google Chrome - 2 окна",""),items).Count!=2 ||
           TaskbarVolume.Resolve(new("Spotify",""),items).Count!=1 ||
           TaskbarVolume.Resolve(new("Other",""),items).Count!=0)throw new Exception("Match failed");
        var discord=new TaskbarVolume.Target("Приложение Discord —1 запущенное окно закреплено","Appid: com.squirrel.Discord.Discord");
        var steam=new TaskbarVolume.Target("Steam —1 запущенное окно","Appid: Valve.Steam.Client");
        items.Add(new("4","Discord",100,false,4));
        if(TaskbarVolume.Resolve(steam,items).Count!=0)throw new Exception("Leaked session");
        items.Add(new("5","steamwebhelper",25,false,5));
        if(TaskbarVolume.Resolve(steam,items).Single().Id!="5" ||
           TaskbarVolume.Resolve(discord,items).Single().Id!="4" ||
           TaskbarVolume.Resolve(discord with{AppId=""},items).Single().Id!="4" ||
           TaskbarVolume.Resolve(discord with{AppId=@"Appid: C:\discord\other.exe"},items).Count!=0)
            throw new Exception("Wrong taskbar session");
        var panel=new QuickPanel("test",TaskbarVolume.Resolve(discord,items));
        var frame=(FrameworkElement)panel.Content;
        panel.Content=null;
        frame.Resources=panel.Resources;
        System.Windows.Documents.TextElement.SetFontFamily(frame,panel.FontFamily);
        frame.Resources["Alloy"]=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(178,124,201));
        frame.Measure(new Size(308,450));int h=(int)Math.Ceiling(frame.DesiredSize.Height);
        frame.Arrange(new Rect(0,0,308,h));
        Preview.Save(frame,System.IO.Path.Combine(AppContext.BaseDirectory,"quick.png"),308,h);
        Console.WriteLine("Match and render OK");
        if(!live)return 0;
        var output=Stereo.DefaultOutput();
        var sessions=SessionMixer.List(output!);
        Console.WriteLine($"Output available: {output!=null}, sessions={sessions.Count}");
        Console.WriteLine(string.Join(",",sessions.Where(s=>s.Name.StartsWith("discord",StringComparison.OrdinalIgnoreCase)||s.Name.StartsWith("steam",StringComparison.OrdinalIgnoreCase)).Select(s=>s.Name)));
        using(var listener=new TaskbarVolume()){
            using var proc=Process.GetCurrentProcess();
            System.Threading.Thread.Sleep(250);
            var cpu=proc.TotalProcessorTime;
            System.Threading.Thread.Sleep(200);
            Console.WriteLine($"Listener 200ms CPU: {(proc.TotalProcessorTime-cpu).TotalMilliseconds} ms");
        }
        var point=Task.Run(()=>Inspect(sessions)).GetAwaiter().GetResult();
        var app=Application.Current;
        app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        app.Startup+=async (_,_)=>{
            using var tool=new TaskbarVolume();
            var shown=await tool.Exercise(point);
            Console.WriteLine($"Simulated menu open/close: {shown}");
            app.Shutdown(shown?0:1);
        };
        return app.Run();
    }
    static TaskbarVolume.Pt Inspect(System.Collections.Generic.List<SessionMixer.Item> sessions){
        TaskbarVolume.Pt testPoint=default;
        var area=System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
        var buttons=new System.Collections.Generic.HashSet<TaskbarVolume.Target>();

        Console.WriteLine(area);
        var taskbar=System.Windows.Automation.AutomationElement.RootElement.FindFirst(System.Windows.Automation.TreeScope.Children,new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ClassNameProperty,"Shell_TrayWnd"));
        if(taskbar!=null){

            foreach(var b in TaskbarVolume.Buttons(taskbar.Current.NativeWindowHandle)){
                var rect=b.Bounds;
                if(new[]{"discord","steam"}.Any(n=>b.Target.AppId.EndsWith(n,StringComparison.OrdinalIgnoreCase)||b.Target.Name.StartsWith(n,StringComparison.OrdinalIgnoreCase)))
                    Console.WriteLine($"Button: {b.Target.AppId} {b.Target.Name.Split(',')[0].Split(" - ")[0]}");
                Console.WriteLine($"{rect} hit {TaskbarVolume.Resolve(b.Target,sessions).Count}");
                if(rect.IsEmpty)continue;
                var point=new TaskbarVolume.Pt{X=(int)(rect.X+rect.Width/2),Y=(int)(rect.Y+rect.Height/2)};
                if(TaskbarVolume.IsTaskbar(point) && TaskbarVolume.Button(point) is {} target){
                    buttons.Add(target);
                    if(testPoint.X==0 || TaskbarVolume.Resolve(target,sessions).Count>0)testPoint=point;
                }
            }
        }
        Console.WriteLine($"Task buttons={buttons.Count}, matches={buttons.Count(t=>TaskbarVolume.Resolve(t,sessions).Count>0)}");
        return testPoint;
    }
}
