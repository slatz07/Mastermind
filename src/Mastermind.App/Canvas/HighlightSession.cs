using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Mastermind.App;

// The board and full-size viewer share the same word selection and normalized marks.
internal sealed class HighlightSession(WorkspaceViewModel vm, Card card, Action redraw)
{
    public Card Slide=>card;
    public string? ImageAsset {get;}=card.Asset;
    public bool Active {get;private set;}
    public bool Dragging=>anchor>=0;
    public HighlightColor Color {get;private set;}
    public event Action? Changed;
    private IReadOnlyList<SlideWord>? words;
    private int anchor=-1,end=-1;
    private int generation;
    private TextHighlight? preview;
    private StackPanel? controls;
    private Button toggle=null!,clear=null!,yellow=null!,green=null!;
    private TextBlock hint=null!;
    private UniformGrid colors=null!;
    internal bool Ready=>words?.Count>0;
    private static string Neon(HighlightColor color)=>color==HighlightColor.NeonYellow?"#FFFF00":"#39FF14";

    public FrameworkElement Controls()
    {
        if(controls!=null){Refresh();return controls;}
        controls=new StackPanel{Margin=new(0,3,0,4)};
        toggle=new Button{Content="Highlight Text"};
        toggle.Click+=(_,_)=>Toggle();
        controls.Children.Add(toggle);
        colors=new UniformGrid{Columns=2,Margin=new(0,4,0,2)};
        Button Swatch(string name,HighlightColor color)
        {
            var button=new Button{Content=name,ToolTip=name,FontSize=11,Foreground=Brushes.Black,
                Background=Theme.Brush(Neon(color)),Padding=new(1,3,1,3),BorderThickness=new(2)};
            button.Click+=(_,_)=>{Color=color;Refresh();};
            colors.Children.Add(button);
            return button;
        }
        yellow=Swatch("Neon Yellow",HighlightColor.NeonYellow);
        green=Swatch("Neon Green",HighlightColor.NeonGreen);
        controls.Children.Add(colors);
        hint=new TextBlock{FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new(3,4,3,4)};
        controls.Children.Add(hint);
        clear=new Button{Content="Clear highlights"};
        clear.Click+=(_,_)=>{
            CancelDrag();vm.Edit("Clear highlights",_=>card.Highlights.Clear());Refresh();redraw();
        };
        controls.Children.Add(clear);
        Refresh();return controls;
    }
    private void Refresh()
    {
        if(controls==null)return;
        toggle.Content=Active?"Done Highlighting":"Highlight Text";
        toggle.SetResourceReference(FrameworkElement.StyleProperty,Active?"Primary":"Framed");
        colors.Visibility=hint.Visibility=Active?Visibility.Visible:Visibility.Collapsed;
        yellow.BorderBrush=Color==HighlightColor.NeonYellow?Brushes.Black:Brushes.Transparent;
        green.BorderBrush=Color==HighlightColor.NeonGreen?Brushes.Black:Brushes.Transparent;
        yellow.FontWeight=Color==HighlightColor.NeonYellow?FontWeights.Bold:FontWeights.Normal;
        green.FontWeight=Color==HighlightColor.NeonGreen?FontWeights.Bold:FontWeights.Normal;
        hint.Text=words==null?"Finding slide text…":Ready?"Drag across words on the slide. Press Esc to finish.":
            "No text found. For image slides, check that Windows text recognition is installed for the slide language.";
        clear.Visibility=card.Highlights.Count>0?Visibility.Visible:Visibility.Collapsed;
    }
    public async void Toggle()
    {
        if(Active){Stop();return;}
        Active=true;
        var current=++generation;
        Refresh();Changed?.Invoke();
        if(Ready)return;
        IReadOnlyList<SlideWord> result;
        try {result=await SlideText.ReadAsync(card,vm.Vault);}
        catch(Exception ex){(Application.Current as App)?.Log(ex);result=[];}
        if(current!=generation)return;
        words=result;Refresh();
    }
    public void Stop()
    {
        if(!Active)return;
        ++generation;Active=false;CancelDrag();Refresh();Changed?.Invoke();
    }
    public void CancelDrag()
    {
        if(!Dragging)return;
        anchor=end=-1;preview=null;redraw();
    }
    private static Rect Project(Box r,Rect fit)=>new(fit.Left+r.X*fit.Width,fit.Top+r.Y*fit.Height,r.W*fit.Width,r.H*fit.Height);
    private int Closest(Point at,Rect fit,bool initial)
    {
        if(!Ready || fit.Width<=0 || fit.Height<=0 || initial&&!fit.Contains(at))return -1;
        double best=double.MaxValue;
        int index=-1;
        for(int i=0;i<words!.Count;i++)
        {
            var r=Project(words[i].Bounds,fit);
            var dx=Math.Max(0,Math.Max(at.X-r.Right,r.Left-at.X));
            var dy=Math.Max(0,Math.Max(at.Y-r.Bottom,r.Top-at.Y));
            var distance=dx*dx+dy*dy;
            if(initial && distance>Math.Pow(Math.Clamp(r.Height*.55,2,12),2))continue;
            if(distance>=best)continue;
            best=distance;index=i;
            if(distance==0)break;
        }
        return index;
    }
    public void Begin(Point at,Rect fit)
    {
        if(!Active)return;
        anchor=Closest(at,fit,true);
        if(Dragging)Extend(at,fit);
    }
    public void Extend(Point at,Rect fit)
    {
        if(!Dragging)return;
        var next=Closest(at,fit,false);
        if(next<0||next==end)return;
        end=next;
        var regions=new List<Box>();
        for(int i=Math.Min(anchor,end);i<=Math.Max(anchor,end);i++)
        {
            var r=words![i].Bounds;
            // Join spaces on a line without filling intervening lines or columns.
            if(regions.Count>0)
            {
                var last=regions[^1];
                var overlap=Math.Min(last.Bottom,r.Bottom)-Math.Max(last.Y,r.Y);
                var gap=Math.Max(r.X-last.Right,last.X-r.Right);
                if(overlap>=.45*Math.Min(last.H,r.H) && gap*fit.Width<=Math.Max(last.H,r.H)*fit.Height)
                {
                    regions[^1]=Box.Union(last,r);continue;
                }
            }
            regions.Add(r);
        }
        preview=new(Color,regions);redraw();
    }
    public void Finish(Point at,Rect fit)
    {
        if(!Dragging)return;
        Extend(at,fit);
        var mark=preview;
        CancelDrag();
        if(mark==null || !vm.Board.Cards.Contains(card))return;
        vm.Edit("Highlight text",_=>card.Highlights.Add(mark));
        Refresh();redraw();
    }
    public static void Draw(DrawingContext dc,Card card,Rect fit,HighlightSession? session)
    {
        void Paint(TextHighlight mark)
        {
            var brush=Theme.Alpha(Neon(mark.Color),.32);
            var edge=Theme.Alpha(Neon(mark.Color),.85);
            foreach(var region in mark.Regions)
            {
                var rect=Project(region,fit);
                rect.Inflate(rect.Height*.06,rect.Height*.12);
                rect.Intersect(fit);
                dc.DrawRectangle(brush,null,rect);
                var stripe=rect.Height*.075;
                dc.DrawRectangle(edge,null,new Rect(rect.Left,rect.Bottom-stripe,rect.Width,stripe));
            }
        }
        foreach(var mark in card.Highlights)Paint(mark);
        if(session?.Slide==card && session.preview!=null)Paint(session.preview);
    }
}
