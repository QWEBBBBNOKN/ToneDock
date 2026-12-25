using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;


public partial class PanelWindow
{
    // Keep indexes compatible with themes from the previous release.
    static readonly (string Name,string Light,string Metal)[] Finishes = [
        ("Шампань", "#F5DCB9","#DCB37D"),
        ("Селадон", "#D1E9DD","#8FBCAA"),
        ("Сталь", "#D8E6FA","#8EADC9"),
        ("Аметист", "#E1D9F6","#AC9DCB"),
        ("Розовое золото", "#F2D3C9","#D49B91"),
        ("Платина", "#F6F5EE","#ACAFB4"),
        ("Закат", "#FFD28C","#FF789C"),
        ("Аврора", "#83FFE1","#9491FF"),
        ("Манго", "#FFF19C","#FF9655"),
        ("Лазурь", "#81F6FF","#6C9AFF"),
        ("Киви", "#DEFF86","#58DCB8"),
        ("Орхидея", "#FFABE6","#B387FF")
    ];
    Bluetooth.Device? Current=>Devices.SelectedItem as Bluetooth.Device;
    Profiles.Rule Rule=>profiles.Rules.GetValueOrDefault(id!)??new(Current!.Data.Label,new());
    bool previewMode,reading;
    Stereo.Level? audio;


    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);

    void Setup(bool preview)
    {
        previewMode=preview;
        Threshold.ItemsSource=new[]{"10%","15%","20%","25%","30%"};
        volumeTimer.Tick+=CommitVolume;
        verifyTimer.Tick+=VerifyVolume;
        pulse.Tick+=PulseTick;
        PulseToggle.IsChecked=profiles.Pulse;
        SourceInitialized+=(_,_)=>{
            int dark=1, corner=2;
            var hwnd = new WindowInteropHelper(this).Handle;
            DwmSetWindowAttribute(hwnd,20,ref dark,4);
            DwmSetWindowAttribute(hwnd,33,ref corner,4);
        };
        ArtworkPicker.ItemsSource=new[]{"Авто","Полноразмерные","Накладные","Вкладыши / TWS","Только волна"};
        for(int i=0;i<Finishes.Length;i++)
        {
            int index=i;
            var button=new Button{
                Height=28,Padding=new Thickness(0),Margin=new Thickness(4),Background=Metal(i),
                Foreground=Brushes.Black,ToolTip=Finishes[i].Name
            };
            AutomationProperties.SetName(button,Finishes[i].Name);
            button.Click+=(_,_)=>{if(id!=null && SaveRule(Rule with{Theme=index})) Theme();};
            Palette.Children.Add(button);
        }
        SetupMotion();
        EnableTrackDrag();
    }

    static Color ColorOf(string value)=>(Color)ColorConverter.ConvertFromString(value);
    static LinearGradientBrush Metal(int index)
    {
        var b=new LinearGradientBrush(ColorOf(Finishes[index].Light),ColorOf(Finishes[index].Metal),30);
        b.Freeze();
        return b;
    }

    int finishIndex=-1;
    void Theme()
    {
        int index=id==null?0:Rule.Theme;
        if(index<0 || index>=Finishes.Length)
            index=id==null?0:1+(int)(Convert.ToUInt64(id,16)%(ulong)(Finishes.Length-1));
        if(finishIndex==index)return;
        finishIndex=index;
        var finish=Finishes[index];
        var accent=ColorOf(finish.Metal);
        var light=ColorOf(finish.Light);
        var ink=Color.FromRgb((byte)((light.R+accent.R)/2),(byte)((light.G+accent.G)/2),(byte)((light.B+accent.B)/2));
        Resources["Accent"]=Resources["Alloy"]=new SolidColorBrush(ink);
        Wave.SetTint(accent,light);
        ThemeName.Text=finish.Name;
        for(int i=0;i<Finishes.Length;i++)
        {
            var button=(Button)Palette.Children[i];
            button.Content=i==index?Symbol("Check",18,Brushes.Black):null;
            AutomationProperties.SetHelpText(button,i==index?"Текущая тема":"Выбрать тему");
        }
    }

    bool SaveRule(Profiles.Rule rule)
    {
        if(id==null)return false;
        try{profiles.Save(id,rule);Forget.IsEnabled=true;return true;}
        catch(Exception ex){Error(ex);return false;}
    }

    // 0 = automatic, 1..3 = stored illustration. Hidden uses the legacy Artwork flag.
    static int DetectArtwork(string label)
    {
        string name=new string(label.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        if(name.Contains("AIRPODSMAX"))return 1;
        if(name.Contains("ONEAR") || name.Contains("LIVE400BT") || name.Contains("LIVE460NC") ||
           name.Contains("TUNE500BT") || name.Contains("TUNE510BT") || name.Contains("TUNE520BT") ||
           name.Contains("BEATSSOLO") || name.Contains("WHCH520") || name.Contains("WHCH510"))return 2;
        if(name.Contains("BUDS") || name.Contains("AIRPODS") || name.Contains("TWS") ||
           name.Contains("INEAR") || name.Contains("WF1000X") || name.Contains("EARPODS"))return 3;
        return 1;
    }

    int shownArtwork;
    bool syncingArtwork;
    void ShowArtwork()
    {
        var rule=id==null?null:Rule;
        int choice=rule?.Artwork==false?4:rule?.ArtworkType is >=1 and <=3?rule.ArtworkType:0;
        syncingArtwork=true;
        try {ArtworkPicker.SelectedIndex=choice;}
        finally {syncingArtwork=false;}
        int kind=id==null || choice==4?0:choice==0?DetectArtwork(Current!.Data.Label):choice;
        if(kind==shownArtwork)return;
        if(kind==0)Headphones.Source=null;
        else
        {
            string file=kind switch{2=>"OnEar",3=>"Earbuds",_=>"Headphones"};
            var image=new BitmapImage();
            image.BeginInit();
            image.UriSource=new Uri($"pack://application:,,,/Assets/{file}.png");
            image.DecodePixelWidth=684;
            image.CacheOption=BitmapCacheOption.OnLoad;
            image.EndInit();
            image.Freeze();
            Headphones.Source=image;
            Headphones.RenderTransform=kind==1?new RotateTransform(10):Transform.Identity;
        }
        shownArtwork=kind;
    }

    void ArtworkChanged(object sender,SelectionChangedEventArgs e)
    {
        int choice=ArtworkPicker.SelectedIndex;
        if(syncingArtwork || id==null || choice<0)return;
        SaveRule(Rule with{Artwork=choice!=4,ArtworkType=choice==4?Rule.ArtworkType:choice});
        ShowArtwork();
        UpdatePreferences();
    }

    void Preference(object sender,RoutedEventArgs e)
    {
        if(id==null)return;
        var next=Rule;
        if(sender==LowAlert)next=next with{LowAlert=LowAlert.IsChecked==true};
        if(sender==Follow) next=next with{Follow=Follow.IsChecked==true};
        if(sender==Notify) next=next with{Notify=Notify.IsChecked==true};
        if(sender==Remember && Current?.Data.Connected!=0)host?.RememberConnection(id);
        if(sender==Remember)next=next with{StartVolume=Remember.IsChecked==true?(int)Level.Value:null};
        SaveRule(next);
        UpdatePreferences();
    }

    void UpdatePreferences()
    {
        ShowOutput();
        ChargePreferences();
        Notify.IsEnabled=Palette.IsEnabled=id!=null;
        double alpha=id==null || !Rule.Artwork ? 0 : Current?.Data.Connected is >0 ? 1 : .45;
        if(Headphones.Opacity!=alpha)
        {
            double before=Headphones.Opacity;
            Headphones.Opacity=alpha;
            if(CanAnimate)Headphones.BeginAnimation(OpacityProperty,Tween(before,alpha,320));
        }
        Follow.IsChecked=id!=null && Rule.Follow;
        Notify.IsChecked=id!=null && Rule.Notify;
        var start=id==null?null:Rule.StartVolume;
        Remember.IsChecked=start!=null;
        Remember.IsEnabled=start!=null || audio!=null;
        Remember.Content=start!=null?$"Громкость при подключении  ·  {start}%":"Запомнить громкость";
        Follow.Content=profiles.Auto?"Применять профили автоматически":"Автоприменение отключено в настройках";
        Follow.IsEnabled=id!=null && profiles.Auto;
    }

    void PinProfiles(object sender,RoutedEventArgs e)
    {
        if(id==null || Current==null || busy)return;
        var choices=new Dictionary<string,bool>(Rule.Choices);
        foreach(var code in Current.Known)choices.TryAdd(code,Current.On.Contains(code));
        if(SaveRule(Rule with{Choices=choices})) SavedMotion();
    }

    void DisplayLevel(Stereo.Level? state)
    {
        reading=true;
        try
        {
            audio=state;
            Mixer.IsEnabled=audio!=null;
            Level.Value=audio?.Percent??0;
            Percent.Text=audio==null?"—":audio.Percent.ToString();
            Unit.Visibility=audio==null?Visibility.Hidden:Visibility.Visible;
            MuteIcon.Data=(Geometry)FindResource(audio?.Muted==true?"Silent":"Volume");
            Mute.ToolTip=audio?.Muted==true?"Вернуть звук":"Отключить звук";
            AutomationProperties.SetName(Mute,(string)Mute.ToolTip);
            Mute.Foreground=audio?.Muted==true?Brushes.Salmon:(Brush)FindResource("Ink");
            Mixer.ToolTip=audio==null?"Стереовыход недоступен":null;
            LevelCaption.Text=audio==null?"Нет стереовыхода":audio.Muted?"Звук выключен":"Громкость";
        }
        finally{reading=false;}
    }

    void ReadAudio(int? set=null,bool? muted=null)
    {
        if((Level.IsMouseCaptureWithin || volumeTimer.IsEnabled || verifyTimer.IsEnabled) && set==null && muted==null)return;
        try
        {
            if(previewMode)DisplayLevel(id==null || Current?.Data.Connected==0 || Current?.On.Contains("110b")!=true?null:new(64,muted??false));
            else DisplayLevel(id!=null && Current?.Data.Connected!=0?Stereo.Access(id,set,muted):null);
        }
        catch(Exception ex){DisplayLevel(null);Error(ex);}
        UpdatePreferences();
        SetMeter();
    }

    void VolumeChanged(object sender,RoutedPropertyChangedEventArgs<double> e)
    {
        if(!reading && audio!=null && id!=null)QueueVolume((int)Math.Round(e.NewValue));
    }
    void MuteClick(object? sender,EventArgs e)
    {
        if(!IsVisible)ReadAudio();
        if(audio!=null)ReadAudio(muted:!audio.Muted);
    }
}



