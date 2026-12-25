using System;
using System.IO;
using System.Diagnostics;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public partial class PanelWindow
{
    // Offline demonstration only. Synthesize a short stereo loop and use its actual
    // peak envelope with the same renderer as the desktop window. No system audio I/O.
    internal static int Demo(string encoder)
    {
        const int width=974,height=680,rate=48000,fps=60,seconds=11,period=rate/fps;
        var view=new PanelWindow();
        var selected=view.Current!;
        view.UpdateDevices([selected with {Charge=null}]);
        var picture=Preview.Prepare(view,width,height);
        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        var bytes=new byte[width*height*4];
        var env=new Envelope();
        var wav=Path.GetFullPath("obj/preview.wav");
        var peaks=new double[seconds*fps];
        var levels=new int[seconds*fps];
        const double beat=.6, gap=.42;
        static double Rise(double x)
        {
            x=Math.Clamp(x,0,1);
            return x*x*(3-2*x);
        }
        static double S(double cycles)=>Math.Sin(2*Math.PI*cycles);
        static double Note(double n)=>440*Math.Pow(2,(n-69)/12);
        int[][] chords=[[50,57,61,64,69],[45,52,56,59,64],[49,56,59,64,68],[47,54,57,61,66]];
        int[] pattern=[3,-1,2,4,-1,2,1,-1, 2,-1,1,3,-1,-1,2,-1];
        var random=new Random(13);
        double previous=0;
        var left=new double[rate*seconds];
        var right=new double[left.Length];
        using(var audioFile=new BinaryWriter(File.Create(wav)))
        {
            audioFile.Write("RIFF"u8);audioFile.Write(36+4*left.Length);audioFile.Write("WAVEfmt "u8);
            audioFile.Write(16);audioFile.Write((short)1);audioFile.Write((short)2);
            audioFile.Write(rate);audioFile.Write(4*rate);audioFile.Write((short)4);audioFile.Write((short)16);
            audioFile.Write("data"u8);audioFile.Write(4*left.Length);
            for(int i=0;i<left.Length;i++)
            {
                double time=(double)i/rate;
                double t=time-gap;
                int index=i/period;
                int level=(int)Math.Round(34+45*Rise((t-1.6)/1.45)-57*Rise((t-5.0)/.9)+35*Rise((t-6.65)/1.3));
                levels[index]=level;
                if(t>=0)
                {
                    int bar=Math.Min((int)(t/(4*beat)),3);
                    int[] chord=chords[bar];
                    double tb=t-4*beat*bar;
                    double k=t%beat;
                    double drums=(.70*S(k*51+2.6*(1-Math.Exp(-44*k)))+.2*S(k*98))*Math.Exp(-14*k)*Rise(k/.002);
                    double noise=random.NextDouble()-.5;
                    double hat=(noise-previous)*Math.Exp(-45*((k+beat/2)%beat))*.16;
                    previous=noise;
                    double bass=.27*S((t%(2*beat))*Note(chord[0]-12))*Math.Exp(-3*k)*Rise(k/.04)*Rise((beat-k)/.065);
                    double harmonyL=0,harmonyR=0;
                    foreach(int n in chord)
                    {
                        double tail=Math.Exp(-.84*tb)*Rise(tb/.15)*Rise((beat*4-tb)/.35);
                        harmonyL+=.068*S(tb*Note(n))*tail;
                        harmonyR+=.068*S(tb*Note(n)*1.002)*tail;
                    }
                    int sixteenth=(int)Math.Floor(t/(beat/4));
                    double pluck=0;
                    for(int j=0;j<=5 && j<=sixteenth;j++)
                    {
                        int slot=sixteenth-j;
                        if(slot>=64)continue;
                        int pos=pattern[slot%pattern.Length];
                        if(pos<0)continue;
                        double since=t-slot*beat/4;
                        double f=Note(chords[slot/16][pos]+12);
                        pluck+=.135*(S(f*since+.12*S(f*2*since))+.22*S(f*2*since))*Math.Exp(-8*since)*Rise(since/.004);
                    }
                    double dry=tb<beat*4?drums+hat+bass:0;
                    int delay=(int)(rate*.445);
                    left[i]=Math.Tanh(dry+harmonyL+pluck+(i>delay?.155*right[i-delay]:0));
                    right[i]=Math.Tanh(dry+harmonyR+.86*pluck+(i>delay?.16*left[i-delay]:0));
                }
                double fade=Rise((seconds-time-1.05)/1.05);
                peaks[index]=Math.Max(peaks[index],Math.Max(Math.Abs(left[i]),Math.Abs(right[i]))*fade);
                double scalar=level*.01*fade*30000;
                audioFile.Write((short)(left[i]*scalar));
                audioFile.Write((short)(right[i]*scalar));
            }
        }
        var start=new ProcessStartInfo(encoder){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardInput=true};
        foreach(string arg in new[]{"-y","-v","error","-f","rawvideo","-pix_fmt","bgra","-s",$"{width}x{height}","-r",fps.ToString(),"-i","pipe:0","-i",wav,"-c:v","libx264","-preset","veryfast","-crf","15","-pix_fmt","yuv420p","-c:a","aac","-b:a","160k","-movflags","+faststart","ToneDock-demo.mp4"})start.ArgumentList.Add(arg);
        using var output=Process.Start(start)!;
        using(var pipe=output.StandardInput.BaseStream)
        {
            for(int i=0;i<peaks.Length;i++)
            {
                env.Step(peaks[i],levels[i],false,1d/fps);
                view.Wave.Frame(.19+.045*Math.Sin(env.Phase*1.35)+.8*env.Amplitude,env.Phase);
                if(i==0 || levels[i]!=levels[i-1])view.DisplayLevel(new(levels[i],false));
                picture.UpdateLayout();
                bitmap.Clear();
                bitmap.Render(picture);
                bitmap.CopyPixels(bytes,width*4,0);
                pipe.Write(bytes);
            }
        }
        output.WaitForExit();
        return output.ExitCode;
    }
}


