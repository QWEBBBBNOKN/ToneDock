using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

public partial class PanelWindow
{
    // Test build only. Standalone offscreen window, empty rules, never plays or writes audio.
    double? testPeak;
    bool testForeground;
    int peakSamples;
    double maxPeak;
    readonly double[] cadence=new double[5000];
    static void Check(bool ok,string reason)
    {
        if(!ok)throw new InvalidOperationException(reason);
    }
    internal static int MeasureAnimation(Application app,string[] args)
    {
        app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        using var host=new DesktopHost(new Profiles(System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid().ToString())),true);
        app.Startup+=async (_,_)=>{
            int code=0;
            try {
                bool quick=Array.IndexOf(args,"--short")>=0;
                host.Start(true);
                await Task.Delay(quick?1100:3500);
                Check(host.Window==null,"Window unexpectedly created in tray");
                using(var p=Process.GetCurrentProcess()) Console.WriteLine($"Cold tray private={p.PrivateMemorySize64/1048576d:F1}MiB ws={p.WorkingSet64/1048576d:F1}MiB");
                host.Open();
                await host.Window!.Smoke(quick);
                Check(host.Window==null,"Window still retained after closing");
                host.Open();
                await Task.Delay(700);
                Check(host.Window!.IsVisible && host.Window!.meter!=null,"Tray reopen failed");
                host.Window.Close();
                Console.WriteLine("Reopen PASS");
            }
            catch(Exception e){Console.WriteLine(e);code=1;}
            finally {app.Shutdown(code);}
        };
        return app.Run();
    }
    async Task Sample(string title,double? value,int ms)
    {
        testPeak=value;
        await Task.Delay(1800);
        using var p=Process.GetCurrentProcess();
        double cpu=p.TotalProcessorTime.TotalMilliseconds;
        int renders=Wave.DrawCount, samples=peakSamples;
        maxPeak=0;
        var activity=Stopwatch.StartNew();
        var alloc=GC.GetTotalAllocatedBytes();
        await Task.Delay(ms);
        double dt=activity.Elapsed.TotalSeconds;
        alloc=GC.GetTotalAllocatedBytes()-alloc;
        p.Refresh();
        var used=p.TotalProcessorTime.TotalMilliseconds-cpu;
        Console.WriteLine($"{title} t={dt:F2}s cpu={used:F1}ms machine={used/10/dt/Environment.ProcessorCount:F3}% oneCore={used/10/dt:F2}% private={p.PrivateMemorySize64/1048576d:F1}MiB ws={p.WorkingSet64/1048576d:F1}MiB allocated={alloc/dt/1024:F0}KiB/s waveFrames={Wave.DrawCount-renders} avgFPS={(Wave.DrawCount-renders)/dt:F2} reads={peakSamples-samples} max={maxPeak:F3}");
        if(title=="silence")Check(Wave.DrawCount>renders,"Idle motion missing");
        if(title=="tray" || title=="minimized")Check(!pulse.IsEnabled && meter==null && peakSamples==samples && Wave.DrawCount==renders,"Meter still active");
        if(title=="music")Check(Wave.DrawCount-renders>10*dt,"No animation");
        if(title=="music" && peakSamples<=cadence.Length)
        {
            double[] frames=cadence[samples..peakSamples];
            Array.Sort(frames);
            Console.WriteLine($"Frame intervals (ms) p10={frames[frames.Length/10]:F1} median={frames[frames.Length/2]:F1} p95={frames[(int)(frames.Length*.95)]:F1} max={frames[^1]:F1}");
        }
    }
    async Task Smoke(bool fast)
    {
        await Task.Delay(900);
        Check(audio!=null,"No active stereo output");
        Console.WriteLine($"Cores={Environment.ProcessorCount} Tier={RenderCapability.Tier>>16} ActiveStereo={audio!=null} Meter={meter!=null} ClientAnimations={SystemParameters.ClientAreaAnimation}");
        Check(meter!=null && pulse.IsEnabled,"No meter");
        Check(Headphones.IsLoaded && Stage.IsVisible,"No window");
        Check(Scroll.ScrollableHeight==0,"Default panel clipped");
        MixTab.IsChecked=true;
        await Task.Delay(350);
        Check(Sessions.Children.Count>0 && MixPage.IsVisible,"No mixer");
        Options.IsChecked=true;
        await Task.Delay(350);
        Check(Prefs.IsVisible && !AudioPage.IsVisible,"No settings");
        DeviceTab.IsChecked=true;
        await Task.Delay(400);
        Console.WriteLine("Tabs OK");
        testForeground=true;
        await Sample("output",null,fast?1400:8500);
        await Sample("music",.68,fast?1800:12500);
        testForeground=false;
        await Sample("unfocused",.68,fast?1200:8000);
        await Sample("silence",0,fast?1800:8500);
        WindowState=WindowState.Minimized;
        await Sample("minimized",null,fast?600:3000);
        WindowState=WindowState.Normal;
        await Task.Delay(600);
        Check(meter!=null,"Did not resume");
        Close();
        await Sample("tray",null,fast?900:9000);
        Console.WriteLine("PASS");
    }
}




