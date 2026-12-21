using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using static RecScreen.Look;

namespace RecScreen;

sealed partial class Home
{
    enum Phase { Home, Choosing, Ready, Countdown, Busy, Recording, Paused, Saving }
    Phase state;
    Area screen, region;
    double scale=1;
    bool portal, autoPaused, overlap;
    Picker? picker;
    Window? bar;
    TextBlock label=null!, size=null!;
    Button record=null!, pause=null!, stop=null!, edit=null!, reset=null!;
    Recorder? capture;
    readonly Stopwatch countdown=new();

    async void Choose(bool adjust=false)
    {
        if (modal || state is not (Phase.Home or Phase.Ready)) return;
        state=Phase.Choosing;
        try {
            if (!adjust) {
                ReleaseSource();
                if (Desktop.Wayland) {
                    Hide();
                    var share=await Task.Run(()=>{
                        int rc=Desktop.portal_open(prefs.Cursor?1:0,out var w,out var h);
                        return (rc,w,h);
                    });
                    if (share.rc==-2) {Return();return;}
                    if (share.rc<0) throw new IOException(share.rc==-3?
                        "无法读取共享画面，请检查 PipeWire，或尝试共享整个屏幕。" :
                        "系统未提供屏幕共享，请检查桌面门户。");
                    portal=true;
                    screen=new Area(0,0,share.w,share.h);
                } else {
                    var s=Screens.ScreenFromWindow(this)??Screens.Primary!;
                    screen=new Area(s.Bounds.X,s.Bounds.Y,s.Bounds.Width,s.Bounds.Height);
                    scale=s.Scaling;
                }
            }
            if (screen.W<64 || screen.H<64) throw new IOException("录制范围至少需要 64 × 64 像素。");
            Desktop.Border(region,0);
            CloseBar();
            Hide();
            await Task.Delay(180);
            picker=new Picker(screen,scale,adjust?region:null,(box,start)=>{
                picker=null;
                if (box==null) { Return(); return; }
                region=box.Value;
                state=Phase.Ready;
                ShowBar();
                if (start) StartCountdown();
            });
            picker.Show();
            picker.Activate();
        } catch (Exception ex) {Return(ex.Message);}
    }

    void ReleaseSource()
    {
        if (portal) { Desktop.portal_close(); portal=false; }
    }

    void Return(string? error=null)
    {
        state=Phase.Home;
        Desktop.Border(region,0);
        CloseBar();
        ReleaseSource();
        autoPaused=false;
        capture=null;
        Show();
        WindowState=WindowState.Normal;
        Activate();
        if (error!=null) Message(error,true);
    }

    void CloseBar()
    {
        var current=bar; bar=null; current?.Close();
    }

    void ShowBar()
    {
        bar=new Window {Title="RecScreen · 录制控制",SystemDecorations=SystemDecorations.None,
            Topmost=true,Width=555,Height=52,CanResize=false,Background=Brush("#1A202E"),
            WindowStartupLocation=Desktop.Wayland ? WindowStartupLocation.CenterScreen : WindowStartupLocation.Manual};
        label=Text("",14,"#A4C5FF",true);
        size=Text(region.Dimensions,13,"#D5DCEF");
        size.Margin=new Thickness(6,0,0,0);
        var move=Row(12,size,label);
        move.Cursor=new Cursor(StandardCursorType.SizeAll);
        move.PointerPressed+=(_,e)=>{if (e.GetCurrentPoint(bar).Properties.IsLeftButtonPressed) bar?.BeginMoveDrag(e);};
        edit=Button("调整",()=>Choose(true));
        reset=Button("重选",()=>Choose());
        record=Button("●  REC",StartCountdown,"#CE3552");
        pause=Button("暂停",()=>_=TogglePause());
        stop=Button("取消",()=>_=Finish());
        var minimize=Button("─",()=>bar!.WindowState=WindowState.Minimized);
        ToolTip.SetTip(minimize,"收起到任务栏，点击任务栏图标恢复");
        bar.Content=new Border{Padding=new Thickness(8,6),Child=Pair(move,Row(6,edit,reset,record,pause,stop,minimize))};
        bar.Closing+=(_,e)=>{if (bar!=null) { e.Cancel=true; Dispatcher.UIThread.Post(()=>_=Finish()); }};
        bar.KeyDown+=(_,e)=>{
            if (e.Key==Key.Escape && state is Phase.Ready or Phase.Countdown) _=Finish();
            if (e.Key==Key.F9 && (shortcuts&1)==0) Toggle();
            if (e.Key==Key.F10 && (shortcuts&2)==0) _=TogglePause();
        };
        PlaceBar();
        UpdateBar();
        bar.Show();
    }

    void PlaceBar()
    {
        if (bar==null) return;
        int h=(int)Math.Ceiling(58*scale), w=(int)Math.Ceiling(bar.Width*scale);
        bool above=region.Y-screen.Y>=h,below=screen.Bottom-region.Bottom>=h;
        overlap=Desktop.Wayland || (!above && !below);
        if (Desktop.Wayland) return;
        int x=Math.Clamp(region.X,screen.X,Math.Max(screen.X,screen.Right-w));
        int y=above?region.Y-h:below?region.Bottom+4:screen.Y+8;
        bar.Position=new PixelPoint(x,y);
    }

