using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using static RecScreen.Look;

namespace RecScreen;

sealed class Picker : Window
{
    readonly Selection canvas;
    readonly WriteableBitmap image;
    bool applied;
    readonly Action<Area?,bool> done;
    public Picker(Area screen, double scale, Area? initial, Action<Area?,bool> finish)
    {
        done=finish;
        Title="RecScreen · 选择区域";
        Background=Brush("#14161D");
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Width=980; Height=680; MinWidth=430; MinHeight=270;
        if (!Desktop.Wayland) {
            SystemDecorations=SystemDecorations.None;
            WindowStartupLocation=WindowStartupLocation.Manual;
            Position=new PixelPoint(screen.X,screen.Y);
            MinWidth=MinHeight=0; Width=screen.W/scale; Height=screen.H/scale;
            CanResize=false; Topmost=true;
        }
        image=Desktop.Snapshot(screen);
        var hint=Text("",13);
        var rec=Button("●  REC",()=>Confirm(true),"#CE3552");
        var keep=Button("固定选区",()=>Confirm(false));
        canvas=new Selection(screen,image,initial,(a,locked)=>{
            hint.Text=locked ? a.Dimensions+(a.Window!=0 ? "  跟随窗口":"") :
                Desktop.Wayland ? "拖动框选，也可录制整个画面" : "拖动框选 · 单击窗口 · 点边缘全屏";
            keep.IsEnabled=rec.IsEnabled=locked;
        });
        var cancel=Button("取消",Close);
        var reset=Button("重选",()=>canvas.Reset());
        var commands=Row(8,hint,reset,keep,rec,cancel);
        commands.HorizontalAlignment=HorizontalAlignment.Center;
        var bar=Card(commands,8);
        bar.HorizontalAlignment=HorizontalAlignment.Center;
        bar.VerticalAlignment=VerticalAlignment.Bottom;
        bar.Margin=new Thickness(0,0,0,10);
        var scene=new Panel { Children={canvas,bar} };
        canvas.Invoking=y=>{
            if (!Desktop.Wayland)
                bar.VerticalAlignment=y>Bounds.Height-78 ? VerticalAlignment.Top : VerticalAlignment.Bottom;
        };
        if (Desktop.Wayland) {
            canvas.Margin=new Thickness(12,10,12,96);
            var tip=Text(Desktop.portal_is_window()==0 ?
                "开始后控制条会收起，可在任务栏恢复并停止录制" : "共享窗口 · 可在预览中调整范围",13,"#C0CCEC");
            tip.HorizontalAlignment=HorizontalAlignment.Center;
            tip.VerticalAlignment=VerticalAlignment.Bottom;
            tip.Margin=new Thickness(0,0,0,69);
            scene.Children.Add(tip);
            ToolTip.SetTip(reset,"重新框选或单击预览图，恢复整个画面");
        }
        Content=scene;
        KeyDown+=(_,e)=>{
            if (e.Key==Key.Escape) Close();
            else if (e.Key==Key.Enter) Confirm(false);
            else if (e.Key==Key.F9 && Desktop.Wayland) Confirm(true);
            else canvas.Nudge(e.Key,e.KeyModifiers.HasFlag(KeyModifiers.Shift)?10:2);
            e.Handled=true;
        };
        Opened+=(_,_)=>canvas.Focus();
        Closed+=(_,_)=>{image.Dispose(); if (!applied) done(null,false);};
    }
    public void Confirm(bool start)
    {
        if (!canvas.Locked || applied) return;
        applied=true;
        var a=canvas.Value;
        Close();
        done(a,start);
    }
}

sealed class Selection : Control
{
    readonly Area screen;
    readonly WriteableBitmap image;
    readonly Area[] windows = new Area[512];
    readonly int count;
    readonly Action<Area,bool> changed;
    public Action<double>? Invoking;
    public Area Value { get; private set; }
    public bool Locked { get; private set; }
    int startX, startY, handle;
    StandardCursorType? lastCursor;
    bool dragging;
    Area original;
    double R => Math.Min(Bounds.Width/screen.W, Bounds.Height/screen.H);
    double Left => (Bounds.Width-screen.W*R)/2;
    double Top => (Bounds.Height-screen.H*R)/2;
    Rect View(Area a)=>new(Left+(a.X-screen.X)*R,Top+(a.Y-screen.Y)*R,a.W*R,a.H*R);

    public Selection(Area bounds,WriteableBitmap source, Area? initial, Action<Area,bool> callback)
    {
        screen=bounds; image=source; changed=callback;
        Focusable=true;
        ClipToBounds=true;
        if (!Desktop.Wayland) count=Desktop.desktop_list(windows,windows.Length);
        Set(initial??screen, initial!=null || Desktop.Wayland);
    }

    void Set(Area box,bool locked=true)
    {
        Value=box.Even(); Locked=locked;
        changed(Value,locked); InvalidateVisual();
    }
    public void Reset() => Set(screen,false);

    Area Hit(int x,int y)
    {
        if (x<=screen.X+5 || x>=screen.Right-6 || y<=screen.Y+5 || y>=screen.Bottom-6) return screen;
        for (int i=0;i<count;i++) {
            var w=windows[i];
            if (!w.Contains(x,y)) continue;
            int l=Math.Max(w.X,screen.X),t=Math.Max(w.Y,screen.Y);
            var visible=new Area(l,t,Math.Min(w.Right,screen.Right)-l,Math.Min(w.Bottom,screen.Bottom)-t);
            if (visible.W<64 || visible.H<64) return screen;
            return visible==w with {Window=0} ? w : visible;
        }
        return screen;
    }

