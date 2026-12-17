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
    // The settings picker and the drawing resources share this ordered list.
    // Most themes use one set of inks. Mixed light/dark surfaces need separate
    // text and selection colors directly on the canvas.
    internal sealed record Palette(Appearance Kind,string Name,string Board,string Panel,
        string Ink,string Muted,string Accent,string Action,string Wash,string Line,string Dot,string LogoDot,
        string? Rail=null,string? BoardInk=null,string? BoardMuted=null,string? BoardAccent=null,
        string ActionInk="#FFFFFF")
    {
        public override string ToString()=>Name;
    }
    private const string PaperBoard="#F7F4EF";
    internal static IReadOnlyList<Palette> Palettes { get; } =
    [
        new(Appearance.Paper,"Paper",PaperBoard,"#FFFCFA",
            "#2E2929","#706467","#962C40","#90283E","#F5E5E4","#DFD8D4","#D3CAC4","#F6C9C8",Rail:"#F6F2EF"),
        new(Appearance.Corporate,"Corporate","#EAE8E3","#FFFDF9",
            "#18293C","#4D5868","#17385B","#17385B","#DCE7F2","#B6BBBE","#C5C0B7","#BAD9FF",Rail:"#F4F2ED"),
        new(Appearance.CherryChocolate,"Cherry Chocolate","#201D20","#292427",
            "#FFFFFF","#E1D8DD","#FFB2C1","#A03750","#593443","#75666E","#53464C","#F6C9C8",Rail:"#241F22"),
        new(Appearance.Midnight,"Midnight","#111A2C","#1C2940",
            "#FFFFFF","#D3E1F7","#AACFFF","#2857A2","#2B456D","#536D92","#334967","#BBD8FF",Rail:"#162238"),
        new(Appearance.Galaxy,"Galaxy","#03082B","#2D234D",
            "#FBF2FF","#FBF2FF","#FBF2FF","#6040AB","#51427B","#826FAD","#252551","#D5CCFF",ActionInk:"#FBF2FF"),
        new(Appearance.Cork,"Cork","#D9B68C","#FFFCFA",
            "#2E2929","#706467","#962C40","#90283E","#F5E5E4","#DFD8D4","#B48B64","#F6C9C8",
            Rail:"#F6F2EF",BoardMuted:"#513B30",BoardAccent:"#712237"),
        new(Appearance.Blackboard,"Blackboard","#0C3027","#B38B54",
            "#181208","#291D0D","#05241B","#14604D","#D3B582","#655031","#396456","#F6C9C8",
            BoardInk:"#FFFFFF",BoardMuted:"#CCE9DC",BoardAccent:"#FFE393"),
        new(Appearance.Glass,"Glass","#DEFFFE","#EBEDED",
            "#133035","#385356","#075D62","#07666C","#C7E7E6","#99B9BA","#A7D6D5","#ADF7F4"),
        new(Appearance.Ruby,"Ruby","#360D19","#501322",
            "#FFE0E3","#FFCCD2","#FFBEC8","#99273F","#742033","#B45668","#6C2437","#FFC2CD",ActionInk:"#FFE0E3"),
        new(Appearance.Sapphire,"Sapphire","#071E4B","#0F3376",
            "#DDEFFF","#CBE7FF","#B6E1FF","#174EAA","#204A91","#567FCA","#254578","#B9E4FF",ActionInk:"#DDEFFF"),
        new(Appearance.Emerald,"Emerald","#0C3027","#143E34",
            "#DDFCD9","#DDFCD9","#DDFCD9","#14604D","#215F50","#619584","#396456","#F6C9C8",
            Rail:"#10362D",ActionInk:"#DDFCD9"),
        new(Appearance.Bubblegum,"Bubblegum","#FFE1EF","#FFE1EF",
            "#541832","#783850","#941B58","#BC276C","#FAC1DC","#D681AA","#E7ACCA","#FFD3ED"),
        new(Appearance.MintChocolate,"Mint Chocolate","#38231E","#BFF3EB",
            "#372019","#553D36","#582F22","#582F22","#98DBD0","#63A69D","#654238","#A4F6E8",
            BoardInk:"#FFF5EB",BoardMuted:"#EED7C7",BoardAccent:"#98F4E4"),
        new(Appearance.Lavender,"Lavender",PaperBoard,"#E7DDF9",
            "#291841","#503866","#573594","#63359C","#D2C0F1","#B49ACF","#D3CAC4","#E5CCFF")
    ];
    internal static Palette For(Appearance theme)=>Palettes.First(p=>p.Kind==theme);
    private static readonly LinearGradientBrush galaxyLogo=CreateGalaxyLogo();
    private static LinearGradientBrush CreateGalaxyLogo()
    {
        var gradient=new LinearGradientBrush
        {
            StartPoint=new(0.5,0),EndPoint=new(0.5,1),
            GradientStops={new(Color.FromRgb(36,103,222),0),new(Color.FromRgb(122,59,194),.5),new(Color.FromRgb(58,30,121),1)}
        };
        gradient.Freeze();return gradient;
    }
    public static void Apply(Appearance theme)
    {
        var p=For(theme);
        var resources=Application.Current.Resources;
        void Set(string key,string color)
        {
            var brush=Brush(color);
            if(resources[key]!=brush)resources[key]=brush;
        }
        Set("CanvasPaper",p.Board);Set("CanvasInk",p.BoardInk??p.Ink);
        Set("CanvasMuted",p.BoardMuted??p.Muted);Set("CanvasAccent",p.BoardAccent??p.Accent);
        var tint=Alpha(p.BoardAccent??p.Accent,.10);
        if(resources["CanvasTint"]!=tint)resources["CanvasTint"]=tint;
        Set("Panel",p.Panel);Set("Rail",p.Rail??p.Panel);Set("Ink",p.Ink);Set("Muted",p.Muted);
        Set("Line",p.Line);Set("Wash",p.Wash);Set("Accent",p.Accent);Set("Dot",p.Dot);
        Set("Action",p.Action);Set("ActionInk",p.ActionInk);Set("LogoDot",p.LogoDot);
        var logo=theme==Appearance.Galaxy?galaxyLogo:Brush(p.Action);
        if(resources["Logo"]!=logo)resources["Logo"]=logo;

        // Preserve the original field colors on the classic palettes.
        var paper=theme is Appearance.Paper or Appearance.Cork;
        var cherry=theme==Appearance.CherryChocolate;
        var warm=paper || theme==Appearance.Corporate;
        Set("EditableInk",paper?"#1B4332":theme==Appearance.Corporate?p.Accent:p.Ink);
        Set("EditableFill",paper?"#F1F8F3":cherry?"#1B4332":p.Wash);
        Set("EditableEdge",paper?"#1B4332":cherry?"#78B899":p.Accent);
        Set("StaticInk",warm?"#6F4E37":cherry?"#F1D8C1":p.Muted);
        Set("StaticFill",warm?"#F8F2EB":cherry?"#6F4E37":p.Rail??p.Panel);
        Set("StaticEdge",warm?"#6F4E37":cherry?"#D9B497":p.Line);
    }
}
