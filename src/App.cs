using System;
using System.Reflection;
using System.Threading;
using System.Windows;
[assembly: AssemblyTitle("RecScreen")]
[assembly: AssemblyProduct("RecScreen")]
[assembly: AssemblyDescription("Windows 屏幕录制工具")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace RecScreen {
    internal static class App {
#if DEBUG
        internal const string Profile = "RecScreen.Dev";
        internal const string Title = "RecScreen DEV";
#else
        internal const string Profile = "RecScreen";
        internal const string Title = "RecScreen";
#endif
        [STAThread]
        static int Main(string[] args) {
            if(args.Length==1 && args[0]=="--worker") {
                try {
                    EmbeddedEngine.Load();
                    return RunWorker();
                } catch(Exception e) {
                    var output=new System.IO.StreamWriter(Console.OpenStandardOutput(),new System.Text.UTF8Encoding(false));
                    output.WriteLine("Error 无法加载录制引擎。"+e.GetBaseException().Message.Replace('\r',' ').Replace('\n',' '));
                    output.Flush();
                    return 1;
                }
            }
            try { return Run(); }
            catch (Exception e) {
                MessageBox.Show("启动失败。\n"+e.GetBaseException().Message,"RecScreen",MessageBoxButton.OK,MessageBoxImage.Warning);
                return 1;
            }
        }
        // Keep the mixed-mode assembly reference out of Main until the engine is available.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static int RunWorker() {return Engine.Run();}
        static int Run() {
            bool first;
            using (var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\"+Profile+".Show.v1",out first)) {
                if(!first) {signal.Set();return 0;}
                var app=new Application { ShutdownMode=ShutdownMode.OnMainWindowClose };
                UI.LoadTheme();
                var main=new MainWindow(Preferences.Read());
                var registration=ThreadPool.RegisterWaitForSingleObject(signal,delegate {
                    main.Dispatcher.BeginInvoke(new Action(main.Restore));
                },null,-1,false);
                try { return app.Run(main); }
                finally { registration.Unregister(null); }
            }
        }
    }
}
