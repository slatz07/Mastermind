using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Mastermind.App;
using Mastermind.Core;

namespace Mastermind.DesktopChecks;

internal static partial class Program
{
    private static async Task VerifyLasso(MainWindow win,WorkspaceViewModel vm,BoardSurface surface,string root)
    {
        var workspace=Workspace.Empty("Freeform selection");
        workspace.Settings.Theme=Appearance.Galaxy;
        var group=new Card{Kind=CardKind.Group,Width=540,Height=350,Opacity=.5,Title="Study group"};
        Card Item(double x,double y,string title)=>new(){Kind=CardKind.Text,X=x,Y=y,Width=125,Height=76,GroupId=group.Id,Title=title};
        var first=Item(40,70,"Attention");
        var second=Item(240,70,"Encoding");
        var third=Item(40,210,"Retention");
        var outside=Item(240,210,"Recall");
        var hidden=Item(40,70,"Hidden");
        var collapsed=new Card{Kind=CardKind.Group,Title="Hidden group",Collapsed=true,X=600,Y=345};
        hidden.GroupId=collapsed.Id;
        workspace.Board.Cards.AddRange([group,first,second,third,outside,collapsed,hidden]);
        vm.Replace(workspace);surface.Fit();win.UpdateLayout();
        Test(BoardSurface.GroupFillLocked(group,new(420,250)) && !BoardSurface.GroupFillLocked(group,new(18,22))
            && !BoardSurface.GroupFillLocked(collapsed,collapsed.Bounds.Center) && surface.Hit(first.Bounds.Center)==first,
            "Colored group surfaces are locked while the grip, collapsed group and direct child remain accessible");
        group.Opacity=0;
        Test(!BoardSurface.GroupFillLocked(group,new(420,250)),"Uncolored group surfaces remain movable");
        group.Opacity=.5;
        var toolbar=(WrapPanel)win.FindName("Toolbar");
        var items=toolbar.Children.OfType<FrameworkElement>().ToList();
        Test(items.OfType<Border>().Select(b=>items[items.IndexOf(b)-1].Tag).SequenceEqual(["lasso","elements","pin"]),
            "Three toolbar boundaries separate the selection, element and pin controls");
        int menus=0;
        void Count(Vec at)=>menus++;
        surface.MenuRequested+=Count;
        try
        {
            surface.BeginLasso(new(15,45),true,false);
            foreach(var point in new Vec[]{new(380,55),new(385,170),new(190,174),new(194,315),new(17,312)})surface.ExtendLasso(point);
            Capture(win,Path.Combine(root,"lasso.png"));
            surface.FinishLasso(new(15,45));
            Test(menus==0 && surface.Selected.SetEquals([first.Id,second.Id,third.Id]) && !surface.IsMouseCaptured,
                "Right-drag selects visible items in a concave loop without a context menu or background selection");
            Click(items.OfType<Button>().Single(b=>Equals(b.Tag,"lasso")));
            Test(surface.Tool==BoardTool.Lasso,"Toolbar activates left-button lasso");
            surface.BeginLasso(new(235,205),false,true);
            surface.ExtendLasso(new(375,205));surface.ExtendLasso(new(375,290));surface.FinishLasso(new(235,290));
            Test(surface.Selected.SetEquals([first.Id,second.Id,third.Id,outside.Id]) && surface.Tool==BoardTool.Hand,
                "Additive lasso closes on release and restores Hand");
            surface.BeginLasso(first.Bounds.Center,true,false);surface.ExtendLasso(new(470,300));surface.CancelGesture();
            Test(menus==0 && surface.Selected.Count==4 && !surface.IsMouseCaptured,"Cancel leaves the selection unchanged");
            surface.BeginLasso(first.Bounds.Center,true,false);surface.FinishLasso(first.Bounds.Center+new Vec(.1,.1));
            Test(menus==1 && surface.Primary==first,"A stationary right-click still opens the item menu");
            var menu=PresentationSource.CurrentSources.OfType<PresentationSource>().Where(s=>s.RootVisual!=null)
                .SelectMany(s=>Children<ContextMenu>(s.RootVisual)).First(m=>m.IsOpen);
            menu.IsOpen=false;await Dispatcher.Yield();
        }
        finally {surface.MenuRequested-=Count;}
    }

