using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
using System.Reflection;

namespace RecScreen {
    internal class UI : Window {
        protected const string Ink="#F4F5FA", Sub="#B4B7C8", Dim="#979BAE", PanelColor="#23242D",
            Line="#343540", Dark="#181920", Accent="#FF5366", Pink="#FF7888";
        private static readonly Dictionary<string,SolidColorBrush> colors=new Dictionary<string,SolidColorBrush>();
        internal static Color Color(string hex){return (Color)ColorConverter.ConvertFromString(hex);}
        internal static SolidColorBrush Brush(string hex) {
            SolidColorBrush b;
            if (!colors.TryGetValue(hex,out b)) {
                b=new SolidColorBrush(Color(hex)); b.Freeze();
                colors.Add(hex,b);
            }
            return b;
        }
        internal static BitmapSource Logo;
        internal static void LoadTheme() {
            var asm=Assembly.GetExecutingAssembly();
            using(var resource=asm.GetManifestResourceStream("theme"))
                Application.Current.Resources=(ResourceDictionary)System.Windows.Markup.XamlReader.Load(resource);
            using(var resource=asm.GetManifestResourceStream("icon")) {
                Logo=new IconBitmapDecoder(resource,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames.Last();
                Logo.Freeze();
            }
            ToolTipService.InitialShowDelayProperty.OverrideMetadata(typeof(FrameworkElement),new FrameworkPropertyMetadata(400));
        }
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr wnd,int key,ref int value,int length);
        [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr wnd,uint affinity);
        protected bool Excluded;
        protected UI(string title,double width,double height,bool square=false) {
            Title=title; Width=width; Height=height;
            Icon=Logo;
            WindowStyle=WindowStyle.None;
            ResizeMode=ResizeMode.NoResize;
            Background=Brush(Dark); Foreground=Brush(Ink);
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            FontFamily=new FontFamily("Microsoft YaHei UI");
            FontSize=14;
            UseLayoutRounding=true;
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this,TextRenderingMode.ClearType);
            SourceInitialized+=delegate {
                IntPtr handle=new WindowInteropHelper(this).Handle;
                int rounded=square?1:2, dark=1;
                DwmSetWindowAttribute(handle,33,ref rounded,4);
                DwmSetWindowAttribute(handle,20,ref dark,4);
            };
        }
        protected void ExcludeFromRecording() {
            Excluded=Environment.OSVersion.Version.Build>=19041 &&
                SetWindowDisplayAffinity(new WindowInteropHelper(this).Handle,0x11);
        }
        protected static TextBlock Label(string value,double size=14,string color=Ink,bool bold=false) {
            var t = new TextBlock { Text=value, FontSize=size, Foreground=Brush(color),
                FontFamily=new FontFamily(value.Any(ch=>ch>255)?"Microsoft YaHei UI":"Segoe UI"),
                FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,
                TextTrimming=TextTrimming.CharacterEllipsis };
            Typography.SetNumeralAlignment(t,FontNumeralAlignment.Tabular);
            return t;
        }
        protected static FrameworkElement IconOf(string name,double size=20,string color=Sub) {return Artwork.Icon(name,size,color);}
        protected static Border Box(UIElement child,string color=PanelColor,double radius=12,string border=null) {
            return new Border { Child=child, CornerRadius=new CornerRadius(radius), Background=Brush(color),
                BorderThickness=new Thickness(border==null?0:1), BorderBrush=border==null?null:Brush(border) };
        }
        protected static StackPanel Stack(params UIElement[] items){
            var s=new StackPanel();
            foreach(var el in items) s.Children.Add(el);
            return s;
        }
        protected static StackPanel Row(params UIElement[] items) {
            var s=Stack(items); s.Orientation=Orientation.Horizontal; s.VerticalAlignment=VerticalAlignment.Center; return s;
        }
        protected static FrameworkElement Gap(double width,double height=1){return new Border { Width=width,Height=height };}
        protected static FrameworkElement Space(double height){return Gap(1,height);}
        protected static Grid Pair(UIElement left,UIElement right,bool rightExpands=false) {
            var g=new Grid();
            var star=new GridLength(1,GridUnitType.Star);
            g.ColumnDefinitions.Add(new ColumnDefinition { Width=rightExpands?GridLength.Auto:star });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width=rightExpands?star:GridLength.Auto });
            Grid.SetColumn(left,0); Grid.SetColumn(right,1);
            g.Children.Add(left); g.Children.Add(right); return g;
        }
        protected static T Center<T>(T el) where T:FrameworkElement {
            el.HorizontalAlignment=HorizontalAlignment.Center; el.VerticalAlignment=VerticalAlignment.Center; return el;
        }
        protected static T MarginOf<T>(T el,double l,double t=0,double r=0,double b=0) where T:FrameworkElement {
            el.Margin=new Thickness(l,t,r,b); return el;
        }
        protected static Border Rule(double inset=0) {
            return MarginOf(new Border { Height=1,Background=Brush(Line) },inset,0,inset);
        }
        protected static Button Btn(object child,Action click,string tip=null,double h=36,double w=double.NaN) {
            var b=new Button { Content=child, Height=h, Width=w };
            if(tip!=null) Hint(b,tip);
            if(click!=null) b.Click+=delegate { click(); };
            return b;
        }
        protected static void Hint(FrameworkElement el,string text){
            el.ToolTip=text; AutomationProperties.SetName(el,text);
        }
        protected static Button IconBtn(string glyph,string tip,Action action,double size=18) {
            return Btn(Center(IconOf(glyph,size)),action,tip,34,36);
        }
        protected void Draggable(FrameworkElement bar) {
            bar.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
                if (e.ButtonState==MouseButtonState.Pressed) {
                    try { DragMove(); } catch(InvalidOperationException){}
                }
            };
        }
        protected static CheckBox Toggle(string glyph,string label,bool initial,Action<bool> setter,string tip,double height=52) {
            var box=new CheckBox { Content=Row(IconOf(glyph,20),Gap(12),Label(label,14.5)), IsChecked=initial,Height=height };
            Hint(box,tip);
            box.Click+=delegate { setter(box.IsChecked==true); };
            return box;
        }

        protected static Button Select(string[] values,int selected,Action<int> setter,double width=110) {
            var text=Label(values[selected],14);
            var select=Btn(MarginOf(Pair(text,IconOf("down",16)),12,0,9),null,null,34,width);
            select.Background=Brush("#30313D"); select.BorderBrush=Brush("#40414E"); select.BorderThickness=new Thickness(1);
            AutomationProperties.SetName(select,values[selected]);
            select.Click+=delegate {
                Choose(select,values,selected,delegate(int i) {
                    selected=i;
                    text.Text=values[i];
                    AutomationProperties.SetName(select,values[i]);
                    setter(i);
                });
            };
            return select;
        }
        protected static Popup ActiveMenu;
        protected static void Choose(FrameworkElement anchor,IList<string> values,int selected,Action<int> select,double width=0) {
            if(ActiveMenu!=null) ActiveMenu.IsOpen=false;
            var items=new StackPanel();
            var scroll=new ScrollViewer { Content=items, MaxHeight=296,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false };
            var content=Box(scroll,"#2B2C37",10,"#464855");
            content.Width=Math.Max(width,anchor.ActualWidth);
            content.Padding=new Thickness(4); content.Margin=new Thickness(0,4,0,4);
            content.SetValue(TextElement.FontFamilyProperty,anchor.GetValue(TextElement.FontFamilyProperty));
            var popup=new Popup { Child=content, Placement=PlacementMode.Bottom, PlacementTarget=anchor,StaysOpen=false, AllowsTransparency=true };
            ActiveMenu=popup;
            popup.Closed+=delegate {
                if(ActiveMenu==popup) ActiveMenu=null;
                if(anchor.IsVisible) anchor.Focus();
            };
            for(int i=0;i<values.Count;i++) {
                int index=i;
                var row=Pair(Label(values[i],14,i==selected?Pink:Ink),i==selected?IconOf("check",16,Pink):Gap(3));
                var item=Btn(MarginOf(row,9,0,8),delegate { popup.IsOpen=false;select(index); },null,37);
                AutomationProperties.SetName(item,values[i]);
                if(values[i].Length>25) item.ToolTip=values[i];
                if(i==selected) item.Background=Brush("#20FF5366");
                items.Children.Add(item);
            }
            content.PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.Key==Key.Escape) {popup.IsOpen=false; e.Handled=true;}
                if(e.Key==Key.Up || e.Key==Key.Down) {
                    int index=items.Children.IndexOf(Keyboard.FocusedElement as UIElement);
                    items.Children[(index+(e.Key==Key.Up?-1:1)+values.Count)%values.Count].Focus(); e.Handled=true;
                }
            };
            popup.IsOpen=true;
            items.Children[Math.Max(0,selected)].Focus();
        }
        protected static FrameworkElement Field(string icon,string name,FrameworkElement control,double height=54) {
            var pair=Pair(Row(IconOf(icon,20),Gap(12),Label(name,14.5)),control); pair.Height=height;
            return MarginOf(pair,12,0,12);
        }
        protected static Border Group(params FrameworkElement[] rows) {
            var list=Stack();
            for(int i=0;i<rows.Length;i++) {
                if(i!=0) list.Children.Add(Rule(12));
                list.Children.Add(rows[i]);
            }
            var b=Box(list,PanelColor,13,"#30313C"); b.Padding=new Thickness(6,3,6,3);
            return b;
        }
        protected void Explain(string message) {
            MessageBox.Show(this,message,"RecScreen",MessageBoxButton.OK,MessageBoxImage.Information);
        }
    }
}
