using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

public partial class PanelWindow
{
    void EnableTrackDrag()=>EnableTrackDrag(this,Stage);
    static double PointerLevel(double x,double width)
        =>Math.Clamp(Math.Round((x-9)*100/Math.Max(1,width-18)),0,100);

    internal static void EnableTrackDrag(Window owner,FrameworkElement Stage)
    {
        Slider? dragging=null;
        Stage.PreviewMouseDown+=(_,e)=>{
            if(e.ChangedButton!=MouseButton.Left)return;
            for(var obj=e.OriginalSource as Visual;obj!=null && obj!=Stage;obj=VisualTreeHelper.GetParent(obj) as Visual)
            {
                if(obj is not Slider bar || !bar.IsEnabled)continue;
                if(!bar.CaptureMouse())return;
                dragging=bar;
                bar.Focus();
                MovePointer(bar,e);
                e.Handled=true;
                return;
            }
        };
        Stage.PreviewMouseMove+=(_,e)=>{
            if(dragging is not Slider bar)return;
            if(e.LeftButton!=MouseButtonState.Pressed){bar.ReleaseMouseCapture();return;}
            MovePointer(bar,e);
            e.Handled=true;
        };
        Stage.PreviewMouseUp+=(_,e)=>{
            if(dragging is not Slider bar || e.ChangedButton!=MouseButton.Left)return;
            MovePointer(bar,e);
            bar.ReleaseMouseCapture();
            e.Handled=true;
        };
        Stage.AddHandler(Mouse.LostMouseCaptureEvent,new MouseEventHandler((_,e)=>{
            if(e.OriginalSource==dragging)dragging=null;
        }),true);
        owner.Deactivated+=(_,_)=>dragging?.ReleaseMouseCapture();
    }

    static void MovePointer(Slider bar,MouseEventArgs e)
    {
        double x=e.GetPosition(bar).X;
        bar.Value=PointerLevel(x,bar.ActualWidth);
    }
}
