using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Drawing;
using System.Windows.Forms;

internal sealed class MenuAnchor
{
    [StructLayout(LayoutKind.Sequential)] struct Box {public int L,T,R,B;}
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] static extern nint GetAncestor(nint window,uint flag);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint window,out Box box);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window,out int pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(nint window,StringBuilder name,int max);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint window,int attr,out Box rect,int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint window,int attr,out int value,int size);
    readonly nint handle;
    readonly Rectangle original;
    readonly Point probe;
    internal readonly Rectangle Work,Bounds;
    MenuAnchor(nint h,Rectangle raw,Rectangle bounds,Rectangle work,Point point){
        handle=h;original=raw;Bounds=bounds;Work=work;probe=point;
    }
    static nint Root(Point point)=>GetAncestor(WindowFromPoint(point),2);
    static Rectangle Read(nint h){
        if(!IsWindowVisible(h) || DwmGetWindowAttribute(h,14,out int cloaked,4)==0 && cloaked!=0)return Rectangle.Empty;
        if(DwmGetWindowAttribute(h,9,out Box b,16)!=0 && !GetWindowRect(h,out b))return Rectangle.Empty;
        return Rectangle.FromLTRB(b.L,b.T,b.R,b.B);
    }
#if TD_CHECKS
    internal static MenuAnchor? Mock;
    internal static MenuAnchor Simulate(Rectangle menu,Rectangle work)=>new(0,menu,menu,work,default);
#endif
    internal bool Visible(){
#if TD_CHECKS
        if(handle==0)return this==Mock;
#endif
        return Read(handle)==original && Root(probe)==handle;
    }
    internal static MenuAnchor? Find(TaskbarVolume.Pt click){
#if TD_CHECKS
        if(Mock!=null)return Mock;
#endif
        var work=Screen.FromPoint(new Point(click.X,click.Y)).WorkingArea;
        bool bottom=click.Y>work.Top+work.Height/2;
        var pt=new Point(click.X,bottom?work.Bottom-40:work.Top+40);
        nint h=Root(pt);
        if(h==0)return null;
        GetWindowThreadProcessId(h,out int pid);
        if(pid==0 || pid==Environment.ProcessId)return null;
        try{
            using var proc=Process.GetProcessById(pid);
            if(proc.ProcessName.ToLowerInvariant() is not ("explorer" or "shellexperiencehost" or "shellhost" or "startmenuexperiencehost"))return null;
        }catch(Exception){return null;}
        var name=new StringBuilder(100);
        GetClassName(h,name,100);
        if(name.ToString() is "CabinetWClass" or "Progman" or "WorkerW" or "TaskListThumbnailWnd" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")return null;
        var box=Read(h);
        if(!box.Contains(pt))return null;
        // Transparent shell hosts can exceed the hit-tested area of the flyout.
        int Edge(int start,int end,bool horizontal){
            while(Math.Abs(start-end)>1){
                int m=(start+end)/2;
                if(Root(horizontal?new Point(m,pt.Y):new Point(pt.X,m))==h)start=m;
                else end=m;
            }
            return start;
        }
        var actual=Rectangle.FromLTRB(Edge(pt.X,box.Left-1,true),Edge(pt.Y,box.Top-1,false),
            Edge(pt.X,box.Right,true)+1,Edge(pt.Y,box.Bottom,false)+1);
        if(actual.Width<140 || actual.Width>Math.Min(1060,work.Width*.84) || actual.Height<55)return null;
        return new(h,box,actual,work,pt);
    }

    internal static Rectangle Place(Rectangle menu,Rectangle work,int height){
        if(menu.Top-height>=work.Top)return new(menu.Left,menu.Top-height,menu.Width,height);
        if(menu.Bottom+height<=work.Bottom)return new(menu.Left,menu.Bottom,menu.Width,height);
        int x=menu.Right+menu.Width<=work.Right?menu.Right:menu.Left-menu.Width;
        if(x<work.Left)return Rectangle.Empty;
        return new(x,Math.Clamp(menu.Bottom-height,work.Top,work.Bottom-height),menu.Width,height);
    }
}
