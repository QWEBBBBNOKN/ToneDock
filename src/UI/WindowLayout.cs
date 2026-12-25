using System;
using System.Windows;
using System.Windows.Controls;

public partial class PanelWindow
{
    // One instance of each control keeps bindings, focus and audio state across breakpoints.
    void LayoutChanged(object sender,SizeChangedEventArgs args)=>Adapt(args.NewSize.Width,args.NewSize.Height);
    internal void Adapt(double width,double height)
    {
        bool narrow=width<826;
        bool shortWindow=height<606;
        double heroHeight=Math.Clamp(height*.36,202,280);
        double zoom=narrow?1:Math.Clamp(Math.Min(width/1070,height/730),1,1.30);
        double inset=narrow || width<920?24:32;
        double deckPad=narrow?inset:Math.Max(inset,Math.Min(104,4*Math.Round((width*.22-316)/4)));
        double padTop=narrow?16:4*Math.Round(Math.Clamp((height/zoom-644)*.25+16,20,80)/4);
        Headphones.MaxHeight=Math.Clamp(width*.36,330,640);
        ConsoleArea.LayoutTransform=new System.Windows.Media.ScaleTransform(zoom,zoom);
        var bounds=System.Windows.Media.Transform.Identity;
        Mixer.LayoutTransform=Brand.LayoutTransform=zoom==1?bounds:new System.Windows.Media.ScaleTransform(zoom,zoom);
        Wave.Compact=narrow;
        double displayFont=narrow?Math.Clamp(width*.043,18,26):Math.Clamp(width*.033,26,38);
        DeckWidth.Width=narrow?new GridLength(1,GridUnitType.Star):new GridLength(44,GridUnitType.Star);
        PageWidth.Width=narrow?new GridLength(0):new GridLength(56,GridUnitType.Star);
        DeckHeight.Height=narrow?new GridLength(heroHeight):new GridLength(1,GridUnitType.Star);
        PageHeight.Height=narrow?new GridLength(1,GridUnitType.Star):new GridLength(0);
        Grid.SetRow(ConsoleArea,narrow?1:0);
        Grid.SetColumn(ConsoleArea,narrow?0:1);
        Seam.Visibility=narrow?Visibility.Collapsed:Visibility.Visible;
        NavHeight.Height=new GridLength(narrow?52:64);
        Navigation.Margin=new Thickness(inset,0,0,0);
        Pages.Margin=new Thickness(inset,padTop,inset,24);
        Brand.Margin=new Thickness(deckPad,0,narrow?144:deckPad-8,0);
        Brand.Height=narrow?52:64;
        Identity.Margin=narrow?new Thickness(inset,60,width*.41,0):new Thickness(deckPad,shortWindow?64:Math.Clamp(88*zoom+padTop-24,84,160),deckPad-8,0);
        Devices.FontSize=displayFont*.79;
        Art.Margin=narrow?new Thickness(width*.54,44,0,0):
            new Thickness(0,shortWindow?128:160*zoom+Math.Max(0,padTop-24),0,shortWindow?120:160*zoom);
        Headphones.Margin=narrow?new Thickness(0,8,0,16):new Thickness(0,16,0,16);
        Mixer.Margin=narrow?new Thickness(inset,0,width*.48,16):new Thickness(deckPad,0,deckPad,shortWindow?20:32*zoom);
        Transport.Visibility=narrow || width<895 || Current==null?Visibility.Collapsed:Visibility.Visible;
        LevelCaption.Visibility=narrow?Visibility.Collapsed:Visibility.Visible;
        MeterReadout.Margin=narrow?new Thickness(-1,0,0,-1):new Thickness(-3,-7,0,-2);
        Percent.FontSize=narrow?26:shortWindow?38:54;
        Unit.FontSize=narrow?16:shortWindow?21:25;
        Unit.Margin=new Thickness(4,0,0,narrow?4:shortWindow?8:13);
        Mute.Width=Mute.Height=narrow?32:shortWindow?40:48;
        MuteIcon.RenderTransformOrigin=new Point(.5,.5);
        var scale=narrow?.7:1;
        MuteIcon.RenderTransform=new System.Windows.Media.ScaleTransform(scale,scale);
        Marks.Visibility=narrow?Visibility.Collapsed:Visibility.Visible;
        TitleKeys.Margin=new Thickness(0,narrow?8:12,8,0);
        DeviceTab.Margin=MixTab.Margin=new Thickness(0,0,width<906&&!narrow?16:24,0);
        DeviceTab.FontSize=MixTab.FontSize=Options.FontSize=width<906&&!narrow?14:15;
        MoveLine(false);
    }
}

