using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Input;

namespace RecScreen {
    internal static class FolderPicker {
        [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")] class Dialog {}
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("42F85136-DB7E-439C-85F1-E4075D135FC8")]
        interface IFileDialog {
            [PreserveSig] int Show(IntPtr parent);
            void SetFileTypes(); void SetFileTypeIndex(); void GetFileTypeIndex(); void Advise(); void Unadvise();
            void SetOptions(uint options); void GetOptions(out uint options);
            void SetDefaultFolder(IShellItem item); void SetFolder(IShellItem item);
            void GetFolder(); void GetCurrentSelection(); void SetFileName(); void GetFileName();
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel(); void SetFileNameLabel();
            void GetResult(out IShellItem item);
        }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
        interface IShellItem {
            void BindToHandler(); void GetParent();
            void GetDisplayName(uint type,[MarshalAs(UnmanagedType.LPWStr)]out string path);
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
        static extern int SHCreateItemFromParsingName(string path,IntPtr ctx,ref Guid iid,out IShellItem item);
        internal static string Select(Window owner,string folder) {
            var dialog=(IFileDialog)new Dialog();
            IShellItem initial=null,result=null;
            try {
                uint options;dialog.GetOptions(out options);
                dialog.SetOptions(options|0x20|0x40|0x800);
                dialog.SetTitle("选择录像保存位置");
                var id=typeof(IShellItem).GUID;
                if(Directory.Exists(folder) && SHCreateItemFromParsingName(folder,IntPtr.Zero,ref id,out initial)==0)
                    dialog.SetFolder(initial);
                int hr=dialog.Show(new WindowInteropHelper(owner).Handle);
                if(hr==unchecked((int)0x800704C7)) return null;
                Marshal.ThrowExceptionForHR(hr);
                dialog.GetResult(out result);
                string path;result.GetDisplayName(0x80058000,out path);
                return path;
            } finally {
                if(initial!=null) Marshal.ReleaseComObject(initial);
                if(result!=null) Marshal.ReleaseComObject(result);
                Marshal.ReleaseComObject(dialog);
            }
        }
    }

    internal sealed class Details : UI {
        readonly Preferences prefs;
        internal Details(Window parent,Preferences settings,bool config):base(config?"录制设置":"录制记录",config?448:540,config?528:442) {
            prefs=settings;
            Owner=parent;
            WindowStartupLocation=WindowStartupLocation.CenterOwner;
            ShowInTaskbar=false;
            var header=Pair(Row(IconOf(config?"gear":"history",20,Pink),Gap(10),Label(Title,17,Ink,true)),IconBtn("close","关闭",Close));
            header.Height=60;header.Background=Brush(Dark);Draggable(header);
            Content=MarginOf(Stack(header,config?Options():History()),20,0,20);
            KeyDown+=delegate(object s,KeyEventArgs e) {if(e.Key==Key.Escape) Close();};
            Closing+=delegate(object s,System.ComponentModel.CancelEventArgs e) {
                if(config && prefs.StartKey==prefs.PauseKey && prefs.StartKey!=9) {
                    e.Cancel=true;Explain("开始和暂停需要使用不同的快捷键。");
                }
            };
        }
        FrameworkElement Options() {
            var rec=Select(Preferences.Keys,prefs.StartKey,delegate(int i){prefs.StartKey=i;},162);
            var pause=Select(Preferences.Keys,prefs.PauseKey,delegate(int i){prefs.PauseKey=i;},162);
            var countdown=Select(new[]{"关闭","3 秒","5 秒"},prefs.Countdown,delegate(int i){prefs.Countdown=i;},162);
            var size=Select(Preferences.Scales,prefs.Scale,delegate(int i){prefs.Scale=i;},162);
            var bar=Toggle("window","显示完整控制条",prefs.Floating,delegate(bool b){prefs.Floating=b;},"关闭后保留计时条，单击计时条可展开");
            var gpu=Toggle("chip","优先使用硬件编码",prefs.Hardware,delegate(bool b){prefs.Hardware=b;},"使用可用的硬件加速，减少 CPU 占用");
            var clicks=Toggle("pointer","高亮鼠标点击",prefs.Clicks,delegate(bool b){prefs.Clicks=b;},"仅在显示鼠标时生效");
            clicks.IsEnabled=prefs.Pointer;
            var foot=Label("MP4  ·  H.264    /    音频使用系统默认设备",12.5,Dim);
            return Stack(Group(Field("clock","开始倒计时",countdown),Field("display","输出尺寸",size),gpu),
                Space(12),Group(Field("keys","开始 / 停止",rec),Field("keys","暂停 / 继续",pause),bar,clicks),Space(14),Center(foot));
        }
        FrameworkElement History() {
            var rows=Stack();
            if(prefs.History.Count==0) {
                rows.Children.Add(Stack(Space(110),Center(IconOf("history",40,Dim)),Space(16),Center(Label("还没有录制记录",16,Ink,true)),
                    Space(8),Center(Label("录制完成后，可以在这里播放视频或打开所在文件夹。",13,Sub))));
            } else {
                foreach(var clip in prefs.History) {
                    string path=clip.Path;
                    bool exists=File.Exists(path);
                    string size="";
                    if(exists) try {size=Preferences.Size(new FileInfo(path).Length);} catch {exists=false;}
                    var info=Label(clip.Created.ToString("yyyy-MM-dd   HH:mm")+"     ·     "+clip.Duration+"     ·     "+(exists?size:"文件已移动或删除"),12.5,Dim);
                    var name=Label(Path.GetFileName(path),14,Ink,true);
                    var play=Btn(Pair(Row(IconOf("play",22,Pink),Gap(14)),Stack(name,Space(5),info),true),
                        delegate{Preferences.Open(path);},path,64);
                    var show=IconBtn("folder","在文件夹中显示",delegate{Preferences.Open(path,true);});
                    play.IsEnabled=show.IsEnabled=exists;
                    rows.Children.Add(MarginOf(Box(MarginOf(Pair(play,show),14,0,12)),0,0,5,8));
                }
            }
            var scroll=new ScrollViewer {Content=rows,Height=322,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
            var open=Btn(Center(Row(IconOf("folder",17),Gap(8),Label("打开保存位置",13))),delegate{
                try{Directory.CreateDirectory(prefs.Folder);Preferences.Open(prefs.Folder);}catch(Exception ex){Explain(ex.Message);}
            },null,34,128);
            return Stack(scroll,Space(9),Pair(Label("最近 50 条  ·  仅保存在本机",12.5,Dim),open));
        }
    }
}
