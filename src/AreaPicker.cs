using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Forms=System.Windows.Forms;
using Point=System.Drawing.Point;
using Rectangle=System.Drawing.Rectangle;

namespace RecScreen {
    internal sealed class AreaPicker : UI {
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);

        // One editor owns all monitors. The candidate list is captured before the overlays appear.
        sealed class Editor {
            internal readonly List<AreaPicker> Views=new List<AreaPicker>();
            internal readonly List<CaptureArea> Windows=CaptureArea.Candidates();
            internal CaptureArea Current, Hover;
            internal Action<CaptureArea> Done;
            internal bool Closed;
            internal void Draw() {foreach(var view in Views) view.Draw();}
            internal void Finish(bool accept) {
                if(Closed || (accept && Current==null)) return;
                Closed=true;
                foreach(var view in Views) if(view.IsVisible) view.Close();
                Done(accept?Current:null);
            }
        }

        readonly Editor editor;
        internal readonly Forms.Screen Display;
        readonly Rectangle screen;
        readonly Canvas layer=new Canvas {Background=Brushes.Transparent};
        readonly System.Windows.Shapes.Path shade=new System.Windows.Shapes.Path {Fill=Brush("#9C090B16"),IsHitTestVisible=false};
        readonly Border outline=Box(null,"Transparent",0,"#478CFF");
        readonly Border[] grips=new Border[8];
        readonly TextBlock title=Label("录制范围",13,Ink,true);
        readonly TextBlock hint=Label("单击选窗口   ·   拖动框选   ·   点屏幕边缘选全屏   ·   Esc 取消",13,Sub);
        readonly Border badge, tools;
        readonly TextBlock dimensions=Label("",13,Ink,true);
        bool pressed, moving;
        Point origin;
        CaptureArea original, preview;
        Grip action;
        double SX {get{return ActualWidth/screen.Width;}}
        double SY {get{return ActualHeight/screen.Height;}}
        bool Local {get{return editor.Current!=null && editor.Current.Desktop==screen;}}
        int Tolerance {get{return (int)Math.Ceiling(7/Math.Max(.2,SX));}}

