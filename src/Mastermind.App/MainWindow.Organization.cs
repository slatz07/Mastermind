using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Mastermind.App;
public partial class MainWindow
{
    private Node? renaming;
    private void BeginRename(object sender,RoutedEventArgs e)
    {
        renaming=vm.State.Active;
        TitleEditor.Text=renaming.Name;BoardTitle.Visibility=Visibility.Collapsed;
        TitleEditor.Visibility=Visibility.Visible;TitleEditor.Focus();TitleEditor.SelectAll();
    }
    private void FinishRename(object sender,KeyboardFocusChangedEventArgs e)=>EndRename(true);
    private void EndRename(bool save)
    {
        var board=renaming;renaming=null;
        TitleEditor.Visibility=Visibility.Collapsed;BoardTitle.Visibility=Visibility.Visible;
        if(!save || board==null || !vm.State.Nodes.Contains(board))return;
        var name=TitleEditor.Text.Trim();
        if(name.Length==0){Notice("Board names cannot be blank.");return;}
        if(name!=board.Name)vm.Edit("Rename board",_=>board.Name=name);
    }
    private void ShowGroups()
    {
        GroupPanel.Children.Clear();
        var byId=vm.Board.Cards.Where(c=>c.Kind==CardKind.Group).ToDictionary(c=>c.Id);
        var groups=byId.Values.ToLookup(c=>c.GroupId);
        GroupCount.Text=byId.Count.ToString();
        void Add(Guid? parent,int depth)
        {
            foreach(var group in groups[parent])
            {
                var button=RailButton(group.Title,group.Collapsed?"⊞":depth==0?"▢":"↳");
                button.Margin=new(Math.Min(48,depth*12),1,1,1);
                button.Tag=group.Id;
                button.ToolTip=group.Title+"\nClick to fit. Drag onto a group to nest without moving cards.";
                button.Click+=(_,_)=>GoToGroup(group);
                button.MouseRightButtonUp+=(_,e)=>{
                    GoToGroup(group);
                    ShowCardMenu(true);e.Handled=true;
                };
                EnableGroupDrop(button,group,byId);
                GroupPanel.Children.Add(button);
                Add(group.Id,depth+1);
            }
        }
        Add(null,0);
        HighlightSelectedGroups();
        if(GroupPanel.Children.Count==0)GroupPanel.Children.Add(new TextBlock{Text="No groups on this board",TextWrapping=TextWrapping.Wrap,FontSize=12,Foreground=Theme.Get("Muted"),Margin=new(4,2,0,0)});
    }
    private void GoToGroup(Card group)
    {
        SetTool(BoardTool.Hand);
        Surface.FocusCard(group);ShowTags();
    }
    private void HighlightSelectedGroups()
    {
        foreach(var button in GroupPanel.Children.OfType<Button>())
            button.Background=button.Tag is Guid id && Surface.Selected.Contains(id)?Theme.Get("Wash"):Brushes.Transparent;
    }
    private void EnableGroupDrop(Button button,Card group,IReadOnlyDictionary<Guid,Card> byId)
    {
        const string format="Mastermind.Group";
        Point? origin=null;
        button.AllowDrop=true;
        button.PreviewMouseLeftButtonDown+=(_,e)=>origin=e.GetPosition(button);
        button.PreviewMouseLeftButtonUp+=(_,_)=>origin=null;
        button.PreviewMouseMove+=(_,e)=>{
            if(origin is not Point start || e.LeftButton!=MouseButtonState.Pressed || !button.IsMouseCaptured)return;
            var delta=e.GetPosition(button)-start;
            if(Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance && Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            origin=null;button.ReleaseMouseCapture();
            DragDrop.DoDragDrop(button,new DataObject(format,group.Id.ToString()),DragDropEffects.Move);
        };
        Card? Source(DragEventArgs e)
        {
            if(!Guid.TryParse(e.Data.GetData(format) as string,out var id) || id==group.Id)return null;
            if(!byId.TryGetValue(id,out var source))return null;
            for(var parent=group.GroupId;parent.HasValue;parent=byId[parent.Value].GroupId)
                if(parent==id)return null;
            return source;
        }
        button.DragOver+=(_,e)=>{
            var valid=Source(e)!=null;
            button.BorderBrush=valid?Theme.Get("Accent"):Brushes.Transparent;
            e.Effects=valid?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;
        };
        button.DragLeave+=(_,_)=>button.ClearValue(BorderBrushProperty);
        button.Drop+=(_,e)=>{
            button.ClearValue(BorderBrushProperty);e.Handled=true;
            if(Source(e) is not Card child)return;
            NestFromSidebar(child,group);
        };
    }
    internal void NestFromSidebar(Card child,Card group)
    {
        // The sidebar edits membership only. The canvas owns position and size.
        vm.Edit("Nest group",w=>new BoardGraph(w.Board).SetGroup(child,group.Id));
    }
    private void RefreshTree()
    {
        buildingTree=true;try
        {
            NavTree.Items.Clear();var children=vm.State.Nodes.ToLookup(n=>n.Parent);
            TreeViewItem Make(Node n)
            {
                var row=new StackPanel{Orientation=Orientation.Horizontal};
                row.Children.Add(new TextBlock{Text=n.Kind switch{NodeKind.Project=>"◆",NodeKind.Folder=>"▱",_=>"▦"},Width=19,Foreground=Theme.Get("Accent"),VerticalAlignment=VerticalAlignment.Center});
                row.Children.Add(new TextBlock{Text=n.Name,FontSize=12,FontWeight=n.Kind==NodeKind.Project?FontWeights.SemiBold:FontWeights.Normal,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=n.Name});
                var header=new Border{Child=row,BorderThickness=new(0,2,0,2),BorderBrush=Brushes.Transparent,
                    ToolTip=n.Name+"\nDrop at an edge to reorder, or in the middle to nest."};
                var item=new TreeViewItem{Tag=n,Header=header,IsExpanded=n.Expanded,IsSelected=n.Id==vm.State.ActiveBoard};
                item.Expanded+=(_,e)=>{if(e.OriginalSource==item&&!buildingTree){n.Expanded=true;vm.Dirty();}};
                item.Collapsed+=(_,e)=>{if(e.OriginalSource==item&&!buildingTree){n.Expanded=false;vm.Dirty();}};
                item.MouseRightButtonUp+=(_,e)=>{item.IsSelected=true;e.Handled=true;Menu(null,[("New sub-board","newboard"),("New folder","newfolder"),("Rename…","rename"),("Duplicate branch","dupnode"),("Delete branch…","delnode")]);};
                foreach(var c in children[n.Id])item.Items.Add(Make(c));return item;
            }
            foreach(var n in children[null])NavTree.Items.Add(Make(n));
        }finally{buildingTree=false;}
        RecentPanel.Children.Clear();foreach(var id in Recent.Take(5)){var n=vm.State.Nodes.First(x=>x.Id==id);var b=RailButton(n.Name,"↗");b.Click+=(_,_)=>Navigate(id);RecentPanel.Children.Add(b);}
    }
    private void RecentProjects()
    {
        var options=Recent.Select(id=>vm.State.Nodes.First(n=>n.Id==id))
            .Select(board=>(Board:board,Project:WorkspaceOps.Ancestors(vm.State,board).Last()))
            .DistinctBy(pair=>pair.Project.Id).Select(pair=>new Pick(pair.Board.Id,pair.Project.Name+" / "+pair.Board.Name)).ToList();
        if(options.Count==0)return;
        var dialog=new EditorDialog(this,"Recent projects");var field=dialog.Choice("Last open board",options,options[0]);
        if(dialog.Ask("Open project") && field.SelectedItem is Pick {Id:Guid target})Navigate(target);
    }
    private static Button RailButton(string title,string glyph)
    {
        var row=new DockPanel();row.Children.Add(new TextBlock{Text=glyph,Width=20,Foreground=Theme.Get("Accent")});
        row.Children.Add(new TextBlock{Text=title,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=12});
        return new Button{Content=row,Padding=new(5,3,3,3),HorizontalContentAlignment=HorizontalAlignment.Left,ToolTip=title};
    }
    private void ShowTags()
    {
        TagPanel.Children.Clear();var all=vm.Board.Cards.SelectMany(c=>c.Tags).SelectMany(tag=>{
            var parts=tag.Split(" > ");return Enumerable.Range(1,parts.Length).Select(i=>string.Join(" > ",parts.Take(i)));}).Distinct(StringComparer.OrdinalIgnoreCase).Order().ToArray();
        foreach(var tag in all)
        {
            var b=RailButton(tag.Split(" > ").Last(),tag.Contains(" > ")?"·":"#");b.Margin=new(tag.Contains(" > ")?13:0,0,0,0);b.ToolTip=tag;
            if(Surface.Filter.Contains(tag))b.Background=Theme.Get("Wash");
            b.Click+=(_,_)=>{if(!Surface.Filter.Remove(tag))Surface.Filter.Add(tag);ShowTags();Surface.RefreshStyle();};TagPanel.Children.Add(b);
        }
        if(all.Length==0)TagPanel.Children.Add(new TextBlock{Text="Tags appear here when added to cards.",TextWrapping=TextWrapping.Wrap,FontSize=12,Foreground=Theme.Get("Muted"),Margin=new(4,2,0,0)});
    }
    private void TreeSelection(object sender,RoutedPropertyChangedEventArgs<object> e)
    {if(!buildingTree && e.NewValue is TreeViewItem{Tag:Node n}&&n.Board!=null&&n.Id!=vm.State.ActiveBoard)Dispatcher.BeginInvoke(()=>Navigate(n.Id));}
    private void TreeDown(object sender,MouseButtonEventArgs e)=>treeStart=e.GetPosition(NavTree);
    private void TreeMove(object sender,MouseEventArgs e)
    {
        if(e.LeftButton!=MouseButtonState.Pressed||NavTree.SelectedItem is not TreeViewItem{Tag:Node n})return;
        var p=e.GetPosition(NavTree);if(Math.Abs(p.X-treeStart.X)+Math.Abs(p.Y-treeStart.Y)>10&&n.Kind!=NodeKind.Project)DragDrop.DoDragDrop(NavTree,new DataObject("Mastermind.Node",n.Id.ToString()),DragDropEffects.Move);
    }
    private Border? dropHeader;
    private void ClearTreeDrop()
    {
        if(dropHeader==null)return;
        dropHeader.BorderBrush=Brushes.Transparent;
        dropHeader.Background=null;
        dropHeader.BorderThickness=new(0,2,0,2);
        dropHeader.Padding=new(0);dropHeader=null;
    }
    private void TreeDragLeave(object sender,DragEventArgs e)=>ClearTreeDrop();
    private void TreeDragOver(object sender,DragEventArgs e)=>HandleTreeDrag(e,false);
    private void TreeDrop(object sender,DragEventArgs e)=>HandleTreeDrag(e,true);
    private void HandleTreeDrag(DragEventArgs e,bool drop)
    {
        ClearTreeDrop();
        e.Handled=true;e.Effects=DragDropEffects.None;
        if(!Guid.TryParse(e.Data.GetData("Mastermind.Node") as string,out var id))return;
        var source=vm.State.Nodes.FirstOrDefault(n=>n.Id==id);
        var item=e.OriginalSource as DependencyObject;
        while(item is Visual && item is not TreeViewItem)item=VisualTreeHelper.GetParent(item);
        if(source==null || source.Kind==NodeKind.Project || item is not TreeViewItem{Tag:Node target,Header:Border header} || target.Id==id)return;
        // Measure the header only. The enclosing item may span many expanded children.
        double position=e.GetPosition(header).Y/Math.Max(1,header.ActualHeight);
        bool before=target.Parent!=null && position<.25;
        bool after=target.Parent!=null && position>.75;
        var parent=before||after?vm.State.Nodes.First(n=>n.Id==target.Parent):target;
        if(WorkspaceOps.Ancestors(vm.State,parent).Any(n=>n.Id==id))return;
        e.Effects=DragDropEffects.Move;
        if(!drop)
        {
            dropHeader=header;
            if(before||after)
            {
                header.BorderBrush=Theme.Get("Accent");
                header.BorderThickness=new(0,before?2:0,0,after?2:0);
                header.Padding=new(0,after?2:0,0,before?2:0);
            }
            else header.Background=Theme.Get("Wash");
            return;
        }
        vm.Edit("Move branch",w=>{
            if(before||after)WorkspaceOps.MoveBeside(w,source,target,after);
            else WorkspaceOps.Reparent(w,source,target);
            parent.Expanded=true;
        });
    }
    private void NewNode(string action)
    {
        var kind=action=="newproject"?NodeKind.Project:action=="newfolder"?NodeKind.Folder:NodeKind.Board;
        var name=EditorDialog.Prompt(this,"New "+kind.ToString().ToLowerInvariant(),"Name");if(name==null)return;
        var node=new Node{Name=name,Kind=kind,Parent=kind==NodeKind.Project?null:CurrentNode.Id,Board=kind==NodeKind.Board?new():null};
        var old=vm.State.ActiveBoard;vm.Edit("Create "+kind,w=>
        {
            w.Nodes.Add(node);if(kind==NodeKind.Project){var first=new Node{Parent=node.Id,Board=new()};w.Nodes.Add(first);w.ActiveBoard=first.Id;}
            if(kind==NodeKind.Board)w.ActiveBoard=node.Id;
        });
        if(vm.State.ActiveBoard!=old){back.Push(old);forward.Clear();Surface.Fit();}
    }
    private void RenameNode()
    {
        var node=CurrentNode;var name=EditorDialog.Prompt(this,"Rename "+node.Kind.ToString().ToLowerInvariant(),"Name",node.Name);
        if(name!=null)vm.Edit("Rename",_=>node.Name=name);
    }
    private void DeleteNode()
    {
        var node=CurrentNode;if(!Confirm($"Delete “{node.Name}” and its descendants?"))return;
        vm.Edit("Delete branch",w=>WorkspaceOps.DeleteBranch(w,node.Id));
    }
    private void ToggleOutline()
    {
        var open=OutlinePanel.Visibility!=Visibility.Visible;
        OutlinePanel.Visibility=open?Visibility.Visible:Visibility.Collapsed;MapFrame.Visibility=!open&&showMap?Visibility.Visible:Visibility.Collapsed;
        OutlineButton.Content=open?"Canvas":"Outline";if(open){RefreshOutline();OutlineTree.Focus();}else Surface.Focus();
    }
    private void RefreshOutline()
    {
        if(OutlinePanel.Visibility!=Visibility.Visible)return;
        OutlineTree.Items.Clear();
        var nodes=vm.State.Nodes.ToLookup(n=>n.Parent);
        var ancestors=WorkspaceOps.Ancestors(vm.State,vm.State.Active).Select(n=>n.Id).ToHashSet();
        TreeViewItem MakeNode(Node node)
        {
            var row=new TreeViewItem{Tag=node,Header=node.Name,IsExpanded=ancestors.Contains(node.Id)};
            foreach(var child in nodes[node.Id])row.Items.Add(MakeNode(child));
            if(node.Board is not Board board)return row;
            var children=board.Cards.ToLookup(c=>c.GroupId);
            TreeViewItem MakeCard(Card card)
            {
                var item=new TreeViewItem{Tag=(node.Id,card.Id),Header=card.Title+"   ·   "+card.Kind,IsExpanded=!card.Collapsed};
                foreach(var child in children[card.Id])item.Items.Add(MakeCard(child));
                return item;
            }
            foreach(var card in children[null])row.Items.Add(MakeCard(card));
            return row;
        }
        foreach(var node in nodes[null])OutlineTree.Items.Add(MakeNode(node));
    }
    private void OutlineSelect(object s,RoutedPropertyChangedEventArgs<object> e)
    {
        if(e.NewValue is TreeViewItem{Tag:ValueTuple<Guid,Guid> entry} && entry.Item1==vm.State.ActiveBoard)Surface.Select([entry.Item2]);
        else if(e.NewValue is TreeViewItem)Surface.Select([]);
    }
    private void OpenOutlineItem()
    {
        var tag=(OutlineTree.SelectedItem as TreeViewItem)?.Tag;
        if(tag is Node {Board:not null} node){Navigate(node.Id);return;}
        if(tag is not ValueTuple<Guid,Guid> entry)return;
        Navigate(entry.Item1);Surface.Select([entry.Item2]);
        if(Surface.Primary is {Kind:CardKind.Group} group)GoToGroup(group);
        else if(Surface.Primary is Card card)OpenCard(card);
    }
    private void RenameOutlineItem()
    {
        var tag=(OutlineTree.SelectedItem as TreeViewItem)?.Tag;
        if(tag is Node node){var name=EditorDialog.Prompt(this,"Rename "+node.Kind,"Name",node.Name);if(name!=null)vm.Edit("Rename",_=>node.Name=name);}
        if(tag is ValueTuple<Guid,Guid> entry){Navigate(entry.Item1);var card=vm.Board.Cards.First(c=>c.Id==entry.Item2);EditProperties(card);}
    }
    private void OutlineOpen(object s,MouseButtonEventArgs e){OpenOutlineItem();e.Handled=true;}
    private void SearchWorkspace()
    {
        var d=new EditorDialog(this,"Search workspace","Search projects, folders, boards, card text, notes and tags.",520);
        var input=d.TextField("Search");var list=new ListBox{Height=245,Margin=new(0,12,0,0),DisplayMemberPath="Label"};d.Fields.Children.Add(list);
        void Results()
        {
            var results=new List<SearchMatch>();var term=input.Text.Trim();
            foreach(var n in vm.State.Nodes)
            {
                if(n.Name.Contains(term,StringComparison.OrdinalIgnoreCase))results.Add(new(n.Name+"  ·  "+n.Kind,n.Id,null));
                if(n.Board==null)continue;
                foreach(var c in n.Board.Cards.Where(c=>string.Join(" ",new[]{c.Title,c.Body,c.SpeakerNotes,c.EditedNotes,string.Join(" ",c.Tags)}).Contains(term,StringComparison.OrdinalIgnoreCase)))
                    results.Add(new(c.Title+"  ·  "+n.Name,n.Id,c.Id));
            }
            list.ItemsSource=results;list.SelectedIndex=results.Count>0?0:-1;
        }
        input.TextChanged+=(_,_)=>Results();Results();list.MouseDoubleClick+=(_,_)=>{if(list.SelectedItem!=null)d.DialogResult=true;};
        if(!d.Ask("Go to result")||list.SelectedItem is not SearchMatch match)return;
        var hit=vm.State.Nodes.First(n=>n.Id==match.Board);
        if(hit.Board==null)
        {
            var branch=WorkspaceOps.Ancestors(vm.State,hit).Reverse().ToList();
            foreach(var item in branch)item.Expanded=true;
            vm.Dirty();RefreshTree();
            ItemsControl parent=NavTree;
            foreach(var item in branch)parent=parent.Items.OfType<TreeViewItem>().First(row=>row.Tag==item);
            var row=(TreeViewItem)parent;row.IsSelected=true;row.BringIntoView();row.Focus();return;
        }
        Navigate(match.Board);
        if(match.Card is Guid id)
        {
            var card=vm.Board.Cards.First(c=>c.Id==id);
            if(card.Kind==CardKind.Group)GoToGroup(card);else Surface.FocusCard(card);
        }
    }
    private sealed record SearchMatch(string Label,Guid Board,Guid? Card);
    private async Task Settings()
    {
        var current=vm.State.Settings;var d=new EditorDialog(this,"Workspace settings");
        var theme=d.Choice("Appearance",Theme.Palettes,Theme.For(current.Theme));
        var grid=d.Check("Show canvas grid",current.Grid);var snap=d.Check("Snap cards to grid and alignment guides",current.Snap);
        var watch=d.Check("Notify when source presentations change",current.WatchSources);
        var hide=d.Check("Hide cards that do not match the selected tags",current.HideUnmatchedTags);
        var version = updates.CurrentVersion?.ToString() ?? typeof(App).Assembly.GetName().Version?.ToString(3);
        d.Fields.Children.Add(EditorDialog.Caption($"Mastermind {version}"));
        bool checkNow = false;
        CheckBox? automatic = null;
        if (updates.IsInstalled)
        {
            automatic = d.Check("Check for app updates automatically", current.CheckForAppUpdates);
            var check = new Button { Content = "Check for updates", HorizontalAlignment = HorizontalAlignment.Left };
            check.Click += (_, _) => { checkNow = true; d.DialogResult = true; };
            d.Fields.Children.Add(check);
        }
        else
        {
            d.Fields.Children.Add(new TextBlock { Text = "Install Mastermind-Setup.exe to receive updates.", TextWrapping = TextWrapping.Wrap });
        }
        if(d.Ask()){vm.Edit("Workspace settings",_=>{current.Theme=((Theme.Palette)theme.SelectedItem).Kind;current.Grid=grid.IsChecked==true;current.Snap=snap.IsChecked==true;current.WatchSources=watch.IsChecked==true;current.HideUnmatchedTags=hide.IsChecked==true;current.CheckForAppUpdates=automatic?.IsChecked??current.CheckForAppUpdates;Theme.Apply(current.Theme);});SetTool(Surface.Tool);}
        if (checkNow) await CheckForAppUpdates(true);
    }
}
