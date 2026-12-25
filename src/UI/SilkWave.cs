using System;
using System.Windows;
using System.Windows.Media;

namespace ToneDock.UI;

public sealed class ScaleMarks : FrameworkElement
{
    static readonly Pen Minor = Line(52);
    static readonly Pen Major = Line(144);

    static Pen Line(byte alpha)
    {
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(alpha, 238, 232, 224)), 1);
        pen.Freeze();
        return pen;
    }

    protected override void OnRender(DrawingContext dc)
    {
        for (int i = 0; i <= 40; i++)
        {
            double x = .5 + Math.Round((ActualWidth - 1) * i / 40);
            bool major = i % 10 == 0;
            dc.DrawLine(major ? Major : Minor, new Point(x, 0), new Point(x, major ? 7 : 3));
        }
    }
}

// A single reusable premultiplied surface. Intersecting strands add light instead of
// obscuring each other. Nothing here owns a timer, touches audio or reads a microphone.
public sealed class SilkWave : FrameworkElement
{
    const int Strands=32, Segments=24;
    readonly uint[] colorRamp=new uint[2048];
    readonly double[] intensity=new double[Strands];
    int[] field=Array.Empty<int>();
    uint[] pixels=Array.Empty<uint>();
    System.Windows.Media.Imaging.WriteableBitmap? surface;
    double energy,phase;
    internal bool Compact {get;set;}
    internal int DrawCount {get;private set;}

    public SilkWave()
    {
        SetTint(Color.FromRgb(229,192,140));
        for(int i=0;i<Strands;i++)
        {
            double z=i/(Strands-1d);
            intensity[i]=.32+.68*Math.Pow(.5+.5*Math.Cos((z-.27)*Math.PI*2),1.6);
        }
    }

    internal void SetTint(Color color,Color? highlight=null)
    {
        for(int i=0;i<colorRamp.Length;i++)
        {
            double light=1-Math.Exp(-i/315d);
            double hot=light*light*.57;
            uint alpha=(uint)Math.Round(244*light);
            var other=highlight??color;
            uint Channel(byte a,byte b)
            {
                double c=a+(b-a)*light;
                return (uint)Math.Round(alpha*(c+(255-c)*hot*.68)/255);
            }
            colorRamp[i]=(alpha<<24)|(Channel(color.R,other.R)<<16)|(Channel(color.G,other.G)<<8)|Channel(color.B,other.B);
        }
        if(surface!=null)Paint();
    }

    internal void Frame(double amplitude, double angle)
    {
        amplitude=Math.Clamp(amplitude,0,1);
        if(energy==amplitude && (amplitude==0 || angle==phase))return;
        energy=amplitude;
        phase=angle;
        if(surface!=null)Paint();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w=ActualWidth, h=Math.Min(ActualHeight,ActualWidth*.92);
        if(w<2 || h<2)return;
        double scale=Math.Min(VisualTreeHelper.GetDpi(this).DpiScaleX,920/w);
        int width=Math.Max(4,(int)Math.Ceiling(w*scale));
        int height=Math.Max(8,(int)Math.Ceiling(h*scale));
        if(surface==null || surface.PixelWidth!=width || surface.PixelHeight!=height)
        {
            surface=new(width,height,96,96,PixelFormats.Pbgra32,null);
            field=new int[width*height];
            pixels=new uint[width*height];
        }
        Paint();
        dc.DrawImage(surface,new Rect(0,(ActualHeight-h)*.5,w,h));
    }

    void Paint()
    {
        var bitmap=surface!;
        int w=bitmap.PixelWidth, h=bitmap.PixelHeight;
        double boost=.135+.244*energy;
        double height=h*boost;
        double mid=h*.505;
        double span=Segments/(double)w;
        double alpha=(145+energy*173)*Math.Clamp(w/Math.Max(ActualWidth,1),.85,1.35);
        Span<double> v=stackalloc double[Segments+3];
        Array.Clear(field);
        int first=h-1,last=0;
        for(int line=0;line<Strands;line++)
        {
            double z=line/(Strands-1d)-.5;
            for(int i=-1;i<=Segments+1;i++)
            {
                double x=(double)i/Segments;
                double travel=energy*Math.Sin(phase-5*x+z);
                double drift=energy*Math.Sin(phase*.73+3*x);
                double swell=.69*Math.Sin(12.4*x-.45+2.85*z+1.5*travel)
                           +.32*Math.Sin(22*x+1.95-2*z+drift);
                double fold=.42*Math.Cos(7*x+1.4)*z;
                double mask=Compact?Math.Clamp(x/.18,0,1):1;
                v[i+1]=mid+height*mask*(swell+fold);
            }
            // Hermite interpolation and sub-pixel coverage. Steep folds need a
            // wider vertical footprint to maintain the same optical weight.
            double gain=alpha*intensity[line];
            int xPixel=0;
            for(int i=0;i<Segments;i++)
            {
                double a=v[i+1],b=v[i+2];
                double m0=(b-v[i])*.5, m1=(v[i+3]-a)*.5;
                double c=3*(b-a)-2*m0-m1, d=2*(a-b)+m0+m1;
                int right=(i+1)*w/Segments;
                for(;xPixel<right;xPixel++)
                {
                    double t=xPixel*span-i;
                    double pos=a+t*(m0+t*(c+t*d));
                    int y=(int)pos;
                    if(y<2 || y>=h-3)continue;
                    first=Math.Min(first,y);
                    last=Math.Max(last,y);
                    double slope=(m0+t*(2*c+3*t*d))*span;
                    double radius=Math.Clamp(Math.Sqrt(1.0+slope*slope),1.05,2.95);
                    double strength=gain;
                    if(Compact && xPixel<.17*w)strength*=xPixel/(.17*w);
                    int index=y*w+xPixel;
                    double f=pos-y;
                    double falloff=strength/radius;
                    field[index]+=(int)(strength-f*falloff);
                    field[index+w]+=(int)(strength-(1-f)*falloff);
                    field[index-w]+=Math.Max(0,(int)(strength-(1+f)*falloff));
                    field[index+w*2]+=Math.Max(0,(int)(strength-(2-f)*falloff));
                    if(radius>2)
                    {
                        field[index-w*2]+=Math.Max(0,(int)(strength-(2+f)*falloff));
                        field[index+w*3]+=Math.Max(0,(int)(strength-(3-f)*falloff));
                    }
                }
            }
        }
        int begin=Math.Max(0,first-2)*w;
        int end=Math.Min(h,last+4)*w;
        Array.Clear(pixels);
        for(int j=begin;j<end;j++)
            pixels[j]=colorRamp[Math.Min(field[j],colorRamp.Length-1)];
        bitmap.WritePixels(new Int32Rect(0,0,w,h),pixels,w*4,0);
        DrawCount++;
    }
}