    int Handle(int x,int y)
    {
        if (!Locked) return 0;
        int pad=Math.Max(5,(int)(8/R));
        var v=Value;
        if (x<v.X-pad || x>v.Right+pad || y<v.Y-pad || y>v.Bottom+pad) return 0;
        int h=(Math.Abs(x-v.X)<=pad?1:Math.Abs(x-v.Right)<=pad?2:0) |
              (Math.Abs(y-v.Y)<=pad?4:Math.Abs(y-v.Bottom)<=pad?8:0);
        return h!=0 ? h : Desktop.Wayland && v==screen.Even() ? 0 : 16;
    }

    (int,int) PointAt(Point p) => (
        Math.Clamp((int)((p.X-Left)/R)+screen.X,screen.X,screen.Right-1),
        Math.Clamp((int)((p.Y-Top)/R)+screen.Y,screen.Y,screen.Bottom-1));

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        var p=e.GetCurrentPoint(this);
        if (p.Properties.IsRightButtonPressed) { Reset(); return; }
        if (!p.Properties.IsLeftButtonPressed || !View(screen).Contains(p.Position)) return;
        Focus();
        (startX,startY)=PointAt(p.Position);
        handle=Handle(startX,startY);
        original=Value;
        dragging=true;
        e.Pointer.Capture(this);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        var p=e.GetPosition(this);
        var (x,y)=PointAt(p);
        if (!dragging) {
            if (!Locked) Set(Hit(x,y),false);
            var next=Handle(x,y) switch {
                1 or 2=>StandardCursorType.SizeWestEast, 4 or 8=>StandardCursorType.SizeNorthSouth,
                5 or 10=>StandardCursorType.TopLeftCorner, 6 or 9=>StandardCursorType.TopRightCorner,
                16=>StandardCursorType.SizeAll, _=>StandardCursorType.Cross
            };
            if (lastCursor!=next) {
                var old=Cursor;
                Cursor=new Cursor(next);
                if (lastCursor!=null) old?.Dispose();
                lastCursor=next;
            }
            return;
        }
        int dx=x-startX,dy=y-startY;
        if (handle==16) { Move(original,dx,dy); return; }
        if (handle==0) {
            if (Math.Abs(dx)+Math.Abs(dy)<6) return;
            int w=Math.Max(64,Math.Abs(dx)),h=Math.Max(64,Math.Abs(dy));
            Set(new Area(Math.Min(screen.Right-w,Math.Min(x,startX)),Math.Min(screen.Bottom-h,Math.Min(y,startY)),w,h));
            return;
        }
        int l=original.X,r=original.Right,t=original.Y,b=original.Bottom;
        if ((handle&1)!=0) l=Math.Min(x,r-64);
        if ((handle&2)!=0) r=Math.Max(x+1,l+64);
        if ((handle&4)!=0) t=Math.Min(y,b-64);
        if ((handle&8)!=0) b=Math.Max(y+1,t+64);
        Set(new Area(l,t,r-l,b-t));
    }

    void Move(Area a,int dx,int dy) => Set(new Area(
        Math.Clamp(a.X+dx,screen.X,screen.Right-a.W),
        Math.Clamp(a.Y+dy,screen.Y,screen.Bottom-a.H),a.W,a.H));

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (!dragging) return;
        dragging=false; e.Pointer.Capture(null);
        var pos=e.GetPosition(this);
        var (x,y)=PointAt(pos);
        if (handle==0 && Math.Abs(x-startX)+Math.Abs(y-startY)<6) Set(Hit(x,y));
        Invoking?.Invoke(pos.Y);
    }

    public void Nudge(Key key,int step)
    {
        if (!Locked) return;
        if (key==Key.Up) Move(Value,0,-step);
        if (key==Key.Down) Move(Value,0,step);
        if (key==Key.Left) Move(Value,-step,0);
        if (key==Key.Right) Move(Value,step,0);
    }

    public override void Render(DrawingContext c)
    {
        var v=View(screen); var a=View(Value);
        c.DrawImage(image,v);
        var shade=Brush("#99060B17");
        void Fill(double x,double y,double w,double h) { if (w>0 && h>0) c.FillRectangle(shade,new Rect(x,y,w,h)); }
        Fill(v.X,v.Y,v.Width,a.Y-v.Y);
        Fill(v.X,a.Bottom,v.Width,v.Bottom-a.Bottom);
        Fill(v.X,a.Y,a.X-v.X,a.Height);
        Fill(a.Right,a.Y,v.Right-a.Right,a.Height);
        var pen=new Pen(Brush("#3986FF"),2);
        c.DrawRectangle(null,pen,a);
        if (!Locked) return;
        foreach (var x in new[]{a.X,a.Center.X,a.Right})
            foreach (var y in new[]{a.Y,a.Center.Y,a.Bottom})
                if (x!=a.Center.X || y!=a.Center.Y)
                    c.DrawRectangle(Brushes.White,pen,new Rect(x-4,y-4,8,8),2,2);
    }
}
