using System.Diagnostics;
using System.Runtime.InteropServices;

namespace RecScreen;

// One independent fragment per pause. Closing a pipe flushes the encoders. The
// final pass joins the fragments without decoding or encoding a second time.
sealed class Recorder(Preferences options, Area crop)
{
    readonly string folder = Path.Combine(options.Folder, ".recscreen-"+Guid.NewGuid().ToString("N"));
    readonly List<string> clips = new();
    readonly string encoder = Path.Combine(AppContext.BaseDirectory,"ffmpeg");
    readonly Stopwatch clock = new();
    readonly bool trace = Environment.GetEnvironmentVariable("RECSCREEN_TRACE")=="1";
    [DllImport("libc")] static extern int kill(int pid,int signal);
    string codec = "", device = "";
    Process? child;
    Task<string>? stderr;
    Task? progress;
    Task? frames;
    CancellationTokenSource? stop;
    public string Recovery => folder;
    public bool Interrupted => child?.HasExited == true || frames?.IsCompleted == true;
    public TimeSpan Elapsed => clock.Elapsed;
    public bool HasClips => clips.Count>0;
    public string EncoderName => codec switch { "h264_vaapi"=>"VA-API", "h264_nvenc"=>"NVENC", _=>"CPU" };

    Process Start(IEnumerable<string> args)
    {
        var info = new ProcessStartInfo(encoder) {
            WorkingDirectory=folder, RedirectStandardError=true, RedirectStandardInput=true, RedirectStandardOutput=true,
            UseShellExecute=false
        };
        foreach (var arg in args) info.ArgumentList.Add(arg);
        return Process.Start(info) ?? throw new IOException("录制引擎无法启动");
    }

    void Video(List<string> args)
    {
        int q=options.Quality;
        args.AddRange(["-c:v",codec,"-g",(options.Fps*2).ToString()]);
        if (codec=="libx264")
            args.AddRange(["-vf","format=yuv420p","-preset","veryfast","-tune","zerolatency",
                "-crf",new[]{"26","19","13"}[q]]);
        else if (codec=="h264_vaapi")
            args.AddRange(["-vf","format=nv12,hwupload","-qp",new[]{"27","20","14"}[q]]);
        else args.AddRange(["-vf","format=nv12","-preset","p4","-rc","constqp",
                "-qp",new[]{"27","20","14"}[q]]);
    }

    string Size => $"{crop.W}x{crop.H}";
    async Task<bool> Probe(string name,string path)
    {
        codec=name;
        var args=new List<string>{"-loglevel","error"};
        if (path!="") args.AddRange(["-vaapi_device",path]);
        args.AddRange(["-f","rawvideo","-pixel_format","bgra","-video_size",Size,
            "-framerate",options.Fps.ToString(),"-i","/dev/zero","-frames:v","1"]);
        Video(args);
        args.AddRange(["-f","null","-"]);
        using var p=Start(args);
        var log=p.StandardError.ReadToEndAsync();
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(4));
        try { await p.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { p.Kill(); await p.WaitForExitAsync(); }
        await log;
        if (p.ExitCode!=0) return false;
        device=path;
        return true;
    }

