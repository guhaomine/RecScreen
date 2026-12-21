using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using Point=System.Drawing.Point;
using Rectangle=System.Drawing.Rectangle;
using Forms=System.Windows.Forms;

namespace RecScreen {
    internal sealed partial class MainWindow {
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
        void Key(int id){PostMessage(Handle,0x312,new IntPtr(id),IntPtr.Zero);}
        [STAThread] static int Main(string[] args) {
            if(args.Contains("--worker")) return Engine.Run();
            try {
                if(args.Contains("--devices")){
                    Console.WriteLine("Default audio output present: "+!string.IsNullOrEmpty(AudioEndpoint.Default(false)));
                    return 0;
                }
                var app=new Application {ShutdownMode=ShutdownMode.OnMainWindowClose};
                UI.LoadTheme();
                Preferences.Location=Path.GetFullPath(".deps/test.json");
                var prefs=new Preferences {Folder=Path.GetFullPath(".deps"),Sound=false,Mic=false,Pointer=false,Countdown=1,StartKey=7,PauseKey=8};
                if(args.Contains("--ultra")) {prefs.Quality=2;prefs.Rate=2;}
                var main=new MainWindow(prefs);
                main.windowTest=args.Contains("--window");
                main.ContentRendered+=delegate {if(!main.started){ main.started=true;main.Test(); }};
                app.Run(main);
                var saved=Preferences.Read();
                if(saved.History.Count!=1 || !File.Exists(saved.History[0].Path)) return 1;
                Console.WriteLine("Saved clip: {0}   {1}",saved.History[0].Path,saved.History[0].Duration);
                return 0;
            } catch(Exception e) {
                while(e!=null) {
                    Console.WriteLine(e.GetType().Name);
                    Console.WriteLine(e.Message);
                    try {Console.WriteLine(e.StackTrace);} catch {}
                    e=e.InnerException;
                }
                return 1;
            }
        }
        bool started,windowTest;
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
        static void Check(bool ok,string label) {
            if(!ok) throw new InvalidOperationException(label);
            Console.WriteLine("OK "+label);
        }
        static void PickerKey(AreaPicker picker,System.Windows.Input.Key key) {
            var e=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(picker),0,key)
                { RoutedEvent=Keyboard.PreviewKeyDownEvent };
            picker.RaiseEvent(e);
        }
        AreaPicker PrimaryPicker() {
            return Application.Current.Windows.OfType<AreaPicker>().Single(a=>a.Display.Primary);
        }
        static void Click(Button button) {button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
        void CheckMenus() {
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate {
                Application.Current.Windows.OfType<Details>().Single().Close();
            }));
            ShowPage(true);
            Click(chooseArea);
            Check(choosing && capture==null && job==null,"home button only enters selection");
            Console.WriteLine("Area selection overlays: "+Application.Current.Windows.OfType<AreaPicker>().Count());
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate {
                var picker=PrimaryPicker();
                picker.Begin(new Point(0,120));picker.End(new Point(0,120));
                Check(area.IsFull && state==Phase.Prepared && !IsVisible,"edge click opens full screen blue frame");
                Click(selectionBar.Reselect);picker=PrimaryPicker();
                picker.Begin(new Point(800,440));picker.End(new Point(20,20));
                Check(area.Initial==new Rectangle(20,20,780,420),"reverse drag");
                Check(frame.Visible && selectionBar.IsVisible && capture==null && job==null,"selection follows release without creating a recording");
                Adjust(new Rectangle(50,80,800,400));
                Check(frame.Bounds==area.Bounds && frame.Bounds.X==50,"moving the prepared frame");
                Adjust(new Rectangle(20,20,780,420));
                Click(selectionBar.Edit);picker=PrimaryPicker();
                picker.Begin(new Point(20,20));picker.End(new Point(0,0));
                picker.Begin(new Point(800,440));picker.End(new Point(880,480));
                PickerKey(picker,System.Windows.Input.Key.Enter);
                Check(area.Initial==new Rectangle(0,0,880,480),"edit confirmed selection");
                SelectArea(true);picker=PrimaryPicker();
                picker.Begin(new Point(200,200));picker.End(new Point(260,260));
                PickerKey(picker,System.Windows.Input.Key.Right);
                Render.Editor(picker);
                PickerKey(picker,System.Windows.Input.Key.Escape);
                Check(area.Initial==new Rectangle(0,0,880,480),"cancel preserves original selection");
                Click(selectionBar.CloseArea);
                Check(IsVisible && state==Phase.Ready && frame==null && capture==null,"close blue frame returns home without recording");
                Key(1);
            }));
        }
        void Test() {
            var test=new Pattern();
            var loop=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(20)};
            int step=-1;
            var measure=Stopwatch.StartNew();
            loop.Tick+=delegate {
                test.Invalidate();
                if(step==-1 && measure.ElapsedMilliseconds>250) {
                    step=-2;
                    Render.Image(this,"shown");
                    CheckMenus();
                    measure.Restart();step=0;
                }
                else if(step==0 && measure.ElapsedMilliseconds>400 && choosing) {
                    Check(state==Phase.Ready && capture==null && job==null,"F9 at home opens picker even with previous selection");
                    PickerKey(PrimaryPicker(),System.Windows.Input.Key.Escape);
                    test.StartPosition=Forms.FormStartPosition.Manual;test.Location=Point.Empty;test.Show();
                    var window=new TargetWindow {Handle=test.Handle,Id=(uint)Process.GetCurrentProcess().Id,Title=test.Text};
                    var win=new CaptureArea(Forms.Screen.PrimaryScreen,test.Bounds,window);
                    Check(CaptureArea.Snap(Forms.Screen.PrimaryScreen,new Point(100,100),new[]{win}).Window==window,"window snap");
                    if(windowTest) area=win;
                    Check(test.Bounds.Contains(area.Bounds),"synthetic test covers all capture pixels");
                    Prepare();
                    Render.Image(selectionBar,"preparedLive");
                    Check(WindowFromPoint(new Point(100,120))==test.Handle,"blue frame interior passes clicks to the application");
                    Console.WriteLine("Start hotkey: {0}, idle pause key released: {1}",startBound,!pauseBound);
                    Click(selectionBar.Rec);step++;
                }
                else if(step==1 && state==Phase.Countdown && measure.ElapsedMilliseconds>900) {
                    Console.WriteLine("Pause hotkey: {0}, bar excluded: {1}",pauseBound,bar.CanExclude);
                    Check(frame.Excluded && frame.Visible && frame.Bounds==area.Bounds,"frame excluded from capture");
                    Check(WindowFromPoint(new Point(1,100))==test.Handle,"frame passes clicks through");
                    Key(3);step++;
                }
                else if(step==2 && state==Phase.Prepared) {
                    Check(frame.Visible && capture==null && !File.Exists(job.Path),"countdown cancel returns to blue frame with no MP4");
                    prefs.Countdown=0;Key(1);step++;
                }
                else if(step==3 && state==Phase.Recording && elapsed.ElapsedMilliseconds>200) {
                    Check(job.Preset==prefs.Quality && job.Fps==Preferences.Rates[prefs.Rate] &&
                        job.Width==area.Bounds.Width && job.Height==area.Bounds.Height && job.OutputWidth==0 &&
                        job.OutputHeight==0,"quality and native dimensions passed through");
                    Check(frame.Visible && frame.Tint.G==52,"recording frame red");
                    if(windowTest) test.Location=new Point(90,90);
                    else SetWindowPos(new WindowInteropHelper(bar).Handle,new IntPtr(-1),230,60,0,0,0x11);
                    step=30;
                }
                else if(step==30 && state==Phase.Recording && elapsed.ElapsedMilliseconds>1300) {
                    Check(frame.Bounds==area.Bounds,"frame follows source");
                    Console.WriteLine("Recording: "+elapsed.ElapsedMilliseconds);
                    Key(2);step=4;
                }
                else if(step==4 && state==Phase.Paused) {
                    Check(frame.Visible && frame.Tint.G==183,"paused frame amber");
                    bar.SetCompact(true);
                    Console.WriteLine("Paused: "+elapsed.ElapsedMilliseconds); measure.Restart();step++;
                }
                else if(step==5 && measure.ElapsedMilliseconds>800) {
                    Render.Image(bar,"compactLive");
                    Check(bar.IsVisible && bar.Compact && bar.Paused,"compact timer remains visible");
                    bar.SetCompact(false);
                    Console.WriteLine("Resuming: "+elapsed.ElapsedMilliseconds); Key(2);step++;
                }
                else if(step==6 && state==Phase.Recording && elapsed.ElapsedMilliseconds>3150) {
                    Console.WriteLine("Stopping: "+elapsed.ElapsedMilliseconds);Key(1);step++;
                }
                else if(step==7 && state==Phase.Ready) {
                    Check(IsVisible && WindowState==WindowState.Normal && afterSave.IsEnabled && File.Exists(job.Path),"saved clip displayed on home without another click");
                    Check(selectionBar==null && frame==null && bar==null && !tray.Visible && capture==null && !tick.IsEnabled,"all overlays closed and capture ended");
                    test.Close();step++;
                }
                else if(step==8) {
                    Render.Image(this,"saved");
                    Render.Image(new Details(null,prefs,false),"recent");
                    loop.Stop();Close();
                }
                if(measure.ElapsedMilliseconds>15000) { Console.WriteLine("Timeout "+step+" "+state);Environment.Exit(1); }
            };
            loop.Start();
        }
    }
}
