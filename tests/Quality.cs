using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ScreenRecorderLib;

namespace RecScreen {
    // A known window, never the user's desktop. A gray patch identifies each moving page
    // so the decoder can match the right reference even with variable frame rate.
    sealed class QualityTest : Form {
        const int W=1280, H=720;
        readonly Bitmap[] pages=new Bitmap[4];
        readonly Queue<string> variants;
        readonly Timer ticker=new Timer {Interval=16};
        readonly Stopwatch elapsed=new Stopwatch();
        CaptureProcess worker;
        bool recording,stopping;
        int page;
        readonly bool hardware;
        static readonly string Root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"quality");

        QualityTest(string[] args) {
            hardware=!args.Contains("--cpu");
            variants=new Queue<string>(args.Where(a=>!a.StartsWith("--")));
            Text="RecScreen · 画质对比";
            StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.None;
            ClientSize=new Size(W,H);
            DoubleBuffered=true;SetStyle(ControlStyles.Opaque,true);
            Directory.CreateDirectory(Root);
            for(int i=0;i<pages.Length;i++) {
                pages[i]=Chart(i);
                pages[i].Save(Path.Combine(Root,"ref"+i+".png"),System.Drawing.Imaging.ImageFormat.Png);
            }
            Shown+=delegate { Next();ticker.Start(); };
            ticker.Tick+=delegate {
                if(!recording && !stopping) Invalidate();
                if(recording) {
                    page=(int)(elapsed.ElapsedMilliseconds/100)%4;Invalidate();
                    if(elapsed.ElapsedMilliseconds>2200 && !stopping) {stopping=true;worker.Write("Stop");}
                }
                if(elapsed.ElapsedMilliseconds>12000) {Console.WriteLine("Timed out");Environment.Exit(1);}
            };
        }
        static Bitmap Chart(int page) {
            var image=new Bitmap(W,H,PixelFormat.Format32bppRgb);
            using(var g=Graphics.FromImage(image))
            using(var small=new Font("Microsoft YaHei UI",12,GraphicsUnit.Pixel))
            using(var mono=new Font("Consolas",13,GraphicsUnit.Pixel))
            using(var title=new Font("Segoe UI",23,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var patch=new SolidBrush(Color.FromArgb(32+64*page,32+64*page,32+64*page))) {
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.FromArgb(248,248,248));
                g.DrawString("RecScreen     /     1280 x 720     /     Detail check",title,Brushes.Black,22,10);
                for(int i=0;i<15;i++) {
                    g.DrawString("小字号测试    屏幕录制  行距与笔画     0123456789   Il1  0O   { } [ ]   —   "+(100+i),
                        small,Brushes.Black,22,52+i*17);
                    g.DrawString("const row = data.filter(n => n.value >= "+i+");",mono,Brushes.Black,495,52+i*17);
                }
                for(int x=855;x<1252;x+=4) g.DrawLine(Pens.Black,x,48,x+12,300);
                for(int y=320;y<H;y+=20) {
                    int line=(y-320)/20+page*20;
                    for(int c=0;c<4;c++) {
                        int x=c*320;
                        bool dark=(c+page)%2==0;
                        g.FillRectangle(dark?Brushes.Black:Brushes.White,x,y,320,20);
                        string text=(line*713+c*29).ToString("D5")+"   |  录屏画质  "+(line*971+c*17).ToString("X6")+"  |  "+(c+1)+" / 4";
                        g.DrawString(text,small,dark?Brushes.White:Brushes.Black,x+6,y+1);
                    }
                }
                g.FillRectangle(patch,0,0,16,16);
            }
            return image;
        }
        protected override void OnPaint(PaintEventArgs e) {e.Graphics.DrawImageUnscaled(pages[page],0,0);}
        void Next() {
            if(variants.Count==0) {ticker.Stop();Close();return;}
            var variant=variants.Dequeue();
            if(!System.Text.RegularExpressions.Regex.IsMatch(variant,"^(p[012]|q[0-9]{1,3}|[vc][0-9]{1,2})$"))
                throw new ArgumentException("Use p0 to p2, q1 to q100, or v/c followed by Mbps.");
            var stem=Path.Combine(Root,variant+(hardware?"":"-cpu"));
            var path=stem+".mp4";
            for(int i=2;File.Exists(path);i++) path=stem+"-"+i+".mp4";
            var job=new Job { Path=path,Handle=Handle.ToInt64(),Hardware=hardware,Fps=30,Width=W,Height=H };
            recording=stopping=false;
            page=0;Refresh();elapsed.Restart();
            worker=new CaptureProcess(Application.ExecutablePath,job,delegate(string msg) {
                BeginInvoke((Action)delegate {
                    if(msg=="Recording") {elapsed.Restart();recording=true;}
                    if(msg=="Complete") recording=false;
                    if(msg.StartsWith("Error")) Console.WriteLine(msg);
                    if(msg.StartsWith("Exit ")) {
                        if(!File.Exists(path) || new FileInfo(path).Length<2048 || msg!="Exit 0")
                            throw new InvalidOperationException(variant+" failed "+msg);
                        Console.WriteLine("{0}  {1:N0} bytes",variant,new FileInfo(path).Length);
                        Next();
                    }
                });
            });
        }
        static RecorderOptions Options(Job job) {
            string name=Path.GetFileNameWithoutExtension(job.Path).Split('-')[0];
            int value=int.Parse(name.Substring(1));
            job.Preset=name[0]=='p'?value:1;
            var opts=Engine.Configure(job);
            if(name[0]=='q') {
                opts.VideoEncoderOptions.Encoder=new H264VideoEncoder {BitrateMode=H264BitrateControlMode.Quality,EncoderProfile=H264Profile.High};
                opts.VideoEncoderOptions.Quality=value;
                opts.VideoEncoderOptions.Bitrate=4000000;
            } else if(name[0]=='v' || name[0]=='c') {
                opts.VideoEncoderOptions.Encoder=new H264VideoEncoder {BitrateMode=name[0]=='c'?H264BitrateControlMode.CBR:H264BitrateControlMode.UnconstrainedVBR,EncoderProfile=H264Profile.High};
                opts.VideoEncoderOptions.Bitrate=value*1000000;
            }
            return opts;
        }
        [STAThread]
        static int Main(string[] args) {
            if(args.Contains("--worker")) return Engine.Run(Options);
            Application.EnableVisualStyles();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.Run(new QualityTest(args));
            return 0;
        }
    }
}
