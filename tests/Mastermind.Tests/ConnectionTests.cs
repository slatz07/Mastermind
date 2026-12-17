using Mastermind.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Mastermind.Tests;

[TestClass]
public class ConnectionTests
{
    [TestMethod]
    public void StandaloneStringsKeepEdgeAndPinAnchorsRegardlessOfShape()
    {
        var slide=new Card{Kind=CardKind.Slide,Width=200,Height=100};
        var group=new Card{Kind=CardKind.Group,X=400,Width=200,Height=100};
        var left=new Pin{U=.25,V=.2};slide.Pins.Add(left);
        var right=new Pin{U=.75,V=.8};group.Pins.Add(right);
        var graph=new BoardGraph(new Board{Cards=[slide,group]});
        foreach(var shape in Enum.GetValues<StringShape>())
        {
            var line=new ThreadLink{Shape=shape,From=new(slide.Id),To=new(group.Id)};
            Assert.IsTrue(graph.TryLine(line,out var a,out var b));
            Assert.AreEqual(new Vec(200,50),a);Assert.AreEqual(new Vec(400,50),b);
            line.From=new(slide.Id,left.Id);line.To=new(group.Id,right.Id);
            Assert.IsTrue(graph.TryLine(line,out var pinnedA,out var pinnedB));
            Assert.AreEqual(new Vec(50,20),pinnedA);Assert.AreEqual(new Vec(550,80),pinnedB);
        }
    }

    [TestMethod]
    public void SavedCurveWithoutToolFlagRemainsAStandaloneString()
    {
        var line=Codec.Read<ThreadLink>("""{"Shape":"Curve","Sag":57,"Bend":0.6}""");
        Assert.IsFalse(line.IsConnection);
        Assert.IsFalse(BoardGraph.BottomAnchored(new Card{Kind=CardKind.Slide},line));
        Assert.AreEqual(57d,line.Sag);Assert.AreEqual(.6,line.Bend);
    }

    [TestMethod]
    public void UndirectedConnectionsFollowBottomCentersThroughResizeAndCollapse()
    {
        var slide=new Card{Kind=CardKind.Slide,X=12,Y=80,Width=200,Height=160};
        var group=new Card{Kind=CardKind.Group,X=410,Y=-110,Width=320,Height=140};
        var pin=new Pin{U=.1,V=.2};slide.Pins.Add(pin);
        var board=new Board{Cards=[slide,group]};
        var parent=BoardGraph.Group(board,[slide.Id],"Parent",default);
        var graph=new BoardGraph(board);
        foreach(var shape in Enum.GetValues<StringShape>())
        {
            var line=new ThreadLink{IsConnection=true,Shape=shape,From=new(slide.Id,pin.Id),To=new(group.Id)};
            Assert.IsTrue(graph.TryLine(line,out var a,out var b));
            Assert.AreEqual(new Vec(112,240),a);Assert.AreEqual(new Vec(570,30),b);
            slide.Width+=80;slide.Height+=60;
            Assert.IsTrue(graph.TryLine(line,out var resized,out _));
            Assert.AreEqual(new Vec(152,300),resized);
            parent.Collapsed=true;group.Collapsed=true;
            Assert.IsTrue(graph.TryLine(line,out var collapsed,out var other));
            Assert.AreEqual(new Vec(parent.Bounds.Center.X,parent.Bounds.Bottom),collapsed);
            Assert.AreEqual(new Vec(group.Bounds.Center.X,group.Bounds.Bottom),other);
            Assert.AreEqual(pin.Id,line.From.PinId);
            parent.Collapsed=false;group.Collapsed=false;slide.Width-=80;slide.Height-=60;
        }
    }

    [TestMethod]
    public void DirectionSwitchRestoresArrowSidesAndPinAttachments()
    {
        var a=new Card{Kind=CardKind.Group,X=0,Width=200,Height=100};
        var b=new Card{Kind=CardKind.Slide,X=400,Width=200,Height=100};
        var pin=new Pin{U=.2,V=.3};a.Pins.Add(pin);
        var graph=new BoardGraph(new Board{Cards=[a,b]});
        foreach(var direction in new[]{Direction.Forward,Direction.Both})
        {
            var line=new ThreadLink{IsConnection=true,From=new(a.Id),To=new(b.Id),Direction=direction};
            graph.TryLine(line,out var start,out var end);
            Assert.AreEqual(new Vec(200,50),start);Assert.AreEqual(new Vec(400,50),end);
            line.From=new(a.Id,pin.Id);
            graph.TryLine(line,out var pinned,out _);
            Assert.AreEqual(new Vec(40,30),pinned);
            line.Direction=Direction.Undirected;
            graph.TryLine(line,out var bottom,out _);
            Assert.AreEqual(new Vec(100,100),bottom);
            line.Direction=direction;
            graph.TryLine(line,out var restored,out _);
            Assert.AreEqual(pinned,restored);
        }
        a.Kind=CardKind.Text;
        graph.TryLine(new ThreadLink{IsConnection=true,From=new(a.Id,pin.Id),To=new(b.Id)},out var text,out var slide);
        Assert.AreEqual(new Vec(40,30),text);
        Assert.AreEqual(new Vec(500,100),slide);
    }
}
