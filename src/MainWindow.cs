using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using FilePath=System.IO.Path;

namespace RecScreen {
    internal sealed partial class MainWindow : UI {
        readonly Preferences prefs;
        CaptureArea area;
        readonly Button chooseArea=Btn(null,null,null,52,252);
        readonly TextBlock status=Label("先选区域，再点框顶的 REC",13.5,Sub);
        readonly Grid lastArea=new Grid { Width=278,Height=52 };
        readonly CheckBox sound, microphone;
        readonly Grid location=new Grid();
        readonly Border keyTag=Box(null,"#30203770",5);
        readonly DispatcherTimer afterSave=new DispatcherTimer { Interval=TimeSpan.FromSeconds(12) };
        bool choosing;
        bool modal;
        readonly string exe=System.Reflection.Assembly.GetExecutingAssembly().Location;

        internal MainWindow(Preferences settings,bool design=false):base(App.Title,744,482) {
            prefs=settings;
            var history=Btn(Center(Row(IconOf("history",17),Gap(7),Label("录制记录",13.5,Sub))),delegate{ShowPage(false);},"录制记录",34,100);
            var commands=Row(history,Gap(6),IconBtn("gear","录制设置",delegate{ShowPage(true);},19),
                Gap(14),new Border { Width=1,Height=16,Background=Brush(Line) },Gap(11),
                IconBtn("min","最小化",delegate{WindowState=WindowState.Minimized;},19),
                IconBtn("close","关闭",Close,18));
            var header=Pair(Row(Gap(24),new Image { Width=29,Height=29,Source=Logo },Gap(10),
                Label(App.Title,20,Ink,true)),MarginOf(commands,0,0,14));
            header.Height=68; header.Background=Brush(Dark); Draggable(header);

            chooseArea.Background=Brush("#346FE7");
            keyTag.Padding=new Thickness(7,2,7,3);
            chooseArea.Content=Center(Row(IconOf("region",21,"White"),Gap(10),Label("选择录制区域",16.5,"White",true),Gap(12),keyTag));
            Hint(chooseArea,"拖动框选、单击窗口或点屏幕边缘选全屏");
            chooseArea.Click+=delegate {SelectArea(false);};
            var preview=new Grid { Height=237 };
            preview.Clip=Geometry.Parse("M0 237V12Q0 0 12 0H384Q396 0 396 12V237Z");
            preview.Children.Add(new Scope());
            preview.Children.Add(Stack(Space(59),Center(chooseArea),Space(13),Center(status)));
            var gestures=Center(Row(IconOf("region",17,"#97B9FF"),Gap(7),Label("拖动框选",13,Sub),Gap(24),
                IconOf("window",17,"#97B9FF"),Gap(7),Label("单击窗口",13,Sub),Gap(24),
                IconOf("display",17,"#97B9FF"),Gap(7),Label("点边缘全屏",13,Sub)));
            gestures.Height=64;
            var left=Box(Stack(preview,Rule(),gestures),"#20212B",13,"#343541");
            left.Width=398;left.HorizontalAlignment=HorizontalAlignment.Left;
            sound=Toggle("sound","系统声音",prefs.Sound,delegate(bool on){prefs.Sound=on;},"录制默认播放设备的声音",54);
            microphone=Toggle("mic","麦克风",prefs.Mic,delegate(bool on){prefs.Mic=on;},"录制默认麦克风的声音",54);
            var options=Group(
                sound,microphone,
                Toggle("pointer","显示鼠标",prefs.Pointer,delegate(bool on){prefs.Pointer=on;},"在视频中显示鼠标指针",54));
            var quality=Select(Preferences.QualityNames,prefs.Quality,delegate(int i){prefs.Quality=i;});
            quality.ToolTip="标准节省空间，高清适合日常录制，超清适合小字和细线。\n画质越高文件越大，录制文字建议将输出尺寸设为原始尺寸。";
            var rate=Select(Preferences.Rates.Select(r=>r+" FPS").ToArray(),prefs.Rate,delegate(int i){prefs.Rate=i;});
            rate.ToolTip="最高帧率。静止画面会减少重复帧";
            var video=Group(Field("quality","画质",quality,54),Field("fps","帧率",rate,55));
            var right=Stack(options,Space(14),video); right.Width=278;
            var body=Pair(left,right);
            afterSave.Tick+=delegate {ShowFolder();};
            var bottom=Pair(MarginOf(location,0,0,20),lastArea);
            Content=Stack(header,Space(6),MarginOf(body,24,0,24),Space(19),Rule(),Space(16),MarginOf(bottom,24,0,24));
            RefreshSource(); ShowFolder();
            if(design) {UpdateKeys(true,true);return;}
            InitializeSession();
            SourceInitialized+=delegate {
                var h=new WindowInteropHelper(this).Handle;
                HwndSource.FromHwnd(h).AddHook(Hook);
                BindKeys();
            };
            Closed+=delegate { UnbindKeys(); tray.Dispose(); prefs.Save(); };
            Activated+=delegate {if(state==Phase.Ready && !choosing) RefreshSource();};
        }
        void ShowPage(bool settings) {
            modal=true;
            try {
                new Details(this,prefs,settings).ShowDialog();
                if(settings){ BindKeys(); ShowFolder(); }
                prefs.Save();
            } finally { modal=false; }
        }
        void ShowFolder() {
            afterSave.Stop(); location.Children.Clear();
            var folder=Label(prefs.Folder,13.5,Sub);
            long bytes=Preferences.Free(prefs.Folder);
            var free=Label(bytes==long.MaxValue?"":("剩余 "+Preferences.Size(bytes)),12,Dim);
            var title=Row(Label("保存位置",13.5,Ink,true),Gap(12),free);
            var copy=Stack(title,Space(3),folder);
            var open=Btn(Pair(MarginOf(IconOf("folder",23),6,0,13),copy,true),delegate {
                try {Directory.CreateDirectory(prefs.Folder);Preferences.Open(prefs.Folder);}
                catch(Exception e){Explain(e.Message);}
            },"打开保存文件夹\n"+prefs.Folder,54);
            var choose=IconBtn("change","更改保存位置",ChangeFolder,17);
            location.Children.Add(Pair(open,choose));
        }
        void ChangeFolder() {
            modal=true;
            try {
                string result=FolderPicker.Select(this,prefs.Folder);
                if(result!=null) { prefs.Folder=result; prefs.Save(); ShowFolder(); }
            } catch(Exception e) {Explain("无法打开文件夹选择器。\n"+e.Message);}
            finally {modal=false;}
        }
        void ShowSaved(string path) {
            location.Children.Clear();
            var name=Label(FilePath.GetFileName(path),13,Sub);
            var done=Stack(Row(IconOf("check",16,"#66DFB2"),Gap(6),Label("录制已保存",14,"#66DFB2",true)),Space(4),name);
            var play=Btn(Center(Row(IconOf("play",16),Gap(5),Label("播放",13))),delegate{Preferences.Open(path);},"播放刚保存的录像",34,68);
            play.Background=Brush("#30313D");
            location.Children.Add(Pair(done,Row(play,Gap(4),IconBtn("folder","在文件夹中显示",delegate{Preferences.Open(path,true);},19),IconBtn("close","收起",ShowFolder,15))));
            afterSave.Start();
        }


