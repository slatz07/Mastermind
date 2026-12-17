using Mastermind.Core;
using Mastermind.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Mastermind.Tests;

[TestClass]
public class WorkspaceTests
{
    [TestMethod] public void SubboardsCanBeMovedAboveOrBelowSiblingsWithoutNesting()
    {
        var w=Workspace.Empty();
        var a=new Node{Name="First",Board=new(),Parent=w.ActiveBoard};
        var b=new Node{Name="Second",Board=new(),Parent=w.ActiveBoard};
        var child=new Node{Name="Child",Board=new(),Parent=b.Id};
        w.Nodes.AddRange([a,b,child]);
        WorkspaceOps.MoveBeside(w,b,a,false);
        Assert.IsTrue(w.Nodes.IndexOf(b)<w.Nodes.IndexOf(a));
        Assert.AreEqual(w.ActiveBoard,b.Parent);
        Assert.AreEqual(b.Id,child.Parent);
        WorkspaceOps.MoveBeside(w,b,a,true);
        Assert.IsTrue(w.Nodes.IndexOf(b)>w.Nodes.IndexOf(a));
        Assert.ThrowsException<InvalidOperationException>(()=>WorkspaceOps.MoveBeside(w,b,child,false));
        WorkspaceOps.Validate(w);
    }

    [TestMethod] public void NestedMembershipAndOverridesControlCollapseCutAndCopy()
    {
        var w=Workspace.Empty();var b=w.Board;
        var a=new Card();var c=new Card{X=320};var other=new Card{X=880};
        b.Cards.AddRange([a,c,other]);
        var child=BoardGraph.Group(b,[a.Id,c.Id],"Chapter",default);
        var root=BoardGraph.Group(b,[child.Id],"Book",default);
        var automatic=new ThreadLink{From=new(a.Id),To=new(c.Id)};
        var removed=new ThreadLink{From=new(a.Id),To=new(c.Id),OverrideGroup=true};
        var assigned=new ThreadLink{From=new(other.Id),To=new(a.Id),OverrideGroup=true,GroupId=root.Id};
        var crossing=new ThreadLink{From=new(other.Id),To=new(a.Id)};
        b.Threads.AddRange([automatic,removed,assigned,crossing]);
        var graph=new BoardGraph(b);
        Assert.ThrowsException<InvalidOperationException>(()=>graph.SetGroup(root,child.Id));
        Assert.AreEqual(child.Id,graph.Owner(automatic));
        Assert.IsNull(graph.Owner(removed));Assert.IsNull(graph.Owner(crossing));
        root.Collapsed=true;
        Assert.IsFalse(graph.IsVisible(a));Assert.IsFalse(graph.TryLine(automatic,out _,out _));
        Assert.IsFalse(graph.TryLine(assigned,out _,out _));Assert.IsTrue(graph.TryLine(crossing,out _,out _));
        root.Collapsed=false;
        var clone=WorkspaceOps.DuplicateBranch(w,w.Active).Board!;
        Assert.AreEqual(clone.Cards.Single(x=>x.Title=="Book").Id,clone.Threads.Single(t=>t.GroupId!=null).GroupId);
        Assert.AreEqual(2,graph.CutTies(b,root.Id));
        CollectionAssert.AreEqual(new[]{removed,crossing},b.Threads);
        WorkspaceOps.Validate(w);
    }
    [TestMethod] public void SlideLayoutsStayTogetherInOpenSpaceInsideAnExistingGroup()
    {
        var w=Workspace.Empty();var b=w.Board;
        var first=new Card{X=10,Y=12};
        b.Cards.Add(first);
        var nested=BoardGraph.Group(b,[first.Id],"First",default);
        var outer=BoardGraph.Group(b,[nested.Id],"Outer",default);
        outer.Collapsed=true;
        var slides=Enumerable.Range(1,5).Select(i=>new RenderedSlide("s"+i,i,"Slide","",1.5,"image","thumbnail")).ToList();
        var added=SlideImport.Apply(w,new(),new("deck","version",0,slides,"test"),b,new(Columns:2),new(10,12),nested.Id);
        Assert.IsTrue(added.All(c=>c.GroupId==nested.Id && !c.Bounds.Intersects(first.Bounds) &&
            nested.Bounds.Contains(new(c.Bounds.Right,c.Bounds.Bottom)) && outer.Bounds.Contains(new(c.Bounds.Right,c.Bounds.Bottom))));
        Assert.AreEqual(328,added[1].X-added[0].X);Assert.AreEqual(added[0].X,added[2].X);
        Assert.IsFalse(outer.Collapsed);WorkspaceOps.Validate(w);
    }
    [TestMethod] public void BoardExportOnlyIncludesRequestedPortalDestinationsAndHandlesCycles()
    {
        var w=Workspace.Empty();var second=new Node{Parent=w.ActiveBoard,Board=new()};
        w.Nodes.Add(second);w.Nodes.Add(new Node{Parent=second.Id,Board=new()});
        w.Board.Cards.Add(new Card{Kind=CardKind.Portal,TargetBoard=second.Id});
        second.Board.Cards.Add(new Card{Kind=CardKind.Portal,TargetBoard=w.ActiveBoard});
        var saved=Codec.Write(w);
        var plain=WorkspaceOps.BoardExport(w);
        Assert.AreEqual(2,plain.Nodes.Count);Assert.IsNull(plain.Board.Cards.Single().TargetBoard);
        var linked=WorkspaceOps.BoardExport(w,true);
        Assert.AreEqual(3,linked.Nodes.Count);Assert.AreEqual(second.Id,linked.Board.Cards.Single().TargetBoard);
        Assert.AreEqual(saved,Codec.Write(w));
    }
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
