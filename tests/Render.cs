using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace RecScreen {
    internal static class Render {
        // Render only the editor's visual tree over a solid background. Never read desktop pixels.
        internal static void Editor(AreaPicker window) {
            var canvas=(FrameworkElement)window.Content;
            canvas.UpdateLayout();
            var size=new Size(canvas.ActualWidth,canvas.ActualHeight);
            var drawing=new DrawingVisual();
            using(var dc=drawing.RenderOpen()) {
                dc.DrawRectangle(UI.Brush("#59708D"),null,new Rect(size));
                dc.DrawRectangle(new VisualBrush(canvas),null,new Rect(size));
            }
            var bitmap=new RenderTargetBitmap(Math.Min(1060,(int)size.Width),Math.Min(650,(int)size.Height),96,96,PixelFormats.Pbgra32);
            bitmap.Render(drawing);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using(var file=File.Create(".deps/editor.png")) encoder.Save(file);
        }
        internal static void Image(Window window,string name,double zoom=1) {
            var visual=(FrameworkElement)window.Content;
            var size=new Size(window.Width,window.Height);
            visual.Measure(size);
            visual.Arrange(new Rect(size));
            visual.UpdateLayout();
            visual.Measure(size);
            visual.Arrange(new Rect(size));
            var bitmap=new RenderTargetBitmap((int)(size.Width*zoom),(int)(size.Height*zoom),96*zoom,96*zoom,PixelFormats.Pbgra32);
            var drawing=new DrawingVisual();
            using (var dc=drawing.RenderOpen()) {
                dc.DrawRectangle(window.Background,null,new Rect(size));
                dc.DrawRectangle(new VisualBrush(visual){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(size)},null,new Rect(size));
            }
            bitmap.Render(drawing);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using(var file=File.Create(".deps/"+name+".png")) encoder.Save(file);
        }
        [STAThread] static int Main() {
            try {
                var app=new Application();
                UI.LoadTheme();
                var prefs=new Preferences {Folder=@"D:\Videos\RecScreen"};
                var main=new MainWindow(prefs,true);
                Image(main,"main");
                Image(main,"large",1.5);
                var details=new Details(null,prefs,true);
                Image(details,"settings");
                Image(new Details(null,prefs,false),"history");
                var bar=new FloatingBar(delegate{},delegate{},"F10","F9");
                bar.Width=820;
                var bounds=new System.Drawing.Rectangle(100,80,814,480);
                bar.Place(bounds);
                bar.Update("00:34:05",false,true,false,false);
                Image(bar,"bar");
                bar.SetCompact(true);
                Image(bar,"compact");
                var ready=new SelectionBar(prefs,delegate{},delegate{},delegate{},delegate{},delegate{},delegate{},"F9");
                ready.SetArea(new CaptureArea(System.Windows.Forms.Screen.PrimaryScreen,bounds));
                ready.Width=820;
                Image(ready,"ready");
                ready.Width=400;
                Image(ready,"narrow");
                return 0;
            } catch(Exception e) {Console.WriteLine(e);return 1;}
        }
    }
}
