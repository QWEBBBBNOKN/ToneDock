using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;



public partial class PanelWindow:Window
{
    readonly Profiles profiles;
    readonly DesktopHost? host;
    string? id;
    bool replacing;
    bool busy=>host?.Busy==true;
    internal PanelWindow(DesktopHost? service=null)
    {
        host=service;
        bool preview=host==null;
        profiles=host?.Store??new Profiles(System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid().ToString()));
        InitializeComponent();
        Setup(preview);
        Height=Math.Min(Height,SystemParameters.WorkArea.Height-16);
        Width=Math.Min(Width,SystemParameters.WorkArea.Width-16);
        Quick.IsChecked=profiles.QuickVolume;
        Auto.IsChecked=profiles.Auto;
        try{Startup.IsChecked=!preview && Profiles.Startup;}
        catch(Exception){Startup.IsEnabled=false;Startup.ToolTip="Нет доступа к автозапуску";}
        if(preview)
        {
            var info=new Bluetooth.Info{Connected=1,Address=1234};
            unsafe { "JBL LIVE400BT".AsSpan().CopyTo(new Span<char>(info.Name,248)); }
            UpdateDevices([new(info,["110b","110c","110e"],["111e","110b","110c","110e"],75)]);
            return;
        }
        Draw(null);
        EmptyMessage.Text="Ищем наушники…";
        Closed+=(_,_)=>{
            closed=true;
            HideMessage();
            EndSaved();
            if(volumeTimer.IsEnabled)CommitVolume(null,EventArgs.Empty);
            CancelVolume();
            StopMeter();
        };
    }

    void Quit(object sender,RoutedEventArgs e)=>host?.ExitApp();
    void Launch(string uri)
    {
        try{Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});}
        catch(Exception ex){Error(ex);}
    }
    void Sound(object sender,RoutedEventArgs e)=>Launch("ms-settings:sound");
    void Settings(object sender,RoutedEventArgs e)=>Launch("ms-settings:bluetooth");

    void Error(Exception ex)=>ShowError(ex);
    internal void ShowError(Exception ex)=>Message(ex.Message,true);
    internal void SyncVolume()=>ReadAudio();
    async void Reload(object sender,RoutedEventArgs e)
    {
        if(busy)return;
        if(CanAnimate)
        {
            var turn=new RotateTransform();
            RefreshIcon.RenderTransform=turn;
            turn.BeginAnimation(RotateTransform.AngleProperty,Tween(-330,0,490));
        }
        await Refresh(force:true);
    }

    async Task Refresh(string? manual=null,bool force=false)
    {
        if(busy || closed || host==null)return;
        Rows.IsEnabled=PinButton.IsEnabled=false;
        try{await host.Refresh(manual,force);}
        finally{
            Rows.IsEnabled=true;
            PinButton.IsEnabled=Rows.Children.Count>0;
        }
    }

    internal void AcceptDevices(List<Bluetooth.Device> list,bool changed,Exception? problem)
    {
        if(closed)return;
        if(changed || Devices.ItemsSource==null)UpdateDevices(list);
        else if(IsVisible && WindowState!=WindowState.Minimized)
        {
            ReadAudio();
            if(!Sessions.IsKeyboardFocusWithin)RefreshSessions();
        }
        if(problem!=null && list.Count==0)
        {
            Connection.Text="Нет связи";
            EmptyMessage.Text=problem.Message;
        }
    }

    internal void UpdateDevices(List<Bluetooth.Device> list)
    {
        var selected=host?.Selected==null?DesktopHost.Choose(list,id):list.Find(x=>x.Data.Id==host.Selected.Data.Id)??DesktopHost.Choose(list,id);
        replacing=true;
        Devices.ItemsSource=list;
        Devices.SelectedItem=selected;
        replacing=false;
        Draw(selected);
    }
    void Selected(object sender,SelectionChangedEventArgs e)
    {
        if(!replacing && Current is Bluetooth.Device d)Draw(d);
    }

    void Draw(Bluetooth.Device? d)
    {
        if(id!=d?.Data.Id){CancelVolume();EndSaved();Enter(Art,8,300);}
        id=d?.Data.Id;
        if(d!=null)host?.Select(d);
        var rule=id==null?null:profiles.Rules.GetValueOrDefault(id);
        bool online=d?.Data.Connected is >0;
        Forget.IsEnabled=rule!=null;
        Connection.Text=d==null?"Нет устройств":online?"Подключено":"Не подключено";
        Devices.Visibility=d==null?Visibility.Collapsed:Visibility.Visible;
        EmptyIdentity.Visibility=d!=null?Visibility.Collapsed:Visibility.Visible;
        StatusLight.Fill=online?new SolidColorBrush(ColorOf("#9BDBB0")):(Brush)FindResource("Ghost");
        Theme();
        ShowArtwork();
        ReadAudio();
        ShowCharge(d);
        RefreshSessions();
        Summary.Text=d==null?"Bluetooth":!online?d.Data.Id[^4..]:d.On.Contains("110b")?"A2DP":d.On.Contains("111e")?"HFP":"Bluetooth";
        Rows.Children.Clear();
        if(d!=null)foreach(var code in Bluetooth.Codes)
        {
            bool saved=rule?.Choices.ContainsKey(code)==true;
            if(!d.Supports(code,rule)) continue;
            bool on=d.On.Contains(code);
            AddProfile(d,code,saved?rule!.Choices[code]:on,on);
        }
        bool empty=Rows.Children.Count==0;

        ShowCapabilities(d,empty);
        PinButton.IsEnabled=!empty;
        EmptyProfiles.Visibility=empty?Visibility.Visible:Visibility.Collapsed;
        EmptyMessage.Text=d==null?"Откройте настройки Bluetooth в Windows и добавьте устройство. Список обновится автоматически.":"Windows не нашла доступных профилей Bluetooth Classic";
    }

    FrameworkElement Symbol(string glyph,double size,Brush ink)
    {
        var path=new Path{Data=(Geometry)FindResource(glyph),Style=(Style)FindResource("Symbol"),Stroke=ink};
        return new Viewbox{Width=size,Height=size,Child=path,IsHitTestVisible=false};
    }

    void AddProfile(Bluetooth.Device d,string code,bool want,bool on)
    {
        var (title,detail,glyph,tag)=Bluetooth.Catalog[code];
        var dock=new DockPanel{Margin=new Thickness(0,8,0,8)};
        var icon=Symbol(glyph,18,(Brush)FindResource(want?"Ink":"Muted"));

        icon.Margin=new Thickness(0,0,14,0);

        dock.Children.Add(icon);
        var content=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        content.Children.Add(new TextBlock{Text=title,FontWeight=FontWeights.Medium,FontSize=15,TextWrapping=TextWrapping.Wrap});
        content.Children.Add(new TextBlock{Text=detail,Style=(Style)FindResource("Hint")});
        if(d.Data.Connected!=0 && want!=on)content.Children.Add(new TextBlock{Text=on?"В Windows пока включено":"В Windows пока выключено",Style=(Style)FindResource("Hint"),Foreground=Brushes.Salmon});
        dock.Children.Add(content);
        if(Rows.Children.Count>0)Rows.Children.Add(new Border{Height=1,Background=(Brush)FindResource("Rule"),Margin=new Thickness(32,0,0,0)});
        var toggle=new CheckBox{Content=dock,IsChecked=want,MinHeight=72,ToolTip=tag+"  ·  "+detail};
        AutomationProperties.SetName(toggle,title);
        AutomationProperties.SetHelpText(toggle,detail);
        toggle.Click+=async (_,_)=>{
            bool request=toggle.IsChecked==true;
            bool focus=toggle.IsKeyboardFocused;
            while(busy && !closed) await Task.Delay(45);
            if(closed || id!=d.Data.Id || !Rows.Children.Contains(toggle))return;
            try
            {
                var choices=new Dictionary<string,bool>(Rule.Choices){[code]=request};
                profiles.Save(d.Data.Id,Rule with{Choices=choices});
                if(d.Data.Connected==0){
                    Draw(Current);
                    Message(profiles.Auto && Rule.Follow?"Сохранено до подключения.":"Сохранено. Автоприменение выключено.");
                    return;
                }
                await Refresh(d.Data.Id);
                if(focus && id==d.Data.Id)
                    Rows.Children.OfType<CheckBox>().FirstOrDefault(c=>AutomationProperties.GetName(c)==title)?.Focus();
            }
            catch(Exception ex){toggle.IsChecked=want;Error(ex);}
        };
        Rows.Children.Add(toggle);
    }

    void Clear(object sender,RoutedEventArgs e)
    {
        if(busy||id==null)return;
        if(MessageBox.Show(this,"Сбросить тему, громкость подключения и правила этой пары? Настройки Windows останутся без изменений.","ToneDock",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
        try{profiles.Save(id);Draw(Current);Message("Настройки пары сброшены.");}
        catch(Exception ex){Error(ex);}
    }
    async void AutoClick(object sender,RoutedEventArgs e)
    {
        if(busy){Auto.IsChecked=profiles.Auto;return;}
        try{profiles.Save(auto:Auto.IsChecked==true);await Refresh(force:true);}
        catch(Exception ex){Auto.IsChecked=profiles.Auto;Error(ex);}
    }
    void QuickClick(object sender,RoutedEventArgs e)
    {
        bool enabled=Quick.IsChecked==true;
        try{host?.SetQuick(enabled);profiles.Save(quick:enabled);}
        catch(Exception ex){
            Quick.IsChecked=profiles.QuickVolume;
            try{host?.SetQuick(profiles.QuickVolume);}catch{Quick.IsChecked=false;}
            Error(ex);
        }
    }
    void StartClick(object sender,RoutedEventArgs e)
    {
        try{Profiles.Startup=Startup.IsChecked==true;}
        catch(Exception ex){Startup.IsChecked=Startup.IsChecked!=true;Error(ex);}
    }
}


