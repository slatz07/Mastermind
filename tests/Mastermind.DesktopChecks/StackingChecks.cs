using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using Mastermind.App;
using Mastermind.Core;

namespace Mastermind.DesktopChecks;

internal static partial class Program
{
    private static async Task VerifyBoardStacking(MainWindow win,WorkspaceViewModel vm,BoardSurface surface,string root,
        Func<Action,Action<Window>,Task> dialog)
    {
        var w=Workspace.Empty("Stacks");
        var chapter=new Node{Parent=w.ActiveBoard,Name="Chapter",Board=new()};
        var sources=new Node{Parent=w.ActiveBoard,Name="Sources",Board=new()};
        w.Nodes.AddRange([chapter,sources]);
        var first=new Card{Kind=CardKind.Portal,Title=chapter.Name,TargetBoard=chapter.Id,Height=76,X=30,Y=20,Z=1};
        var second=new Card{Kind=CardKind.Portal,Title=sources.Name,TargetBoard=sources.Id,Height=76,X=410,Y=20,Z=9};
        w.Board.Cards.AddRange([first,second]);
        var g=BoardGraph.Group(w.Board,[],"A",new(10,250));
        var h=BoardGraph.Group(w.Board,[],"B",new(520,250));
        vm.Replace(w);
        surface.Select([g.Id]);
        var old=h.Bounds;
        vm.Edit("Overlap groups",_=>{
            g.X=h.X-56;g.Y=h.Y+58;
            surface.CompleteMove(new HashSet<Guid>{g.Id},false);
        });
        Test(g.GroupId==null && h.GroupId==null && h.Bounds==old && g.Z>h.Z && surface.Hit(g.Bounds.Center)==g,
            "Overlapping peer groups stay independent and the moved group is on top");

        surface.Select([first.Id]);
        vm.Edit("Stack portals",_=>{
            first.X=second.X-62;first.Y=second.Y+30;
            surface.CompleteMove(new HashSet<Guid>{first.Id},false);
        });
        var overlap=first.Bounds.Center;
        Test(first.Z>second.Z && surface.Hit(overlap)==first && second.X==410 && second.Y==20,
            "A dragged portal covers the other portal at the drop point and receives clicks");
        surface.Fit();Capture(win,Path.Combine(root,"stacked-portals.png"));
        vm.History.Undo();
        Test(surface.Hit(overlap)?.Id==second.Id && vm.Board.Cards.First(c=>c.Id==first.Id).Z==1,
            "Undo restores both the previous position and the previous layer");
        vm.History.Redo();
        Test(surface.Hit(overlap)?.Id==first.Id,"Redo restores stacking and click order");

        surface.Select([first.Id]);
        win.ShowCardMenu(false);
        var menu=PresentationSource.CurrentSources.OfType<PresentationSource>().Where(p=>p.RootVisual!=null)
            .SelectMany(p=>Children<ContextMenu>(p.RootVisual)).First(m=>m.IsOpen);
        var rename=menu.Items.OfType<MenuItem>().Single(m=>Equals(m.Header,"Edit Board Portal Properties"));
        menu.IsOpen=false;
        await dialog(()=>rename.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent,rename)),d=>{
            var name=Children<TextBox>(d).Single(t=>AutomationProperties.GetName(t)=="Board Portal name");
            Test(name.Text==chapter.Name && d.Title=="Edit Board Portal Properties","Portal context menu exposes the portal name");
            name.Text="Start here";
            Capture(d,Path.Combine(root,"portal-name.png"));
            Click(Children<Button>(d).Single(b=>b.IsDefault));
        });
        Test(surface.Primary?.Title=="Start here" && surface.Primary.TargetBoard==chapter.Id &&
            vm.State.Nodes.Single(n=>n.Id==chapter.Id).Name=="Chapter","Renaming a portal preserves the destination board and its title");
        vm.History.Undo();
        Test(surface.Primary?.Title=="Chapter","Portal rename supports Undo");
    }
}
