using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using ScreenRecorderLib;

namespace RecScreen {
    public sealed class Job {
        public string Path, Device;
        public long Handle;
        public int X, Y, Width, Height, OutputWidth, OutputHeight;
        public int Fps, Preset;
        public bool Sound, Mic, Pointer, Clicks, Hardware;
        public bool UseWgc;

        public void SetGeometry(int width,int height,int scale) {
            Width=width;Height=height;
            OutputWidth=OutputHeight=0;
            if(scale==0) return;
            int limit=scale==1?1080:720;
            double factor=Math.Min((double)limit/Math.Min(width,height),(limit*16d/9)/Math.Max(width,height));
            if(factor>=1) return;
            OutputWidth=Math.Max(2,((int)Math.Round(width*factor))&~1);
            OutputHeight=Math.Max(2,((int)Math.Round(height*factor))&~1);
        }

        // Reference rates for 1080p30. Fine text in small crops still needs a rate floor.
        // At 60 fps, most adjacent screen frames share content, so scale sublinearly.
        static readonly int[] ReferenceMbps={16,30,54};
        static readonly int[] MinMbps={2,4,7};
        static readonly int[] MaxMbps={60,112,180};
        static readonly int[] SoftwareLevels={60,82,100};
        internal int SoftwareQuality {get {return SoftwareLevels[Preset];}}
        internal int TargetBitrate {
            get {
                int w=OutputWidth>0?OutputWidth:Width, h=OutputHeight>0?OutputHeight:Height;
                double pixels=(double)w*h/(1920*1080);
                double mbps=ReferenceMbps[Preset]*pixels*Math.Pow(Fps/30d,0.75);
                mbps=Math.Max(MinMbps[Preset],Math.Min(MaxMbps[Preset],mbps));
                return (int)Math.Round(mbps*10)*100000;
            }
        }
    }