    private static async Task VerifyHighlights(MainWindow win,WorkspaceViewModel vm,BoardSurface surface,string root)
    {
        var w=Workspace.Empty("Slide highlights");
        w.Settings.Theme=Appearance.Midnight;
        var page=(await DocumentImporter.ReadAsync(Path.Combine(AppContext.BaseDirectory,"Samples","Recall-cues.pdf"),vm.Vault))[0];
        page.Width=620;page.Height=420;
        w.Board.Cards.Add(page);vm.Replace(w);
        surface.Select([page.Id]);surface.Fit();
        var words=await SlideText.ReadAsync(page,vm.Vault);
        Vec At(string value)
        {
            var center=words.Single(x=>x.Text==value).Bounds.Center;
            var r=BoardSurface.SlideFit(page);
            return new(r.X+center.X*r.Width,r.Y+center.Y*r.Height);
        }
        void Press(string name)
        {
            win.UpdateLayout();Click(Children<Button>(win).Single(b=>Equals(b.Content,name)));
        }
        Press("Highlight Text");
        var session=surface.Highlighter(page);
        for(int i=0;i<100&&!session.Ready;i++)await Task.Delay(30);
        Test(session.Ready && session.Color==HighlightColor.NeonYellow && surface.Tool==BoardTool.Highlight,
            "Details Dashboard activates Highlight Text with Neon Yellow");
        surface.TryBeginHighlight(page,At("remember?"));surface.ExtendHighlight(At("helped"));surface.FinishHighlight(At("What"));
        Test(page.Highlights is [{Color:HighlightColor.NeonYellow}] && page.Highlights[0].Regions.First().Contains(words[3].Bounds.Center)
            && page.Highlights[0].Regions.Last().Contains(words[^1].Bounds.Center) && session.Active,
            "Backward selection marks the intended span and keeps the highlighter active");
        Press("Neon Green");surface.TryBeginHighlight(page,At("Cue"));surface.FinishHighlight(At("Cue"));
        Test(page.Highlights.Count==2 && page.Highlights[1].Color==HighlightColor.NeonGreen,"Neon Green marks a single word");
        surface.TryBeginHighlight(page,At("LAB"));surface.CancelGesture();
        Test(page.Highlights.Count==2 && !session.Dragging,"Cancelled highlighting does not save a mark");
        await Task.Delay(250);Capture(win,Path.Combine(root,"highlights.png"));
        Press("Done Highlighting");
        Test(surface.Tool==BoardTool.Hand,"Done Highlighting returns to Hand");
        var viewer=new InspectorWindow(win,vm,page);
        try
        {
            viewer.Show();viewer.UpdateLayout();
            Click(Children<Button>(viewer).Single(b=>Equals(b.Content,"Highlight Text")));
            viewer.UpdateLayout();
            Test(Children<Button>(viewer).Any(b=>Equals(b.Content,"Neon Green") && b.IsVisible),
                "Full-size slide viewer exposes the same highlighting controls");
            await Task.Delay(120);Capture(viewer,Path.Combine(root,"highlight-viewer.png"));
        }
        finally {viewer.Close();}
        Press("Clear highlights");
        Test(page.Highlights.Count==0,"Clear removes slide highlights");
        vm.History.Undo();
        page=vm.Board.Cards.Single();
        Test(page.Highlights.Count==2 && Codec.Clone(page).Highlights[1].Regions[0]==page.Highlights[1].Regions[0],
            "Undo and serialization restore both normalized marks");
        page.Width=400;page.Height=640;
        var resized=BoardSurface.SlideFit(page);
        var point=At("Cue");
        var mark=page.Highlights[1].Regions.Single();
        Test(resized.Top>page.Y+100 && mark.Contains(new((point.X-resized.X)/resized.Width,(point.Y-resized.Y)/resized.Height)),
            "Highlights follow the fitted slide image inside a resized card");
        int cut=(int)(Images.Read(vm.Vault.Resolve(page.Asset!)).PixelHeight*.55);
        vm.Edit("Slice",state=>PageSlicer.Split(state.Board,page,[cut],vm.Vault));
        Test(vm.Board.Cards[0].Highlights is [{Color:HighlightColor.NeonGreen}] &&
            vm.Board.Cards[1].Highlights is [{Color:HighlightColor.NeonYellow}],"A slice keeps each mark on its own segment");
        vm.History.Undo();vm.History.Undo();
        Test(vm.Board.Cards.Single().Highlights is [{Color:HighlightColor.NeonYellow}],
            "Each highlight drag and slice is independently undoable");
    }
}