public partial class PanelWindow
{
    internal static int CheckCapabilities()
    {
        var w=new PanelWindow();
        var original=w.Current!;
        bool Visible(UIElement element)=>element.Visibility==Visibility.Visible;
        bool Has(string code){
            foreach(var item in w.Rows.Children)
                if(item is System.Windows.Controls.CheckBox c && System.Windows.Automation.AutomationProperties.GetName(c)==Bluetooth.Catalog[code].Title)return true;
            return false;
        }
        Check(Has("111e") && Visible(w.LowAlert),"JBL");
        Check(w.shownArtwork==2 && w.finishIndex==1+1234%11,"Automatic artwork and theme");
        Check(DetectArtwork("AirPods Max")==1 && DetectArtwork("AirPods Pro")==3 &&
              DetectArtwork("WF-1000XM5")==3 && DetectArtwork("WH-CH520")==2,"Artwork detection");
        w.ArtworkPicker.SelectedIndex=3;
        Check(w.shownArtwork==3 && w.Headphones.Source!=null,"Earbuds override");
        w.ArtworkPicker.SelectedIndex=4;
        Check(w.Headphones.Source==null,"Wave only");
        w.ArtworkPicker.SelectedIndex=3;
        var info=new Bluetooth.Info{Address=789,Connected=1};
        unsafe {"Stereo Mini".AsSpan().CopyTo(new Span<char>(info.Name,248));}
        var stereo=new Bluetooth.Device(info,["110b","110f"],["110b","110f"]){Other=[Bluetooth.Service("1200")]};
        var folder=System.IO.Directory.CreateTempSubdirectory("TD-capability").FullName;
        var prefs=new Profiles(folder);
        prefs.Save(original.Data.Id,new("Original",new(){["111e"]=false},ArtworkType:2));
        Check(new Profiles(folder).Rules[original.Data.Id].ArtworkType==2,"Artwork persistence");
        prefs.Save(original.Data.Id);
        prefs=new Profiles(folder);
        var cleared=original with{Known=["110b"]};
        prefs.IncludeHistory(cleared);
        prefs.IncludeHistory(stereo);
        Check(cleared.Known.Contains("111e") && !stereo.Known.Contains("111e") && prefs.Rules.Count==0,"History isolation");
        System.IO.File.Delete(System.IO.Path.Combine(folder,"profiles.json"));
        System.IO.Directory.Delete(folder);
        w.UpdateDevices([stereo]);
        Check(w.shownArtwork==1 && w.ArtworkPicker.SelectedIndex==0,"Separate artwork");
        Check(!Has("111e") && Has("110f") && Visible(w.ServiceNotes) && !Visible(w.LowAlert) && Visible(w.MixTab),"Stereo only");
        var root=Preview.Prepare(w,974,680);
        Preview.Save(root,System.IO.Path.Combine(AppContext.BaseDirectory,"stereo.png"),974,680);
        w.MixTab.IsChecked=true;
        info.Address++;
        var voice=new Bluetooth.Device(info,["1108"],["1108"],50);
        w.UpdateDevices([voice]);
        Check(Has("1108") && !Has("110b") && !Visible(w.MixTab) && Visible(w.BatteryStatus) && !Visible(w.Remember) && w.DeviceTab.IsChecked==true,"Voice");
        info.Connected=0;
        var offline=voice with {Data=info,Charge=null};
        w.UpdateDevices([offline]);
        Check(Visible(w.OfflineHint) && !Visible(w.Mixer),"Offline");
        Check(DesktopHost.Choose([offline,stereo],offline.Data.Id)==stereo,"Prefer connected");
        w.UpdateDevices([]);
        Check(!Visible(w.AlertsPanel) && !Visible(w.Mixer) && !Visible(w.Reconnect) && Visible(w.EmptyProfiles),"Empty");
        w.UpdateDevices([original]);
        Check(Has("111e") && !Has("110f") && Visible(w.Mixer),"Return");
        foreach(var code in Bluetooth.Codes){
            w.UpdateDevices([stereo with{On=[code],Known=[code]}]);
            Check(Has(code) && w.Rows.Children.Count==1,code);
        }
        w.UpdateDevices([original]);
        Check(w.shownArtwork==3,"Restore artwork");
        w.ArtworkPicker.SelectedIndex=0;
        Check(w.shownArtwork==2,"Restore auto");
        System.IO.File.Delete(System.IO.Path.Combine(w.profiles.FolderForTests,"profiles.json"));
        System.IO.Directory.Delete(w.profiles.FolderForTests);
        Console.WriteLine("PASS artwork, theme, 10 services, stereo, voice, no charge, unknown, offline, switch, empty, return");
        return 0;
    }
}
