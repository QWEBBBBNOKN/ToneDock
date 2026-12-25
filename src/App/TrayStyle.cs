using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Drawing;
using Forms=System.Windows.Forms;

internal sealed partial class DesktopHost
{
    static Icon TrayIcon()=>new(typeof(DesktopHost).Assembly.GetManifestResourceStream("ToneDock.Tray.ico")!,32,32);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    internal static Icon NumberIcon(int percent){
        using var bitmap=new Bitmap(32,32);
        using var g=Graphics.FromImage(bitmap);
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.Clear(percent<=20?Color.FromArgb(255,154,109):Color.FromArgb(239,210,166));
        using var font=new Font("Arial",percent==100?16:21, System.Drawing.FontStyle.Bold,GraphicsUnit.Pixel);
        using var format=new StringFormat(StringFormat.GenericTypographic){Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
        g.DrawString(percent.ToString(),font,Brushes.Black,new RectangleF(0,0,32,32),format);
        var handle=bitmap.GetHicon();
        try{return (Icon)System.Drawing.Icon.FromHandle(handle).Clone();}
        finally{DestroyIcon(handle);}
    }
    void ShowCharge(Bluetooth.Device? d){
        var charge=d?.Charge;
        var name=d?.Data.Label??"Bluetooth";
        var label=d==null?"Нет устройств":d.Data.Connected==0?"Не подключено":charge==null?"Подключено":$"{charge}%";
        muteItem.Available=d?.Data.Connected is >0 && d.On.Contains("110b");
        string text="ToneDock · "+label+" · "+name;
        text=text[..Math.Min(text.Length,63)];
        if(tray.Text!=text){batteryItem.Text=name+"  ·  "+label;tray.Text=text;}
        if(shownCharge==charge)return;
        var old=tray.Icon;
        tray.Icon=charge.HasValue?NumberIcon(charge.Value):TrayIcon();
        old?.Dispose();
        shownCharge=charge;
    }
    void CheckCharge(Bluetooth.Device device){
        var key=device.Data.Id;
        var rule=Store.Rules.GetValueOrDefault(key);
        if(warnings.ShouldNotify(key,device.Charge,rule?.LowAlert??true,rule?.Threshold??20))
            tray?.ShowBalloonTip(7000,"Низкий заряд · "+device.Data.Label,$"Осталось {device.Charge} %. Подключите наушники к зарядке.",Forms.ToolTipIcon.Warning);
    }
    sealed class NightMenu : Forms.ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground=>Color.FromArgb(30,30,31);
        public override Color MenuBorder=>Color.FromArgb(64,63,64);
        public override Color MenuItemSelected=>Color.FromArgb(57,53,49);
        public override Color MenuItemBorder=>Color.FromArgb(74,65,58);
        public override Color SeparatorLight=>Color.FromArgb(30,30,31);
        public override Color SeparatorDark=>Color.FromArgb(66,63,60);
    }

    readonly Forms.ToolStripMenuItem muteItem=new("Отключить / вернуть звук"){Available=false};
    Forms.ContextMenuStrip TrayMenu()
    {
        var menu=new Forms.ContextMenuStrip{
            ShowImageMargin=false,ForeColor=Color.FromArgb(243,241,239),
            Renderer=new Forms.ToolStripProfessionalRenderer(new NightMenu()){RoundedEdges=false},
            Padding=new Forms.Padding(3)
        };
        batteryItem.ForeColor=Color.FromArgb(230,201,158);
        batteryItem.Enabled=true;
        batteryItem.Click+=(_,_)=>Open();
        menu.Items.Add(batteryItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Открыть ToneDock",null,(_,_)=>Open());
        muteItem.Click+=MuteClick;
        menu.Items.Add(muteItem);
        menu.Items.Add("Звук Windows",null,(_,_)=>Launch("ms-settings:sound"));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Выйти",null,(_,_)=>ExitApp());
        foreach(Forms.ToolStripItem item in menu.Items)
            if(item is Forms.ToolStripMenuItem)item.Padding=new Forms.Padding(10,6,12,6);
        return menu;
    }
}