        void RefreshSource() {
            sound.IsChecked=prefs.Sound;microphone.IsChecked=prefs.Mic;
            lastArea.Children.Clear();
            if(area!=null && area.Valid) {
                var rect=area.Bounds;
                var reopen=Btn(Center(Row(IconOf("region",17,"#96BDFF"),Gap(9),Label("恢复上次选区",13,Ink,true),
                    Gap(12),Label(rect.Width+" × "+rect.Height,13,Sub))),delegate {Prepare();},"恢复蓝框，确认范围后可再录一段",40);
                reopen.Background=Brush(PanelColor);
                lastArea.Children.Add(reopen);
            } else {
                var format=Row(Label("MP4",13.5,Sub,true),Gap(12),Label("H.264",13.5,Dim));
                format.HorizontalAlignment=HorizontalAlignment.Right;
                lastArea.Children.Add(format);
            }
            RefreshStatus();
        }
        void SelectArea(bool edit) {
            if(choosing || (state!=Phase.Ready && state!=Phase.Prepared)) return;
            bool fromFrame=state==Phase.Prepared;
            if(fromFrame) DismissFrame();
            choosing=true;
            Hide();
            AreaPicker.Pick(edit?area:null,delegate(CaptureArea result) {
                choosing=false;
                if(result!=null) area=result;
                if((result!=null || fromFrame) && area!=null && area.Valid) Prepare();
                else Restore();
            });
        }
    }
}
