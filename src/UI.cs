using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Linq;
using System.Windows.Input;

namespace RxMedia{
 public class UI : Window {
    public const string Ink="#1D1D22",Sub="#626878",Light="#868C9A",Line="#E0E4ED",Blue="#0067D8",Pale="#E8F2FF",Green="#087653",Navy="#F0F4FA";
    static Dictionary<string,Brush> colors=new Dictionary<string,Brush>();
    public static Brush C(string value){
        Brush brush;
        if(!colors.TryGetValue(value,out brush)){
            brush=(Brush)new BrushConverter().ConvertFromString(value);brush.Freeze();colors.Add(value,brush);
        }
        return brush;
    }
    static readonly Dictionary<string,BitmapImage> pictures=new Dictionary<string,BitmapImage>();
    public static Image BrandImage(string resource,double width){
        BitmapImage bitmap;if(!pictures.TryGetValue(resource,out bitmap)){
        bitmap=new BitmapImage();
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)){
            bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
            bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();pictures[resource]=bitmap;
            }
        }
        var result=new Image{Source=bitmap,Width=width,Stretch=Stretch.Uniform};
        RenderOptions.SetBitmapScalingMode(result,BitmapScalingMode.HighQuality);
        return result;
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
    public static System.Drawing.Icon TrayIcon(){
        var assembly=Assembly.GetExecutingAssembly();
        try{
            object light=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","SystemUsesLightTheme",0);
            if(Convert.ToInt32(light)==0){
                using(var stream=assembly.GetManifestResourceStream("Reverse.png"))
                using(var source=new System.Drawing.Bitmap(stream))
                using(var image=new System.Drawing.Bitmap(32,32)){
                    using(var g=System.Drawing.Graphics.FromImage(image)){
                        g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        float height=28f*source.Height/source.Width;
                        g.DrawImage(source,2f,(32f-height)/2f,28f,height);
                    }
                    IntPtr h=image.GetHicon();
                    try{using(var shared=System.Drawing.Icon.FromHandle(h))return (System.Drawing.Icon)shared.Clone();}
                    finally{DestroyIcon(h);}
                }
            }
        }catch(Exception){}
        return System.Drawing.Icon.ExtractAssociatedIcon(assembly.Location);
    }
    public static void Load(){
        // Initialize HTTPS before the timer or the first RSS fetch, even without a model request.
        System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml"))
            Application.Current.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(s));
    }
    public static void Base(Window w,string title){
        w.Title=title;w.FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI");w.FontSize=14;
        w.Foreground=C(Ink); w.Background=C("White");w.UseLayoutRounding=true;
        w.WindowStartupLocation=WindowStartupLocation.Manual;
        FrameFit.Track(w);
        TextOptions.SetTextFormattingMode(w,TextFormattingMode.Display);
        using(var ico=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location)){
            w.Icon=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
        }
    }
    public static T M<T>(T v,double l=0,double t=0,double r=0,double b=0) where T:FrameworkElement{
        v.Margin=new Thickness(l,t,r,b);return v;
    }
    public static T Add<T>(Panel p,T v,int c=0,int r=0) where T:FrameworkElement {
        if(c!=0)Grid.SetColumn(v,c);if(r!=0)Grid.SetRow(v,r);
        p.Children.Add(v);return v;
    }
    static GridLength Len(string s){return (GridLength)new GridLengthConverter().ConvertFromInvariantString(s);}
    public static Grid GridOf(string cols="*",string rows="*"){
        var g=new Grid();
        foreach(string c in cols.Split(','))g.ColumnDefinitions.Add(new ColumnDefinition{Width=Len(c)});
        foreach(string r in rows.Split(','))g.RowDefinitions.Add(new RowDefinition{Height=Len(r)});
        return g;
    }
    public static StackPanel Stack(bool horizontal=false){return new StackPanel{Orientation=horizontal?Orientation.Horizontal:Orientation.Vertical};}
    public static TextBlock Txt(string s,double size=14,string color=Ink,bool bold=false){
        return new TextBlock {Text=s,FontSize=size,Foreground=C(color),FontWeight=bold?FontWeights.Bold:FontWeights.Normal,
            TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
    }
    public static TextBlock Para(string s,double size=13,string color=Sub){
        var t=Txt(s,size,color);t.TextWrapping=TextWrapping.Wrap;t.LineHeight=size*1.65;return t;
    }
    public static TextBlock Glyph(string code,double size=16,string color=Ink){
        var t=Txt(code,size,color);t.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");t.HorizontalAlignment=HorizontalAlignment.Center;return t;
    }
    public static Border Box(UIElement e,string bg="White",double radius=8,string stroke=null){
        var v=new Border{Child=e,CornerRadius=new CornerRadius(radius),Background=C(bg)};
        if(stroke!=null){v.BorderThickness=new Thickness(1);v.BorderBrush=C(stroke);}
        return v;
    }
    public static Border Dot(string color,double size=7){
        var v=Box(null,color,size);v.Width=v.Height=size;v.VerticalAlignment=VerticalAlignment.Center;return v;
    }
    public static Button Btn(object content,Action act,string bg="Transparent",string fg=Ink,string tip=null){
        var b=new Button{Content=content,Background=C(bg),Foreground=C(fg),VerticalAlignment=VerticalAlignment.Center,ToolTip=tip};
        if(content is string||tip!=null)System.Windows.Automation.AutomationProperties.SetName(b,(content as string)??tip);
        b.Click+=(s,e)=>{e.Handled=true;act();};return b;
    }
    public static Button Primary(string text,Action act,string icon=null){
        var p=Stack(true); if(icon!=null)Add(p,M(Glyph(icon,15,"White"),0,0,8));
        Add(p,Txt(text,14,"White",true));var b=Btn(p,act,Blue);System.Windows.Automation.AutomationProperties.SetName(b,text);b.Height=39;b.Padding=new Thickness(18,0,18,0);return b;
    }
    public static Button IconBtn(string icon,Action act,string tip){
        var b=Btn(Glyph(icon,16,Sub),act,"Transparent",Sub,tip);b.Width=34;b.Padding=new Thickness(0);
        System.Windows.Automation.AutomationProperties.SetName(b,tip);return b;
    }
    public static ComboBox Pick(IEnumerable<object> values,int index=0){
        var c=new ComboBox();
        foreach(var o in values)c.Items.Add(o);
        c.SelectedIndex=index;return c;
    }
    public static ScrollViewer Scroll(UIElement v){return new ScrollViewer{Content=v,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};}
    public static Border Pill(string text,string ink,string bg){
        var p=Box(M(Txt(text,12,ink,true),8,4,8,4),bg,5);p.VerticalAlignment=VerticalAlignment.Center;return p;
    }
    public static Border Badge(string name){
        string[] f={Blue,"#007D78","#784CCC","#B65D24","#B9436C"};
        string[] b={"#E5EFFF","#DCF5F0","#F0EAFF","#FFF0E2","#FFE9F0"};
        int i=name[0]%f.Length;
        var t=Txt(System.Globalization.StringInfo.GetNextTextElement(name).ToUpperInvariant(),17,f[i],true);
        t.HorizontalAlignment=HorizontalAlignment.Center;
        var v=Box(t,b[i],11);v.Height=v.Width=39;v.VerticalAlignment=VerticalAlignment.Center;return v;
    }
    public static T Center<T>(T v) where T:FrameworkElement {v.HorizontalAlignment=HorizontalAlignment.Center;return v;}
 }
}

