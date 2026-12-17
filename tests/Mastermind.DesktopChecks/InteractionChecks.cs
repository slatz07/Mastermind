using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Mastermind.App;
using Mastermind.Core;

namespace Mastermind.DesktopChecks;

internal static partial class Program
{
    private static async Task VerifyInteractions(MainWindow win,WorkspaceViewModel vm,BoardSurface surface,string root)
    {
        var w=Workspace.Empty("Navigation");
        w.Settings.Theme=Appearance.Corporate;
        w.Settings.HideUnmatchedTags=true;
        var parent=BoardGraph.Group(w.Board,[],"Parent",new(-500,-500));
        var other=BoardGraph.Group(w.Board,[],"Other",new(600,600));
        var child=BoardGraph.Group(w.Board,[],"Child",new(6000,2000));
        var note=new Card{Kind=CardKind.Text,Title="Travel with the group",GroupId=child.Id,X=6030,Y=2050};
        var offset=note.Bounds.Center-child.Bounds.Center;
        w.Board.Cards.Add(note);
        parent.Collapsed=true;
        vm.Replace(w);win.UpdateLayout();
        var graph=new BoardGraph(w.Board);
        var originalLayout=w.Board.Cards.Select(c=>(c.X,c.Y,c.Width,c.Height,c.Z)).ToArray();
        win.NestFromSidebar(child,parent);
        Test(child.GroupId==parent.Id && parent.Collapsed && originalLayout.SequenceEqual(w.Board.Cards.Select(c=>(c.X,c.Y,c.Width,c.Height,c.Z))),
            "Sidebar nesting preserves the layout, layers and collapsed state of distant groups and their members");
        bool cycle=false;
        try {graph.SetGroup(parent,child.Id);}catch(InvalidOperationException){cycle=true;}
        Test(cycle && parent.GroupId==null,"A group cannot be nested in its own descendant");
        surface.IsolateGroup(other);
        surface.Filter.Add("missing");surface.RefreshStyle();
        var buttons=((StackPanel)win.FindName("GroupPanel")).Children.OfType<Button>().ToArray();
        Test(buttons.Length==3 && buttons.All(b=>b.AllowDrop) && !surface.IsCardVisible(child),
            "All groups remain in the sidebar during isolation, filtering and collapse");
        Click(buttons.Single(b=>Equals(b.Tag,child.Id)));
        await Task.Delay(500);
        var bounds=child.Bounds;
        Test(surface.Primary==child && surface.IsCardVisible(note) && !surface.IsIsolated &&
            surface.Viewport.Contains(new(bounds.X,bounds.Y)) && surface.Viewport.Contains(new(bounds.Right,bounds.Bottom))
            && Math.Abs(surface.Viewport.Center.X-bounds.Center.X)<1,"Clicking a nested group reveals, centers and fits its contents");
        Test(originalLayout.SequenceEqual(w.Board.Cards.Select(c=>(c.X,c.Y,c.Width,c.Height,c.Z))) &&
            note.Bounds.Center-child.Bounds.Center==offset,"Sidebar fit changes the viewport without repositioning board items");

        surface.PlaceBubble(new(child.X+354,child.Y+92));win.UpdateLayout();
        var editor=(TextBox)win.FindName("BubbleEditor");
        void EditNumber()=>Click(Children<Button>(win).Single(b=>Equals(b.Content,"Edit Number")));
        EditNumber();
        Test(editor.IsVisible && editor.SelectedText=="1","Number editor selects the current value in place");
        Test(Theme.Get("CanvasPaper")==Theme.Brush("#EAE8E3") && editor.Foreground==Theme.Brush("#17385B")
            && EditorDialog.Caption("Label").Foreground==Theme.Brush("#6F4E37"),"Corporate has warm gray, editable dark blue and static brown surfaces");
        editor.IsReadOnly=true;
        Test(editor.Foreground==Theme.Get("StaticInk"),"Read-only styling follows the field state");
        editor.IsReadOnly=false;
        editor.Text="42";Capture(win,Path.Combine(root,"number-edit.png"));
        surface.Focus();await Dispatcher.Yield();
        Test(!editor.IsVisible && surface.Primary?.Title=="42" && vm.Board.NextBubble==2,"Clicking away commits the number and preserves automatic numbering");
        vm.History.Undo();
        Test(surface.Primary?.Title=="1","Number edits support undo");
        vm.History.Redo();win.UpdateLayout();
        EditNumber();editor.Text="ten";
        Test(!win.EndNumberEdit(true) && editor.IsVisible && surface.Primary?.Title=="42","Invalid numbers stay out of the board");
        editor.Text="71";win.EndNumberEdit(false);
        surface.PlaceBubble(new(child.X+354,child.Y+156));
        Test(surface.Primary?.Title=="2" && vm.Board.Cards.Any(c=>c.Title=="42"),"Cancel leaves the edited bubble and the sequence intact");

        var text=Path.Combine(root,"attachment.txt");File.WriteAllText(text,"Local copy");
        var pdf=Path.Combine(AppContext.BaseDirectory,"Samples","Recall-cues.pdf");
        surface.IsolateGroup(vm.Board.Cards.Single(c=>c.Id==child.Id));
        await win.AddAttachments([text,pdf]);
        var attachments=vm.Board.Cards.Where(c=>surface.Selected.Contains(c.Id)).ToArray();
        Test(attachments.Length==2 && attachments.Any(c=>c.Kind==CardKind.Pdf && c.Thumbnail!=null)
            && attachments.All(c=>c.GroupId==child.Id && surface.IsCardVisible(c) && File.Exists(vm.Vault.Resolve(c.Asset!))),
            "Elements attaches multiple files to the active group and selects their managed copies");
        vm.History.Undo();
        Test(!vm.Board.Cards.Any(c=>c.Asset!=null),"Attaching files is one undo step");
        var wide=vm.Board.Cards.Single(c=>c.Id==other.Id);
        vm.Edit("Large group",_=>wide.Width=25000);
        surface.FocusCard(wide);
        await Task.Delay(500);
        WorkspaceOps.Validate(vm.State);
        Test(surface.Viewport.Contains(new(wide.X,wide.Y)) && surface.Viewport.Contains(new(wide.Bounds.Right,wide.Bounds.Bottom)),
            "Very wide groups fit in their entirety below eight percent zoom");
    }
}
