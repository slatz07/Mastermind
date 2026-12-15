using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Mastermind.App;

internal sealed class ColorField : StackPanel
{
    private const double Radius=57;
    private static readonly (string Name,string Hex)[] Swatches=[
        ("Red","#DC3545"),("Orange","#F47B20"),("Yellow","#FACC15"),("Green","#16A34A"),
        ("Blue","#2563EB"),("Purple","#9333EA"),("Pink","#EC4899")];
    private static readonly Lazy<ImageBrush> Wheel=new(CreateWheel);
    private readonly TextBox input=EditorDialog.Input("");
    private readonly Ellipse shade=new(){Width=Radius*2,Height=Radius*2,Fill=Brushes.Black};
    private readonly Ellipse marker=new(){Width=11,Height=11,Stroke=Brushes.White,StrokeThickness=2};
    private readonly Slider value=new(){Minimum=0,Maximum=1,SmallChange=.01,LargeChange=.1};
    private readonly Border preview=new(){Width=32,CornerRadius=new(5),Margin=new(0,0,7,0),BorderThickness=new(1),BorderBrush=Theme.Get("Line")};
    private readonly List<Button> buttons=[];
    private double hue,saturation;
    private bool syncing;
    public string Hex=>"#"+input.Text.Trim().TrimStart('#').ToUpperInvariant();
    public event Action<string>? Changed;
    public ColorField(string label,string initial,bool groupPalette=false)
    {
        var presets=new WrapPanel{Margin=new(0,0,0,7)};Children.Add(presets);
        foreach(var (name,hex) in Swatches)
        {
            var dot=new Ellipse{Width=22,Height=22,Fill=Theme.Brush(hex)};
            var button=new Button{Content=dot,ToolTip=name,Tag=hex,Padding=new(4),Margin=new(0,0,4,0),BorderThickness=new(2)};
            AutomationProperties.SetName(button,name);
            button.Click+=(_,_)=>input.Text=hex;buttons.Add(button);presets.Children.Add(button);
        }
        if(groupPalette)
        {
            var defaults=new WrapPanel{Margin=new(0,0,0,4)};Children.Add(defaults);
            foreach(var hex in EditorDialog.Palette)
            {
                var button=new Button{Tag=hex,ToolTip=hex,Margin=new(0,0,4,0),Padding=new(3),MinHeight=23,BorderThickness=new(2),
                    Content=new Ellipse{Width=16,Height=16,Fill=Theme.Brush(hex)}};
                AutomationProperties.SetName(button,"Group color "+hex);
                button.Click+=(_,_)=>input.Text=hex;buttons.Add(button);defaults.Children.Add(button);
            }
        }
        var line=new DockPanel();Children.Add(line);
        var canvas=new Canvas{Width=Radius*2,Height=Radius*2,Margin=new(3,4,19,4),Cursor=Cursors.Cross};
        line.Children.Add(canvas);
        canvas.Children.Add(new Ellipse{Width=Radius*2,Height=Radius*2,Fill=Wheel.Value});
        canvas.Children.Add(shade);canvas.Children.Add(marker);
        void Pick(MouseEventArgs e)
        {
            var p=e.GetPosition(canvas);var x=p.X-Radius;var y=p.Y-Radius;
            saturation=Math.Min(1,Math.Sqrt(x*x+y*y)/Radius);
            hue=Math.Atan2(y,x);
            if(value.Value==0)value.Value=1;
            Sync(true);
        }
        canvas.MouseLeftButtonDown+=(_,e)=>{canvas.CaptureMouse();Pick(e);};
        canvas.MouseMove+=(_,e)=>{if(canvas.IsMouseCaptured)Pick(e);};
        canvas.MouseLeftButtonUp+=(_,_)=>canvas.ReleaseMouseCapture();
        var right=new StackPanel{VerticalAlignment=VerticalAlignment.Center};line.Children.Add(right);
        right.Children.Add(EditorDialog.Caption("HEX"));
        var field=new DockPanel();right.Children.Add(field);field.Children.Add(preview);field.Children.Add(input);
        right.Children.Add(EditorDialog.Caption("Brightness"));right.Children.Add(value);
        AutomationProperties.SetName(input,label+" HEX");AutomationProperties.SetName(value,label+" brightness");
        value.ValueChanged+=(_,_)=>Sync(true);
        input.TextChanged+=(_,_)=>Sync(false);
        input.Text=initial;
    }
    private void Sync(bool fromWheel)
    {
        if(syncing || !fromWheel && !EditorDialog.ValidColor(Hex))return;
        syncing=true;
        try
        {
            if(fromWheel)
            {
                var color=Rgb(hue,saturation,value.Value);
                input.Text=$"#{color.R:X2}{color.G:X2}{color.B:X2}";
            }
            else
            {
                var color=((SolidColorBrush)Theme.Brush(Hex)).Color;
                double r=color.R,g=color.G,b=color.B;
                double max=Math.Max(r,Math.Max(g,b)),range=max-Math.Min(r,Math.Min(g,b));
                value.Value=max/255;saturation=max==0?0:range/max;
                if(range>0)hue=Math.PI/3*(r==max?(g-b)/range:g==max?2+(b-r)/range:4+(r-g)/range);
            }
            foreach(var button in buttons)button.BorderBrush=Equals(button.Tag,Hex)?Theme.Get("Ink"):Brushes.Transparent;
            preview.Background=marker.Fill=Theme.Brush(Hex);
            marker.Stroke=Theme.Contrast(Hex);shade.Opacity=1-value.Value;
            Canvas.SetLeft(marker,Radius*(1+saturation*Math.Cos(hue))-5.5);
            Canvas.SetTop(marker,Radius*(1+saturation*Math.Sin(hue))-5.5);
            Changed?.Invoke(Hex);
        }
        finally{syncing=false;}
    }
    private static Color Rgb(double angle,double s,double v)
    {
        var h=(angle*3/Math.PI+6)%6;
        byte Channel(double offset)=> (byte)Math.Round(255*v*(1-s*Math.Clamp(Math.Min((h+offset)%6,4-(h+offset)%6),0,1)));
        return Color.FromRgb(Channel(5),Channel(3),Channel(1));
    }
    private static ImageBrush CreateWheel()
    {
        const int n=228;
        var pixels=new byte[n*n*4];
        for(int y=0;y<n;y++)for(int x=0;x<n;x++)
        {
            var dx=(x+.5)/n*2-1;var dy=(y+.5)/n*2-1;
            var c=Rgb(Math.Atan2(dy,dx),Math.Min(1,Math.Sqrt(dx*dx+dy*dy)),1);
            int i=(y*n+x)*4;pixels[i]=c.B;pixels[i+1]=c.G;pixels[i+2]=c.R;pixels[i+3]=255;
        }
        var brush=new ImageBrush(BitmapSource.Create(n,n,96,96,PixelFormats.Bgra32,null,pixels,n*4));brush.Freeze();return brush;
    }
}
