using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Mastermind.App;
using Mastermind.Core;

namespace Mastermind.DesktopChecks;

internal static partial class Program
{
    private static void VerifyConnectionLayers(WorkspaceViewModel vm,BoardSurface surface)
    {
        var w=Workspace.Empty("Layer check");
        w.Settings.Grid=false;
        var a=new Card{Kind=CardKind.Slide,Width=160,Height=120};
        var b=new Card{Kind=CardKind.Slide,X=440,Width=160,Height=120};
        var cover=new Card{Kind=CardKind.Slide,X=220,Y=20,Width=160,Height=240,Z=-100};
        var line=new ThreadLink{From=new(a.Id),To=new(b.Id),IsConnection=true,Color="#FF0000",Thickness=6,Opacity=1};
        w.Board.Cards.AddRange([a,b]);w.Board.Threads.Add(line);vm.Replace(w);
        surface.Center(new(300,150));
        static bool RedAtCenter(BitmapSource image)
        {
            var pixels=new byte[image.PixelHeight*4];
            image.CopyPixels(new Int32Rect(image.PixelWidth/2,0,1,image.PixelHeight),pixels,4,0);
            for(int i=0;i<pixels.Length;i+=4)
                if(pixels[i+2]>245 && pixels[i+1]<20 && pixels[i]<20)return true;
            return false;
        }
        bool CanvasLine()
        {
            surface.UpdateLayout();
            var frame=new RenderTargetBitmap((int)surface.ActualWidth,(int)surface.ActualHeight,96,96,PixelFormats.Pbgra32);
            frame.Render(surface);
            return RedAtCenter(frame);
        }
        foreach(var shape in new[]{StringShape.Straight,StringShape.Curve,StringShape.Bracket,StringShape.Brace})
        {
            line.Shape=shape;line.Direction=shape==StringShape.Straight?Direction.Forward:Direction.Undirected;
            w.Board.Cards.Remove(cover);surface.Rebuild();
            if(!CanvasLine() || !RedAtCenter(surface.Snapshot()))throw new InvalidDataException($"Missing {shape} reference line.");
            w.Board.Cards.Add(cover);surface.Rebuild();
            if(CanvasLine() || RedAtCenter(surface.Snapshot()))throw new InvalidDataException($"{shape} rendered over a slide.");
        }
        Test(true,"A slide at the back covers every Connection shape on the live canvas and in exports");
    }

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
                var regular=BoardSurface.RoutedCurve(link,from,to,first,second);
                if(regular.ToString()!=BoardSurface.Curve(link,from,to).ToString())
                    throw new InvalidDataException($"Standalone {shape} string changed its original path.");
                link.IsConnection=true;
                graph.TryLine(link,out from,out to);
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
        Test(true,"Strings retain their original paths and non-arrow connections have selectable bottom stems that clear both cards");
    }
}
