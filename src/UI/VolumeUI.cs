using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

public partial class PanelWindow
{
    readonly DispatcherTimer volumeTimer=new(){Interval=TimeSpan.FromMilliseconds(85)};
    readonly DispatcherTimer verifyTimer=new(){Interval=TimeSpan.FromMilliseconds(550)};
    int target;
    string? targetDevice;
    void CancelVolume()
    {
        volumeTimer.Stop();
        verifyTimer.Stop();
        targetDevice=null;
    }
    void QueueVolume(int percent)
    {
        targetDevice=id;
        target=percent;
        Percent.Text=percent.ToString();
        verifyTimer.Stop();
        if(!volumeTimer.IsEnabled)volumeTimer.Start();
    }
    void CommitVolume(object? sender,EventArgs e)
    {
        volumeTimer.Stop();
        if(id==null || id!=targetDevice || previewMode)return;
        try{
            if(Stereo.Access(id,target)==null)throw new Exception("Стереовыход отключён.");
            verifyTimer.Start();
        }catch(Exception ex){ReadAudio();Error(ex);}
    }
    void VerifyVolume(object? sender,EventArgs e)
    {
        if(Level.IsMouseCaptureWithin)return;
        verifyTimer.Stop();
        if(id!=targetDevice)return;
        ReadAudio();
        if(audio==null || Math.Abs(target-audio.Percent)>3)
            Message("Windows не подтвердила громкость. Попробуйте микшер приложений.",true);
        else if(!audio.IsDefault)Message("Windows использует другой выход по умолчанию.");
        else if(audio.Muted)Message("Громкость изменена. Звук по-прежнему отключён.");
    }
    void RefreshSessions()
    {
        if(MixPage.Visibility!=Visibility.Visible || Sessions.IsMouseCaptureWithin)return;
        Sessions.Children.Clear();
        try
        {
            List<SessionMixer.Item> items=previewMode && audio!=null?
              [new("0","Системные звуки",50,false),new("1","Браузер",76,false),new("2","Музыка",64,false),new("3","Видеозвонки",30,true)]:
              id!=null && audio!=null?SessionMixer.List(id):new();
            if(id!=null)foreach(var item in items) AddSession(id,item);
            if(Sessions.Children.Count==0)
            {
                var empty=new StackPanel{Margin=new Thickness(0,74,0,20)};
                empty.Children.Add(Symbol("Sound",44,(Brush)FindResource("Accent")));
                empty.Children.Add(new TextBlock{Text=audio==null?"Стереовыход недоступен":"Здесь пока тихо",Style=(Style)FindResource("Heading"),HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,16,0,6)});
                empty.Children.Add(new TextBlock{Text=audio==null?"Подключите наушники и включите стереозвук.":"Начните воспроизведение в приложении.",Style=(Style)FindResource("Hint"),TextAlignment=TextAlignment.Center});
                Sessions.Children.Add(empty);
            }
        }
        catch(Exception ex){Error(ex);}
    }

    void AddSession(string address,SessionMixer.Item item)
    {
        if(Sessions.Children.Count>0) Sessions.Children.Add(new Border{Height=1,Background=(Brush)FindResource("Rule")});
        var line=new DockPanel{Margin=new Thickness(0,12,0,12)};
        var mute=new Button{Width=40,Height=40,Style=(Style)FindResource("Round"),Margin=new Thickness(0,0,16,0)};
        var controls=new StackPanel();
        var header=new DockPanel();
        var label=new TextBlock{Text=item.Name,FontSize=15,FontWeight=FontWeights.Medium,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=item.Name};
        var percent=new TextBlock{Text=item.Percent+"%",Width=60,TextAlignment=TextAlignment.Right,Foreground=(Brush)FindResource("Muted")};
        percent.Typography.NumeralAlignment=FontNumeralAlignment.Tabular;
        var slider=new Slider{Maximum=100,Value=item.Percent,Margin=new Thickness(-8,0,-8,-4)};
        AutomationProperties.SetName(slider,item.Name);
        bool silent=item.Muted;
        void Status()
        {
            mute.Content=Symbol(silent?"Silent":"Volume",18,(Brush)FindResource(silent?"Muted":"Ink"));
            mute.ToolTip=silent?"Вернуть звук":"Отключить звук";
            AutomationProperties.SetName(mute,mute.ToolTip+" · "+item.Name);
            slider.Opacity=silent?.52:1;
        }
        bool Change(int? value,bool? off)
        {
            if(id!=address)return false;
            try{
                if(previewMode || SessionMixer.Set(address,item.Id,value,off))return true;
                Message("Сеанс завершён. Обновите список.");
            }catch(Exception ex){Error(ex);}
            return false;
        }
        Status();
        mute.Click+=(_,_)=>{if(Change(null,!silent)){silent=!silent;Status();}};
        var throttle=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(70)};
        void Flush()
        {
            if(!throttle.IsEnabled)return;
            throttle.Stop();
            Change((int)Math.Round(slider.Value),null);
        }
        throttle.Tick+=(_,_)=>Flush();
        slider.LostMouseCapture+=(_,_)=>Flush();
        slider.ValueChanged+=(_,e)=>{
            int value=(int)Math.Round(e.NewValue);
            percent.Text=value+"%";
            if(slider.IsMouseCaptured){if(!throttle.IsEnabled)throttle.Start();}
            else Change(value,null);
        };
        DockPanel.SetDock(percent,Dock.Right);
        header.Children.Add(percent);header.Children.Add(label);
        controls.Children.Add(header);controls.Children.Add(slider);
        line.Children.Add(mute);line.Children.Add(controls);
        Sessions.Children.Add(line);
    }
}
