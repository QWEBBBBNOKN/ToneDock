using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

// Bluetooth monitoring, tray commands and saved rules work without a WPF window.
// In particular, --tray never constructs the scene, fonts, bitmap or meter.
internal sealed partial class DesktopHost:IDisposable
{
    internal const string WakeName=@"Local\ToneDock.Open.3";
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(8)};
    readonly Forms.NotifyIcon tray;
    readonly Forms.ContextMenuStrip menu;
    readonly HashSet<string> connected=new(),initialized=new();
    readonly ChargeWarnings warnings=new();
    readonly Forms.ToolStripMenuItem batteryItem=new();
    readonly EventWaitHandle? wake;
    readonly RegisteredWaitHandle? listener;
    internal Profiles Store {get;}
    internal PanelWindow? Window { get; private set; }
    internal bool Busy {get;private set;}
    internal List<Bluetooth.Device> Devices { get; private set; }=new();
    internal Bluetooth.Device? Selected {get;private set;}
    bool disposed;
    string? lastError;
    int? shownCharge;
    Rect? placement;
    int lastTab;
    readonly bool testing;
    public DesktopHost(Profiles store,bool test=false)
    {
        testing=test;
        Store=store;
        menu=TrayMenu();
        tray=new(){Icon=TrayIcon(),Text="ToneDock",Visible=!test,ContextMenuStrip=menu};
        tray.MouseClick+=(_,e)=>{if(e.Button==Forms.MouseButtons.Left) Open();};
        timer.Tick+=async (_,_)=>await Refresh();
        if(!test)
        {
            var dispatcher=Dispatcher.CurrentDispatcher;
            wake=new EventWaitHandle(false,EventResetMode.AutoReset,WakeName);
            listener=ThreadPool.RegisterWaitForSingleObject(wake,(_,_)=>dispatcher.InvokeAsync(Open),null,Timeout.Infinite,false);
        }
    }

    TaskbarVolume? quick;
    internal void SetQuick(bool enable)
    {
        if(enable)quick??=new TaskbarVolume();
        else {quick?.Dispose();quick=null;}
    }
    public void Start(bool background)
    {
        if(!testing && Store.QuickVolume){
            try{SetQuick(true);}catch(Exception ex){Report(ex);}
        }
        timer.Start();
        if(!background)Open();
        else _=Refresh();
    }

    internal void Open()
    {
        if(disposed)return;
        if(Window==null)
        {
            Window=new PanelWindow(this);
            if(placement is Rect r && SystemParameters.WorkArea.Contains(r))
            {
                Window.WindowStartupLocation=WindowStartupLocation.Manual;
                Window.Top=r.Top;Window.Left=r.Left;Window.Width=r.Width;Window.Height=r.Height;
            }
            if(testing)
            {
                Window.ShowInTaskbar=false;
                Window.ShowActivated=false;
                Window.WindowStartupLocation=WindowStartupLocation.Manual;
                Window.Left=SystemParameters.VirtualScreenLeft-5000;
                Window.Top=SystemParameters.VirtualScreenTop-5000;
            }
            Window.Closed+=WindowClosed;
            Application.Current.MainWindow=Window;
            if(Devices.Count>0)Window.UpdateDevices(Devices);
            if(lastTab==1 && Window.MixTab.Visibility==Visibility.Visible)Window.MixTab.IsChecked=true;
            else if(lastTab==2)Window.Options.IsChecked=true;
            Window.Show();
        }
        if(Window.WindowState==WindowState.Minimized)Window.WindowState=WindowState.Normal;
        if(!testing)Window.Activate();
        _=Refresh(force:true);
    }

    void WindowClosed(object? sender,EventArgs args)
    {
        if(sender is not PanelWindow view)return;
        view.Closed-=WindowClosed;
        placement=view.RestoreBounds;
        lastTab=view.MixTab.IsChecked==true?1:view.Options.IsChecked==true?2:0;
        Window=null;
        if(Application.Current is Application app && app.MainWindow==view)app.MainWindow=null;
    }

    public void ExitApp()=>Application.Current.Shutdown();
    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        listener?.Unregister(null);
        wake?.Dispose();
        SetQuick(false);
        timer.Stop();
        tray.Visible=false;
        tray.Icon?.Dispose();
        tray.Dispose();
        menu.Dispose();
    }

    internal static Bluetooth.Device? Choose(List<Bluetooth.Device> list,string? selected)=>
        list.Find(d=>d.Data.Id==selected && d.Data.Connected!=0) ??
            list.Find(d=>d.Data.Connected!=0) ?? list.Find(d=>d.Data.Id==selected) ?? list.FirstOrDefault();

    internal void Select(Bluetooth.Device? d)
    {
        Selected=d;
        ShowCharge(d);
    }
    internal void RememberConnection(string key)=>initialized.Add(key);

    internal async Task Refresh(string? manual=null,bool force=false)
    {
        if(Busy || disposed)return;
        Busy=true;
        try
        {
            List<Bluetooth.Device> list;
            Exception? problem=null;
            try{list=await Task.Run(()=>Store.Refresh(manual));}
            catch(Exception e)
            {
                problem=e;
                try{
                    list=await Task.Run(()=>Bluetooth.Scan());
                    foreach(var device in list)Store.IncludeHistory(device);
                }catch{list=new();}
            }
            if(disposed)return;
            OnConnections(list);
            bool updated=force || manual!=null || lastError!=null || list.Count!=Devices.Count ||
                list.Where((d,i)=>d.Data.Id!=Devices[i].Data.Id || d.Data.Label!=Devices[i].Data.Label ||
                  d.Data.Connected!=Devices[i].Data.Connected || d.Charge!=Devices[i].Charge ||
                  !d.Other.SetEquals(Devices[i].Other)||!d.On.SetEquals(Devices[i].On)||!d.Known.SetEquals(Devices[i].Known)).Any();
            var previous=Selected;
            bool newConnection=list.Any(d=>d.Data.Connected!=0 && !Devices.Any(old=>old.Data.Id==d.Data.Id && old.Data.Connected!=0));
            Devices=list;
            var pinned=previous?.Data.Connected==0 && !newConnection?list.Find(d=>d.Data.Id==previous.Data.Id):null;
            Select(pinned??Choose(list,previous?.Data.Id));
            Window?.AcceptDevices(list,updated,problem);
            if(problem==null)lastError=null;
            else Report(problem);
        }
        catch(Exception ex){if(!disposed)Report(ex);}
        finally{Busy=false;}
    }

    void Report(Exception ex)
    {
        if(lastError!=ex.Message)
        {
            if(Window?.IsVisible==true)Window.ShowError(ex);
            else if(!testing)tray.ShowBalloonTip(5000,"ToneDock",ex.Message,Forms.ToolTipIcon.Warning);
        }
        lastError=ex.Message;
    }
    void OnConnections(List<Bluetooth.Device> list)
    {
        var online=list.Where(d=>d.Data.Connected!=0).ToList();
        connected.RemoveWhere(key=>online.All(d=>d.Data.Id!=key));
        initialized.IntersectWith(connected);
        foreach(var d in online)
        {
            if(!testing)CheckCharge(d);
            var key=d.Data.Id;
            var justConnected=connected.Add(key);
            if(!Store.Rules.TryGetValue(key,out var rule))continue;
            if(justConnected && rule.Notify && !testing)tray.ShowBalloonTip(3000,"ToneDock",d.Data.Label+" · подключено",Forms.ToolTipIcon.Info);
            if(!Store.Auto || !rule.Follow || rule.StartVolume==null || initialized.Contains(key))continue;
            try{if(Stereo.Access(key,rule.StartVolume)!=null)initialized.Add(key);}
            catch(Exception ex){Report(ex);}
        }
    }

    void MuteClick(object? sender,EventArgs args)
    {
        try
        {
            if(Selected==null || Selected.Data.Connected==0 || Stereo.Access(Selected.Data.Id) is not Stereo.Level level)
                throw new InvalidOperationException("Стереовыход недоступен.");
            Stereo.Access(Selected.Data.Id,muted:!level.Muted);
            Window?.SyncVolume();
        }
        catch(Exception ex){Report(ex);}
    }
    void Launch(string uri)
    {
        try{Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});}
        catch(Exception ex){Report(ex);}
    }
}
