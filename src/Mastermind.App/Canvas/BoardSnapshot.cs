using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Mastermind.App;

public sealed partial class BoardSurface
{
    private double exportScale;
    internal BitmapSource Snapshot()
    {
        // Draw the entire board, independent of camera, temporary filters and editor adorners.
        var items=B.Cards.Where(graph.IsVisible).ToList();
        var bounds=Bounds(items)??new Box(0,0,900,600);
        var links=new List<(ThreadLink Link,Vec Start,Vec End)>();
        foreach(var t in B.Threads)
        {
            if(!graph.TryLine(t,out var a,out var b))continue;
            links.Add((t,a,b));
            var r=Curve(t,a,b).Bounds;
            bounds=Box.Union(bounds,new Box(r.X,r.Y,r.Width,r.Height).Pad(t.Label.Length==0?10:94));
        }
        bounds=bounds.Pad(32);
        exportScale=Math.Min(3,Math.Min(6500/Math.Max(bounds.W,bounds.H),Math.Sqrt(24000000/(bounds.W*bounds.H))));
        var width=Math.Max(1,(int)Math.Ceiling(bounds.W*exportScale));
        var height=Math.Max(1,(int)Math.Ceiling(bounds.H*exportScale));
        var visual=new DrawingVisual();
        exporting=true;
        try
        {
            using var dc=visual.RenderOpen();
            dc.DrawRectangle(Theme.Get("CanvasPaper"),null,new Rect(0,0,width,height));
            dc.PushTransform(new MatrixTransform(exportScale,0,0,exportScale,-bounds.X*exportScale,-bounds.Y*exportScale));
            if(Vm.State.Settings.Theme==Appearance.Cork)dc.DrawRectangle(Theme.CorkGrain,null,RectOf(bounds));
            foreach(var group in items.Where(c=>c.Kind==CardKind.Group&&!c.Collapsed).OrderBy(c=>graph.Parents(c).Count()).ThenBy(c=>c.Z))
                DrawCard(dc,group);
            foreach(var (link,a,b) in links)DrawLink(dc,link,a,b);
            foreach(var card in items.Where(c=>c.Kind!=CardKind.Group||c.Collapsed).OrderBy(c=>c.Z))DrawCard(dc,card);
            dc.Pop();
        }
        finally {exporting=false;}
        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        bitmap.Render(visual);bitmap.Freeze();return bitmap;
    }
}