        AreaPicker(Forms.Screen display,Editor group):base("选择录制区域",220,180) {
            editor=group; Display=display; screen=display.Bounds;
            AllowsTransparency=true; Background=Brush("#01000000"); Topmost=true; ShowInTaskbar=false; ShowActivated=false;
            WindowStartupLocation=WindowStartupLocation.Manual;
            Left=screen.Left; Top=screen.Top;
            Cursor=Cursors.Cross;
            Content=layer;
            outline.BorderThickness=new Thickness(2);
            outline.IsHitTestVisible=false;
            layer.Children.Add(shade);layer.Children.Add(outline);
            for(int i=0;i<grips.Length;i++) {
                var grip=Box(null,"White",2,"#478CFF");
                grip.Width=grip.Height=10;grip.IsHitTestVisible=false;grips[i]=grip;
                layer.Children.Add(grip);
            }
            badge=Box(Row(IconOf("region",17,"#87B4FF"),Gap(9),title,Gap(15),hint),"#F71C1D26",10,"#685A5E74");
            badge.Padding=new Thickness(15,10,15,10); badge.IsHitTestVisible=false;
            layer.Children.Add(badge);
            var reset=Btn(Center(Label("重选",13,Sub)),Reset,"重新选择范围",32,48);
            var accept=Btn(Center(Label("完成",13,Ink,true)),delegate{editor.Finish(true);},"完成选区  ·  Enter",32,56);
            accept.Background=Brush("#346FE7");
            var cancel=IconBtn("close","放弃本次更改  ·  Esc",delegate{editor.Finish(false);},15);
            tools=Box(Row(Gap(9),dimensions,Gap(12),new Border{Width=1,Height=16,Background=Brush("#4C4D5B")},
                Gap(4),reset,Gap(4),accept,Gap(2),cancel),"#FB1D1F29",12,"#585A69");
            tools.Padding=new Thickness(6);
            tools.Cursor=Cursors.Arrow;
            layer.Children.Add(tools);
            Loaded+=delegate {
                SetWindowPos(new WindowInteropHelper(this).Handle,new IntPtr(-1),screen.X,screen.Y,screen.Width,screen.Height,0x50);
                Draw();
            };
            SizeChanged+=delegate {Draw();};
            Closed+=delegate { if(!editor.Closed) Dispatcher.BeginInvoke(new Action(delegate {editor.Finish(false);})); };
            PreviewKeyDown+=OnKey;
            MouseRightButtonDown+=delegate {editor.Finish(false);};
            MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e) {
                if(tools.IsMouseOver) return;
                var p=Forms.Cursor.Position;
                if(e.ClickCount==2 && Local && editor.Current.Initial.Contains(p)) {editor.Finish(true);return;}
                Begin(p);
                if(pressed) CaptureMouse();
            };
            MouseMove+=delegate { if(pressed || !tools.IsMouseOver) MoveTo(Forms.Cursor.Position); };
            MouseLeftButtonUp+=delegate {
                if(!pressed) return;
                End(Forms.Cursor.Position);
                ReleaseMouseCapture();
            };
            LostMouseCapture+=delegate { if(pressed) {pressed=moving=false;editor.Draw();} };
        }
        void OnKey(object sender,KeyEventArgs e) {
            if(e.Key==Key.Escape) {editor.Finish(false);e.Handled=true;return;}
            if(pressed || editor.Current==null) return;
            if(e.Key==Key.Enter) {editor.Finish(true);e.Handled=true;return;}
            int step=(Keyboard.Modifiers&ModifierKeys.Shift)!=0?10:2;
            int x=e.Key==Key.Left?-step:e.Key==Key.Right?step:0;
            int y=e.Key==Key.Up?-step:e.Key==Key.Down?step:0;
            if(x==0 && y==0) return;
            var area=editor.Current;
            var r=AreaMath.Drag(area.Desktop,area.Initial,Grip.Move,Point.Empty,new Point(x,y));
            if(r!=area.Initial) editor.Current=new CaptureArea(area.Monitor,r);
            editor.Draw();e.Handled=true;
        }
        void Reset() {
            editor.Current=null;
            editor.Hover=null;
            editor.Draw();
            MoveTo(Forms.Cursor.Position);
        }
        Grip Hit(Point p) {
            return Local ? AreaMath.Hit(editor.Current.Initial,p,Tolerance) : Grip.New;
        }
        internal void Begin(Point p) {
            if(!screen.Contains(p)) return;
            origin=p; action=Hit(p);
            original=editor.Current;
            pressed=true; moving=false;
            preview=action==Grip.New?CaptureArea.Snap(Display,p,editor.Windows):original;
        }
        internal void MoveTo(Point p) {
            if(pressed) {
                if(!moving && Math.Abs(p.X-origin.X)<4 && Math.Abs(p.Y-origin.Y)<4) return;
                moving=true;
                var next=AreaMath.Drag(screen,original==null?Rectangle.Empty:original.Initial,action,origin,p);
                preview=new CaptureArea(Display,next);
                Draw();
                return;
            }
            if(!screen.Contains(p)) return;
            var part=Hit(p);
            Cursor=part==Grip.Move?Cursors.SizeAll:
                part==Grip.Left || part==Grip.Right?Cursors.SizeWE:
                part==Grip.Top || part==Grip.Bottom?Cursors.SizeNS:
                part==(Grip.Left|Grip.Top) || part==(Grip.Right|Grip.Bottom)?Cursors.SizeNWSE:
                part==Grip.New?Cursors.Cross:Cursors.SizeNESW;
            if(editor.Current!=null) return;
            var hover=CaptureArea.Snap(Display,p,editor.Windows);
            if(editor.Hover!=null && editor.Hover.Initial==hover.Initial && editor.Hover.Window==hover.Window) return;
            editor.Hover=hover;editor.Draw();
        }
        internal void End(Point p) {
            if(!pressed) return;
            MoveTo(p);
            pressed=moving=false;
            editor.Current=AreaMath.LargeEnough(preview.Initial)?preview:original;
            if(original==null && editor.Current!=null) editor.Finish(true);
            else editor.Draw();
        }
        static string SizeText(Rectangle r) {return r.Width+" × "+r.Height;}
        internal static void AcceptSelection() {
            var views=Application.Current.Windows.OfType<AreaPicker>().ToArray();
            if(views.Length>0 && !views.Any(v=>v.pressed)) views[0].editor.Finish(true);
        }
        void Position(FrameworkElement item, double x,double y,double pad) {
            Canvas.SetLeft(item,Math.Max(pad,Math.Min(ActualWidth-item.DesiredSize.Width-pad,x)));
            Canvas.SetTop(item,Math.Max(pad,Math.Min(ActualHeight-item.DesiredSize.Height-pad,y)));
        }
        void Draw() {
            if(ActualWidth<=0 || ActualHeight<=0) return;
            var area=moving?preview:editor.Current??editor.Hover;
            bool show=area!=null && area.Desktop==screen;
            bool edit=show && editor.Current!=null && !moving;
            var mask=new GeometryGroup {FillRule=FillRule.EvenOdd};
            mask.Children.Add(new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight)));
            var rect=new Rect();
            if(show) {
                var r=area.Initial;
                rect=new Rect((r.X-screen.X)*SX,(r.Y-screen.Y)*SY,r.Width*SX,r.Height*SY);
                mask.Children.Add(new RectangleGeometry(rect));
                Canvas.SetLeft(outline,rect.Left);Canvas.SetTop(outline,rect.Top);
                outline.Width=rect.Width;outline.Height=rect.Height;
            }
            outline.Visibility=show?Visibility.Visible:Visibility.Collapsed;
            shade.Data=mask;
            for(int i=0;i<8;i++) {
                var g=grips[i];
                g.Visibility=edit?Visibility.Visible:Visibility.Collapsed;
                if(!edit) continue;
                int cell=i<4?i:i+1;
                g.Measure(new Size(10,10));
                Position(g,rect.Left+rect.Width*(cell%3)/2-5,rect.Top+rect.Height*(cell/3)/2-5,0);
            }
            badge.Visibility=show?Visibility.Visible:Visibility.Collapsed;
            tools.Visibility=edit?Visibility.Visible:Visibility.Collapsed;
            if(!show) return;
            string dims=SizeText(area.Initial);
            title.Text=area.Name+"   "+dims;
            hint.Text=edit?"拖动内部移动   ·   拖动边角缩放   ·   方向键微调   ·   Esc 取消":
                moving?(AreaMath.LargeEnough(area.Initial)?"松开后可继续调整":"最小范围为 64 × 64 像素"):
                "单击选窗口   ·   拖动框选   ·   点屏幕边缘选全屏   ·   Esc 取消";
            var infinity=new Size(double.PositiveInfinity,double.PositiveInfinity);
            badge.Measure(infinity);
            double center=rect.Left+rect.Width/2;
            double header=rect.Top>badge.DesiredSize.Height+22?rect.Top-badge.DesiredSize.Height-12:rect.Top+15;
            Position(badge,center-badge.DesiredSize.Width/2,header,9);
            if(edit) {
                dimensions.Text=dims;
                tools.Measure(infinity);
                double y=rect.Bottom+13;
                if(y+tools.DesiredSize.Height+10>ActualHeight) y=rect.Bottom-tools.DesiredSize.Height-15;
                if(Math.Abs(y-Canvas.GetTop(badge))<58) badge.Visibility=Visibility.Collapsed;
                Position(tools,center-tools.DesiredSize.Width/2,y,8);
            }
        }
        internal static void Pick(CaptureArea previous,Action<CaptureArea> done) {
            var session=new Editor {Done=done};
            if(previous!=null && previous.Valid) {
                var monitor=previous.Monitor;
                var rect=Rectangle.Intersect(monitor.Bounds,previous.Bounds);
                if(AreaMath.LargeEnough(rect)) session.Current=new CaptureArea(monitor,rect,rect==previous.Bounds?previous.Window:null);
            }
            foreach(var display in Forms.Screen.AllScreens) session.Views.Add(new AreaPicker(display,session));
            foreach(var view in session.Views) view.Show();
            var p=Forms.Cursor.Position;
            var focus=session.Views.FirstOrDefault(v=>session.Current==null?v.screen.Contains(p):v.Local)??session.Views[0];
            focus.Activate();focus.Focus();focus.MoveTo(p);
        }
    }
}