    async Task Initialize()
    {
        if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException();
        Directory.CreateDirectory(options.Folder);
        Directory.CreateDirectory(folder,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
        if (options.Hardware)
        {
            if (File.Exists("/dev/nvidia0") && await Probe("h264_nvenc","")) return;
            if (Directory.Exists("/dev/dri"))
                foreach (var path in Directory.EnumerateFiles("/dev/dri","renderD*"))
                    if (await Probe("h264_vaapi",path)) return;
        }
        codec="libx264";
    }

    public async Task Begin()
    {
        if (codec=="") await Initialize();
        var args=new List<string>{"-hide_banner","-loglevel",trace?"info":"warning","-nostats","-y",
            "-progress","pipe:1","-stats_period","0.1"};
        if (device!="") args.AddRange(["-vaapi_device",device]);
        // Opening an idle monitor can take seconds. Open it before the video
        // clock starts so x11grab never has to catch up with stale timestamps.
        int videoIndex=0;
        void Audio(string input) {
            args.AddRange(["-thread_queue_size","256","-probesize","32",
                "-analyzeduration","1","-f","pulse","-sample_rate","48000","-channels","2",
                "-fragment_size","3840","-i",input]);
            videoIndex++;
        }
        if (options.Sound) Audio("@DEFAULT_MONITOR@");
        if (options.Mic) Audio("default");
        args.AddRange(["-thread_queue_size","8","-framerate",options.Fps.ToString(),
            "-video_size",Size,"-probesize","32","-analyzeduration","1"]);
        if (Desktop.Wayland) {
            args.AddRange(["-f","rawvideo","-pixel_format","bgra","-use_wallclock_as_timestamps","1","-i","pipe:0"]);
        } else {
            string source=Environment.GetEnvironmentVariable("DISPLAY")!;
            args.AddRange(["-f","x11grab","-draw_mouse", options.Cursor?"1":"0"]);
            if (crop.Window!=0) args.AddRange(["-window_id",crop.Window.ToString()]);
            else source+=$"+{crop.X},{crop.Y}";
            args.AddRange(["-i",source]);
        }
        args.AddRange(["-map",$"{videoIndex}:v","-r",options.Fps.ToString(),"-fps_mode","cfr"]);
        if (options.Sound || options.Mic) {
            if (options.Sound && options.Mic)
                args.AddRange(["-filter_complex","[0:a][1:a]amix=inputs=2:duration=longest,aresample=async=1:first_pts=0[mix]","-map","[mix]"]);
            else args.AddRange(["-map","0:a","-af","aresample=async=1:first_pts=0"]);
            args.AddRange(["-c:a","aac","-b:a","160k"]);
        }
        Video(args);
        args.AddRange(["-movflags","+frag_keyframe+empty_moov+default_base_moof",
            "-frag_duration","1000000",$"{clips.Count}.mp4"]);
        child=Start(args);
        stderr=child.StandardError.ReadToEndAsync();
        var ready=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        progress=ReadProgress(child.StandardOutput,ready);
        if (Desktop.Wayland) {
            stop=new();
            var pipe=child.StandardInput.BaseStream;
            var token=stop.Token;
            frames=Task.Run(()=>Feed(pipe,token));
        }
        // A PulseAudio source can take time to wake up. Don't claim recording
        // or enable Pause until the encoder actually writes the first frame.
        if (!await ready.Task.WaitAsync(TimeSpan.FromSeconds(10)) || Interrupted) {
            await FinishSegment();
            throw new IOException("未收到画面，请重新选择录制区域。");
        }
        clock.Start();
    }

    static async Task ReadProgress(StreamReader output,TaskCompletionSource<bool> ready)
    {
        try {
            while (await output.ReadLineAsync().ConfigureAwait(false) is string line) {
                if (line.StartsWith("frame=") && int.TryParse(line.AsSpan(6),out int framesWritten) && framesWritten>0)
                    ready.TrySetResult(true);
            }
        } finally { ready.TrySetResult(false); }
    }

    async Task Feed(Stream pipe,CancellationToken token)
    {
        var frame=GC.AllocateUninitializedArray<byte>(checked(crop.W*crop.H*4),pinned:true);
        var timer=Stopwatch.StartNew();
        long i=0;
        try {
            while (!token.IsCancellationRequested) {
                unsafe {
                    fixed (byte* p=frame)
                        if (Desktop.portal_copy((IntPtr)p,crop.W*4,crop.X,crop.Y,crop.W,crop.H)==0) break;
                }
                // Stop between complete frames so the last raw frame is never truncated.
                await pipe.WriteAsync(frame);
                double elapsed=timer.Elapsed.TotalSeconds;
                i=Math.Max(i+1,(long)(elapsed*options.Fps));
                int delay=(int)((i/(double)options.Fps-elapsed)*1000);
                if (delay>0) await Task.Delay(delay,token);
            }
        } catch (OperationCanceledException) { }
          catch (IOException) { }
        finally { pipe.Close(); }
    }

    public async Task FinishSegment()
    {
        if (child==null) return;
        clock.Stop();
        using var p=child;
        child=null;
        try {
            // A live monitor can stop producing audio when the desktop goes silent.
            // End both inputs explicitly so that it cannot truncate the video.
            bool interrupted=false;
            if (Desktop.Wayland) {
                if (!p.HasExited && (options.Sound || options.Mic)) interrupted=kill(p.Id,2)==0;
                stop!.Cancel();
            }
            else if (!p.HasExited) {
                try { await p.StandardInput.WriteLineAsync("q"); p.StandardInput.Close(); }
                catch (IOException) { }
            }
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(12));
            try { await p.WaitForExitAsync(timeout.Token); }
            catch (OperationCanceledException) { p.Kill(); await p.WaitForExitAsync(); }
            if (frames!=null) await frames;
            if (progress!=null) await progress;
            string message=await stderr!;
            if (trace) Console.WriteLine(message);
            string name=$"{clips.Count}.mp4";
            var file=new FileInfo(Path.Combine(folder,name));
            if ((p.ExitCode!=0 && !(interrupted && p.ExitCode==255)) || !file.Exists || file.Length<512) {
                Console.Error.WriteLine(message);
                string hint=message.Contains("pulse",StringComparison.OrdinalIgnoreCase) ?
                    "无法打开音频设备，请检查系统音源或关闭音频后重试。" :
                    "录制中断，请检查所选窗口、存储空间或关闭硬件编码。";
                throw new IOException(hint);
            }
            clips.Add(name);
        } finally {
            frames=null;
            stop?.Dispose();
            stop=null;
        }
    }

    public async Task<string> Save()
    {
        await FinishSegment();
        if (clips.Count==0) throw new IOException("没有收到可保存的画面。");
        await File.WriteAllLinesAsync(Path.Combine(folder,"join.txt"),clips.Select(f=>"file "+f));
        using var p=Start(["-hide_banner","-loglevel",trace?"verbose":"error","-nostdin","-f","concat",
            "-safe","1","-i","join.txt","-c","copy","-movflags","+faststart","output.mp4"]);
        var log=p.StandardError.ReadToEndAsync();
        await p.WaitForExitAsync();
        string error=await log;
        if (trace) Console.WriteLine(error);
        string output=Path.Combine(folder,"output.mp4");
        if (p.ExitCode!=0 || !File.Exists(output) || new FileInfo(output).Length<512) {
            Console.Error.WriteLine(error);
            throw new IOException("合并录制片段失败，原片段已保留。");
        }
        string path=Path.Combine(options.Folder,$"RecScreen-{DateTime.Now:yyyyMMdd-HHmmss-fff}.mp4");
        File.Move(output,path);
        try {
            foreach (var clip in clips) File.Delete(Path.Combine(folder,clip));
            File.Delete(Path.Combine(folder,"join.txt"));
            Directory.Delete(folder);
        } catch (IOException e) { Console.Error.WriteLine(e.Message); }
        return path;
    }
}
