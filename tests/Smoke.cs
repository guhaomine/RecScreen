using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace RecScreen {
    class Pattern : Form {
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Bitmap background;
        public int Painted;
        public Pattern(bool large=false) {
            Text="RecScreen • 录屏测试";
            ClientSize=large?new Size(1920,1080):new Size(960,540);
            DoubleBuffered=true;
            StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.None;
            TopMost=true;
            background=new Bitmap(ClientSize.Width,ClientSize.Height);
            using(var g=Graphics.FromImage(background))
            using(var bg=new LinearGradientBrush(ClientRectangle,Color.FromArgb(28,25,55),Color.FromArgb(117,56,103),32f))
                g.FillRectangle(bg,ClientRectangle);
            SetStyle(ControlStyles.Opaque,true);
        }
        protected override void OnPaint(PaintEventArgs e) {
            Painted++;
            var g=e.Graphics;
            g.DrawImageUnscaled(background,0,0);
            g.ScaleTransform(ClientSize.Width/960f,ClientSize.Height/540f);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            int x=(int)(Math.Sin(clock.Elapsed.TotalSeconds*2)*310+442);
            g.FillEllipse(Brushes.Coral,x,303,76,76);
            using (var font=new Font("Segoe UI",30,FontStyle.Bold))
                g.DrawString("RecScreen    " + clock.Elapsed.ToString(@"mm\:ss\.ff"),font,Brushes.White,255,170);
        }
        [STAThread]
        static int Main(string[] args) {
            if(args.Contains("--worker")) return Engine.Run(delegate(Job job) {
                var options=Engine.Configure(job);
                // Test the default render endpoint and AAC muxing without storing desktop sound.
                foreach(var device in options.AudioOptions.AudioSources) device.Volume=0;
                return options;
            });
            Application.EnableVisualStyles();
            var form=new Pattern(args.Contains("--1080p"));
            var ticker=new Timer { Interval=10 };
            int phase=0;
            string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"录制-test-"+DateTime.Now.ToString("HHmmssfff")+".mp4");
            Console.WriteLine(file);
            var time=Stopwatch.StartNew();
            var sample=new Stopwatch();
            CaptureProcess capture=null;
            Process worker=null;
            double cpu=0;
            bool completed=false;
            bool region=args.Contains("--region");
            ticker.Tick+=delegate {
                form.Invalidate();
                if(phase==0 && time.ElapsedMilliseconds>450) {
                    phase=1;
                    var j=new Job { Handle=form.Handle.ToInt64(), Path=file, Hardware=!args.Contains("--cpu"),
                        Width=form.Width,Height=form.Height,Preset=1, Fps=args.Contains("--60")?60:30, Pointer=false, Sound=args.Contains("--audio") };
                    if(region) {
                        var screen=Screen.FromControl(form);
                        j.Handle=0; j.Device=screen.DeviceName;
                        j.X=form.Left-screen.Bounds.Left+40; j.Y=form.Top-screen.Bounds.Top+30;
                        j.Width=880; j.Height=480;
                    }
                    if(args.Contains("--scale")) { j.OutputWidth=640; j.OutputHeight=360; }
                    var exe=j.Sound ? Application.ExecutablePath : args.FirstOrDefault(a=>a.EndsWith(".exe")) ?? Application.ExecutablePath;
                    capture=new CaptureProcess(Path.GetFullPath(exe),j,delegate(string msg) {
                        form.BeginInvoke((Action)delegate {
                            Console.WriteLine("{0} ms   {1}",time.ElapsedMilliseconds,msg);
                            if(msg=="Recording" && phase==1) {
                                phase=2;
                                form.Painted=0;
                                sample.Start();
                                worker=Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)).FirstOrDefault(p=>p.Id!=Process.GetCurrentProcess().Id);
                                if(worker!=null) cpu=worker.TotalProcessorTime.TotalMilliseconds;
                            }
                            if(msg=="Complete") completed=true;
                            if(msg.StartsWith("Exit")) form.Close();
                        });
                    });
                }
                if(phase==2 && sample.ElapsedMilliseconds>1900){ phase++; capture.Write("Pause"); }
                if(phase==3 && sample.ElapsedMilliseconds>2900){ phase++; capture.Write("Resume"); }
                if(phase==4 && sample.ElapsedMilliseconds>5100){
                    phase++;
                    Console.WriteLine("Test window redraws/sec: {0:F2}",form.Painted/sample.Elapsed.TotalSeconds);
                    if(worker!=null && !worker.HasExited)
                        Console.WriteLine("Worker CPU {0:F2}%  peak working set {1:F1} MiB",(worker.TotalProcessorTime.TotalMilliseconds-cpu)*100/sample.Elapsed.TotalMilliseconds/Environment.ProcessorCount,worker.PeakWorkingSet64/1048576.0);
                    capture.Write("Stop");
                }
                if(time.ElapsedMilliseconds>18000) form.Close();
            };
            ticker.Start();
            Application.Run(form);
            return completed && File.Exists(file) && new FileInfo(file).Length>4096 ? 0 : 1;
        }
    }
}
