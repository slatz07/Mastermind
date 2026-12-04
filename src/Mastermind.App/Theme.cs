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
    public static void Apply(Appearance theme)
    {
        var dark=theme==Appearance.Midnight;
        void Set(string k,string v)=>Application.Current.Resources[k]=Brush(v);
        Set("Ink",dark?"#F4ECE7":"#2E2929");Set("Muted",dark?"#BBAEB0":"#706467");Set("Panel",dark?"#292427":"#FFFCFA");
        Set("Rail",dark?"#241F22":"#F6F2EF");Set("CanvasPaper",dark?"#201D20":theme==Appearance.Cork?"#D9B68C":"#F7F4EF");
        Set("Line",dark?"#4E4247":"#DFD8D4");Set("Wash",dark?"#493038":"#F5E5E4");Set("Accent",dark?"#EBA4AE":"#962C40");
        Set("Action",dark?"#9C3B50":"#90283E");Set("Dot",dark?"#53464C":theme==Appearance.Cork?"#B48B64":"#D3CAC4");
    }
}
