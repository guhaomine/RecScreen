using System;
using System.Drawing;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;

namespace RecScreen {
    // Four narrow surfaces keep the desktop interactive and avoid a full-screen alpha texture.
    internal sealed class RecordingFrame : IDisposable {
        const int Thickness=3;
        readonly Edge[] edges=new Edge[4];
        Rectangle last;
        Color lastColor;
        internal bool Excluded { get; private set; }
        internal bool Visible { get {return edges[0].Visible;} }
        internal Rectangle Bounds { get {return last;} }
        internal Color Tint {get {return lastColor;}}

        sealed class Edge : Forms.Form {
            [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr wnd,uint mode);
            [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h,uint key,byte alpha,uint flags);
            [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
            readonly bool interactive;
            public Edge(bool editable) {
                interactive=editable;
                FormBorderStyle=Forms.FormBorderStyle.None;
                ShowInTaskbar=false; StartPosition=Forms.FormStartPosition.Manual;
                AutoScaleMode=Forms.AutoScaleMode.None;TopMost=true;
                Size=new Size(1,1);
            }
            protected override bool ShowWithoutActivation {get {return true;}}
            protected override Forms.CreateParams CreateParams {
                get {
                    var cp=base.CreateParams;
                    // Layered + transparent forwards pointer input even to other processes.
                    cp.ExStyle|=0x80000|0x08000000|0x80;
                    if(!interactive) cp.ExStyle|=0x20;
                    return cp;
                }
            }
            internal bool Protect() {
                return SetLayeredWindowAttributes(Handle,0,255,2) && SetWindowDisplayAffinity(Handle,0x11);
            }
            internal void Place(int left,int top,int width,int height) {
                if(!Visible) {Bounds=new Rectangle(left,top,width,height);Show();}
                SetWindowPos(Handle,new IntPtr(-1),left,top,width,height,0x10);
            }
        }
        internal RecordingFrame(Action<Rectangle> resize=null) {
            Excluded=true;
            for(int i=0;i<edges.Length;i++) {
                var edge=edges[i]=new Edge(resize!=null);
                Excluded &= edge.Protect();
                if(resize!=null) EnableResize(edge,resize);
            }
        }
        void EnableResize(Edge edge,Action<Rectangle> resize) {
            Point start=Point.Empty;
            Rectangle source=Rectangle.Empty;
            Grip grip=Grip.New;
            edge.MouseDown+=delegate(object s,Forms.MouseEventArgs e) {
                if(e.Button!=Forms.MouseButtons.Left) return;
                start=Forms.Cursor.Position;source=last;
                grip=AreaMath.Hit(source,start,12);
                edge.Capture=true;
            };
            edge.MouseMove+=delegate {
                Point p=Forms.Cursor.Position;
                if(grip!=Grip.New && edge.Capture) {
                    var d=Forms.Screen.FromRectangle(source).Bounds;
                    if(d.Contains(source)) resize(AreaMath.Drag(d,source,grip,start,p));
                    return;
                }
                var part=AreaMath.Hit(last,p,12);
                edge.Cursor=part==Grip.Left || part==Grip.Right?Forms.Cursors.SizeWE:
                    part==Grip.Top || part==Grip.Bottom?Forms.Cursors.SizeNS:
                    part==(Grip.Left|Grip.Top) || part==(Grip.Right|Grip.Bottom)?Forms.Cursors.SizeNWSE:Forms.Cursors.SizeNESW;
            };
            edge.MouseUp+=delegate {grip=Grip.New;edge.Capture=false;};
            edge.MouseCaptureChanged+=delegate {if(!edge.Capture) grip=Grip.New;};
        }
        internal void Hide() {
            if(Visible) foreach(var edge in edges) edge.Hide();
            last=Rectangle.Empty;
        }
        internal void Update(Rectangle rect,bool paused,bool waiting) {
            if(rect.Width<Thickness*2 || rect.Height<Thickness*2) {Hide();return;}
            Color color=paused?Color.FromArgb(255,183,64):waiting?Color.FromArgb(51,122,224):Color.FromArgb(255,52,78);
            if(color!=lastColor) {
                foreach(var edge in edges) edge.BackColor=color;
                lastColor=color;
            }
            if(rect==last && Visible) return;
            last=rect;
            var monitor=Forms.Screen.FromRectangle(rect).Bounds;
            // Sit outside the capture wherever possible. Flush edges go just inside the monitor.
            int x=rect.Left-(rect.Left-Thickness>=monitor.Left?Thickness:0);
            int y=rect.Top-(rect.Top-Thickness>=monitor.Top?Thickness:0);
            int right=rect.Right+(rect.Right+Thickness<=monitor.Right?Thickness:0);
            int bottom=rect.Bottom+(rect.Bottom+Thickness<=monitor.Bottom?Thickness:0);
            edges[0].Place(x,y,right-x,Thickness);
            edges[1].Place(x,bottom-Thickness,right-x,Thickness);
            edges[2].Place(x,y+Thickness,Thickness,bottom-y-2*Thickness);
            edges[3].Place(right-Thickness,y+Thickness,Thickness,bottom-y-2*Thickness);
        }
        public void Dispose(){foreach(var edge in edges) edge.Dispose();}
    }
}
