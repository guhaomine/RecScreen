using System.Runtime.InteropServices;
using System.Text.Json;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace RecScreen;

sealed class Preferences
{
    public bool Sound { get; set; } = true;
    public bool Mic { get; set; }
    public bool Cursor { get; set; } = true;
    public bool Hardware { get; set; } = true;
    public int Fps { get; set; } = 30;
    public int Quality { get; set; } = 1;
    public int Countdown { get; set; } = 3;
    public string Folder { get; set; } = Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.MyVideos) is {Length: > 0} videos ? videos :
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Videos"),"RecScreen");

    static readonly string FileName = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"RecScreen","settings.json");
    public static Preferences Read()
    {
        if (!File.Exists(FileName)) return new();
        try
        {
            var p = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(FileName));
            if (p != null && p.Fps is 24 or 30 or 60 && p.Quality is >=0 and <=2 &&
                p.Countdown is 0 or 3 or 5 && Path.IsPathFullyQualified(p.Folder)) return p;
        }
        catch (Exception e) { Console.Error.WriteLine(e.Message); }
        return new();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FileName)!);
            File.WriteAllText(FileName+".tmp", JsonSerializer.Serialize(this));
            File.Move(FileName+".tmp", FileName, true);
        }
        catch (Exception e) { Console.Error.WriteLine(e.Message); }
    }
}

[StructLayout(LayoutKind.Sequential)]
readonly record struct Area(int X, int Y, int W, int H, ulong Window = 0)
{
    public int Right => X+W;
    public int Bottom => Y+H;
    public bool Contains(int x, int y) => x>=X && x<Right && y>=Y && y<Bottom;
    public Area Even() => this with { W=W&~1, H=H&~1 };
    public string Dimensions => $"{W} × {H}";
}

static class Desktop
{
    public static readonly bool Wayland = Environment.GetEnvironmentVariable("XDG_SESSION_TYPE")=="wayland" ||
        (Environment.GetEnvironmentVariable("XDG_SESSION_TYPE")!="x11" &&
        !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")));
    const string X="recdesktop", PW="recportal";
    [DllImport(X)] public static extern int desktop_open();
    [DllImport(X)] public static extern int desktop_keys();
    [DllImport(X)] public static extern int desktop_window(ulong id, out Area box);
    [DllImport(X)] public static extern int desktop_list([Out] Area[] boxes, int count);
    [DllImport(X)] static extern int desktop_image(int x,int y,int w,int h,IntPtr dst,int stride);
    [DllImport(X)] static extern void desktop_border(int x,int y,int w,int h,uint color);
    [DllImport(PW)] public static extern int portal_open(int cursor,out int w,out int h);
    [DllImport(PW)] public static extern int portal_alive();
    [DllImport(PW)] public static extern int portal_is_window();
    [DllImport(PW)] public static extern void portal_close();
    [DllImport(PW)] public static extern int portal_copy(IntPtr dst,int stride,int x,int y,int w,int h);

    public static void Border(Area a, uint color)
    {
        if (!Wayland) desktop_border(a.X,a.Y,a.W,a.H,color);
    }

    public static WriteableBitmap Snapshot(Area screen)
    {
        var image = new WriteableBitmap(new PixelSize(screen.W,screen.H),new Vector(96,96),
            PixelFormat.Bgra8888, AlphaFormat.Opaque);
        using var data=image.Lock();
        int ok=Wayland ? portal_copy(data.Address,data.RowBytes,0,0,screen.W,screen.H)
                       : desktop_image(screen.X,screen.Y,screen.W,screen.H,data.Address,data.RowBytes);
        if (ok==0) throw new IOException("未获取到画面，请重新选择录制区域。");
        return image;
    }
}
