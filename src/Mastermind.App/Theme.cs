using System.Windows;
using System.Windows.Media;

namespace Mastermind.App;

public static class Theme
{
    private static readonly Lazy<DrawingBrush> cork=new(CreateCork);
    public static Brush CorkGrain=>cork.Value;
    private static DrawingBrush CreateCork()
    {
        var random=new Random(413);var pattern=new DrawingGroup();
        using(var d=pattern.Open())
        {
            d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,120,120));
            for(int i=0;i<1050;i++)
            {
                var grain=i%3==0?Alpha("#754B2E",.14):Alpha("#FFF1DB",.21);
                d.DrawEllipse(grain,null,new Point(random.NextDouble()*120,random.NextDouble()*120),
                    .35+random.NextDouble()*1.9,.25+random.NextDouble()*.75);
            }
        }
        var brush=new DrawingBrush(pattern){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,120,120)};
        brush.Freeze();return brush;
    }
    private static readonly Dictionary<string,Brush> colors=new(StringComparer.OrdinalIgnoreCase);
    public static Brush Brush(string value)
    {
        if(colors.TryGetValue(value,out var brush))return brush;
        try {var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));b.Freeze();return colors[value]=b;}
        catch(FormatException){return Brushes.IndianRed;}
    }
    public static Brush Alpha(string hex,double opacity)
    {
        var c=((SolidColorBrush)Brush(hex)).Color;
        var key=$"#{(byte)(Math.Clamp(opacity,0,1)*255):X2}{c.R:X2}{c.G:X2}{c.B:X2}";return Brush(key);
    }
    public static Brush Get(string key)=>(Brush)Application.Current.FindResource(key);
    public static Brush Contrast(string hex,double opacity=1)
    {
        var c=((SolidColorBrush)Brush(hex)).Color;
        if(opacity<1)
        {
            var background=((SolidColorBrush)Get("CanvasPaper")).Color;
            byte Blend(byte fg,byte bg)=>(byte)(fg*opacity+bg*(1-opacity));
            c=Color.FromRgb(Blend(c.R,background.R),Blend(c.G,background.G),Blend(c.B,background.B));
        }
        return .2126*c.ScR+.7152*c.ScG+.0722*c.ScB>.179?Brushes.Black:Brushes.White;
    }
    public static void Apply(Appearance theme)
    {
        string[] keys=["Ink","Muted","Panel","Rail","CanvasPaper","Line","Wash","Accent","Action","Dot"];
        string[] palette=theme switch
        {
            Appearance.Midnight=>["#FFFFFF","#E1D8DD","#292427","#241F22","#201D20","#75666E","#593443","#FFB2C1","#A03750","#53464C"],
            Appearance.Blackboard=>["#FFFFFF","#CCE9DC","#143E34","#10362D","#0C3027","#619584","#215F50","#FFE393","#14604D","#396456"],
            Appearance.Corporate=>["#212721","#6F4E37","#FFFDF9","#F4F2ED","#EAE8E3","#BCB5A9","#D6E8DF","#1B4332","#1B4332","#C5C0B7"],
            _=>["#2E2929","#706467","#FFFCFA","#F6F2EF",theme==Appearance.Cork?"#D9B68C":"#F7F4EF","#DFD8D4","#F5E5E4","#962C40","#90283E",theme==Appearance.Cork?"#B48B64":"#D3CAC4"]
        };
        var resources=Application.Current.Resources;
        // On dark surfaces, put the deep color behind light text.
        var dark=theme is Appearance.Midnight or Appearance.Blackboard;
        void Set(string key,string color)
        {
            var brush=Brush(color);
            if(resources[key]!=brush)resources[key]=brush;
        }
        Set("EditableInk",dark?"#FFFFFF":"#1B4332");
        Set("EditableFill",dark?"#1B4332":"#F1F8F3");
        Set("EditableEdge",dark?"#78B899":"#1B4332");
        Set("StaticInk",dark?"#F1D8C1":"#6F4E37");
        Set("StaticFill",dark?"#6F4E37":"#F8F2EB");
        Set("StaticEdge",dark?"#D9B497":"#6F4E37");
        for(int i=0;i<keys.Length;i++)Set(keys[i],palette[i]);
    }
}
