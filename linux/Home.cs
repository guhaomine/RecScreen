using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using static RecScreen.Look;

namespace RecScreen;

sealed partial class Home : Window
{
    readonly Preferences prefs=Preferences.Read();
    readonly int shortcuts;
    readonly TextBlock notice=Text("",13,"#AFB6CF");
    readonly TextBlock folder=Text("",13,"#C1C6D6");
    readonly Button play;
    readonly DispatcherTimer timer=new(){ Interval=TimeSpan.FromMilliseconds(100) };
    string? saved;
    bool modal;

    public Home()
    {
        Title="RecScreen";
        Width=756; Height=498;
        CanResize=false;
        SystemDecorations=SystemDecorations.None;
        Background=Brush("#181A22");
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        if (!Desktop.Wayland) shortcuts=Math.Max(0,Desktop.desktop_open());
        var logo=new Border {
            Width=30,Height=30,CornerRadius=new(9),Background=Brush("#FF4265"),
            Child=new Border{Width=16,Height=16,BorderBrush=Brushes.White,BorderThickness=new(2),
                CornerRadius=new(5),Child=new Border{Width=6,Height=6,Background=Brushes.White,CornerRadius=new(3)}}
        };
        var caption=Row(10,logo,Text("RecScreen",20,"#FFFFFF",true));
        var head=Pair(caption,Row(8,Button("录制记录",History),Button("设置",Settings),
            Button("─",()=>WindowState=WindowState.Minimized),Button("✕",Close)));
        head.PointerPressed+=(_,e)=>{if(e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e);};
        var pick=Button("选择录制区域"+((shortcuts&1)!=0?"     F9":""),()=>Choose(),"#356CE3");
        pick.Width=252; pick.Height=52; pick.FontSize=17; pick.FontWeight=FontWeight.SemiBold;
        pick.HorizontalAlignment=HorizontalAlignment.Center;
        var subtitle=Text(Desktop.Wayland?"系统授权后，在预览里调整范围":"选好范围后，点击 REC 开始录制",13,"#BFC4D9");
        subtitle.HorizontalAlignment=HorizontalAlignment.Center;
        var hint=Text(Desktop.Wayland?"选择屏幕或窗口    ·    拖动裁剪":"拖动框选      单击窗口      点边缘全屏",13,"#C3C9DD");
        hint.HorizontalAlignment=HorizontalAlignment.Center;
        var hero=Column(12,new Border{Height=46},pick,subtitle,new Wave{Height=101},Rule(),hint);
        var left=Card(hero,0);
        left.Background=Brush("#1E202B");
        left.ClipToBounds=true;
        var select=Column(12,Card(Column(9,
            Switch("系统声音",prefs.Sound,v=>prefs.Sound=v),Rule(),
            Switch("麦克风",prefs.Mic,v=>prefs.Mic=v),Rule(),
            Switch("显示鼠标",prefs.Cursor,v=>prefs.Cursor=v))),
            Card(Column(9,
                Pick("画质",["标准","高清","超清"],prefs.Quality,i=>prefs.Quality=i),Rule(),
                Pick("帧率",["24 FPS","30 FPS","60 FPS"],Array.IndexOf(new[]{24,30,60},prefs.Fps),
                     i=>prefs.Fps=new[]{24,30,60}[i]))));
        select.Width=277;
        var body=Pair(left,select); body.ColumnSpacing=18; body.Height=306;
        folder.Text=prefs.Folder;
        var open=Button("打开文件夹",()=>Open(prefs.Folder));
        var change=Button("更改",ChangeFolder);
        play=Button("播放成片",()=>Open(saved!),"#346FE7"); play.IsVisible=false;
        var bottom=Pair(Column(6,notice,folder),Row(8,play,open,change));
        notice.Text="保存位置";
        Content=new Border{Padding=new Thickness(24,19),Child=Column(18,head,body,Rule(),bottom)};
        KeyDown+=(_,e)=>{if (e.Key==Key.F9 && (shortcuts&1)==0) Choose();};
        Closing+=(_,e)=>{
            if (state!=Phase.Home) {e.Cancel=true; _=Finish(); return;}
            prefs.Save();
        };
        timer.Tick+=(_,_)=>Tick();
        timer.Start();
    }

