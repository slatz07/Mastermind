using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Mastermind.App;
public partial class MainWindow
{
    private Vec DropPoint=>Surface.Viewport.Center-new Vec(125,70);
    private void AddCard(string action)
    {
        var kind=action switch{"sticky"=>CardKind.Sticky,"portal"=>CardKind.Portal,"link"=>CardKind.Link,_=>CardKind.Text};
        var d=new EditorDialog(this,kind==CardKind.Portal?"Add board portal":"Add "+(kind==CardKind.Sticky?"sticky note":kind==CardKind.Link?"web link":"text card"));
        var title=d.TextField("Title","",required:kind!=CardKind.Portal);TextBox? body=null,url=null;ComboBox? destination=null;
        if(kind==CardKind.Portal){var boards=vm.State.Nodes.Where(n=>n.Board!=null&&n.Id!=vm.State.ActiveBoard).ToArray();if(boards.Length==0){Notice("Create another board to link to it.");return;}destination=d.Choice("Destination",boards,boards[0]);}
        else {body=d.TextField(kind==CardKind.Sticky?"Note":"Description","",true);if(kind==CardKind.Link){url=d.TextField("Web address","https://");d.Validate(()=>WebAddress(url.Text)==null?"Enter an HTTP or HTTPS address.":null);}}
        if(!d.Ask("Add to board"))return;
        var p=DropPoint;var dest=destination?.SelectedItem as Node;
        var card=new Card{Kind=kind,Title=string.IsNullOrWhiteSpace(title.Text)?dest!.Name:title.Text.Trim(),Body=body?.Text??"",Link=url?.Text,TargetBoard=dest?.Id,X=p.X,Y=p.Y,Width=260,Height=kind==CardKind.Portal?76:158,
            Color=kind==CardKind.Sticky?"#F3DE9D":kind==CardKind.Portal?"#637D76":"#A24C5B",Z=NextLayer()};
        card.GroupId=Surface.IsolatedGroup;
        vm.Edit("Add card",_=>vm.Board.Cards.Add(card));Surface.Select([card.Id]);Surface.Focus();
    }
    private int NextLayer()=>vm.Board.Cards.Count==0?1:vm.Board.Cards.Max(c=>c.Z)+1;
    private static Uri? WebAddress(string? url)=>Uri.TryCreate(url,UriKind.Absolute,out var uri)&&uri.Scheme is "https" or "http"?uri:null;
    private void GroupSelection()
    {
        var name=EditorDialog.Prompt(this,"Create group","Group name","New group");if(name==null)return;
        Card? group=null;vm.Edit("Create group",_=>group=BoardGraph.Group(vm.Board,Surface.Selected,name,DropPoint));Surface.Select([group!.Id]);
    }
    private void Arrange(LayoutKind kind)
    {
        var graph=new BoardGraph(vm.Board);
        var selection=Surface.Selected.ToHashSet();
        if(selection.Count==1&&Surface.Primary?.Kind==CardKind.Group){var group=Surface.Primary;selection=vm.Board.Cards.Where(c=>c.GroupId==group.Id).Select(c=>c.Id).ToHashSet();}
        var cards=(selection.Count>0?vm.Board.Cards.Where(c=>selection.Contains(c.Id)&&!HasSelectedAncestor(c)):vm.Board.Cards.Where(c=>c.GroupId==null)).ToList();
        bool HasSelectedAncestor(Card c){for(var p=c.GroupId;p.HasValue;p=graph.Items[p.Value].GroupId)if(selection.Contains(p.Value))return true;return false;}
        if(cards.Count==0)return;var start=new Vec(cards.Min(c=>c.X),cards.Min(c=>c.Y));var layout=new ImportLayout(kind,3,cards.Max(c=>c.Bounds.W),32);var height=cards.Max(c=>c.Bounds.H);
        vm.Edit("Arrange cards",_=>{for(int i=0;i<cards.Count;i++){var c=cards[i];var dest=SlideImport.Position(i,layout,start,height);graph.Move([c.Id],dest-new Vec(c.X,c.Y));}});Surface.Fit(selection.Count>1);
    }
    internal void Copy(uint sequence)
    {
        if(Surface.Selected.Count==0)return;
        clipboard=CardClipboard.Capture(vm.Board,Surface.Selected);
        copiedAtSequence=sequence;
        Notice("Selection copied.");
    }
    private void Paste(CardClipboard? data)
    {
        if(data==null||data.Cards.Count==0)return;
        Dictionary<Guid,Guid>? ids=null;vm.Edit("Paste cards",_=>{ids=data.Paste(vm.Board,new(30,30));foreach(var c in vm.Board.Cards.Where(c=>ids.ContainsValue(c.Id)))if(c.TargetBoard is Guid t && vm.State.Nodes.All(n=>n.Id!=t))c.TargetBoard=null;});
        Surface.Select(ids!.Values);
    }
    private void Layer(bool front)
    {
        if(Surface.Selected.Count==0)return;
        vm.Edit("Change layer",_=>{var z=front?NextLayer():vm.Board.Cards.Min(c=>c.Z)-Surface.Selected.Count;foreach(var c in vm.Board.Cards.Where(c=>Surface.Selected.Contains(c.Id)).OrderBy(c=>c.Z))c.Z=z++;});
    }
    private void DeleteSelection()
    {
        if(Surface.SelectedPin is Pin pin && Surface.Primary is Card parent)
        {if(Confirm("Delete this pin and its attached strings?"))vm.Edit("Delete pin",_=>BoardGraph.RemovePin(vm.Board,parent,pin.Id));return;}
        if(Surface.SelectedThread is ThreadLink line){if(Confirm("Delete this string?"))vm.Edit("Delete string",_=>vm.Board.Threads.Remove(line));return;}
        var count=Surface.Selected.Count;if(count==0||!Confirm($"Delete {count} selected object(s), their group members and attached strings?"))return;
        vm.Edit("Delete selection",_=>BoardGraph.Remove(vm.Board,Surface.Selected.ToHashSet()));
    }
    internal async Task AddAttachments(string[]? files=null)
    {
        if(files==null){var dlg=new OpenFileDialog{Title="Attach Files",Multiselect=true,Filter="All files|*.*"};if(dlg.ShowDialog(this)!=true)return;files=dlg.FileNames;}
        if(files.Length==0)return;
        var p=DropPoint;
        var list=await ProgressTask("Attaching files",async (progress,cancel)=>
        {
            var added=new List<Card>();
            foreach(var file in files)
            {
                progress.Report(Path.GetFileName(file));
                var evidence=await EvidenceReader.Read(file,vm.Vault,cancel);
                added.Add(new Card{Kind=evidence.Kind,Asset=evidence.Asset,Thumbnail=evidence.Thumbnail,FileName=evidence.FileName,
                    Title=Path.GetFileNameWithoutExtension(file),Body=evidence.Description,X=p.X+added.Count*28,Y=p.Y+added.Count*28,
                    Z=NextLayer()+added.Count,Color="#657A80"});
            }
            return added;
        });
        var owner=Surface.IsolatedGroup;
        vm.Edit("Attach files",w=>{
            w.Board.Cards.AddRange(list);
            SlideImport.Place(w.Board,list,owner);
        });
        if(OutlinePanel.IsVisible)ToggleOutline();
        if(Surface.Filter.Count>0){Surface.Filter.Clear();Surface.RefreshStyle();ShowTags();}
        Surface.Select(list.Select(c=>c.Id));
        if(list.Any(c=>!Surface.Viewport.Contains(c.Bounds.Center)))Surface.Fit(true);
        Surface.Focus();
    }
    private async void OpenCard(Card c)
    {
        try
        {
            if(c.Kind==CardKind.Portal){if(c.TargetBoard is Guid id)Navigate(id);else Notice("The linked board was deleted. Choose a new destination in the Details Dashboard.");}
            else if(c.Kind==CardKind.Group)vm.Edit("Toggle group",_=>c.Collapsed=!c.Collapsed);
            else if(c.Kind==CardKind.NumberBubble)BeginNumberEdit(c);
            else if(c.Kind==CardKind.Image && (c.Asset==null||!File.Exists(vm.Vault.Resolve(c.Asset))))await Relink(c);
            else if(c.Kind==CardKind.Slide||c.Kind==CardKind.Image)new InspectorWindow(this,vm,c).ShowDialog();
            else if(c.Kind==CardKind.Link){if(WebAddress(c.Link) is Uri u)Process.Start(new ProcessStartInfo(u.AbsoluteUri){UseShellExecute=true});else Notice("Edit the card and enter a valid web address.");}
            else if(c.Kind is CardKind.File or CardKind.Pdf)
            {
                if(c.Asset==null||!File.Exists(vm.Vault.Resolve(c.Asset))){await Relink(c);return;}
                if(c.Kind==CardKind.Pdf && Path.GetExtension(c.Asset)==".pdf")Process.Start(new ProcessStartInfo(vm.Vault.Resolve(c.Asset)){UseShellExecute=true});
                else SaveAttachment(c);
            }
            else if(c.Kind is CardKind.Text or CardKind.Sticky)RichEditor.Edit(this,vm,c);else EditProperties(c);
        }catch(Exception ex){Report(ex);}
    }
    private void SaveAttachment(Card c)
    {
        if(c.Asset==null)return;var d=new SaveFileDialog{Title="Save attachment as",FileName=c.FileName??c.Title};
        if(d.ShowDialog(this)==true)File.Copy(vm.Vault.Resolve(c.Asset),d.FileName,true);
    }
    private async Task Relink(Card c)
    {
        var dlg=new OpenFileDialog{Title="Locate attachment",FileName=c.FileName??""};if(dlg.ShowDialog(this)!=true)return;
        var evidence=await ProgressTask("Restoring attachment",(_,cancel)=>EvidenceReader.Read(dlg.FileName,vm.Vault,cancel));
        vm.Edit("Relink attachment",_=>{c.Kind=evidence.Kind;c.Asset=evidence.Asset;c.Thumbnail=evidence.Thumbnail;c.FileName=evidence.FileName;});
    }
}
