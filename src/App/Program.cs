using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

class Program {
 [STAThread] static int Main(string[] args){
    if(Array.IndexOf(args,"--check")>=0){
        foreach(var d in Bluetooth.Scan()) Console.WriteLine($"{d} connected={d.Data.Connected} on={string.Join(",",d.On)} battery={d.Charge} audio={Stereo.Access(d.Data.Id)} sessions={SessionMixer.List(d.Data.Id).Count}");
        return 0;
    }
    if(Array.IndexOf(args,"--test")>=0){
        var envelope=new Envelope();
        for(int i=0;i<60;i++)envelope.Step(.49,25,false,1d/60);
        if(Math.Abs(envelope.Amplitude-.35)>.002)return 1;
        for(int i=0;i<60;i++)envelope.Step(.49,100,false,1d/60);
        if(Math.Abs(envelope.Amplitude-.70)>.002)return 1;
        for(int i=0;i<120;i++)envelope.Step(1,100,true,1d/60);
        if(envelope.Amplitude!=0)return 1;
        envelope.Step(1,0,false,1d/60);
        if(envelope.Amplitude!=0)return 1;
        var warn=new ChargeWarnings();
        bool Alert(int? n)=>warn.ShouldNotify("A",n,true,20);
        if(Alert(null)||Alert(40)||!Alert(20)||Alert(15)||!Alert(5)||Alert(0)||Alert(26)||!Alert(19))return 1;
        using var sample=DesktopHost.NumberIcon(85);
        var folder=Directory.CreateTempSubdirectory("ToneDockTests").FullName;
        File.WriteAllText(Path.Combine(folder,"profiles.json"),"""{"Auto":true,"Rules":{"old":{"Name":"Legacy","Choices":{"111e":false},"Theme":0,"StartVolume":34}}}""");
        var p=new Profiles(folder);
        if(!p.Pulse || !p.Rules["old"].Artwork || p.Rules["old"].Choices["111e"] || p.Rules["old"].StartVolume!=34)return 1;
        p.Save("old");
        p.Save("A",new("JBL",new(){["111e"]=false},2,38,false,true));
        p.Save("B",new("Test",new(){["110b"]=true},Artwork:false),false,pulse:false);
        if(new Profiles(folder).Pulse || new Profiles(folder).Rules["B"].Artwork)return 1;
        var q=new Profiles(folder);
        if(!q.Rules["A"].LowAlert || q.Rules["A"].Threshold!=20 || q.Rules["A"].Theme!=2 || q.Rules["A"].StartVolume!=38 || q.Rules["A"].Follow || !q.Rules["A"].Notify || q.Rules["B"].Theme!=-1 || !q.Rules["B"].Follow || q.Auto || q.Rules["A"].Choices["111e"] || !q.Rules["B"].Choices["110b"]) return 1;
        if(!q.QuickVolume)return 1;
        q.Save("A",quick:false);
        if(new Profiles(folder).QuickVolume)return 1;
        if(new Profiles(folder).Rules.Count!=1) return 1;
        File.Delete(Path.Combine(folder,"profiles.json"));
        Directory.Delete(folder);
        var library=System.Runtime.InteropServices.NativeLibrary.Load("BluetoothApis.dll");
        System.Runtime.InteropServices.NativeLibrary.GetExport(library,"BluetoothSetServiceState");
        Console.WriteLine("OK");
        return 0;
    }
    var app=new Application();

#if TD_CHECKS
    if(Array.IndexOf(args,"--quick-test")>=0)return QuickTest.Run(args.Length>1);
    if(Array.IndexOf(args,"--inventory")>=0){
        var config=new Profiles();
        foreach(var item in Bluetooth.Scan()){
            config.IncludeHistory(item);
            config.Rules.TryGetValue(item.Data.Id,out var rule);
            foreach(var code in Bluetooth.Codes)if(item.Supports(code,rule))Console.WriteLine($"{item} {Bluetooth.Catalog[code].Code} {item.On.Contains(code)}");
            Console.WriteLine($"Other: {item.Other.Count}");
        }
        return 0;
    }
    if(Array.IndexOf(args,"--adaptive")>=0)return PanelWindow.CheckCapabilities();
    if(args.Length==2 && args[0]=="--demo")return PanelWindow.Demo(args[1]);
    if(Array.IndexOf(args,"--bench")>=0)return PanelWindow.MeasureAnimation(app,args);
#endif
    if(Array.IndexOf(args,"--preview")>=0)return Preview.Run(args);
    using var mutex=new Mutex(true,@"Local\Ushi.Desktop",out bool first);
    bool background=Array.IndexOf(args,"--tray")>=0;
    if(!first){
        if(!background){
            if(EventWaitHandle.TryOpenExisting(DesktopHost.WakeName,out var show)){
                using(show)show.Set();
            }else MessageBox.Show("Запущена предыдущая версия. Выберите «Выйти» в её меню в трее и снова откройте ToneDock.","ToneDock");
        }
        return 0;
    }
    try{
        app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        using var host=new DesktopHost(new Profiles());
        app.Startup+=(_,_)=>host.Start(background);
        return app.Run();
    }catch(Exception e){MessageBox.Show(e.Message,"ToneDock");return 1;}
 }
}

