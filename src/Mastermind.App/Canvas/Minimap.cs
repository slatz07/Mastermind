using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Mastermind.App;
public sealed class Minimap:FrameworkElement
{
    private BoardSurface? board;
    private DrawingGroup? map;
    private Box extent;
    private double scale;
    private Vec offset;
    public void Attach(BoardSurface surface){board=surface;board.SceneChanged+=Rebuild;board.CameraChanged+=InvalidateVisual;Rebuild();}
    private void Rebuild()
    {
        if(board?.Vm==null)return;
        map=DrawOverview(board.Vm.Board,board.IsCardVisible);
        var bounds=map.Bounds;
        extent=bounds.IsEmpty?new(-100,-100,400,300):new Box(bounds.X,bounds.Y,bounds.Width,bounds.Height).Pad(42);
        InvalidateVisual();
    }
    internal static DrawingGroup DrawOverview(Board scene,Func<Card,bool>? visible=null)
    {
        var overview=new DrawingGroup();using(var d=overview.Open())
        {
            var graph=new BoardGraph(scene);
            foreach(var c in scene.Cards.Where(visible??graph.IsVisible).OrderBy(c=>c.Kind!=CardKind.Group))
            {
                var b=c.Bounds;var brush=c.Kind==CardKind.Group?Theme.Alpha(c.Color,.17):Theme.Alpha(c.Kind==CardKind.Sticky?c.Color:"#A9616B",.84);
                d.DrawRoundedRectangle(brush,null,new Rect(b.X,b.Y,b.W,b.H),6,6);
            }
        }
        overview.Freeze();return overview;
    }
    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Theme.Get("Panel"),null,new Rect(0,0,ActualWidth,ActualHeight));if(map==null||board==null)return;
        var area=Box.Union(extent,board.Viewport);scale=Math.Min((ActualWidth-12)/Math.Max(1,area.W),(ActualHeight-12)/Math.Max(1,area.H));
        if(scale<=0)return;offset=new((ActualWidth-area.W*scale)/2-area.X*scale,(ActualHeight-area.H*scale)/2-area.Y*scale);
        dc.PushTransform(new MatrixTransform(scale,0,0,scale,offset.X,offset.Y));dc.DrawDrawing(map);
        var v=board.Viewport;dc.DrawRectangle(null,new Pen(Theme.Get("Accent"),1.25/scale),new Rect(v.X,v.Y,v.W,v.H));dc.Pop();
    }
    private void Navigate(MouseEventArgs e){if(board==null||scale<=0)return;var p=e.GetPosition(this);board.Center(new((p.X-offset.X)/scale,(p.Y-offset.Y)/scale));}
    protected override void OnMouseDown(MouseButtonEventArgs e){base.OnMouseDown(e);CaptureMouse();Navigate(e);e.Handled=true;}
    protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(IsMouseCaptured)Navigate(e);}
    protected override void OnMouseUp(MouseButtonEventArgs e){base.OnMouseUp(e);ReleaseMouseCapture();}
}
