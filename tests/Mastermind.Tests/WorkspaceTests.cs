using Mastermind.Core;
using Mastermind.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Mastermind.Tests;

[TestClass]
public class WorkspaceTests
{
    [TestMethod] public void NestedGroupsRedirectStringsWithoutChangingTheirEndpoints()
    {
        var w=Workspace.Empty();var a=new Card{X=0};var b=new Card{X=600};var pin=new Pin{U=.25,V=.8};a.Pins.Add(pin);
        w.Board.Cards.AddRange([a,b]);var edge=new ThreadLink {From=new(a.Id,pin.Id),To=new(b.Id)};w.Board.Threads.Add(edge);
        var group=BoardGraph.Group(w.Board,[a.Id],"Memory",default);var graph=new BoardGraph(w.Board);
        graph.Move([group.Id,a.Id],new(40,-100));Assert.AreEqual(40,a.X);Assert.AreEqual(-100,a.Y);
        a.Width=400;graph.TryLine(edge,out var anchor,out _);Assert.AreEqual(140,anchor.X);Assert.AreEqual(36,anchor.Y);
        group.Collapsed=true;Assert.AreEqual(group,graph.Representative(a));Assert.IsTrue(graph.TryLine(edge,out var compact,out _));
        Assert.AreNotEqual(anchor,compact);Assert.AreEqual(pin.Id,edge.From.PinId);group.Collapsed=false;
        graph.TryLine(edge,out var restored,out _);Assert.AreEqual(anchor,restored);
    }
    [TestMethod] public void HistoryAndSqliteReopenRestoreTheSameGraph()
    {
        var dir=Path.Combine(Path.GetTempPath(),"mm-test-"+Guid.NewGuid());
        try
        {
            var w=Workspace.Empty();var h=new History(w);
            h.Edit("Connect",s=>{var a=new Card();var b=new Card();s.Board.Cards.AddRange([a,b]);s.Board.Threads.Add(new(){From=new(a.Id),To=new(b.Id)});});
            h.Undo();Assert.AreEqual(0,h.State.Board.Cards.Count);h.Redo();
            var store=new WorkspaceStore(dir);Assert.IsNull(store.Load());store.Save(h.State);
            var copy=new WorkspaceStore(dir).Load()!;Assert.AreEqual(Codec.Write(h.State),Codec.Write(copy));
        }
        finally {if(Directory.Exists(dir))Directory.Delete(dir,true);}
    }
    [TestMethod] public void ViewportQueryScalesToThousandsAndSupportsNegativeCoordinates()
    {
        var index=new SpatialIndex<int>();for(int i=0;i<10000;i++)index.Add(i,new((i%100)*400-20000,(i/100)*220-11000,220,140));
        Assert.IsTrue(index.Query(new(-100,-100,1000,600)).Count is >0 and <40);
        var c=new Camera();var anchor=c.ToWorld(new(70,90));c.ZoomAt(new(70,90),2.2);Assert.AreEqual(anchor,c.ToWorld(new(70,90)));
    }
    [TestMethod] public void NestedBoardsAndPortalsDuplicateWithFreshIdentities()
    {
        var w=Workspace.Empty();var child=new Node{Name="Detail",Parent=w.ActiveBoard,Board=new()};w.Nodes.Add(child);
        w.Board.Cards.Add(new Card{Kind=CardKind.Portal,TargetBoard=child.Id});
        Assert.ThrowsException<InvalidOperationException>(()=>WorkspaceOps.Reparent(w,w.Active,child));
        var clone=WorkspaceOps.DuplicateBranch(w,w.Active);
        Assert.AreNotEqual(child.Id,clone.Board!.Cards[0].TargetBoard);
        WorkspaceOps.Validate(w);Assert.AreEqual(3,WorkspaceOps.Ancestors(w,child).Count());
    }
}
