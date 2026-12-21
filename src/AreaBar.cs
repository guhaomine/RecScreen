using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Forms=System.Windows.Forms;
using Point=System.Drawing.Point;
using Rectangle=System.Drawing.Rectangle;

namespace RecScreen {
    internal abstract class AreaBar : UI {
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
        protected Rectangle anchor;
        protected bool moved,compact;
        protected bool closing;
        readonly double minWidth;
        internal bool CanExclude {get {return Excluded;}}
        internal bool Compact {get {return compact;}}
        internal AreaBar(string name,double minimum):base(name,minimum,36,true) {
            minWidth=minimum;
            Topmost=true; ShowInTaskbar=false; ShowActivated=false;
            WindowStartupLocation=WindowStartupLocation.Manual;
            Background=Brush("#182130");
            SourceInitialized+=delegate {ExcludeFromRecording();};
            Loaded+=delegate {Position();};
        }
        internal void Place(Rectangle rect) {
            if(rect.IsEmpty || anchor==rect) return;
            anchor=rect;
            OnAreaChanged();
            if(!IsLoaded) {Left=rect.Left;Top=rect.Top;}
            else if(!moved) Position();
        }
        protected virtual void OnAreaChanged() {}
        protected void Position() {
            if(!IsLoaded || anchor.IsEmpty) return;
            var monitor=Forms.Screen.FromRectangle(anchor).Bounds;
            var scale=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;
            int minimum=(int)Math.Ceiling(minWidth*scale.M11);
            int w=compact?(int)Math.Ceiling(182*scale.M11):Math.Min(monitor.Width,Math.Max(minimum,anchor.Width+6));
            int h=(int)Math.Ceiling(Height*scale.M22);
            int x=AreaMath.Clamp(anchor.Left+(anchor.Width-w)/2,monitor.Left,monitor.Right-w);
            int y=anchor.Top-h-3;
            if(y<monitor.Top) y=anchor.Bottom+h+3<=monitor.Bottom?anchor.Bottom+3:anchor.Top+3;
            y=AreaMath.Clamp(y,monitor.Top,monitor.Bottom-h);
            Width=w/scale.M11;
            SetWindowPos(new WindowInteropHelper(this).Handle,new IntPtr(-1),x,y,w,h,0x10);
        }
        protected static Border Divider() {return new Border {Height=16,Width=1,Background=Brush("#435063")};}
        internal void Dismiss() {closing=true;Close();}
    }

    // Only the four edges and this toolbar have windows. The desktop inside stays usable.
    internal sealed class SelectionBar : AreaBar {
        readonly Preferences prefs;
        readonly Action changeAudio;
        readonly Action<Rectangle> adjust;
        readonly TextBlock size=Label("",13,Ink,true), kind=Label("自定义区域",12,Sub);
        readonly TextBlock profile=Label("输出",12,"#A8C8F6");
        readonly Button sound,mic;
        internal readonly Button Rec, Edit, Reselect, CloseArea;
        Point start;
        Rectangle original;
        bool dragging;
        internal SelectionBar(Preferences options,Action begin,Action redraw,Action edit,Action back,
            Action<Rectangle> move,Action audio,string shortcut):base("RecScreen · 录制区域",400) {
            prefs=options;changeAudio=audio;adjust=move;
            var grip=IconOf("grip",17,"#8D9BB3");
            Reselect=Tool("region","重新选择区域",redraw);
            Edit=Tool("change","调整范围  ·  拖动边角缩放，方向键微调",edit);
            var left=Row(Gap(6),grip,Gap(5),Reselect,Edit,Gap(7),Divider(),Gap(12),size,Gap(10),kind,Gap(12),profile);
            sound=Tool("sound","系统声音",delegate {prefs.Sound=!prefs.Sound;AudioChanged();});
            mic=Tool("mic","麦克风",delegate {prefs.Mic=!prefs.Mic;AudioChanged();});
            UpdateAudio();
            Rec=Btn(Center(Row(new Ellipse { Width=12,Height=12,Fill=Brush("#FF485D") },Gap(7),Label("REC",13.5,"White",true))),
                begin,"开始录制  "+shortcut,28,69);
            Rec.Background=Brush("#20FF5366");
            CloseArea=Tool("close","关闭选区，返回首页",back);
            var right=Row(sound,mic,Gap(7),Divider(),Gap(9),Rec,Gap(5),CloseArea,Gap(3));
            var root=Pair(left,right);
            root.Background=Background;
            Content=root;
            Cursor=Cursors.SizeAll;
            root.SizeChanged+=delegate {Adapt(root.ActualWidth);};
            Adapt(Width);
            MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e) {
                if(e.ButtonState!=MouseButtonState.Pressed) return;
                start=Forms.Cursor.Position;original=anchor;
                dragging=CaptureMouse();
            };
            MouseMove+=delegate {
                if(!dragging) return;
                Point p=Forms.Cursor.Position;
                if(Math.Abs(p.X-start.X)<3 && Math.Abs(p.Y-start.Y)<3 && anchor==original) return;
                var d=Forms.Screen.FromRectangle(original).Bounds;
                if(d.Contains(original)) adjust(AreaMath.Drag(d,original,Grip.Move,start,p));
            };
            MouseLeftButtonUp+=delegate {if(dragging) ReleaseMouseCapture();};
            LostMouseCapture+=delegate {dragging=false;};
            KeyDown+=delegate(object s,KeyEventArgs e){if(e.Key==Key.Escape) back();};
            Closing+=delegate(object s,System.ComponentModel.CancelEventArgs e) {
                if(!closing) {e.Cancel=true;Dispatcher.BeginInvoke(back);}
            };
        }
        static Button Tool(string glyph,string hint,Action action) {
            return Btn(Center(IconOf(glyph,17,"#E1E8F4")),action,hint,28,31);
        }
        void AudioChanged() {UpdateAudio();changeAudio();}
        void UpdateAudio() {
            sound.Content=Center(IconOf(prefs.Sound?"sound":"silent",18,prefs.Sound?"#E2EDFF":"#8C98AC"));
            mic.Content=Center(IconOf(prefs.Mic?"mic":"micOff",18,prefs.Mic?"#E2EDFF":"#8C98AC"));
            Hint(sound,prefs.Sound?"系统声音已开，点击关闭":"系统声音已关，点击开启");
            Hint(mic,prefs.Mic?"麦克风已开，点击关闭":"麦克风已关，点击开启");
        }
        void Adapt(double width) {
            kind.Visibility=width>500?Visibility.Visible:Visibility.Collapsed;
            profile.Visibility=width>(prefs.Scale==0?650:770)?Visibility.Visible:Visibility.Collapsed;
        }
        internal void SetArea(CaptureArea area) {
            kind.Text=area.Name;
            Place(area.Bounds);
        }
        protected override void OnAreaChanged() {
            size.Text=anchor.Width+" × "+anchor.Height;
            var plan=new Job {Preset=prefs.Quality,Fps=Preferences.Rates[prefs.Rate]};
            plan.SetGeometry(anchor.Width,anchor.Height,prefs.Scale);
            string output=plan.OutputWidth>0?"输出 "+plan.OutputWidth+" × "+plan.OutputHeight+"  ·  ":"";
            string rate=prefs.Hardware?"目标 "+(plan.TargetBitrate/1000000d).ToString("0.#")+" Mbps":"软件编码";
            profile.Text=output+Preferences.QualityNames[prefs.Quality]+"  ·  "+plan.Fps+" FPS  ·  "+rate;
            size.ToolTip=profile.Text;
        }
    }
}