    // Resolve only the requested default endpoint. Do not open it in the UI process.
    internal static class AudioEndpoint {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class Enumerator {}
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
        private interface IDevices {
            void EnumAudioEndpoints(int flow, int mask, out IntPtr collection);
            void GetDefaultAudioEndpoint(int flow, int role, out IDevice endpoint);
        }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("D666063F-1587-4E43-81F1-B948E807363F")]
        private interface IDevice {
            void Activate(ref Guid id, int ctx, IntPtr options, out IntPtr obj);
            void OpenPropertyStore(int mode, out IntPtr store);
            void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        }
        internal static string Default(bool mic) {
            IDevices devices = null;
            IDevice device = null;
            try {
                devices = (IDevices)new Enumerator();
                devices.GetDefaultAudioEndpoint(mic ? 1 : 0, 1, out device);
                string id;
                device.GetId(out id);
                return id;
            } catch (COMException) {
                throw new InvalidOperationException(mic
                    ? "找不到默认麦克风。请在 Windows 中检查输入设备，或关闭麦克风后重试。"
                    : "找不到默认播放设备。请检查 Windows 声音设置，或关闭系统声音后重试。");
            } finally {
                if (device != null) Marshal.ReleaseComObject(device);
                if (devices != null) Marshal.ReleaseComObject(devices);
            }
        }
    }

    internal static class Engine {
        [DllImport("kernel32.dll")] static extern uint SetErrorMode(uint mode);
        internal static RecorderOptions Configure(Job j) {
            var options = RecorderOptions.Default;
            RecordingSourceBase source;
            if (j.Handle != 0) {
                source = new WindowRecordingSource(new IntPtr(j.Handle)) {
                    IsCursorCaptureEnabled = j.Pointer, IsBorderRequired = true
                };
            } else {
                source = new DisplayRecordingSource(j.Device) {
                    RecorderApi = j.UseWgc ? RecorderApi.WindowsGraphicsCapture : RecorderApi.DesktopDuplication,
                    IsCursorCaptureEnabled = j.Pointer, IsBorderRequired = true
                };
                if (j.Width > 0 && j.Height > 0)
                    source.SourceRect = new ScreenRect(j.X, j.Y, j.Width, j.Height);
            }
            options.SourceOptions.RecordingSources = new List<RecordingSourceBase> { source };
            options.OutputOptions.IsVideoFramePreviewEnabled = false;
            if (j.OutputWidth > 0 && j.OutputHeight > 0)
                options.OutputOptions.OutputFrameSize = new ScreenSize(j.OutputWidth, j.OutputHeight);
            // Media Foundation's software encoder preserves small glyphs better in quality mode.
            options.VideoEncoderOptions = new VideoEncoderOptions {
                Encoder = new H264VideoEncoder {
                    BitrateMode = j.Hardware ? H264BitrateControlMode.UnconstrainedVBR : H264BitrateControlMode.Quality,
                    EncoderProfile = H264Profile.High
                },
                Quality = j.SoftwareQuality, Framerate = j.Fps,
                IsHardwareEncodingEnabled = j.Hardware, IsFixedFramerate = false,
                IsThrottlingDisabled = false, IsMp4FastStartEnabled = false
            };
            if(j.Hardware) options.VideoEncoderOptions.Bitrate=j.TargetBitrate;
            options.MouseOptions.IsMousePointerEnabled = j.Pointer;
            options.MouseOptions.IsMouseClicksDetected = j.Pointer && j.Clicks;
            options.MouseOptions.MouseLeftClickDetectionColor = "#FF5068";
            options.MouseOptions.MouseRightClickDetectionColor = "#6CA9FF";
            options.AudioOptions.IsAudioEnabled = j.Sound || j.Mic;
            options.AudioOptions.Bitrate = AudioBitrate.bitrate_160kbps;
            var audio = new List<AudioSourceBase>();
            if (j.Sound) audio.Add(new LoopbackAudioSource(AudioEndpoint.Default(false)));
            if (j.Mic) audio.Add(new CaptureAudioSource(AudioEndpoint.Default(true)));
            options.AudioOptions.AudioSources = audio;
            return options;
        }

        // The parent owns the controls. EOF is equivalent to Stop, including on a UI crash.
        internal static int Run(Func<Job,RecorderOptions> configure=null) {
            SetErrorMode(0x8003);
            var input = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8);
            var output = TextWriter.Synchronized(new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush=true });
            Action<string> send = delegate(string text) {
                try { output.WriteLine(text.Replace('\r',' ').Replace('\n',' ')); } catch (IOException) {}
            };
            var done = new ManualResetEvent(false);
            bool success = false;
            try {
                var job = new JavaScriptSerializer().Deserialize<Job>(input.ReadLine());
                using (var recorder = Recorder.CreateRecorder((configure ?? Configure)(job))) {
                    recorder.OnStatusChanged += delegate(object sender, RecordingStatusEventArgs e) {
                        send(e.Status.ToString());
                    };
                    recorder.OnRecordingComplete += delegate {
                        success = true;
                        send("Complete");
                        done.Set();
                    };
                    recorder.OnRecordingFailed += delegate(object sender, RecordingFailedEventArgs e) {
                        send("Error " + e.Error);
                        done.Set();
                    };
                    recorder.Record(job.Path);
                    var reader = new Thread(new ThreadStart(delegate {
                        try {
                            while (!done.WaitOne(0)) {
                                string command = input.ReadLine();
                                if (done.WaitOne(0)) return;
                                if (command == "Pause") recorder.Pause();
                                else if (command == "Resume") recorder.Resume();
                                else if (command == "Stop" || command == null) {
                                    recorder.Stop();
                                    return;
                                }
                            }
                        } catch (Exception ex) {
                            if (!done.WaitOne(0)) {
                                send("Error " + ex.Message);
                                done.Set();
                            }
                        }
                    }));
                    reader.IsBackground = true;
                    reader.Start();
                    done.WaitOne();
                }
                return success ? 0 : 1;
            } catch (Exception ex) {
                send("Error " + ex.Message);
                return 1;
            }
        }
    }

    internal sealed class CaptureProcess {
        private readonly Process process;
        private readonly object writeLock = new object();
        internal CaptureProcess(string executable, Job job, Action<string> receive) {
            var info = new ProcessStartInfo(executable, "--worker") {
                UseShellExecute=false, CreateNoWindow=true, RedirectStandardInput=true,
                RedirectStandardOutput=true, StandardOutputEncoding=Encoding.UTF8
            };
            process = Process.Start(info);
            var thread = new Thread(new ThreadStart(delegate {
                try {
                    string line;
                    while ((line = process.StandardOutput.ReadLine()) != null) receive(line);
                    process.WaitForExit();
                    receive("Exit " + process.ExitCode);
                } catch (Exception ex) { receive("Exit " + ex.Message); }
                finally { lock (writeLock) process.Dispose(); }
            }));
            thread.IsBackground = true;
            thread.Start();
            Write(new JavaScriptSerializer().Serialize(job));
        }
        internal void Write(string line) {
            lock (writeLock) {
                try {
                    // Use UTF-8 even on machines with a legacy console code page.
                    var bytes = Encoding.UTF8.GetBytes(line + "\n");
                    var stream = process.StandardInput.BaseStream;
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush();
                } catch (IOException) {} catch (InvalidOperationException) {}
            }
        }
    }
}
