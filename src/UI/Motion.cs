using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

public partial class PanelWindow
{
    readonly DispatcherTimer toastTimer = new() { Interval=TimeSpan.FromSeconds(4) };
    readonly DispatcherTimer savedTimer = new() { Interval=TimeSpan.FromSeconds(2) };
    bool CanAnimate => !previewMode && IsVisible && WindowState!=WindowState.Minimized && SystemParameters.ClientAreaAnimation;

    static DoubleAnimation Tween(double from,double to,int milliseconds)=>new(from,to,TimeSpan.FromMilliseconds(milliseconds))
    {
        EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},
        FillBehavior=FillBehavior.Stop
    };

    void SetupMotion()
    {
        savedTimer.Tick+=(_,_)=>EndSaved();
        toastTimer.Tick+=(_,_)=>HideMessage();
        Stage.AddHandler(ToggleButton.CheckedEvent,new RoutedEventHandler(SwitchMotion));
        Stage.AddHandler(ToggleButton.UncheckedEvent,new RoutedEventHandler(SwitchMotion));
        Stage.AddHandler(Mouse.PreviewMouseDownEvent,new MouseButtonEventHandler(Press),true);
        Tabs.SizeChanged+=(_,_)=>MoveLine(false);
        Stage.Loaded+=(_,_)=>{MoveLine(false);SetMeter();};
        IsVisibleChanged+=(_,_)=>{
            SetMeter();
            if(IsVisible) Enter(Art,4,200);
            else { HideMessage(); EndSaved(); }
        };
        StateChanged+=(_,_)=>{
            MaxGlyph.Data=(Geometry)FindResource(WindowState==WindowState.Maximized?"Restore":"Max");
            MaximizeButton.ToolTip=WindowState==WindowState.Maximized?"Восстановить":"Развернуть";
            Stage.Margin=WindowState==WindowState.Maximized?new Thickness(SystemParameters.WindowResizeBorderThickness.Left+4):new Thickness(0);
            SetMeter();
        };
        PreviewKeyDown+=(_,e)=>{
            if(e.Key==Key.Escape && NoticeBox.IsVisible){HideMessage();e.Handled=true;}
            if(e.Key==Key.F5){Reload(this,new RoutedEventArgs());e.Handled=true;}
            if((Keyboard.Modifiers & ModifierKeys.Control)!=0 && e.Key==Key.Tab)
            {
                RadioButton[] tabs=MixTab.Visibility==Visibility.Visible?[DeviceTab,MixTab,Options]:[DeviceTab,Options];
                int dir=(Keyboard.Modifiers & ModifierKeys.Shift)!=0?tabs.Length-1:1;
                RadioButton key=tabs[(Array.FindIndex(tabs,t=>t.IsChecked==true)+dir)%tabs.Length];
                key.IsChecked=true;
                key.Focus();
                e.Handled=true;
            }
        };
    }

    void Press(object sender,MouseButtonEventArgs e)
    {
        if(!CanAnimate || e.ChangedButton!=MouseButton.Left)return;
        for(var element=e.OriginalSource as Visual; element!=null && element!=Stage; element=VisualTreeHelper.GetParent(element) as Visual)
        {
            if(element is not Button button)continue;
            if(button.Style==FindResource("WindowKey"))return;
            var scale=new ScaleTransform();
            button.RenderTransform=scale;
            double start=button.ActualWidth>160?.986:.94;
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,Tween(start,1,140));
            scale.BeginAnimation(ScaleTransform.ScaleYProperty,Tween(start,1,140));
            return;
        }
    }

    void SwitchMotion(object sender,RoutedEventArgs args)
    {
        if(!CanAnimate || args.OriginalSource is not CheckBox {IsLoaded:true,IsVisible:true} toggle) return;
        if(toggle.Template.FindName("Dot",toggle) is not Ellipse dot)return;
        var move=new TranslateTransform();
        dot.RenderTransform=move;
        move.BeginAnimation(TranslateTransform.XProperty,Tween(toggle.IsChecked==true?-16:16,0,160));
    }

    void Enter(FrameworkElement target,int dy,int ms)
    {
        if(!CanAnimate)return;
        var move=new TranslateTransform();
        target.RenderTransform=move;
        move.BeginAnimation(TranslateTransform.YProperty,Tween(dy,0,ms));
        target.BeginAnimation(OpacityProperty,Tween(.35,1,ms-30));
    }

    void MoveLine(bool animate)
    {
        if(Tabs==null || TabLine==null)return;
        var tab=Options.IsChecked==true?Options:MixTab.IsChecked==true?MixTab:DeviceTab;
        if(tab.ActualWidth<=0)return;
        double x=tab.TranslatePoint(new Point(),Navigation).X;
        double w=tab.ActualWidth;
        double from=TabOffset.X, width=TabLine.Width*TabScale.ScaleX;
        TabScale.BeginAnimation(ScaleTransform.ScaleXProperty,null);
        TabOffset.BeginAnimation(TranslateTransform.XProperty,null);
        TabOffset.X=x;
        TabLine.Width=w;
        if(animate && CanAnimate)
        {
            TabOffset.BeginAnimation(TranslateTransform.XProperty,Tween(from,x,180));
            TabScale.BeginAnimation(ScaleTransform.ScaleXProperty,Tween(width/w,1,180));
        }
    }

    void TabChanged(object sender,RoutedEventArgs e)
    {
        if(Pages==null)return;
        var target=sender==MixTab?MixPage:sender==Options?Prefs:AudioPage;
        AudioPage.Visibility=MixPage.Visibility=Prefs.Visibility=Visibility.Collapsed;
        target.Visibility=Visibility.Visible;
        if(target==MixPage)RefreshSessions();
        Scroll.ScrollToTop();
        MoveLine(true);
        Enter(target,4,180);
    }

    void SavedMotion()
    {
        savedTimer.Stop();
        PinCaption.Text="Профили сохранены";
        PinIcon.Data=(Geometry)FindResource("Check");
        Enter(PinCaption,4,190);
        savedTimer.Start();
    }
    void EndSaved()
    {
        savedTimer.Stop();
        PinCaption.Text="Сохранить профили";
        PinIcon.Data=(Geometry)FindResource("Bookmark");
    }
    void Message(string text,bool important=false)
    {
        Notice.Text=text;
        NoticeBox.Visibility=Visibility.Visible;
        if(!IsVisible)return;
        toastTimer.Stop();
        toastTimer.Interval=TimeSpan.FromSeconds(important?9:3);
        Enter(NoticeBox,7,190);
        toastTimer.Start();
    }
    void HideMessage(){ toastTimer.Stop(); NoticeBox.Visibility=Visibility.Collapsed; }
    void Dismiss(object sender,RoutedEventArgs args)=>HideMessage();
    void MinimizeWindow(object sender,RoutedEventArgs args)=>SystemCommands.MinimizeWindow(this);
    void ResizeWindow(object sender,RoutedEventArgs args)
    {
        if(WindowState==WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }
    void ToTray(object sender,RoutedEventArgs args)=>Close();
}
