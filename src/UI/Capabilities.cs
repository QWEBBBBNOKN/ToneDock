using System;
using System.Linq;
using System.Windows;

public partial class PanelWindow
{
    static Visibility ShowIf(bool condition)=>condition?Visibility.Visible:Visibility.Collapsed;

    void ShowOutput()
    {
        bool output=audio!=null;
        if(!output && MixTab.IsChecked==true)DeviceTab.IsChecked=true;
        Mixer.Visibility=MixTab.Visibility=ShowIf(output);
        Remember.Visibility=ShowIf(output || (id!=null && Rule.StartVolume.HasValue));
        Reconnect.Visibility=ShowIf(Rows.Children.Count>0 || Remember.Visibility==Visibility.Visible);
    }

    void ShowCapabilities(Bluetooth.Device? device,bool empty)
    {
        bool paired=device!=null;
        bool charge=device?.Charge.HasValue==true;
        ProfileHeading.Text=paired?"Профили Bluetooth":"Подключите наушники";
        OfflineHint.Visibility=ShowIf(device?.Data.Connected==0 && !empty);
        BatteryStatus.Visibility=ChargeRow.Visibility=LowAlert.Visibility=ShowIf(charge);
        Palette.Visibility=ArtworkRow.Visibility=ThemeName.Visibility=Forget.Visibility=AlertsPanel.Visibility=ShowIf(paired);
        Transport.Visibility=ShowIf(paired && Stage.ActualWidth>=895);
        PinButton.Visibility=ShowIf(!empty);
        Reconnect.Visibility=ShowIf(!empty || Remember.Visibility==Visibility.Visible);
        ServiceNotes.Visibility=ShowIf(device?.Other.Count>0);
        if(serviceOwner!=device?.Data.Id || ServiceNotes.Visibility!=Visibility.Visible){
            serviceOwner=device?.Data.Id;
            ServiceList.Visibility=Visibility.Collapsed;
            ServiceNotes.Content="Службы";
        }
        ServiceDetail.Text=device?.Other.Count>0
            ?"Службы Windows, доступные только для просмотра\n"+
             string.Join("\n",device.Other.OrderBy(x=>x).Select(Describe))
            :"";
    }

    string? serviceOwner;
    void ToggleServices(object sender,RoutedEventArgs args){
        bool expand=ServiceList.Visibility!=Visibility.Visible;
        ServiceList.Visibility=ShowIf(expand);
        ServiceNotes.Content=expand?"Скрыть":"Службы";
        if(expand)Scroll.ScrollToEnd();
    }

    static string Describe(Guid uuid)
    {
        if(uuid==Bluetooth.Service("1200"))return "Сведения об устройстве · PnP";
        if(uuid==Bluetooth.Service("1124"))return "Устройство ввода · HID";
        if(uuid==Bluetooth.Service("1101"))return "Последовательный порт · SPP";
        if(uuid==Bluetooth.Service("1203"))return "Общий аудиосервис";
        return uuid.ToString();
    }
}
