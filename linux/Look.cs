using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace RecScreen;

sealed class App : Application
{
    [STAThread] public static int Main(string[] args) =>
        AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant=ThemeVariant.Dark;
    }
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) {
            desktop.ShutdownMode=ShutdownMode.OnMainWindowClose;
            desktop.MainWindow=new Home();
        }
        base.OnFrameworkInitializationCompleted();
    }
}

static class Look
{
    public static SolidColorBrush Brush(string hex) => new(Color.Parse(hex));
    public static TextBlock Text(string value,double size=14,string color="#F4F5FC",bool bold=false) => new() {
        Text=value,FontSize=size,Foreground=Brush(color),FontWeight=bold?FontWeight.SemiBold:FontWeight.Normal,
        VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis
    };
    public static Button Button(string title,Action click,string bg="#303443")
    {
        var b=new Button{Content=title,Padding=new Thickness(12,6),MinHeight=32,CornerRadius=new(7),
            Foreground=Brushes.White,BorderThickness=new Thickness(0),HorizontalContentAlignment=HorizontalAlignment.Center,
            Background=Brush(bg),VerticalAlignment=VerticalAlignment.Center};
        b.Click+=(_,_)=>click();
        return b;
    }
    public static Border Card(Control child,double pad=16) => new() {
        Background=Brush("#222530"),BorderThickness=new Thickness(1),BorderBrush=Brush("#343845"),
        CornerRadius=new(12),Padding=new Thickness(pad),Child=child
    };
    public static StackPanel Row(double gap,params Control[] items)
    {
        var panel=new StackPanel{Orientation=Orientation.Horizontal,Spacing=gap};
        foreach (var item in items) panel.Children.Add(item);
        return panel;
    }
    public static StackPanel Column(double gap,params Control[] items)
    {
        var panel=Row(gap,items); panel.Orientation=Orientation.Vertical; return panel;
    }
    public static Grid Pair(Control left,Control right)
    {
        var grid=new Grid{ColumnDefinitions=new ColumnDefinitions("*,Auto"),ColumnSpacing=10};
        Grid.SetColumn(right,1);
        grid.Children.Add(left); grid.Children.Add(right);
        return grid;
    }
    public static Border Rule()=>new(){Height=1,Background=Brush("#373946")};
}

// A static vector wave stays sharp at fractional desktop scales without an animation timer.
sealed class Wave : Control
{
    public override void Render(DrawingContext c)
    {
        double w=Bounds.Width,h=Bounds.Height;
        for (int j=0;j<32;j++) {
            var line=new StreamGeometry();
            using (var p=line.Open()) {
                for (int i=0;i<=148;i++) {
                    double t=i/148d,f=j/31d;
                    var pt=new Point(t*w,h*(.52+.3*Math.Sin(10*t+f*2.8)*Math.Cos(2*t+f*1.8)+.18*(f-.5)));
                    if (i==0) p.BeginFigure(pt,false); else p.LineTo(pt);
                }
                p.EndFigure(false);
            }
            c.DrawGeometry(null,new Pen(new SolidColorBrush(Color.FromArgb((byte)(25+j*3),
                (byte)(248-j*5),116,(byte)(155+j*3))),1.15),line);
        }
    }
}
