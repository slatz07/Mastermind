using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Mastermind.App;
public partial class MainWindow:Window
{
    private readonly WorkspaceViewModel vm;
    private readonly Stack<Guid> back=[],forward=[];
    private List<Guid> Recent=>vm.State.Settings.RecentBoards;
    private readonly DispatcherTimer noticeTimer=new(){Interval=TimeSpan.FromSeconds(4)};
    private readonly DispatcherTimer watcher=new(){Interval=TimeSpan.FromSeconds(8)};
    private readonly Dictionary<Guid,long> announced=[];
    private bool buildingTree,closing,busy,showMap=true;
    private Point treeStart;
    private CardClipboard? clipboard;
    private Node CurrentNode=>(NavTree.SelectedItem as TreeViewItem)?.Tag as Node??vm.State.Active;
    public MainWindow(WorkspaceViewModel model)
    {
        vm=model;InitializeComponent();DataContext=vm;
        Width=Math.Min(Width,SystemParameters.WorkArea.Width);Height=Math.Min(Height,SystemParameters.WorkArea.Height);
        if(Width<1110){LeftCol.Width=new(167);RightCol.Width=new(202);}if(Width<900)RightCol.Width=new(0);
        Surface.Attach(vm);Map.Attach(Surface);
        Surface.SelectionChanged+=ShowInspector;Surface.CameraChanged+=()=>ZoomLabel.Text=$"{vm.Board.Camera.Zoom:P0}".Replace(" ","");
        Surface.Activated+=OpenCard;Surface.MenuRequested+=CanvasContext;Surface.Hint+=Notice;
        vm.SceneChanged+=UpdateChrome;vm.SaveError+=Report;
        noticeTimer.Tick+=(_,_)=>{noticeTimer.Stop();NoticeBox.Visibility=Visibility.Collapsed;};
        watcher.Tick+=(_,_)=>CheckSources();watcher.Start();
        StartUpdateChecks();
        ContentRendered+=(_,_)=>{if(!vm.Board.Camera.Initialized)Surface.Fit();if(vm.Board.Cards.FirstOrDefault(c=>c.Kind==CardKind.Slide) is Card c)Surface.Select([c.Id]);Surface.Focus();};
        UpdateChrome();SetTool(BoardTool.Select);
    }
    internal void Notice(string msg){NoticeText.Text=msg;NoticeBox.Visibility=Visibility.Visible;noticeTimer.Stop();noticeTimer.Start();}
    internal void Report(Exception ex)
    {
        (Application.Current as App)?.Log(ex);MessageBox.Show(this,ex.Message,"Mastermind",MessageBoxButton.OK,MessageBoxImage.Warning);
    }
    private bool Confirm(string message)=>MessageBox.Show(this,message,"Mastermind",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
    private async void WindowClosing(object? sender,CancelEventArgs e)
    {
        if(closing)return;e.Cancel=true;
        if(busy){Notice("Finish or cancel the current operation before closing.");return;}
        try{await vm.FlushAsync();}
        catch(Exception ex)
        {
            (Application.Current as App)?.Log(ex);
            var choice=MessageBox.Show(this,ex.Message+"\n\nSave your open edits to a portable backup before closing? Choose Cancel to keep editing, or No to discard unsaved changes.",
                "Mastermind could not save",MessageBoxButton.YesNoCancel,MessageBoxImage.Warning,MessageBoxResult.Cancel);
            if(choice==MessageBoxResult.Cancel)return;
            if(choice==MessageBoxResult.Yes)
            {
                try{if(!await Backup())return;}catch(Exception backupError){Report(backupError);return;}
            }
        }
        closing=true;watcher.Stop();_ = Dispatcher.BeginInvoke(Close);
    }
    private void UpdateChrome()
    {
        if(Recent.FirstOrDefault()!=vm.State.ActiveBoard){Recent.Remove(vm.State.ActiveBoard);Recent.Insert(0,vm.State.ActiveBoard);}
        Recent.RemoveAll(id=>vm.State.Nodes.All(n=>n.Id!=id || n.Board==null));if(Recent.Count>32)Recent.RemoveRange(32,Recent.Count-32);
        RefreshTree();ShowTags();RefreshOutline();ShowInspector();UndoButton.IsEnabled=vm.History.CanUndo;RedoButton.IsEnabled=vm.History.CanRedo;
        ZoomLabel.Text=$"{vm.Board.Camera.Zoom*100:0}%";Title=vm.BoardName+" — Mastermind";Theme.Apply(vm.State.Settings.Theme);
    }
    internal void Navigate(Guid id,bool remember=true)
    {
        if(id==vm.State.ActiveBoard)return;
        if(!vm.State.Nodes.Any(n=>n.Id==id&&n.Board!=null)){Notice("The destination board is unavailable.");return;}
        if(remember){back.Push(vm.State.ActiveBoard);forward.Clear();}
        vm.Navigate(id);if(!vm.Board.Camera.Initialized)Surface.Fit();Surface.Focus();
    }
    private void Travel(Stack<Guid> from,Stack<Guid> to){while(from.TryPop(out var id))if(vm.State.Nodes.Any(n=>n.Id==id&&n.Board!=null)){to.Push(vm.State.ActiveBoard);Navigate(id,false);return;}}
    private async void Act(object sender,RoutedEventArgs e){if(sender is FrameworkElement f && f.Tag is string tag)await Run(tag,f);}
    private async Task Run(string id,FrameworkElement? anchor=null)
    {
        if(busy)return;
        try
        {
            switch(id)
            {
                case "select":SetTool(BoardTool.Select);break;case "hand":SetTool(BoardTool.Hand);break;case "string":SetTool(BoardTool.String);break;case "pin":SetTool(BoardTool.Pin);break;
                case "undo":vm.History.Undo();break;case "redo":vm.History.Redo();break;
                case "left":LeftCol.Width=new(LeftCol.ActualWidth<20?198:0);break;case "right":RightCol.Width=new(RightCol.ActualWidth<20?242:0);break;
                case "plus":Surface.Zoom(1.2);break;case "minus":Surface.Zoom(1/1.2);break;case "fit":Surface.Fit();break;case "fitsel":Surface.Fit(true);break;
                case "map":showMap=!showMap;MapFrame.Visibility=showMap&&OutlinePanel.Visibility!=Visibility.Visible?Visibility.Visible:Visibility.Collapsed;break;
                case "outline":ToggleOutline();break;case "back":Travel(back,forward);break;case "forward":Travel(forward,back);break;
                case "parent":var p=WorkspaceOps.Ancestors(vm.State,vm.State.Active).Skip(1).FirstOrDefault(n=>n.Board!=null);if(p!=null)Navigate(p.Id);break;
                case "workspace":Menu(anchor,[("New project","newproject"),("Recent projects","recentprojects"),("Refresh source…","refresh"),("Back up workspace…","backup"),("Restore backup…","restore"),("Settings…","settings")]);break;
                case "recentprojects":RecentProjects();break;
                case "newnode":Menu(anchor,[("Project","newproject"),("Folder","newfolder"),("Board","newboard")]);break;
                case "newproject":case "newfolder":case "newboard":NewNode(id);break;
                case "rename":RenameNode();break;case "dupnode":vm.Edit("Duplicate branch",s=>WorkspaceOps.DuplicateBranch(s,CurrentNode));break;case "delnode":DeleteNode();break;
                case "add":Menu(anchor,[("Text card","text"),("Sticky note","sticky"),("Image or file…","attachment"),("Web link…","link"),("Board portal…","portal")]);break;
                case "sticky":case "text":case "link":case "portal":AddCard(id);break;
                case "group":GroupSelection();break;case "arrange":Menu(anchor,[("Uniform grid","layoutGrid"),("Horizontal timeline","layoutHorizontal"),("Vertical timeline","layoutVertical"),("Stacked deck","layoutDeck")]);break;
                case "copy":Copy();break;case "cut":Copy();DeleteSelection();break;case "paste":Paste(clipboard);break;case "duplicate":Paste(CardClipboard.Capture(vm.Board,Surface.Selected));break;
                case "delete":DeleteSelection();break;case "front":case "behind":Layer(id=="front");break;
                case "collapse":if(Surface.Primary is Card g && g.Kind==CardKind.Group)vm.Edit("Toggle group",_=>g.Collapsed=!g.Collapsed);break;
                case "iso1":case "iso2":case "isoall":case "uniso":Surface.Isolate(id=="iso1"?1:id=="iso2"?2:id=="isoall"?int.MaxValue:0);break;
                case "inspect":if(Surface.Primary is Card inspect)OpenCard(inspect);break;
                case "search":SearchWorkspace();break;case "settings":await Settings();break;
                case "installupdate":await InstallAvailableUpdate();break;
                case "attachment":await AddAttachments();break;case "import":await Import();break;case "refresh":await RefreshSource();break;
                case "paths":ShowPaths();break;case "backup":await Backup();break;case "restore":await Restore();break;
                default:if(id.StartsWith("layout")&&Enum.TryParse<LayoutKind>(id[6..],out var layout))Arrange(layout);break;
            }
        }
        catch(OperationCanceledException){Notice("Operation cancelled.");}catch(Exception ex){Report(ex);}
    }
    private void SetTool(BoardTool t)
    {
        Surface.SetTool(t);
        foreach(var b in Toolbar.Children.OfType<Button>().Where(b=>b.Tag is "select" or "hand" or "string" or "pin"))
        {var on=string.Equals((string)b.Tag,t.ToString(),StringComparison.OrdinalIgnoreCase);b.Background=on?Theme.Get("Wash"):Brushes.Transparent;b.Foreground=on?Theme.Get("Accent"):Theme.Get("Ink");}
        if(t==BoardTool.String)Notice("Click a card or a pin, then click its destination.");if(t==BoardTool.Pin)Notice("Click a position on a card to add a pushpin.");
        Surface.Focus();
    }
    private void Menu(FrameworkElement? anchor,IEnumerable<(string Label,string Action)> entries)
    {
        var menu=new ContextMenu();foreach(var (label,action) in entries)
        {var mi=new MenuItem{Header=label};mi.Click+=async(_,_)=>await Run(action);menu.Items.Add(mi);}
        menu.PlacementTarget=anchor??Surface;menu.Placement=anchor==null?System.Windows.Controls.Primitives.PlacementMode.MousePoint:System.Windows.Controls.Primitives.PlacementMode.Bottom;menu.IsOpen=true;
    }
    private void CanvasContext(Vec point)
    {
        if(Surface.SelectedThread!=null||Surface.SelectedPin!=null){Menu(null,[("Delete selected pin or string","delete"),("Fit board","fit")]);return;}
        if(Surface.Selected.Count==0){Menu(null,[("Add sticky note","sticky"),("Add text card","text"),("Paste","paste"),("Fit board","fit")]);return;}
        var actions=new List<(string,string)>{("Open","inspect"),("Fit selection","fitsel"),("Duplicate","duplicate"),("Bring to front","front"),("Send to back","behind"),("Group selection","group"),("Isolate connections","iso1")};
        if(Surface.Primary?.Kind==CardKind.Group)actions.Add(("Collapse / expand","collapse"));actions.Add(("Delete…","delete"));Menu(null,actions);
    }
    private async void WindowKeys(object sender,KeyEventArgs e)
    {
        if(busy)return;var ctrl=Keyboard.Modifiers.HasFlag(ModifierKeys.Control);var alt=Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);
        var key=e.Key==Key.System?e.SystemKey:e.Key;
        if(key==Key.Escape){Surface.CancelGesture();Surface.Isolate(0);SetTool(BoardTool.Select);e.Handled=true;return;}
        if(Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase or ComboBox)return;
        if(key==Key.F6)
        {
            if(Surface.IsKeyboardFocusWithin || OutlineTree.IsKeyboardFocusWithin)NavTree.Focus();
            else if(OutlinePanel.IsVisible)OutlineTree.Focus();else Surface.Focus();
            e.Handled=true;return;
        }
        if(Surface.IsKeyboardFocusWithin && !ctrl && !alt && key is Key.PageUp or Key.PageDown)
        {Surface.SelectAdjacent(key==Key.PageDown?1:-1);e.Handled=true;return;}
        if(OutlineTree.IsKeyboardFocusWithin && key==Key.F2){RenameOutlineItem();e.Handled=true;return;}
        if(OutlineTree.IsKeyboardFocusWithin && key==Key.Enter){OpenOutlineItem();e.Handled=true;return;}
        string? id=ctrl?key switch{Key.Z=>"undo",Key.Y=>"redo",Key.C=>"copy",Key.X=>"cut",Key.V=>"paste",Key.D=>"duplicate",Key.F=>"search",Key.O=>"import",Key.G=>"group",Key.S=>"save",_=>null}
            :alt?key switch{Key.Left=>"back",Key.Right=>"forward",Key.Up=>"parent",_=>null}:key switch{Key.Delete=>"delete",Key.V=>"select",Key.H=>"hand",Key.C=>"string",Key.P=>"pin",Key.N=>"sticky",Key.F=>"fit",Key.OemPlus or Key.Add=>"plus",Key.OemMinus or Key.Subtract=>"minus",Key.Enter=>"inspect",_=>null};
        if(ctrl&&key==Key.A){Surface.Select(vm.Board.Cards.Where(Surface.IsCardVisible).Select(c=>c.Id));e.Handled=true;return;}
        if(id=="save"){e.Handled=true;try{await vm.FlushAsync();}catch(Exception ex){Report(ex);}return;}
        if(id!=null){e.Handled=true;await Run(id);return;}
        if(!ctrl&&!alt&&key is Key.Left or Key.Right or Key.Up or Key.Down){Surface.Pan(key==Key.Left?-68:key==Key.Right?68:0,key==Key.Up?-68:key==Key.Down?68:0);e.Handled=true;}
    }
}
