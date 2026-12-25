using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Runtime.InteropServices;

internal sealed class QuickPanel:Window
{
    static readonly Lazy<ResourceDictionary> Styles=new(()=>new ResourceDictionary{Source=new Uri("pack://application:,,,/src/UI/Studio.xaml")});
    readonly DispatcherTimer expiry=new(){Interval=TimeSpan.FromMilliseconds(50)};
    readonly DispatcherTimer delay=new(){Interval=TimeSpan.FromMilliseconds(65)};
    readonly TextBlock heading=new(){FontSize=12,FontWeight=FontWeights.SemiBold};
    readonly Dictionary<string,int> pending=new();
    readonly string output;
    bool closed;
    MenuAnchor? anchor;
    int missing;
    readonly Border shell;
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint h,nint order,int x,int y,int w,int height,uint flags);

    internal QuickPanel(string output,List<SessionMixer.Item> items){
        this.output=output;
        Title="ToneDock · Громкость";
        Width=308;
        SizeToContent=SizeToContent.Height;
        ShowActivated=false;
        ShowInTaskbar=false;
        Topmost=true;
        ResizeMode=ResizeMode.NoResize;
        WindowStyle=WindowStyle.None;
        AllowsTransparency=true;
        Background=Brushes.Transparent;
        Resources.MergedDictionaries.Add(Styles.Value);
        FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI");
        SourceInitialized+=(_,_)=>{
            var source=(HwndSource)PresentationSource.FromVisual(this);
            source.AddHook(KeepMenu);
        };
        bool light=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","SystemUsesLightTheme",0) is 1;
        Foreground=light?Brushes.Black:Brushes.White;
        Resources["Muted"]=light?Brushes.DimGray:Brushes.LightGray;
        var accent=SystemParameters.WindowGlassColor;
        accent.A=255;
        Resources["Alloy"]=new SolidColorBrush(light?accent:Color.FromRgb((byte)(90+accent.R*.64),(byte)(90+accent.G*.64),(byte)(90+accent.B*.64)));
        Resources["Rail"]=new SolidColorBrush(light?Color.FromRgb(154,154,154):Color.FromRgb(147,147,147));
        var body=new StackPanel();
        Content=shell=new Border{Child=body,Background=new SolidColorBrush(light?Color.FromArgb(251,246,246,246):Color.FromArgb(251,43,43,43)),CornerRadius=new CornerRadius(8,8,0,0),Padding=new Thickness(16,4,16,8),BorderBrush=new SolidColorBrush(light?Color.FromRgb(204,204,204):Color.FromRgb(66,66,66)),BorderThickness=new Thickness(1)};


        heading.Foreground=(Brush)FindResource("Muted");
        heading.Visibility=Visibility.Collapsed;
        heading.Margin=new Thickness(0,4,0,0);
        body.Children.Add(heading);
        var rows=new StackPanel();
        body.Children.Add(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=280});
        var counts=new Dictionary<string,int>();
        foreach(var item in items){
            int index=counts.GetValueOrDefault(item.Name)+1;
            counts[item.Name]=index;
            var line=new DockPanel{Margin=new Thickness(0,4,0,0)};
            var pct=new TextBlock{VerticalAlignment=VerticalAlignment.Center,Foreground=(Brush)FindResource("Muted"),Text=item.Percent+"%",FontSize=14};
            pct.Typography.NumeralAlignment=FontNumeralAlignment.Tabular;
            DockPanel.SetDock(pct,Dock.Right);
            line.Children.Add(pct);
            string caption=index==1?item.Name:item.Name+" · "+index;
            line.Children.Add(new TextBlock{Text=caption,Foreground=Foreground,FontSize=14,FontWeight=FontWeights.Normal,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,0,8,0)});
            rows.Children.Add(line);
            var track=new DockPanel();
            bool muted=item.Muted;
            var mute=new Button{Style=(Style)FindResource("Round"),Width=32,Height=32,Margin=new Thickness(0,0,12,0),Padding=new Thickness(0)};
            var slider=new Slider{Maximum=100,Value=item.Percent,Margin=new Thickness(0,0,4,0)};
            AutomationProperties.SetName(slider,caption);
            void Update(){
                mute.Content=new System.Windows.Shapes.Path{Data=(Geometry)FindResource(muted?"Silent":"Volume"),Style=(Style)FindResource("Symbol"),Stroke=muted?Brushes.Salmon:Foreground,Stretch=Stretch.Uniform,Width=18,Height=18};
                mute.ToolTip=muted?"Вернуть звук":"Отключить звук";
                AutomationProperties.SetName(mute,mute.ToolTip+" · "+caption);
                slider.Opacity=muted?.5:1;
            }
            Update();
            mute.Click+=(_,_)=>{if(Write(item.Id,null,!muted)){muted=!muted;Update();}};
            slider.ValueChanged+=(_,e)=>{
                int value=(int)Math.Round(e.NewValue);
                pct.Text=value+"%";
                pending[item.Id]=value;
                if(!delay.IsEnabled)delay.Start();
            };
            slider.LostMouseCapture+=(_,_)=>Flush();
            track.Children.Add(mute);track.Children.Add(slider);
            rows.Children.Add(track);
        }
        PanelWindow.EnableTrackDrag(this,body);
        delay.Tick+=(_,_)=>Flush();
        expiry.Tick+=(_,_)=>{
            if(anchor?.Visible()==true){missing=0;return;}
            if(++missing>=2 && !closed && !IsMouseCaptureWithin && !IsMouseOver)Close();
            else if(missing>=20 && !closed && !IsMouseCaptureWithin)Close();
        };
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape)Close();};
        Closed+=(_,_)=>{closed=true;expiry.Stop();Flush();};
    }
    void Flush(){
        delay.Stop();
        foreach(var change in pending)Write(change.Key,change.Value,null);
        pending.Clear();
    }
    bool Write(string id,int? value,bool? mute){
        try{
            if(SessionMixer.Set(output,id,value,mute))return true;
        }catch(Exception e){System.Diagnostics.Debug.WriteLine(e.Message);}
        heading.Visibility=Visibility.Visible;heading.Text="Аудиосеанс недоступен";
        return false;
    }
    static nint KeepMenu(nint hwnd,int message,nint w,nint l,ref bool handled){
        if(message!=0x21)return 0;
        handled=true;
        return 3; // MA_NOACTIVATE: do not steal focus from Explorer.
    }
    internal void Pop(MenuAnchor menu){
        anchor=menu;
        Opacity=0;
        Show();
        var dpi=VisualTreeHelper.GetDpi(this).DpiScaleX;
        Width=menu.Bounds.Width/dpi;
        UpdateLayout();
        var rect=MenuAnchor.Place(menu.Bounds,menu.Work,(int)Math.Ceiling(ActualHeight*dpi));
        if(rect.IsEmpty || !menu.Visible()){Close();return;}
        shell.CornerRadius=rect.Bottom==menu.Bounds.Top?new CornerRadius(8,8,0,0):
            rect.Top==menu.Bounds.Bottom?new CornerRadius(0,0,8,8):
            rect.Left==menu.Bounds.Right?new CornerRadius(0,8,8,0):new CornerRadius(8,0,0,8);
        SetWindowPos(new WindowInteropHelper(this).Handle,-1,rect.X,rect.Y,rect.Width,rect.Height,0x10);
#if !TD_CHECKS
        Opacity=1;
#endif
        expiry.Start();
    }
}