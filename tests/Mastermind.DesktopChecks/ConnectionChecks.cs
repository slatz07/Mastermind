using System.IO;
using System.Windows;
using System.Windows.Media;
using Mastermind.App;
using Mastermind.Core;

namespace Mastermind.DesktopChecks;

internal static partial class Program
{
    private static void VerifyConnections()
    {
        var a=new Card{Kind=CardKind.Slide,Width=220,Height=120};
        var b=new Card{Kind=CardKind.Group,Width=320,Height=200};
        var graph=new BoardGraph(new Board{Cards=[a,b]});
        foreach(var (x,y) in new[]{(340,-80),(-50,175),(400,260)})
        {
            b.X=x;b.Y=y;
            foreach(var shape in Enum.GetValues<StringShape>())
            foreach(var orientation in Enum.GetValues<ConnectionOrientation>())
            foreach(var (first,second) in new[]{(a,b),(b,a)})
            {
                var link=new ThreadLink{From=new(first.Id),To=new(second.Id),Shape=shape,Orientation=orientation};
                graph.TryLine(link,out var from,out var to);
                var curve=BoardSurface.RoutedCurve(link,from,to,first,second);
                var path=PathGeometry.CreateFromGeometry(curve);
                for(int step=0;step<=100;step++)
                {
                    path.GetPointAtFractionLength(step/100d,out var point,out _);
                    var p=new Vec(point.X,point.Y);
                    if(a.Bounds.Pad(-.1).Contains(p) || b.Bounds.Pad(-.1).Contains(p))
                        throw new InvalidDataException($"{shape} crosses its endpoint card at {p}.");
                }
                var stroke=new Pen(Brushes.Black,3);
                if(!curve.StrokeContains(stroke,new Point(from.X,from.Y+3)) || !curve.StrokeContains(stroke,new Point(to.X,to.Y+3)))
                    throw new InvalidDataException($"{shape} lacks a selectable bottom stem.");
            }
        }
        Test(true,"Non-arrow routes have selectable bottom stems and clear both cards in aligned and stacked layouts");
    }
}
