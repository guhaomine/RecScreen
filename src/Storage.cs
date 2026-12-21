using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace RecScreen {
    public sealed class Clip {
        public string Path, Duration;
        public DateTime Created;
    }

    public sealed class Preferences {
        public bool Sound=true, Mic=false, Pointer=true, Clicks=false, Hardware=true, Floating=true;
        public int Countdown=1, Quality=1, Rate=1, Scale=0, StartKey=3, PauseKey=4;
        public string Folder=DefaultFolder();
        public List<Clip> History=new List<Clip>();
        internal static readonly int[] Rates={24,30,60};
        internal static readonly int[] Seconds={0,3,5};
        internal static readonly string[] Keys={"F6","F7","F8","F9","F10","F11","F12","Ctrl + Shift + R","Ctrl + Shift + P","关闭"};
        internal static readonly string[] QualityNames={"标准","高清","超清"};
        internal static readonly string[] Scales={"原始尺寸","最高 1080p","最高 720p"};
        internal static string Location=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),App.Profile,"settings.json");
        static string DefaultFolder(){
            var videos=Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            if(string.IsNullOrEmpty(videos)) videos=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Videos");
            return Path.Combine(videos,App.Profile);
        }
        internal static Preferences Read() {
            try {
                var v=new JavaScriptSerializer().Deserialize<Preferences>(File.ReadAllText(Location));
                if (v.History==null || v.Folder==null || !Path.IsPathRooted(v.Folder) ||
                    new[]{v.Quality,v.Countdown,v.Rate,v.Scale}.Any(i=>i<0 || i>2) ||
                    new[]{v.StartKey,v.PauseKey}.Any(i=>i<0 || i>=Keys.Length)) return new Preferences();
                v.History=v.History.Where(c=>c!=null && c.Path!=null && c.Path.EndsWith(".mp4",StringComparison.OrdinalIgnoreCase)).Take(50).ToList();
                return v;
            } catch { return new Preferences(); }
        }
        internal bool Save() {
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(Location));
                var tmp=Location+".new";
                File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(this));
                if(File.Exists(Location)) File.Replace(tmp,Location,null);
                else File.Move(tmp,Location);
                return true;
            } catch {return false;}
        }
        internal void Remember(string path,string duration) {
            History.Insert(0,new Clip { Path=path, Duration=duration, Created=DateTime.Now });
            if(History.Count>50) History.RemoveRange(50,History.Count-50);
        }
        internal static long Free(string folder) {
            try {
                var drive=new DriveInfo(Path.GetPathRoot(folder));
                return drive.DriveType==DriveType.Fixed ? drive.AvailableFreeSpace : long.MaxValue;
            } catch { return long.MaxValue; }
        }
        internal string CreatePath() {
            Directory.CreateDirectory(Folder);
            if(Free(Folder)<256L*1024*1024) throw new IOException("保存位置的可用空间不足 256 MB，请更换文件夹。");
            var stem=Path.Combine(Folder,"RecScreen_"+DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"));
            string file=stem+".mp4";
            for(int n=2; File.Exists(file);n++) file=stem+"_"+n+".mp4";
            // Check permissions without touching an existing recording.
            using(new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose)) {}
            return file;
        }
        internal static string Size(long bytes) {
            if(bytes>=1073741824) return (bytes/1073741824d).ToString("0.0")+" GB";
            if(bytes>=1048576) return (bytes/1048576d).ToString("0.0")+" MB";
            return (bytes/1024d).ToString("0")+" KB";
        }
        internal static string Time(TimeSpan span) {
            return string.Format("{0:00}:{1:00}:{2:00}",(int)span.TotalHours,span.Minutes,span.Seconds);
        }
        internal static void Open(string path,bool reveal=false) {
            try {
                if(reveal) Process.Start("explorer.exe","/select,\""+path+"\"");
                else Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
            } catch (Exception e) {
                System.Windows.MessageBox.Show("无法打开文件或文件夹。\n"+e.Message,"RecScreen");
            }
        }
    }
}
