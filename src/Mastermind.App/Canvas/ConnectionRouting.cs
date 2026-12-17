using System.Windows;
using System.Windows.Media;

namespace Mastermind.App;

public sealed partial class BoardSurface
{
    private void DrawLinePreview(DrawingContext dc)
    {
        if(pending is Endpoint e && graph.Items.TryGetValue(e.CardId,out var start))
            dc.DrawGeometry(null,PenOf(Theme.Get("CanvasAccent"),2),PreviewLine(e,start));
    }

    private StreamGeometry PreviewLine(Endpoint from,Card start)
    {
        var line=NewLine();
        line.From=from;
        var anchor=BoardGraph.Anchor(start,from,start.Bounds.Center,line);
        if(!line.IsConnection)return Curve(line,anchor,pointer);
        if(line.Direction==Direction.Undirected && Hit(pointer) is Card end && end.Id!=start.Id)
        {
            line.To=new(end.Id,HitPin(end,pointer)?.Id);
            if(graph.TryLine(line,out var a,out var b))return Route(line,a,b);
        }
        return RoutedCurve(line,anchor,pointer,start,null);
    }

    private StreamGeometry Route(ThreadLink t,Vec a,Vec b) =>
        RoutedCurve(t,a,b,graph.Representative(graph.Items[t.From.CardId]),graph.Representative(graph.Items[t.To.CardId]));

    private Box LinkBounds(ThreadLink t,Vec a,Vec b)
    {
        var r=Route(t,a,b).Bounds;
        return new Box(r.X,r.Y,r.Width,r.Height).Pad(t.Label.Length==0?18:94);
    }

    private Box IncludeLinkBounds(Box area,IReadOnlySet<Guid>? members=null)
    {
        foreach(var t in B.Threads)
        {
            if(members!=null && (!members.Contains(t.From.CardId) || !members.Contains(t.To.CardId)))continue;
            if(IsLinkVisible(t) && graph.TryLine(t,out var a,out var b))
                area=Box.Union(area,LinkBounds(t,a,b));
        }
        return area;
    }

    internal static StreamGeometry RoutedCurve(ThreadLink t,Vec a,Vec b,Card first,Card? second)
    {
        bool dockA=BoardGraph.BottomAnchored(first,t);
        bool dockB=second!=null && BoardGraph.BottomAnchored(second,t);
        if(!dockA && !dockB)return Curve(t,a,b);

        // Route beneath the lower of the two anchors. When the upper stem would
        // pass through the lower card, go around its nearest edge first.
        bool aAbove=a.Y<=b.Y;
        var upper=aAbove?a:b;
        var lower=aAbove?b:a;
        var obstacle=(aAbove?second:first)?.Bounds;
        var vertical=t.Orientation==ConnectionOrientation.Vertical;
        var clearance=t.Shape is StringShape.Yarn or StringShape.Curve?10d:24d;
        // For a loose pointer or a normal top/side anchor below the dock, use
        // the gap above that endpoint instead of going through its container.
        var gap=(obstacle?.Y??lower.Y)-upper.Y;
        bool bridge=(aAbove?!dockB:!dockA) && gap>0;
        var spineVertical=!bridge && vertical && lower.Y-upper.Y>36;
        var y=bridge?upper.Y+gap*(vertical?.6:.35):lower.Y+clearance+(vertical&&!spineVertical?24:0);
        var left=new Vec(a.X,y);var right=new Vec(b.X,y);
        var side=upper.X;
        bool detour=!bridge && obstacle is Box box && upper.Y<lower.Y &&
            upper.X>box.X-12 && upper.X<box.Right+12;
        if(detour)
        {
            var bounds=obstacle!.Value;
            side=upper.X<bounds.Center.X?bounds.X-26:bounds.Right+26;
        }
        if(spineVertical && !detour && obstacle is Box target)
        {
            var edge=upper.X<target.Center.X?target.X:target.Right;
            side=(upper.X+edge)*.5;
        }
        var turnY=upper.Y+Math.Clamp(gap/2,4,clearance);
        var highTurn=new Vec(upper.X,turnY);
        var lowTurn=new Vec(lower.X,y);
        if(detour || spineVertical)
        {
            var top=new Vec(side,turnY);
            var bottom=new Vec(side,y);
            var start=spineVertical?top:bottom;
            var end=spineVertical?bottom:lowTurn;
            (left,right)=aAbove?(start,end):(end,start);
        }

        var geometry=new StreamGeometry();
        using(var path=geometry.Open())
        {
            path.BeginFigure(Pt(a),false,false);
            void To(Vec point)=>path.LineTo(Pt(point),true,false);
            if(aAbove && (detour || spineVertical))
            {
                To(highTurn);
                if(!spineVertical)To(new(side,turnY));
            }
            else if(spineVertical)To(lowTurn);
            To(left);
            var normal=spineVertical?new Vec(side<lower.X?-1:1,0):new Vec(0,1);
            Spine(path,t,left,right,normal,bridge?gap*.25:double.PositiveInfinity);
            if(!aAbove && (detour || spineVertical))
            {
                if(!spineVertical)To(new(side,turnY));
                To(highTurn);
            }
            else if(spineVertical)To(lowTurn);
            To(b);
        }
        geometry.Freeze();
        return geometry;
    }

    private static void Spine(StreamGeometryContext path,ThreadLink link,Vec start,Vec end,Vec normal,double maxDepth)
    {
        var delta=end-start;
        var length=Math.Abs(delta.X)+Math.Abs(delta.Y);
        if(length==0)return;
        var reach=Math.Clamp(length*.1,12,40);
        switch(link.Shape)
        {
            case StringShape.Yarn:
            case StringShape.Curve:
                var sag=Math.Min(maxDepth,link.Shape==StringShape.Yarn?link.Sag:reach*link.Bend*3);
                path.BezierTo(Pt(start+delta*.25+normal*sag),Pt(end-delta*.25+normal*sag),Pt(end),true,false);
                break;
            case StringShape.Brace:
                var radius=delta*Math.Min(.18,reach/Math.Max(1,length));
                var offset=normal*Math.Min(reach*.6,maxDepth*.5);
                var middle=(start+end)*.5+offset;
                path.QuadraticBezierTo(Pt(start+offset),Pt(start+offset+radius),true,false);
                path.LineTo(Pt(middle-radius),true,false);
                path.QuadraticBezierTo(Pt(middle),Pt(middle+offset),true,false);
                path.QuadraticBezierTo(Pt(middle),Pt(middle+radius),true,false);
                path.LineTo(Pt(end+offset-radius),true,false);
                path.QuadraticBezierTo(Pt(end+offset),Pt(end),true,false);
                break;
            default:
                path.LineTo(Pt(end),true,false);
                break;
        }
    }
}
