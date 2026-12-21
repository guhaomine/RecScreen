using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Point=System.Drawing.Point;




using Forms=System.Windows.Forms;
using Rectangle=System.Drawing.Rectangle;

namespace RecScreen {
    internal sealed class TargetWindow {
        internal IntPtr Handle;
        internal string Title;
        internal uint Id;
        [StructLayout(LayoutKind.Sequential)]
        struct Bounds { public int Left,Top,Right,Bottom; }
        delegate bool EnumProc(IntPtr h,IntPtr arg);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc,IntPtr data);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int cmd);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Bounds rect);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder text,int count);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int Cloaked(IntPtr hwnd,int attr,out int result,int size);
        [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int Frame(IntPtr hwnd,int attr,out Bounds result,int size);
        internal static List<TargetWindow> List() {
            uint self=(uint)Process.GetCurrentProcess().Id;
            var all=new List<TargetWindow>();
            IntPtr shell=GetShellWindow();
            EnumWindows(delegate(IntPtr h,IntPtr unused) {
                uint pid; int hidden;
                if(!IsWindowVisible(h) || shell==h || (GetWindowLong(h,-20)&0x80)!=0) return true;
                GetWindowThreadProcessId(h,out pid);
                if(pid==self || (Cloaked(h,14,out hidden,4)==0 && hidden!=0)) return true;
                var name=new StringBuilder(600);
                if(GetWindowText(h,name,name.Capacity)==0 || string.IsNullOrWhiteSpace(name.ToString())) return true;
                all.Add(new TargetWindow { Handle=h,Title=name.ToString().Trim(),Id=pid });
                return true;
            },IntPtr.Zero);
            return all;
        }
        internal bool Valid {
            get {
                uint pid;
                return GetWindowThreadProcessId(Handle,out pid)!=0 && pid==Id && IsWindowVisible(Handle);
            }
        }
        internal bool Minimized { get {return IsIconic(Handle);} }
        internal void Activate() {
            if(Minimized) ShowWindowAsync(Handle,9);
            SetForegroundWindow(Handle);
        }
        internal Rectangle Size {
            get {
                Bounds b;
                if(Frame(Handle,9,out b,16)!=0) GetWindowRect(Handle,out b);
                return Rectangle.FromLTRB(b.Left,b.Top,b.Right,b.Bottom);
            }
        }
    }


    // All rectangles in the picker and the frame use physical, virtual-desktop coordinates.
    // Convert to monitor-relative coordinates only when creating the capture job.
    internal sealed class CaptureArea {
        internal readonly string Device;
        internal readonly Rectangle Desktop, Initial;
        internal readonly TargetWindow Window;
        internal CaptureArea(Forms.Screen monitor,Rectangle rect,TargetWindow window=null) {
            Device=monitor.DeviceName; Desktop=monitor.Bounds; Initial=rect;Window=window;
        }
        internal Forms.Screen Monitor {
            get {
                if(Window!=null) return Window.Valid?Forms.Screen.FromHandle(Window.Handle):null;
                return Forms.Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==Device && s.Bounds==Desktop);
            }
        }
        internal bool Valid {get {return Monitor!=null;}}
        internal Rectangle Bounds {
            get {return Window!=null && Window.Valid && !Window.Minimized ? Window.Size : Initial;}
        }
        internal bool IsFull { get {return Window==null && Initial==AreaMath.Align(Desktop,Desktop);} }
        internal string Name {get {return Window!=null?"跟随窗口":IsFull?"全屏":"自定义区域";}}
        internal string Description {
            get {
                if(Window!=null) return Window.Title;
                return "显示器 "+new string(Device.Where(char.IsDigit).ToArray())+"  ·  "+Name;
            }
        }

        internal static CaptureArea Snap(Forms.Screen monitor, Point p, IList<CaptureArea> windows) {
            Rectangle d=monitor.Bounds;
            int margin=7;
            if(p.X>=d.Left+margin && p.X<d.Right-margin && p.Y>=d.Top+margin && p.Y<d.Bottom-margin) {
                foreach(var item in windows) {
                    if(!item.Initial.Contains(p)) continue;
                    if(d.Contains(item.Initial)) return item;
                    var clipped=AreaMath.Align(Rectangle.Intersect(item.Initial,d),d);
                    if(AreaMath.LargeEnough(clipped)) return new CaptureArea(monitor,clipped);
                    break;
                }
            }
            return new CaptureArea(monitor,AreaMath.Align(d,d));
        }
        internal static List<CaptureArea> Candidates() {
            var items=new List<CaptureArea>();
            foreach(var win in TargetWindow.List()) {
                if(win.Minimized) continue;
                var rect=win.Size;
                if(AreaMath.LargeEnough(rect)) items.Add(new CaptureArea(Forms.Screen.FromRectangle(rect),rect,win));
            }
            return items;
        }
    }

    [Flags]
    internal enum Grip { New=0, Left=1, Top=2, Right=4, Bottom=8, Move=16 }

    internal static class AreaMath {
        internal const int Minimum=64;
        internal static int Clamp(int v,int min,int max){return Math.Max(min,Math.Min(max,v));}
        internal static bool LargeEnough(Rectangle rect){return rect.Width>=Minimum && rect.Height>=Minimum;}
        internal static Rectangle Align(Rectangle r,Rectangle d) {
            return new Rectangle(d.X+((r.X-d.X)&~1),d.Y+((r.Y-d.Y)&~1),r.Width&~1,r.Height&~1);
        }
        internal static Grip Hit(Rectangle r,Point p,int distance) {
            if(!Rectangle.Inflate(r,distance,distance).Contains(p)) return Grip.New;
            Grip hit=Grip.New;
            if(Math.Abs(r.Left-p.X)<=distance) hit|=Grip.Left;
            else if(Math.Abs(r.Right-p.X)<=distance) hit|=Grip.Right;
            if(Math.Abs(r.Top-p.Y)<=distance) hit|=Grip.Top;
            else if(Math.Abs(r.Bottom-p.Y)<=distance) hit|=Grip.Bottom;
            return hit==Grip.New?Grip.Move:hit;
        }
        internal static Rectangle Drag(Rectangle display,Rectangle r,Grip grip,Point start,Point p) {
            var d=Align(display,display);
            int x=Clamp(p.X,d.Left,d.Right), y=Clamp(p.Y,d.Top,d.Bottom);
            if(grip==Grip.New) {
                if(x>=d.Right-1) x=d.Right;
                if(y>=d.Bottom-1) y=d.Bottom;
                return Align(Rectangle.FromLTRB(Math.Min(start.X,x),Math.Min(start.Y,y),
                    Math.Max(start.X,x),Math.Max(start.Y,y)),d);
            }
            r=Align(r,d);
            int dx=p.X-start.X, dy=p.Y-start.Y;
            if(grip==Grip.Move)
                return Align(new Rectangle(Clamp(r.X+dx,d.Left,d.Right-r.Width),
                    Clamp(r.Y+dy,d.Top,d.Bottom-r.Height),r.Width,r.Height),d);
            int left=r.Left, right=r.Right, top=r.Top,bottom=r.Bottom;
            if((grip&Grip.Left)!=0) left=Clamp(left+dx,d.Left,right-Minimum);
            if((grip&Grip.Right)!=0) right=Clamp(right+dx,left+Minimum,d.Right);
            if((grip&Grip.Top)!=0) top=Clamp(top+dy,d.Top,bottom-Minimum);
            if((grip&Grip.Bottom)!=0) bottom=Clamp(bottom+dy,top+Minimum,d.Bottom);
            return Rectangle.FromLTRB(d.X+((left-d.X)&~1),d.Y+((top-d.Y)&~1),
                d.X+((right-d.X)&~1),d.Y+((bottom-d.Y)&~1));
        }
    }
}
