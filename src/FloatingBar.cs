using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Rectangle=System.Drawing.Rectangle;
using Forms=System.Windows.Forms;

namespace RecScreen {
    internal sealed class FloatingBar : AreaBar {
        readonly Button pause, stop;
        readonly TextBlock time=Label("",16,Ink,true);
        readonly TextBlock phase=Label("准备",12,Pink,true);
        readonly Ellipse dot=new Ellipse {Width=8,Height=8};
        readonly string pauseKey, stopKey;
        readonly StackPanel controls;
        readonly TextBlock size=Label("",13,Sub,true);
        readonly StackPanel resolution;
        internal bool Paused;
        internal FloatingBar(Action end,Action toggle,string pauseShortcut,string stopShortcut):base("RecScreen · 录制控制",320) {
            pauseKey=pauseShortcut; stopKey=stopShortcut;
            pause=IconBtn("play","暂停",toggle);
            stop=Btn(Center(Box(new Border { Width=14,Height=14 },Accent,3)),end,"停止并保存",34,36);
            time.Width=88; time.TextAlignment=TextAlignment.Center;
            phase.Width=40; phase.TextAlignment=TextAlignment.Center;
            resolution=Row(IconOf("region",17,Sub),Gap(8),size,Gap(12),Divider(),Gap(12));
            var handle=Row(Gap(5),IconOf("grip",16,Dim),Gap(6),resolution,dot,Gap(4),phase,Gap(1),time);
            var collapse=IconBtn("min","收起为计时条",delegate {SetCompact(true);});
            // A WPF tooltip is a separate popup and would not inherit the bar's capture exclusion.
            foreach(var button in new[]{pause,stop,collapse}) {
                ToolTipService.SetIsEnabled(button,false);
                button.Cursor=Cursors.Hand;
            }
            controls=Row(pause,Gap(2),stop,Gap(2),collapse);
            Content=Box(MarginOf(Pair(handle,controls),1,0,6),"#182130",0);
            resolution.Visibility=Visibility.Collapsed;
            ((FrameworkElement)Content).SizeChanged+=delegate(object sender,SizeChangedEventArgs e) {
                resolution.Visibility=e.NewSize.Width>=465?Visibility.Visible:Visibility.Collapsed;
            };
            MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                if(e.ButtonState!=MouseButtonState.Pressed) return;
                var p=Forms.Cursor.Position;
                try {DragMove();} catch(InvalidOperationException) {}
                var next=Forms.Cursor.Position;
                if(Math.Abs(next.X-p.X)>3 || Math.Abs(next.Y-p.Y)>3) moved=true;
                else if(compact) SetCompact(false);
            };
            Closing+=delegate(object s,System.ComponentModel.CancelEventArgs e) {
                if(!closing) {e.Cancel=true; Dispatcher.BeginInvoke(end);}
            };
        }
        protected override void OnAreaChanged() {size.Text=anchor.Width+" × "+anchor.Height;}
        internal void SetCompact(bool value) {
            compact=value;
            controls.Visibility=value?Visibility.Collapsed:Visibility.Visible;
            Width=value?182:320;Height=value?34:36;
            Cursor=value?Cursors.Hand:Cursors.SizeAll;
            moved=false;Position();
        }
        internal void Update(string value,bool paused,bool active,bool counting,bool saving) {
            time.Text=value;
            Paused=paused;
            phase.Text=paused?"已暂停":active?"录制中":saving?"收尾":"准备";
            phase.Foreground=dot.Fill=Brush(paused?"#FFBB66":active?Pink:"#83BCFF");
            pause.IsEnabled=active; stop.IsEnabled=!saving;
            Hint(pause,(paused?"继续":"暂停")+" "+pauseKey);
            Hint(stop,(counting?"取消":"停止并保存")+" "+stopKey);
            if((pause.Tag as bool?)!=paused) {
                pause.Tag=paused;
                pause.Content=paused?(FrameworkElement)Center(IconOf("play",19,Ink)):Center(Row(
                    Box(Gap(4,14),Ink,1),Gap(4),Box(Gap(4,14),Ink,1)));
            }
        }
    }
}
