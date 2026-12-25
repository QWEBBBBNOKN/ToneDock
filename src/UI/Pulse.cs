using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;

internal sealed class Envelope
{
    public double Amplitude {get; private set;}
    public double Phase {get; private set;}
    public void Reset() => Amplitude = Phase = 0;
    public void Step(double peak, int percent, bool muted, double seconds)
    {
        double dt = Math.Clamp(seconds, .001, .085);
        // GetPeakValue is pre-fader. Map the volume control and peak to a perceptual range.
        double signal = muted || peak < .00045 ? 0 : Math.Sqrt(Math.Clamp(peak,0,1)*Math.Clamp(percent,0,100)/100);
        double timeConstant = signal > Amplitude ? .045 : .205;
        Amplitude += (signal-Amplitude) * (1-Math.Exp(-dt/timeConstant));
        if (Amplitude < .0015 && signal == 0) Amplitude = 0;
        Phase += dt * (.85 + 3.25*Amplitude);
    }
}

public partial class PanelWindow
{
    static readonly TimeSpan Dormant = TimeSpan.FromMilliseconds(40);
    readonly DispatcherTimer pulse = new(DispatcherPriority.Background){Interval=Dormant};
    readonly Envelope envelope = new();
    Stereo.OutputMeter? meter;
    long lastFrame, lastLevel;
    bool closed;
    static readonly TimeSpan Playing=TimeSpan.FromMilliseconds(14);
    static readonly TimeSpan BackgroundPlayback=TimeSpan.FromMilliseconds(30);
    bool FullRate => IsActive
#if TD_CHECKS
        || testForeground
#endif
        ;
    void AnimateRibbon(bool run)
    {
        TimeSpan next=run?(FullRate?Playing:BackgroundPlayback):(FullRate?Dormant:TimeSpan.FromMilliseconds(60));
        if(pulse.Interval!=next)pulse.Interval=next;
    }
    void SetMeter()
    {
        bool canRun = !previewMode && !closed && IsVisible && WindowState!=WindowState.Minimized &&
            profiles.Pulse && SystemParameters.ClientAreaAnimation;
        bool online=audio!=null && Current?.Data.Connected is >0 && id!=null;
        if (canRun && pulse.IsEnabled && (online?meter?.Device==id:meter==null)) return;
        StopMeter();
        if (!canRun) return;
        try
        {
            if(online)meter = new Stereo.OutputMeter(id!);
            lastLevel = lastFrame = Stopwatch.GetTimestamp();
            pulse.Interval = Dormant;
            pulse.Start();
        }
        catch (Exception ex) { MeterError(ex); }
    }

    void StopMeter()
    {
        AnimateRibbon(false);
        pulse.Stop();
        meter?.Dispose();
        meter=null;
        envelope.Reset();
        Wave.Frame(0,0);
    }

    void MeterError(Exception ex)
    {
        meter?.Dispose();
        meter=null;
        lastFrame=Stopwatch.GetTimestamp();
        pulse.Interval=Dormant;
        pulse.Start();
        Debug.WriteLine(ex.Message);
        PulseToggle.ToolTip="Windows не предоставила индикатор уровня этого выхода.";
    }

    void PulseTick(object? sender, EventArgs args)
    {
        if (!IsVisible || WindowState==WindowState.Minimized)
        {
            StopMeter();
            return;
        }
        try
        {
            long now=Stopwatch.GetTimestamp();
            if (meter!=null && audio!=null && Stopwatch.GetElapsedTime(lastLevel,now).TotalMilliseconds>=175 &&
                !volumeTimer.IsEnabled && !verifyTimer.IsEnabled && !Level.IsMouseCaptureWithin)
            {
                var state=meter.Settings();
                if (state.Percent!=audio.Percent || state.Muted!=audio.Muted)
                    DisplayLevel(audio with { Percent=state.Percent,Muted=state.Muted });
                lastLevel=now;
            }
            double peak=meter==null || audio?.Muted!=false || Level.Value==0 ? 0 : meter.Peak();
#if TD_CHECKS
            if (testPeak!=null)peak=testPeak.Value;
            if (peakSamples<cadence.Length)cadence[peakSamples]=Stopwatch.GetElapsedTime(lastFrame,now).TotalMilliseconds;
            peakSamples++;
            maxPeak=Math.Max(maxPeak,peak);
#endif
            envelope.Step(peak,(int)Level.Value,audio?.Muted!=false,Stopwatch.GetElapsedTime(lastFrame,now).TotalSeconds);
            lastFrame=now;
            Wave.Frame(.19+.045*Math.Sin(envelope.Phase*1.35)+.80*envelope.Amplitude,envelope.Phase);
            AnimateRibbon(envelope.Amplitude>0);
        }
        catch (Exception ex) { MeterError(ex); }
    }

    void ChangePulse(object sender, RoutedEventArgs args)
    {
        try {profiles.Save(pulse:PulseToggle.IsChecked==true);}
        catch(Exception ex){PulseToggle.IsChecked=profiles.Pulse;Error(ex);}
        SetMeter();
    }
}




