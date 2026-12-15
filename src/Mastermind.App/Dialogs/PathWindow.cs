using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Mastermind.App;
internal sealed class PathWindow:Window
{
    private readonly WorkspaceViewModel vm;
    private readonly List<SlidePath> paths;
    private readonly ComboBox names=new(){DisplayMemberPath="Name",MinWidth=170};
    private readonly ListBox sequence=new(){DisplayMemberPath="Label"},available=new(){DisplayMemberPath="Label"};
    private readonly CheckBox connected=new(){Content="Follow strings from selected step",Margin=new(2,7,2,4),Foreground=Theme.Get("Ink")};
    private readonly TextBlock info=new(){TextWrapping=TextWrapping.Wrap,Foreground=Theme.Get("Muted"),Margin=new(0,5,0,4)};
    private SlidePath Current=null!;
    private sealed record Step(Guid Id,string Label);
    public PathWindow(Window owner,WorkspaceViewModel model,Guid? initial)
    {
        Style=(Style)FindResource(typeof(Window));
        Owner=owner;vm=model;paths=Codec.Clone(vm.Board.Paths);
        if(paths.Count==0)paths.Add(new(){Name="Presentation path",Cards=vm.Board.Cards.Any(c=>c.Id==initial&&c.Kind==CardKind.Slide)?[initial!.Value]:[]});
        Title="Presentation paths — Mastermind";Width=Math.Min(890,SystemParameters.WorkArea.Width);Height=Math.Min(620,SystemParameters.WorkArea.Height);
        MinWidth=640;MinHeight=400;WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
        var root=new DockPanel{Margin=new(20,15,20,16)};Content=root;
        var head=new StackPanel();DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);
        head.Children.Add(new TextBlock{Text="Presentation paths",FontSize=26,FontWeight=FontWeights.SemiBold});
        var line=new WrapPanel{Margin=new(0,12,0,5)};head.Children.Add(line);line.Children.Add(names);
        Button(line,"＋ New",()=>{var name=EditorDialog.Prompt(this,"New path","Path name");if(name!=null){var p=new SlidePath{Name=name};paths.Add(p);Bind(p);}});
        Button(line,"Rename",()=>{var name=EditorDialog.Prompt(this,"Rename path","Path name",Current.Name);if(name!=null){Current.Name=name;Bind(Current);}});
        Button(line,"Delete path",()=>{if(MessageBox.Show(this,"Delete this saved path?","Mastermind",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;paths.Remove(Current);if(paths.Count==0)paths.Add(new());Bind(paths[0]);});
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);footer.Children.Add(info);
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};footer.Children.Add(actions);
        Button(actions,"Preview",Preview);Button(actions,"Save paths",Save);Button(actions,"Export images…",()=>Export(true));Button(actions,"Export editable .pptx…",()=>Export(false),true);
        var grid=new Grid();grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new(){Width=new(20)});grid.ColumnDefinitions.Add(new());root.Children.Add(grid);
        var left=new DockPanel();grid.Children.Add(left);var right=new DockPanel();Grid.SetColumn(right,2);grid.Children.Add(right);
        var lhead=new StackPanel();DockPanel.SetDock(lhead,Dock.Top);left.Children.Add(lhead);lhead.Children.Add(EditorDialog.Caption("SLIDES ON THIS BOARD"));lhead.Children.Add(connected);
        var add=new WrapPanel();DockPanel.SetDock(add,Dock.Bottom);left.Children.Add(add);Button(add,"Add to sequence  →",Add);left.Children.Add(available);
        var rhead=EditorDialog.Caption("PRESENTATION SEQUENCE");DockPanel.SetDock(rhead,Dock.Top);right.Children.Add(rhead);
        var moves=new WrapPanel();DockPanel.SetDock(moves,Dock.Bottom);right.Children.Add(moves);
        Button(moves,"Move up",()=>Move(-1));Button(moves,"Move down",()=>Move(1));
        Button(moves,"Remove",()=>{var i=sequence.SelectedIndex;if(i>=0){Current.Cards.RemoveAt(i);Refresh(Math.Min(i,Current.Cards.Count-1));}});right.Children.Add(sequence);
        names.SelectionChanged+=(_,_)=>{if(names.SelectedItem is SlidePath p){Current=p;Refresh(0);}};
        sequence.SelectionChanged+=(_,_)=>Candidates();connected.Checked+=(_,_)=>Candidates();connected.Unchecked+=(_,_)=>Candidates();available.MouseDoubleClick+=(_,_)=>Add();sequence.MouseDoubleClick+=(_,_)=>Preview();
        Bind(paths[0]);Closing+=(_,e)=>{if(Codec.Write(paths)==Codec.Write(vm.Board.Paths))return;
            var res=MessageBox.Show(this,"Save changes to your presentation paths?","Mastermind",MessageBoxButton.YesNoCancel);if(res==MessageBoxResult.Cancel)e.Cancel=true;else if(res==MessageBoxResult.Yes)Save();};
    }
    private static void Button(Panel p,string title,Action action,bool primary=false)
    {var b=new Button{Content=title,Margin=new(2,4,2,3)};if(primary)b.Style=(Style)Application.Current.FindResource("Primary");b.Click+=(_,_)=>{try{action();}catch(Exception e){MessageBox.Show(Window.GetWindow(b),e.GetBaseException().Message,"Mastermind");}};p.Children.Add(b);}
    private void Bind(SlidePath p){names.ItemsSource=null;names.ItemsSource=paths;names.SelectedItem=p;Current=p;Refresh(0);}
    private Card Card(Guid id)=>vm.Board.Cards.First(c=>c.Id==id);
    private void Refresh(int index)
    {
        sequence.ItemsSource=Current.Cards.Select((id,i)=>new Step(id,$"{i+1:00}    {Card(id).Title}")).ToArray();sequence.SelectedIndex=Math.Min(index,Current.Cards.Count-1);Candidates();
        info.Text=Current.Cards.Count+" slide"+(Current.Cards.Count==1?"":"s")+" in this path";
    }
    private void Candidates()
    {
        if(Current==null)return;var cards=vm.Board.Cards.Where(c=>c.Kind==CardKind.Slide);
        if(connected.IsChecked==true)
        {
            var start=(sequence.SelectedItem as Step)?.Id;
            var ids=vm.Board.Threads.SelectMany(t=>{var result=new List<Guid>();if(t.From.CardId==start)result.Add(t.To.CardId);if(t.To.CardId==start&&t.Direction!=Direction.Forward)result.Add(t.From.CardId);return result;}).ToHashSet();
            cards=cards.Where(c=>ids.Contains(c.Id));
        }
        available.ItemsSource=cards.OrderBy(c=>c.SlideNumber).Select(c=>new Step(c.Id,c.Title)).ToArray();available.SelectedIndex=available.Items.Count>0?0:-1;
    }
    private void Add(){if(available.SelectedItem is Step s){var i=sequence.SelectedIndex<0?Current.Cards.Count:sequence.SelectedIndex+1;Current.Cards.Insert(i,s.Id);Refresh(i);}}
    private void Move(int delta){var i=sequence.SelectedIndex;var j=i+delta;if(i<0||j<0||j>=Current.Cards.Count)return;(Current.Cards[i],Current.Cards[j])=(Current.Cards[j],Current.Cards[i]);Refresh(j);}
    private void Save(){vm.Edit("Save presentation paths",_=>vm.Board.Paths=Codec.Clone(paths));info.Text="Presentation paths saved.";}
    private void Preview()
    {
        if(Current.Cards.Count==0)return;int idx=Math.Max(0,sequence.SelectedIndex);
        var win=new Window{Title=Current.Name,Owner=this,Width=850,Height=570,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false};
        var dock=new DockPanel{Margin=new(10)};win.Content=dock;var bar=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(bar,Dock.Bottom);dock.Children.Add(bar);
        var image=new Image();dock.Children.Add(image);var label=new TextBlock{VerticalAlignment=VerticalAlignment.Center,Margin=new(10,0,10,0)};
        void Show(){var c=Card(Current.Cards[idx]);label.Text=$"{idx+1} / {Current.Cards.Count}    {c.Title}";image.Source=c.Asset==null?null:Images.Read(vm.Vault.Resolve(c.Asset));}
        Button(bar,"‹ Previous",()=>{if(idx>0){idx--;Show();}});bar.Children.Add(label);Button(bar,"Next ›",()=>{if(idx+1<Current.Cards.Count){idx++;Show();}});Show();win.ShowDialog();
    }
    private void Export(bool flattened)
    {
        if(Current.Cards.Count==0){info.Text="Add at least one slide before exporting.";return;}
        var dlg=new SaveFileDialog{Title=flattened?"Export image-based PowerPoint":"Export editable PowerPoint",FileName=Current.Name+(flattened?"-images":"")+".pptx",Filter="PowerPoint presentation|*.pptx"};
        if(dlg.ShowDialog(this)!=true)return;
        var temp=Directory.CreateTempSubdirectory("Mastermind-export-").FullName;
        try
        {
            var items=new List<ExportItem>();using var template=new PresentationPackage(Demo.DeckPath);
            foreach(var id in Current.Cards)
            {
                var c=Card(id);
                if(flattened)
                {
                    if(c.Asset==null)throw new InvalidDataException("The slide preview is missing. Refresh its source.");
                    var jpg=Images.FitJpeg(vm.Vault.Resolve(c.Asset),Path.Combine(temp,items.Count+".jpg"),template.Aspect);
                    items.Add(new(Demo.DeckPath,template.Slides[0].Key,c.EditedNotes??c.SpeakerNotes,jpg,c.Title));
                }
                else
                {
                    if(c.SourceVersion==null||c.SlideKey==null)throw new InvalidDataException("The editable source is unavailable. Choose image-based export.");
                    items.Add(new(vm.Vault.Resolve(c.SourceVersion),c.SlideKey,c.EditedNotes));
                }
            }
            DeckExporter.Write(dlg.FileName,items,vm.State.Sources.Select(s=>s.Path),Demo.DeckPath);Save();info.Text="Exported "+Path.GetFileName(dlg.FileName);
        }finally{Directory.Delete(temp,true);}
    }
}
