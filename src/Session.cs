using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace RecScreen {
    internal sealed partial class MainWindow {
        enum Phase { Ready, Prepared, Countdown, Starting, Recording, Paused, Saving }
        Phase state;
        CaptureProcess capture;
        int generation;
        Job job;
        readonly Stopwatch elapsed=new Stopwatch(), stage=new Stopwatch();
        readonly DispatcherTimer tick=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(150)};
        int lastCheck;
        bool closeAfter, pausePending, requestedStop, startBound, pauseBound, escapeBound, retry;
        string note, failure, keyConflict;
        FloatingBar bar;
        SelectionBar selectionBar;
        RecordingFrame frame;
        bool pausedByMinimize;
        TargetWindow SelectedWindow {get {return area==null?null:area.Window;}}
        Forms.NotifyIcon tray;
        Forms.ToolStripMenuItem pauseItem, stopItem;
        IntPtr Handle {get{return new WindowInteropHelper(this).Handle;}}
        [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
        bool Register(int id,int index) {
            if(index==9) return false;
            uint code=index<7?(uint)(0x75+index):(uint)(index==7?'R':'P');
            return RegisterHotKey(Handle,id,index<7?0x4000u:0x4006u,code);
        }
        void UnbindKeys(){
            if(startBound) UnregisterHotKey(Handle,1);
            if(pauseBound) UnregisterHotKey(Handle,2);
            if(escapeBound) UnregisterHotKey(Handle,3);
            startBound=pauseBound=escapeBound=false;
        }
        void BindKeys() {
            UnbindKeys();
            startBound=Register(1,prefs.StartKey); pauseBound=Register(2,prefs.PauseKey);
            UpdateKeys(startBound,pauseBound);
            ReleasePauseKey();
        }
        void ReleasePauseKey() {
            if(pauseBound) UnregisterHotKey(Handle,2);
            pauseBound=false;
        }
        void UpdateKeys(bool start,bool pause) {
            string name=Preferences.Keys[prefs.StartKey];
            keyTag.Child=Label(name, name.Length>5?11:13,"White",true);
            keyTag.Visibility=start?Visibility.Visible:Visibility.Collapsed;
            Hint(chooseArea,"选择录制区域"+(start?"  ·  "+name:""));
            keyConflict=(!start && prefs.StartKey!=9)?name:(!pause && prefs.PauseKey!=9)?Preferences.Keys[prefs.PauseKey]:null;
            RefreshStatus();
        }
        void RefreshStatus() {
            status.Text=keyConflict!=null?keyConflict+" 已被占用，请更换快捷键":"选好范围后，点击框顶的 REC";
            status.Foreground=Brush(keyConflict!=null?"#FFBA68":Sub);
        }
        IntPtr Hook(IntPtr h,int msg,IntPtr id,IntPtr l,ref bool handled) {
            if(msg==0x0312 && !modal) {
                if(id.ToInt32()==1) {
                    if(choosing) AreaPicker.AcceptSelection();
                    else if(state==Phase.Ready) SelectArea(false);
                    else if(state==Phase.Prepared) BeginCapture();
                    else Stop();
                }
                if(id.ToInt32()==2) TogglePause();
                if(id.ToInt32()==3 && state==Phase.Countdown) Stop();
                handled=true;
            }
            if(msg==0x007E)
                Dispatcher.BeginInvoke(new Action(delegate {
                    if(state==Phase.Ready) RefreshSource();
                    else if(state==Phase.Prepared) {if(!area.Valid) BackHome();}
                    else if(SelectedWindow==null && !area.Valid) {note="显示器配置已改变，录制已停止。";Stop();}
                }));
            return IntPtr.Zero;
        }
        void InitializeSession() {
            tray=new Forms.NotifyIcon { Icon=System.Drawing.Icon.ExtractAssociatedIcon(exe),Text="RecScreen" };
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("显示控制条",null,delegate{ShowBar();});
            pauseItem=new Forms.ToolStripMenuItem("暂停录制",null,delegate{TogglePause();});
            stopItem=new Forms.ToolStripMenuItem("停止并保存",null,delegate{Stop();});
            menu.Items.Add(pauseItem); menu.Items.Add(stopItem);
            tray.ContextMenuStrip=menu;
            tray.MouseClick+=delegate(object sender,Forms.MouseEventArgs e){ if(e.Button==Forms.MouseButtons.Left) ShowBar(); };
            tick.Tick+=delegate { Tick(); };
            Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e) {
                if(state==Phase.Prepared) DismissFrame();
                if(state!=Phase.Ready) {e.Cancel=true;closeAfter=true;Stop();}
            };
        }
        internal void Restore() {
            if(choosing) return;
            if(state!=Phase.Ready) {ShowBar();return;}
            Show(); WindowState=WindowState.Normal; Activate();
        }
        void ShowBar() {
            if(state==Phase.Prepared) {selectionBar.Activate();return;}
            if(bar==null || state==Phase.Ready) return;
            bar.SetCompact(false);
            if(bar.CanExclude || SelectedWindow!=null || state==Phase.Countdown) {bar.Show();bar.Activate();}
        }
        // A visible blue frame is a separate, file-free stage. The home page can never record.
        void Prepare() {
            if(state!=Phase.Ready || choosing) return;
            if(area==null || !area.Valid) {Restore();return;}
            if(ActiveMenu!=null) ActiveMenu.IsOpen=false;
            Hide();
            state=Phase.Prepared;
            frame=new RecordingFrame(Adjust);
            selectionBar=new SelectionBar(prefs,BeginCapture,delegate {SelectArea(false);},
                delegate {SelectArea(true);},BackHome,Adjust,delegate {prefs.Save();},
                startBound?Preferences.Keys[prefs.StartKey]:"");
            if(SelectedWindow!=null && SelectedWindow.Minimized) SelectedWindow.Activate();
            selectionBar.SetArea(area);
            frame.Update(area.Bounds,false,true);
            selectionBar.Show();
            tick.Interval=TimeSpan.FromMilliseconds(60);
            if(SelectedWindow!=null) tick.Start();
        }
        void Adjust(System.Drawing.Rectangle rect) {
            if(state!=Phase.Prepared || !AreaMath.LargeEnough(rect) || rect==area.Bounds) return;
            var monitor=area.Monitor;
            if(monitor==null || !monitor.Bounds.Contains(rect)) return;
            tick.Stop();
            area=new CaptureArea(monitor,rect);
            frame.Update(rect,false,true);
            selectionBar.SetArea(area);
        }
        void DismissFrame() {
            tick.Stop();
            if(selectionBar!=null) {selectionBar.Dismiss();selectionBar=null;}
            if(frame!=null) {frame.Dispose();frame=null;}
            state=Phase.Ready;
        }
        void BackHome() {
            if(state!=Phase.Prepared) return;
            DismissFrame();
            Restore();RefreshSource();
            ShowFolder();
        }
        void BeginCapture() {
            if(state!=Phase.Prepared || choosing || modal) return;
            if(area==null || !area.Valid) {
                BackHome();return;
            }
            string path;
            try {path=prefs.CreatePath();}
            catch(Exception e) {BackHome();Explain("无法写入保存位置，请检查磁盘或更换文件夹。\n"+e.Message);return;}
            DismissFrame();
            prefs.Save(); afterSave.Stop();
            requestedStop=pausePending=retry=pausedByMinimize=false; lastCheck=-1;lastTrayText="";
            note=failure=null;
            elapsed.Reset();
            job=new Job {Path=path, Fps=Preferences.Rates[prefs.Rate], Preset=prefs.Quality,
                Hardware=prefs.Hardware,Sound=prefs.Sound,Mic=prefs.Mic,Clicks=prefs.Clicks,Pointer=prefs.Pointer};
            if(SelectedWindow!=null) {job.Handle=SelectedWindow.Handle.ToInt64();SelectedWindow.Activate();}
            else {
                var region=area.Initial;
                job.Device=area.Device;
                job.X=region.X-area.Desktop.X; job.Y=region.Y-area.Desktop.Y;
            }
            state=Phase.Countdown; Hide();
            pauseBound=Register(2,prefs.PauseKey);
            bar=new FloatingBar(Stop,TogglePause,pauseBound?Preferences.Keys[prefs.PauseKey]:"",startBound?Preferences.Keys[prefs.StartKey]:"");
            frame=new RecordingFrame();
            bar.Place(area.Bounds);
            tray.Visible=true;
            escapeBound=RegisterHotKey(Handle,3,0x4000,0x1B);
            stage.Restart();
            RenderBar();
            bar.Show();
            tick.Interval=TimeSpan.FromMilliseconds(SelectedWindow==null?150:50);
            tick.Start();
        }
        void Start() {
            if(escapeBound) UnregisterHotKey(Handle,3);
            escapeBound=false;
            if(SelectedWindow!=null && (!SelectedWindow.Valid || SelectedWindow.Minimized)) {Finish(false,"目标窗口已关闭或最小化，请重新选择。");return;}
            if(!area.Valid) {
                Finish(false,"显示器配置发生变化，请重新选择录制范围。");return;
            }
            var size=area.Bounds;
            if(size.Width<2 || size.Height<2) {Finish(false,"无法读取目标尺寸，请重新选择。");return;}
            job.SetGeometry(size.Width,size.Height,prefs.Scale);
            state=Phase.Starting;
            stage.Restart();
            if(SelectedWindow==null && (!frame.Excluded || !bar.CanExclude)) {
                Finish(false,"当前系统无法将范围提示排除在视频外，请检查 Windows 版本或改为单击选择应用窗口。");
                return;
            }
            if(!prefs.Floating) bar.SetCompact(true);
            RenderBar();
            try {
                int id=++generation;
                capture=new CaptureProcess(exe,job,delegate(string message) {
                    Dispatcher.BeginInvoke(new Action(delegate { if(id==generation) Receive(message); }));
                });
            } catch(Exception e) {Finish(false,e.Message);}
        }
        void Receive(string message) {
            if(state==Phase.Ready) return;
            if(message=="Recording") {
                if(requestedStop) {capture.Write("Stop");return;}
                state=Phase.Recording; pausePending=false; elapsed.Start();
            } else if(message=="Paused") {
                if(!requestedStop) state=Phase.Paused;
                pausePending=false;elapsed.Stop();
            } else if(message=="Finishing") {
                elapsed.Stop(); state=Phase.Saving;
            } else if(message=="Complete") {
                if(File.Exists(job.Path) && new FileInfo(job.Path).Length>0) Finish(true,null);
                else Finish(false,"没有生成视频，请检查保存位置。");
                return;
            } else if(message.StartsWith("Error ")) {
                failure=message.Substring(6);
            } else if(message.StartsWith("Exit ")) {
                // Retry only before any recording began. Never replace a nonempty partial clip.
                if(!retry && !requestedStop && state==Phase.Starting && job.Hardware &&
                    (failure==null || !failure.StartsWith("找不到默认")) && (!File.Exists(job.Path) || new FileInfo(job.Path).Length==0)) {
                    retry=true; job.Hardware=false; job.UseWgc=true; failure=null;
                    Start();return;
                }
                Finish(false,failure??("录制进程已退出 ("+message.Substring(5)+")。请检查音频设备、显卡驱动或尝试关闭硬件编码。"));
                return;
            }
            RenderBar();
        }
        void TogglePause() {
            if(pausePending || (state!=Phase.Recording && state!=Phase.Paused)) return;
            if(state==Phase.Paused && SelectedWindow!=null && SelectedWindow.Minimized) {
                pausedByMinimize=true;SelectedWindow.Activate();return;
            }
            pausePending=true;
            capture.Write(state==Phase.Paused?"Resume":"Pause");
        }
        void Stop() {
            if(state==Phase.Ready || state==Phase.Prepared || state==Phase.Saving) return;
            if(state==Phase.Countdown) {Finish(false,null);return;}
            requestedStop=true;
            elapsed.Stop(); stage.Restart(); state=Phase.Saving;
            capture.Write("Stop");RenderBar();
        }
        void Finish(bool saved,string error) {
            bool cancelledCountdown=state==Phase.Countdown && !saved && error==null;
            generation++;
            tick.Stop();elapsed.Stop();
            if(escapeBound) UnregisterHotKey(Handle,3);
            escapeBound=false;
            tray.Visible=false;
            ReleasePauseKey();
            state=Phase.Ready;
            if(frame!=null) {frame.Dispose();frame=null;}
            if(bar!=null) {bar.Dismiss();bar=null;}
            capture=null;
            if(saved) {prefs.Remember(job.Path,Preferences.Time(elapsed.Elapsed));prefs.Save();}
            if(closeAfter) {Close();return;}
            if(cancelledCountdown && area!=null && area.Valid) {
                Prepare();
                return;
            }
            Restore();RefreshSource();
            if(saved) ShowSaved(job.Path); else ShowFolder();
            if(!string.IsNullOrEmpty(error)) Explain("录制未完成。\n"+error);
            else if(note!=null) Explain(note);
        }
        void Tick() {
            if(state==Phase.Prepared) {
                if(!area.Valid) {BackHome();return;}
                if(SelectedWindow!=null && SelectedWindow.Minimized) {frame.Hide();return;}
                frame.Update(area.Bounds,false,true);
                selectionBar.SetArea(area);
                return;
            }
            if(state==Phase.Ready) return;
            if(state==Phase.Countdown && stage.ElapsedMilliseconds>=Math.Max(300,Preferences.Seconds[prefs.Countdown]*1000)) {
                Start();return;
            }
            if(state==Phase.Recording || state==Phase.Paused) {
                int second=(int)elapsed.Elapsed.TotalSeconds;
                if(SelectedWindow!=null && !SelectedWindow.Valid) {
                    note="目标窗口已关闭，录像已保存。";Stop();return;
                }
                if(SelectedWindow!=null && !pausePending) {
                    if(state==Phase.Recording && SelectedWindow.Minimized) {
                        pausedByMinimize=true;TogglePause();
                    } else if(state==Phase.Paused && pausedByMinimize && !SelectedWindow.Minimized) {
                        pausedByMinimize=false;TogglePause();
                    }
                }
                if(second/5!=lastCheck) {
                    lastCheck=second/5;
                    if(Preferences.Free(prefs.Folder)<128L*1024*1024) {
                        note="磁盘空间不足，已提前停止并保存录像。"; Stop();return;
                    }
                }
            }
            RenderBar();
        }
        string lastTrayText="";
        void RenderBar() {
            string time=Preferences.Time(elapsed.Elapsed);
            bool paused=state==Phase.Paused;
            bool counting=state==Phase.Countdown;
            bool active=paused || state==Phase.Recording;
            if(SelectedWindow!=null && (!SelectedWindow.Valid || SelectedWindow.Minimized)) frame.Hide();
            else {
                var bounds=area.Bounds;
                frame.Update(bounds,paused,!active);
                bar.Place(bounds);
            }
            if(counting) {
                int n=Preferences.Seconds[prefs.Countdown]-(int)stage.Elapsed.TotalSeconds;
                time=n>0?n+" 秒后开始":"即将开始";
            } else if(state==Phase.Starting) time=retry?"切换编码器":"正在启动";
            else if(state==Phase.Saving) time="正在保存";
            if(lastTrayText==time && bar.Paused==paused) return;
            lastTrayText=time;
            pauseItem.Enabled=active;
            pauseItem.Text=paused?"继续录制":"暂停录制";
            stopItem.Text=counting?"取消录制":"停止并保存";
            stopItem.Enabled=state!=Phase.Saving;
            tray.Text="RecScreen  ·  "+(paused?"已暂停  ":active?"录制中  ":"")+time;
            bar.Update(time,paused,active,counting,state==Phase.Saving);
        }
    }
}