    Grid Switch(string title,bool value,Action<bool> apply)
    {
        var toggle=new ToggleSwitch { IsChecked=value,OffContent=null,OnContent=null,
            MinWidth=46,Width=50,Height=34 };
        toggle.IsCheckedChanged+=(_,_)=>{apply(toggle.IsChecked==true);prefs.Save();};
        return Pair(Text(title),toggle);
    }
    Grid Pick(string title,string[] labels,int selected,Action<int> apply)
    {
        var combo=new ComboBox{ItemsSource=labels,SelectedIndex=selected,Width=145,Height=34};
        combo.SelectionChanged+=(_,_)=>{if (combo.SelectedIndex>=0) { apply(combo.SelectedIndex); prefs.Save(); }};
        return Pair(Text(title),combo);
    }
    async void ChangeFolder()
    {
        modal=true;
        try {
            var result=await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions{
                Title="选择录像保存目录",AllowMultiple=false });
            if (result.FirstOrDefault()?.TryGetLocalPath() is string path) {
                prefs.Folder=folder.Text=path;
                prefs.Save();
            }
        } catch (Exception e) { Message(e.Message,true); }
        finally {modal=false;}
    }
    void Open(string path)
    {
        try {
            if (path==prefs.Folder) Directory.CreateDirectory(path);
            if (!File.Exists(path) && !Directory.Exists(path)) throw new IOException("文件已移动或删除。");
            Process.Start(new ProcessStartInfo("xdg-open"){ArgumentList={path},UseShellExecute=false});
        } catch (Exception e) { Message("无法打开文件或目录。"+e.Message,true); }
    }
    async void Dialog(string title,Control content,double height)
    {
        modal=true;
        var dialog=new Window{Title=title,Width=458,Height=height,Background=Background,CanResize=false,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=new Border{
                Padding=new Thickness(18),Child=content}};
        try { await dialog.ShowDialog(this); }
        finally {modal=false;}
    }
    void Settings() => Dialog("录制设置", Column(14,
        Switch("优先使用硬件编码",prefs.Hardware,v=>prefs.Hardware=v),
        Pick("录制倒计时",["关闭","3 秒","5 秒"],Array.IndexOf(new[]{0,3,5},prefs.Countdown),
            i=>prefs.Countdown=new[]{0,3,5}[i]),Rule(),
        Text(Desktop.Wayland?"Wayland · 系统授权后选择画面":"X11 · 快捷键仅在可用时启用"),
        Text($"开始 / 停止   {((shortcuts&1)!=0?"F9":"窗口内 F9")}        暂停 / 继续   {((shortcuts&2)!=0?"F10":"窗口内 F10")}",13,"#C6CDE7"),
        Text("系统声音包含其他应用的声音。",13,"#B8C2D7")),283);
    void History()
    {
        try {
            var list=Column(8);
            if (Directory.Exists(prefs.Folder))
                foreach (var file in Directory.EnumerateFiles(prefs.Folder,"RecScreen-*.mp4")
                           .OrderByDescending(File.GetLastWriteTimeUtc).Take(50)) {
                    list.Children.Add(Pair(Text(Path.GetFileName(file)),Button("播放",()=>Open(file))));
                }
            if (list.Children.Count==0) list.Children.Add(Text("当前保存目录还没有录像。"));
            Dialog("录制记录",new ScrollViewer{Content=list},393);
        } catch (Exception e) { Message(e.Message,true); }
    }
    void Message(string message,bool error=false)
    {
        notice.Text=message;
        notice.Foreground=Brush(error?"#FF8D99":"#73E2B5");
        ToolTip.SetTip(notice,message);
    }
}