    void UpdateBar()
    {
        if (bar==null) return;
        bool ready=state==Phase.Ready;
        edit.IsVisible=reset.IsVisible=record.IsVisible=ready;
        stop.Content=ready||state==Phase.Countdown?"取消":"■  停止";
        stop.IsEnabled=state is not (Phase.Saving or Phase.Busy);
        stop.Background=Brush(ready?"#32394A":"#BB344F");
        pause.IsVisible=state==Phase.Recording || state==Phase.Paused;
        pause.Content=state==Phase.Paused?"继续":"暂停";
        string detail=capture?.EncoderName??"";
        string time=capture?.Elapsed.ToString(@"hh\:mm\:ss")??"";
        label.Text=state switch {
            Phase.Ready=>"待录",
            Phase.Countdown=>$"即将录制  {Math.Max(1,prefs.Countdown-(int)countdown.Elapsed.TotalSeconds)}",
            Phase.Paused=>(autoPaused?"窗口最小化  ":"已暂停  ")+time,
            Phase.Recording=>$"●  {time}   {detail}",
            Phase.Saving=>"正在保存…",_=>"准备中…"
        };
        label.Foreground=Brush(state==Phase.Recording?"#FF617B":state==Phase.Paused?"#FFBB5A":"#AAC8FF");
        bar.Title="RecScreen · "+label.Text;
        ToolTip.SetTip(size,Desktop.Wayland?$"相对于共享画面 ({region.X}, {region.Y}) · {prefs.Fps} FPS":
            $"选区坐标 ({region.X}, {region.Y}) · {prefs.Fps} FPS");
        Desktop.Border(region,state==Phase.Recording?0xFF4265u:state==Phase.Paused?0xFFAA39u:0x3986FFu);
    }

    void Toggle()
    {
        if (state==Phase.Home) Choose();
        else if (state==Phase.Choosing) picker?.Confirm(true);
        else if (state==Phase.Ready) StartCountdown();
        else if (state is Phase.Recording or Phase.Paused or Phase.Countdown) _=Finish();
    }
    void StartCountdown()
    {
        if (state!=Phase.Ready) return;
        state=Phase.Countdown;
        countdown.Restart();
        UpdateBar();
    }

    async Task Begin()
    {
        state=Phase.Busy;
        UpdateBar();
        if (overlap && (Desktop.Wayland ? Desktop.portal_is_window()==0 : (shortcuts&1)!=0))
            bar!.WindowState=WindowState.Minimized;
        await Task.Delay(200);
        capture=new Recorder(prefs,region);
        try {
            await capture.Begin();
            state=Phase.Recording;
            UpdateBar();
        } catch (Exception e) { await Fail(e); }
    }
    async Task TogglePause(bool automatic=false)
    {
        if (state is not (Phase.Recording or Phase.Paused)) return;
        bool pausing=state==Phase.Recording;
        if (!pausing && autoPaused && !automatic) return;
        state=Phase.Busy;
        UpdateBar();
        try {
            if (pausing) await capture!.FinishSegment();
            else await capture!.Begin();
            autoPaused=automatic && pausing;
            state=pausing?Phase.Paused:Phase.Recording;
            UpdateBar();
        } catch (Exception e) { await Fail(e); }
    }

    async Task Fail(Exception e)
    {
        string warning=e.Message;
        if (capture!=null) {
            try {await capture.FinishSegment();} catch (Exception ex) {Console.Error.WriteLine(ex.Message);}
            if (capture.HasClips) {
                try { saved=await capture.Save(); play.IsVisible=true; warning+=" 可用片段已保存。"; }
                catch (Exception ex) {Console.Error.WriteLine(ex.Message);}
            }
            if (Directory.Exists(capture.Recovery)) warning+=" 临时文件位于 "+capture.Recovery;
        }
        Return(warning);
    }

    async Task Finish()
    {
        if (state==Phase.Ready) { Return(); return; }
        if (state==Phase.Countdown) { state=Phase.Ready; UpdateBar(); return; }
        if (state is not (Phase.Recording or Phase.Paused)) return;
        state=Phase.Saving;
        UpdateBar();
        try {
            saved=await capture!.Save();
            play.IsVisible=true;
            Message("已保存  "+Path.GetFileName(saved));
            Return();
        } catch (Exception e) { await Fail(e); }
    }

    void Tick()
    {
        if (shortcuts!=0) {
            int key=Desktop.desktop_keys();
            if (key==9) Toggle();
            if (key==10) _=TogglePause();
        }
        if (state is Phase.Home or Phase.Choosing or Phase.Saving or Phase.Busy) return;
        if (portal && Desktop.portal_alive()==0) {
            if (capture==null) Return("系统已结束共享。");
            else _=Finish();
            return;
        }
        if (region.Window!=0) {
            int valid=Desktop.desktop_window(region.Window,out var live);
            if (valid<0 || valid==1 && (live.W<region.W || live.H<region.H)) {
                if (capture==null) Return("窗口已关闭或缩小，请重新选择。");
                else _=Finish();
                return;
            }
            if (valid==0) {
                if (state==Phase.Recording) _=TogglePause(true);
                return;
            }
            if (live.X!=region.X || live.Y!=region.Y) {
                region=region with {X=live.X,Y=live.Y};
                PlaceBar();
                UpdateBar();
            }
            if (autoPaused && state==Phase.Paused) { _=TogglePause(true); return; }
        }
        if (state==Phase.Countdown && countdown.Elapsed.TotalSeconds>=prefs.Countdown) { _=Begin(); return; }
        if (state==Phase.Recording && capture!.Interrupted) { _=Finish(); return; }
        if (state==Phase.Recording) {
            var next=$"●  {capture!.Elapsed:hh\\:mm\\:ss}   {capture.EncoderName}";
            if (label.Text!=next) {label.Text=next;bar!.Title="RecScreen · "+next;}
        } else if (state==Phase.Countdown) UpdateBar();
    }
}
