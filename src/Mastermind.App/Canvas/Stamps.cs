using System.Windows;
using System.Windows.Media;

namespace Mastermind.App;

public sealed partial class BoardSurface
{
    public StampShape StampShape {get;set;}
    public bool StampFull {get;set;}

    // Use the same vector outlines for menu icons, the property preview, the
    // board and export. Separate closed paths keep the punctuation dots hollow.
    private static readonly Dictionary<StampShape,Geometry> StampPaths=CreateStampPaths();
    private static Dictionary<StampShape,Geometry> CreateStampPaths()
    {
        var bang=Geometry.Parse("M0,7 Q0,0 7,0 H13 Q20,0 20,7 L17,37 Q17,41 13,41 H7 Q3,41 3,37 Z "+
            "M2,56 A8,8 0 1 0 18,56 A8,8 0 1 0 2,56 Z");
        var second=bang.Clone();second.Transform=new TranslateTransform(26,0);
        var paths=new Dictionary<StampShape,Geometry>
        {
            [StampShape.Heart]=Geometry.Parse("M32,56 C27,52 0,33 0,17 C0,0 21,-7 32,10 C43,-7 64,0 64,17 C64,33 37,52 32,56 Z"),
            [StampShape.Star]=Geometry.Parse("M32,0 L41,20 64,23 47,39 52,61 32,50 12,61 17,39 0,23 23,20 Z"),
            [StampShape.LightningBolt]=Geometry.Parse("M32,0 L0,37 18,37 11,64 44,25 25,25 Z"),
            [StampShape.Diamond]=Geometry.Parse("M24,0 L48,32 24,64 0,32 Z"),
            [StampShape.Exclamation]=bang,
            [StampShape.DoubleExclamation]=new GeometryGroup{Children={bang,second}}
        };
        foreach(var path in paths.Values)path.Freeze();
        return paths;
    }
    internal static GeometryDrawing StampDrawing(StampShape shape,bool full,Brush color,Rect? area=null)
    {
        var path=StampPaths[shape];
        var source=path.Bounds;
        var r=area??source;
        // Inset the outline before stretching so the stroke stays inside the
        // handles and retains a consistent thickness on non-square stamps.
        var weight=Math.Min(.055*Math.Max(r.Width,r.Height),.16*Math.Min(r.Width,r.Height));
        r.Inflate(-weight/2,-weight/2);
        var sx=r.Width/source.Width;var sy=r.Height/source.Height;
        var geometry=path.Clone();
        geometry.Transform=new MatrixTransform(sx,0,0,sy,r.X-source.X*sx,r.Y-source.Y*sy);
        return new GeometryDrawing(full?color:null,new Pen(color,weight){LineJoin=PenLineJoin.Round},geometry);
    }
    internal void PlaceStamp(Vec at)
    {
        var size=StampPaths[StampShape].Bounds;
        var stamp=new Card{Kind=CardKind.Stamp,Title=MainWindow.StampLabel(StampShape),
            StampShape=StampShape,StampFull=StampFull,Color="#DC3545",
            Width=size.Width,Height=size.Height,X=at.X-size.Width/2,Y=at.Y-size.Height/2,
            GroupId=Hit(at,true)?.Id??IsolatedGroup,Z=B.Cards.Select(c=>c.Z).DefaultIfEmpty().Max()+1};
        Vm.Edit("Place stamp",_=>B.Cards.Add(stamp));
        SetTool(BoardTool.Hand);
        Select([stamp.Id]);
    }
    private void DrawStampHandles(DrawingContext dc,Rect r)
    {
        var outline=PenOf(Theme.Get("CanvasAccent"),1.4/Cam.Zoom);
        dc.DrawRectangle(null,outline,r);
        var half=Math.Min(4/Cam.Zoom,Math.Min(r.Width,r.Height)/4);
        foreach(var corner in new[]{r.TopLeft,r.TopRight,r.BottomLeft,r.BottomRight})
            dc.DrawRectangle(Theme.Get("Panel"),outline,new Rect(corner.X-half,corner.Y-half,2*half,2*half));
    }
    internal bool HitStampHandle(Box bounds,Vec point) =>
        Math.Min(Math.Abs(point.X-bounds.X),Math.Abs(point.X-bounds.Right))<=Math.Min(8/Cam.Zoom,bounds.W/3) &&
        Math.Min(Math.Abs(point.Y-bounds.Y),Math.Abs(point.Y-bounds.Bottom))<=Math.Min(8/Cam.Zoom,bounds.H/3);

    internal static void ResizeStamp(Card stamp,Box original,Vec down,Vec delta)
    {
        // Anchor the opposite corner even at the workspace's minimum card size.
        bool left=down.X<original.Center.X,top=down.Y<original.Center.Y;
        stamp.Width=Math.Max(20,original.W+(left?-delta.X:delta.X));
        stamp.Height=Math.Max(20,original.H+(top?-delta.Y:delta.Y));
        stamp.X=left?original.Right-stamp.Width:original.X;
        stamp.Y=top?original.Bottom-stamp.Height:original.Y;
    }
}
