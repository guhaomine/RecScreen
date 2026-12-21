using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

namespace RecScreen {
    internal static class Artwork {
        // Draw each icon on a common 24 px grid to keep line weights consistent.
        internal static FrameworkElement Icon(string name, double size, string color) {
            string path;
            switch (name) {
                case "display": path="M4 4H20Q22 4 22 6V16Q22 18 20 18H4Q2 18 2 16V6Q2 4 4 4ZM12 18V21M8 21H16"; break;
                case "region": path="M3 8V4Q3 3 4 3H8M16 3H20Q21 3 21 4V8M21 16V20Q21 21 20 21H16M8 21H4Q3 21 3 20V16M3 11V13M11 3H13M21 11V13M11 21H13"; break;
                case "window": path="M2 6Q2 4 4 4H20Q22 4 22 6V18Q22 20 20 20H4Q2 20 2 18ZM2 9H22M6 6.5H6.2M9 6.5H9.2"; break;
                case "sound": path="M3 9H7L12 5V19L7 15H3ZM16 8.5C18 10 18 14 16 15.5M19 5C23 8.5 23 15.5 19 19"; break;
                case "silent": path="M3 9H7L12 5V19L7 15H3ZM16 9L22 15M22 9L16 15"; break;
                case "micOff": path="M9 5A3.5 3.5 0 0 1 15.5 6V10M8.5 9V11A3.5 3.5 0 0 0 14 14M5 11A7 7 0 0 0 17 16M19 11L18.7 13M12 18V22M9 22H15M3 3L21 21"; break;
                case "mic": path="M8.5 6A3.5 3.5 0 0 1 15.5 6V11A3.5 3.5 0 0 1 8.5 11ZM5 11A7 7 0 0 0 19 11M12 18V22M9 22H15"; break;
                case "pointer": path="M4 3L21 10.5L14 13L11 20Z M14 13L20 20"; break;
                case "quality": path="M2 9L7 4H17L22 9L12 21ZM2 9H22M12 21L8 9L11 4M12 21L16 9L13 4"; break;
                case "fps": path="M3.5 18A10 10 0 1 1 20.5 18H3.5ZM12 14L17 9M5 12H6M7 7L8 8M12 5V6M18 12H19"; break;
                case "folder": path="M3 17V6Q3 4 5 4H10L12.5 7H19Q21 7 21 9V10M3 18L5 11H22L20 19Q19.7 20 18 20H5Q2 20 3 17Z"; break;
                case "history": path="M3 10A9 9 0 1 1 4 17M3 5V10H8M12 7V12L15 14"; break;
                case "gear": path="M9.5 4L10 2H14L14.5 4L17 5.5L19 5L21.5 9L20 10.5V13.5L21.5 15L19 19L17 18.5L14.5 20L14 22H10L9.5 20L7 18.5L5 19L2.5 15L4 13.5V10.5L2.5 9L5 5L7 5.5ZM8.5 12A3.5 3.5 0 1 1 15.5 12A3.5 3.5 0 1 1 8.5 12"; break;
                case "down": path="M6 9L12 15L18 9"; break;
                case "next": path="M9 6L15 12L9 18"; break;
                case "close": path="M5 5L19 19M5 19L19 5"; break;
                case "min": path="M5 12H19"; break;
                case "check": path="M4 12L10 18L20 6"; break;
                case "play": path="M6.5 4L20 12L6.5 20Z"; break;
                case "change": path="M4 16L16 4Q17 3 18 4L20 6Q21 7 20 8L8 20L3 21ZM14 6L18 10"; break;
                case "clock": path="M3 13A9 9 0 1 1 21 13A9 9 0 1 1 3 13M12 13L15 9M10 1H14"; break;
                case "keys": path="M2 6H22V18H2ZM6 10H6.5M10 10H10.5M14 10H14.5M18 10H18.5M8 14H16"; break;
                case "chip": path="M5 5H19V19H5ZM9 9H15V15H9ZM9 2V5M15 2V5M9 19V22M15 19V22M2 9H5M2 15H5M19 9H22M19 15H22"; break;
                case "grip": path="M9 5V5.4M9 12V12.4M9 19V19.4M15 5V5.4M15 12V12.4M15 19V19.4"; break;
                default: throw new ArgumentException(name);
            }
            var g = new DrawingGroup();
            using(var d = g.Open()) {
                d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,24,24));
                var pen = new Pen(UI.Brush(color),name=="grip"?3:1.8) { LineJoin=PenLineJoin.Round, StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round };
                d.DrawGeometry(null,pen,Geometry.Parse(path));
            }
            g.Freeze();
            return new System.Windows.Controls.Image { Source=new DrawingImage(g),Width=size,Height=size };
        }
    }

    // Render the home illustration once, without an idle animation loop.
    internal sealed class Scope : FrameworkElement {
        protected override void OnRender(DrawingContext dc) {
            double w=ActualWidth, h=ActualHeight;
            if(w==0 || h==0) return;
            dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
            dc.DrawRectangle(new LinearGradientBrush(UI.Color("#1C1B29"),UI.Color("#171923"),90),null,new Rect(0,0,w,h));
            for(int x=10;x<w;x+=14)
                for(int y=10;y<h;y+=14)
                    dc.DrawEllipse(UI.Brush("#165F6A93"),null,new Point(x,y),.85,.85);
            dc.PushTransform(new ScaleTransform(w/400,h/192));
            Glow(dc,40,145,168,100,"#53C03777");
            Glow(dc,340,145,150,95,"#683D47D5");
            Glow(dc,220,176,132,56,"#449E36C9");
            var ramp = new LinearGradientBrush();
            ramp.StartPoint=new Point(0,0); ramp.EndPoint=new Point(1,0);
            ramp.GradientStops.Add(new GradientStop(UI.Color("#FF4462"),0));
            ramp.GradientStops.Add(new GradientStop(UI.Color("#FF7F8F"),.2));
            ramp.GradientStops.Add(new GradientStop(UI.Color("#DD5FBF"),.44));
            ramp.GradientStops.Add(new GradientStop(UI.Color("#AA8BFF"),.67));
            ramp.GradientStops.Add(new GradientStop(UI.Color("#5573FF"),1));
            for(int n=0;n<54;n++) {
                double t=n/53.0;
                var curve=new StreamGeometry();
                using(var c=curve.Open()) {
                    c.BeginFigure(new Point(-3,94+t*94),false,false);
                    c.BezierTo(new Point(65,198-113*t),new Point(103,77+132*t),new Point(186,139+26*t),true,false);
                    c.BezierTo(new Point(289,216-165*t),new Point(309,69+151*t),new Point(405,122+27*t),true,false);
                }
                dc.PushOpacity(.16+.57*Math.Pow(1-t,4));
                dc.DrawGeometry(null,new Pen(ramp,.76),curve);
                dc.Pop();
            }
            var edge=new Pen(UI.Brush("#838F91B1"),1.5);
            dc.DrawGeometry(null,edge,Geometry.Parse("M18 33V22Q18 18 22 18H33M367 18H378Q382 18 382 22V33M18 159V170Q18 174 22 174H33M367 174H378Q382 174 382 170V159"));
            dc.Pop(); dc.Pop();
        }
        static void Glow(DrawingContext d,double x,double y,double rx,double ry,string color) {
            d.DrawEllipse(new RadialGradientBrush(UI.Color(color),UI.Color("#0017172C")),null,new Point(x,y),rx,ry);
        }
    }
}
