using System.Windows;
using System.Windows.Controls;

namespace Mastermind.App;

public partial class MainWindow
{
    private sealed record Tie(Guid Id,string Label,Guid? Owner);

    private void EditTies(Card group,bool preserveLayout=false)
    {
        // Stage all membership changes together, including a bulk cut, until Save.
        var board=Codec.Clone(vm.Board);
        var dialog=new EditorDialog(this,"Edit Ties","Select one or more items to remove or move. Changes take effect when you save.",640);
        var search=dialog.TextField("Find slides, elements or strings");
        var only=dialog.Check("Only show members of "+group.Title,true);
        var list=new ListBox{SelectionMode=SelectionMode.Extended,DisplayMemberPath=nameof(Tie.Label),Height=246,Margin=new(0,10,0,0)};
        dialog.Fields.Children.Add(list);
        var destination=dialog.Choice("Assign selected items to",Array.Empty<Pick>(),new Pick(group.Id,group.Title));
        var controls=new WrapPanel{Margin=new(0,8,0,0)};
        dialog.Fields.Children.Add(controls);
        var feedback=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new(0,8,0,0),Foreground=Theme.Get("Muted")};
        dialog.Fields.Children.Add(feedback);
        void Refresh()
        {
            var graph=new BoardGraph(board);
            var current=graph.Items[group.Id];
            var members=graph.WithMembers([group.Id]);
            var ancestors=graph.Parents(current).Select(c=>c.Id).Append(group.Id).ToHashSet();
            string Location(Guid? id)=>id.HasValue?graph.Items[id.Value].Title:"No group";
            var entries=board.Cards.Where(c=>!ancestors.Contains(c.Id)).Select(c=>new Tie(c.Id,$"{c.Kind}    {c.Title}    ·    {Location(c.GroupId)}",c.GroupId))
                .Concat(board.Threads.Select(t=>{
                    var owner=graph.Owner(t);
                    var name=string.IsNullOrWhiteSpace(t.Label)?"String":t.Label;
                    return new Tie(t.Id,$"{name}    {graph.Items[t.From.CardId].Title} → {graph.Items[t.To.CardId].Title}    ·    {Location(owner)}",owner);
                }));
            list.ItemsSource=entries.Where(item=>(only.IsChecked!=true||item.Owner is Guid id && members.Contains(id))
                && item.Label.Contains(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)).ToArray();
            var selected=(destination.SelectedItem as Pick)?.Id??group.Id;
            var choices=board.Cards.Where(c=>c.Kind==CardKind.Group).Select(c=>new Pick(c.Id,c.Title)).ToList();
            destination.ItemsSource=choices;destination.SelectedItem=choices.First(p=>p.Id==selected);
        }
        void Assign(Guid? parent,bool create=false)
        {
            var selection=list.SelectedItems.Cast<Tie>().Select(t=>t.Id).ToHashSet();
            if(selection.Count==0){feedback.Text="Select at least one item.";return;}
            var graph=new BoardGraph(board);
            var cards=board.Cards.Where(c=>selection.Contains(c.Id)).ToList();
            if(parent is Guid id && graph.WithMembers(cards.Select(c=>c.Id)).Contains(id))
            {feedback.Text="A group cannot be placed inside itself or one of its children.";return;}
            if(create)
            {
                var name=EditorDialog.Prompt(dialog,"Create group","Group name","New group");if(name==null)return;
                parent=BoardGraph.Group(board,cards.Select(c=>c.Id),name,DropPoint,enclose:!preserveLayout).Id;
            }
            else foreach(var card in cards)
            {
                if(preserveLayout)graph.SetGroup(card,parent);
                else graph.AssignParent(card,parent);
            }
            foreach(var link in board.Threads.Where(t=>selection.Contains(t.Id)))
            {link.OverrideGroup=true;link.GroupId=parent;}
            feedback.Text=$"{selection.Count} item(s) updated. Clear the members filter to see all items.";
            Refresh();
        }
        void ActionButton(string label,Action action)
        {
            var button=new Button{Content=label,Style=(Style)FindResource("Framed")};
            button.Click+=(_,_)=>action();controls.Children.Add(button);
        }
        ActionButton("Assign",()=>Assign(((Pick)destination.SelectedItem).Id));
        ActionButton("New group…",()=>Assign(null,true));
        ActionButton("Remove from group",()=>Assign(null));
        ActionButton("Cut All Ties",()=>{
            if(MessageBox.Show(dialog,"Delete all strings belonging to this group and its subgroups when you save?","Cut All Ties",
                MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            var count=new BoardGraph(board).CutTies(board,group.Id);
            feedback.Text=$"{count} string(s) marked for deletion.";Refresh();
        });
        search.TextChanged+=(_,_)=>Refresh();only.Click+=(_,_)=>Refresh();Refresh();
        if(dialog.Ask())vm.Edit("Edit group ties",w=>w.Active.Board=board);
    }
}
