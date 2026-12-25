using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal static class Preview
{
    internal static void Save(FrameworkElement frame,string file,int width,int height,double scale=1)
    {
        frame.UpdateLayout();
        var bitmap=new RenderTargetBitmap((int)Math.Round(width*scale),(int)Math.Round(height*scale),96*scale,96*scale,PixelFormats.Pbgra32);
        bitmap.Render(frame);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output=File.Create(file);
        encoder.Save(output);
    }

    internal static Border Prepare(PanelWindow view,int width,int height)
    {
        var root=view.Stage;
        view.Content=null;
        root.Resources=view.Resources;
        TextElement.SetFontSize(root,14);
        TextElement.SetFontFamily(root,view.FontFamily);
        TextElement.SetForeground(root,view.Foreground);
        var frame=new Border{Background=view.Background,Child=root,UseLayoutRounding=true,SnapsToDevicePixels=true};
        TextOptions.SetTextRenderingMode(frame,TextRenderingMode.ClearType);
        view.Adapt(width,height);
        frame.Measure(new Size(width,height));
        frame.Arrange(new Rect(0,0,width,height));
        frame.UpdateLayout();
        return frame;
    }

    public static int Run(string[] args)
    {
        bool Has(string key)=>Array.IndexOf(args,key)>=0;
        string Read(string key,string fallback)
        {
            int idx=Array.IndexOf(args,key);
            return idx<0 || idx+1>=args.Length?fallback:args[idx+1];
        }
        int width=int.Parse(Read("--width","974")),height=int.Parse(Read("--height","680"));
        var view=new PanelWindow();
        if(Has("--options"))view.Options.IsChecked=true;
        if(Has("--mix"))view.MixTab.IsChecked=true;
        if(Has("--empty"))view.UpdateDevices(new());
        if(Has("--bare"))view.Headphones.Visibility=Visibility.Hidden;
        if(Has("--missing") && view.Devices.SelectedItem is Bluetooth.Device d)view.UpdateDevices([d with { Charge=null }]);
        if(Has("--services") && view.Devices.SelectedItem is Bluetooth.Device device)
            view.UpdateDevices([device with {Other=[Bluetooth.Service("1200")]}]);
        bool playing=Has("--music");
        if(playing)view.Wave.Frame(.64,3.8);
        var frame=Prepare(view,width,height);
        var file=Read("--out",Has("--options")?"settings.png":Has("--mix")?"mixer.png":"preview.png");
        Save(frame,file,width,height);
        Console.WriteLine($"{file} · {width}x{height}, {view.Scroll.ScrollableHeight:0} scroll, {view.TabLine.Width} tab, {view.Wave.DrawCount} renders");
        return 0;
    }
}


