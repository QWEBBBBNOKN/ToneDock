using System;
using System.Windows.Controls;

public partial class PanelWindow
{
    bool updatingThreshold;
    void ShowCharge(Bluetooth.Device? d){
        int? charge=d?.Charge;
        Gauge.Opacity=charge==null?.55:1;
        ChargeFill.Width=(charge??0)*.16;
        BatteryText.Text=charge==null?"—":$"{charge}%";
        BatteryText.ToolTip=charge==null?"Windows не передаёт заряд. Некоторые модели передают его только через Hands-Free.":"Последнее значение от Windows";
        BatteryStatus.ToolTip=BatteryText.ToolTip;
    }
    void ThresholdChanged(object sender,SelectionChangedEventArgs e){
        if(updatingThreshold || id==null || Threshold.SelectedIndex<0)return;
        SaveRule(Rule with{Threshold=10+Threshold.SelectedIndex*5});
        UpdatePreferences();
    }
    void ChargePreferences(){
        updatingThreshold=true;
        LowAlert.IsEnabled=id!=null;
        LowAlert.IsChecked=id!=null && Rule.LowAlert;
        Threshold.IsEnabled=LowAlert.IsChecked==true;
        Threshold.SelectedIndex=id==null?2:Math.Clamp((Rule.Threshold-10)/5,0,4);
        updatingThreshold=false;
    }
}




