using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Mastermind.App;
public partial class MainWindow
{
    private void InspectorText(string value,double size=12,bool bold=false,bool muted=false)
    {
        Inspector.Children.Add(new TextBlock{Text=value,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Foreground=Theme.Get(muted || !bold?"StaticInk":"Ink"),Margin=new(0,2,0,5),TextWrapping=TextWrapping.Wrap});
    }
    private void InspectorSection(string label)
    {
        Inspector.Children.Add(new Border{Height=1,Background=Theme.Get("Line"),Margin=new(0,12,0,10)});
        InspectorText(label.ToUpperInvariant(),10,true,true);
    }
    private void InspectorButton(string label,Action act,bool primary=false)
    {
        var b=new Button{Content=label,Style=(Style)FindResource(primary?"Primary":"Framed"),HorizontalContentAlignment=HorizontalAlignment.Left,Margin=new(0,4,0,1)};
        b.Click+=(_,_)=>{try{act();}catch(Exception e){Report(e);}};Inspector.Children.Add(b);
    }
    private void ShowInspector()
    {
        if(Inspector==null||vm==null)return;Inspector.Children.Clear();
        if(Surface.IsIsolated)InspectorButton("Exit isolation   ×",()=>Surface.Isolate(0),true);
        if(Surface.SelectedThread is ThreadLink line)
        {
            InspectorText("STRING",10,true,true);InspectorText(string.IsNullOrWhiteSpace(line.Label)?"Connection":line.Label,21,true);
            string Name(Endpoint e)
            {
                var card=vm.Board.Cards.First(c=>c.Id==e.CardId);
                return card.Title+(BoardGraph.BottomAnchored(card,line)?" · bottom center":e.PinId.HasValue?" · pin":"");
            }
            InspectorSection("Endpoints");InspectorText(Name(line.From)+"  →  "+Name(line.To));InspectorText(line.Shape+"   ·   "+line.Direction,12,false,true);
            InspectorButton("Edit string…",()=>EditString(line),true);InspectorButton("Delete string…",DeleteSelection);return;
        }
        if(Surface.SelectedPin is Pin pin && Surface.Primary is Card parent)
        {
            InspectorText("PUSHPIN",10,true,true);InspectorText(parent.Title,19,true);InspectorText($"Position   {pin.U:P0}, {pin.V:P0}",12,false,true);
            InspectorButton("Change pin color…",()=>{
                var d=new EditorDialog(this,"Pushpin color");var f=d.TextField("Hex color",pin.Color);d.Validate(()=>EditorDialog.ValidColor(f.Text)?null:"Use a color such as #A93648.");
                if(d.Ask())vm.Edit("Change pin color",_=>pin.Color=f.Text);});
            InspectorButton("Delete pin…",DeleteSelection);return;
        }
        if(Surface.Selected.Count>1)
        {
            InspectorText("SELECTION",10,true,true);InspectorText(Surface.Selected.Count+" objects",20,true);
            InspectorButton("Create group…",GroupSelection,true);InspectorButton("Fit selection",()=>Surface.Fit(true));InspectorButton("Duplicate",()=>Paste(CardClipboard.Capture(vm.Board,Surface.Selected)));return;
        }
        if(Surface.Primary is not Card c)
        {
            InspectorText("BOARD OVERVIEW",10,true,true);InspectorText(vm.BoardName,21,true);InspectorText(vm.Summary,12,false,true);
            InspectorSection("Presentation paths");foreach(var path in vm.Board.Paths)InspectorText(path.Name+"  ·  "+path.Cards.Count+" slides");
            InspectorButton("Open path builder",ShowPaths);InspectorSection("Sources");
            foreach(var s in vm.State.Sources.Where(s=>vm.Board.Cards.Any(c=>c.SourceId==s.Id)))InspectorText(Path.GetFileName(s.Path));
            if(!vm.Board.Cards.Any(x=>x.SourceId!=null))InspectorText("Import a presentation to add slide cards.",12,false,true);
            InspectorSection("Board controls");InspectorText("Drag blank space to pan. Right-drag around items to select them. Double-click a card to open it.",12,false,true);
            return;
        }
        InspectorText(c.Kind switch{CardKind.Slide=>c.Page==null?"POWERPOINT SLIDE":"DOCUMENT SLIDE",CardKind.NumberBubble=>"NUMBER BUBBLE",CardKind.Portal=>"BOARD PORTAL",CardKind.Group=>"GROUP",CardKind.Sticky=>"STICKY NOTE",_=>c.Kind.ToString().ToUpperInvariant()},10,true,true);
        InspectorText(c.Title,21,true);
        if(c.Kind==CardKind.Slide)
        {
            var src=vm.State.Sources.FirstOrDefault(s=>s.Id==c.SourceId);
            InspectorText($"Slide {c.SlideNumber:00}   ·   {c.Aspect:0.00}:1",12,false,true);
            InspectorButton("View Slide   ↗",()=>OpenCard(c),true);
            Inspector.Children.Add(Surface.Highlighter(c).Controls());
            if(c.Page is DocumentPage page)
            {
                InspectorButton("Slice…",()=>Slice(c));InspectorSection("Source file");InspectorText(c.FileName??"Document");
                if(page.Comments.Length>0){InspectorSection("Page comments");foreach(var comment in page.Comments)InspectorText(comment);}
            }
            else
            {
                InspectorSection("Source presentation");InspectorText(src==null?"Source unavailable":Path.GetFileName(src.Path));if(c.SourceRemoved)InspectorText("Removed from source. Archived copy available.",12,true);
                InspectorSection("Speaker notes");InspectorText(string.IsNullOrWhiteSpace(c.EditedNotes??c.SpeakerNotes)?"No speaker notes.":c.EditedNotes??c.SpeakerNotes);
            }
        }
        else if(c.Kind==CardKind.Group)
        {
            InspectorText(vm.Board.Cards.Count(x=>x.GroupId==c.Id)+" direct members");
            if(c.Opacity>0 && !c.Collapsed)InspectorText("Drag the grip beside the name to move the group.");
            InspectorButton(c.Collapsed?"Expand Group":"Collapse Group",()=>OpenCard(c));
            if(Surface.IsolatedGroup!=c.Id)InspectorButton("Isolate Group",()=>Surface.IsolateGroup(c));
            InspectorButton("Edit Ties…",()=>EditTies(c));
        }
        else if(c.Kind==CardKind.Stamp)
        {
            InspectorText(StampLabel(c.StampShape)+(c.StampFull?"  ·  Full":"  ·  Hollow"));
            InspectorButton(c.StampFull?"Make Hollow":"Make Full",()=>vm.Edit("Toggle stamp fill",_=>c.StampFull=!c.StampFull));
        }
        else if(c.Kind==CardKind.NumberBubble)
        {
            InspectorButton("Edit Number",()=>BeginNumberEdit(c));
            InspectorButton("Reset numbering",()=>vm.Edit("Reset numbering",w=>w.Board.NextBubble=1));
        }
        else if(c.Kind==CardKind.Portal)InspectorButton("Open linked board   ↗",()=>OpenCard(c),true);
        else if(c.Kind is CardKind.Pdf or CardKind.File or CardKind.Image or CardKind.Link)InspectorButton(c.Kind==CardKind.Link?"Open link   ↗":"Open file   ↗",()=>OpenCard(c),true);
        else if(c.Kind is CardKind.Text or CardKind.Sticky)InspectorButton("Edit text…",()=>RichEditor.Edit(this,vm,c));
        InspectorSection(c.Kind==CardKind.Sticky?"Note":"Workspace notes");
        InspectorText(string.IsNullOrWhiteSpace(c.Body)?"No workspace notes.":c.Body,12,false,string.IsNullOrWhiteSpace(c.Body));
        if(c.Tags.Count>0){InspectorSection("Tags");foreach(var s in c.Tags)InspectorText("#   "+s,12,false,true);}
        InspectorButton(c.Kind==CardKind.Portal?"Edit Board Portal Properties…":"Edit Properties…",()=>EditProperties(c));
        int count=vm.Board.Threads.Count(t=>t.From.CardId==c.Id||t.To.CardId==c.Id);
        InspectorSection("Connections");InspectorText($"{count} {(count==1?"string":"strings")}   ·   {c.Pins.Count} {(c.Pins.Count==1?"pin":"pins")}",12,false,true);
        if(count>0)InspectorButton("Isolate connections ▾",()=>Menu(null,[("Direct connections","iso1"),("Two levels","iso2"),("Connected cluster","isoall"),("Exit isolation","uniso")]));
    }
    private sealed record Pick(Guid? Id,string Name){public override string ToString()=>Name;}
    private void EditProperties(Card c,bool preserveLayout=false)
    {
        if(c.Kind==CardKind.Stamp){EditStamp(c);return;}
        var isGroup=c.Kind==CardKind.Group;
        var portal=c.Kind==CardKind.Portal;
        var d=new EditorDialog(this,isGroup?"Group properties":portal?"Edit Board Portal Properties":"Card properties",width:470);
        var title=d.TextField(isGroup?"Group name":portal?"Board Portal name":c.Kind==CardKind.NumberBubble?"Number":"Title",c.Title,required:true);
        if(c.Kind==CardKind.NumberBubble)d.Validate(()=>ValidBubbleNumber(title.Text)?null:NumberHint);
        var font=isGroup?d.NumberField("Group name font size",c.TextSize,6,96):null;
        var color=d.ColorPicker(isGroup?"Group color":c.Kind==CardKind.Sticky?"Paper color":"Color",c.Color,isGroup);
        TextBox? opacity=null,border=null,url=null;ComboBox? dest=null;
        if(isGroup)
        {
            opacity=d.OpacityField(c.Opacity);border=d.TextField("Border color",c.BorderColor);
            color.Changed+=hex=>border.Text=hex;
            d.Validate(()=>EditorDialog.ValidColor(border.Text)?null:"Enter a valid border color.");
        }
        var groups=new List<Pick>{new(null,"None")};var excluded=new BoardGraph(vm.Board).WithMembers([c.Id]);
        groups.AddRange(vm.Board.Cards.Where(x=>x.Kind==CardKind.Group&&!excluded.Contains(x.Id)).Select(x=>new Pick(x.Id,x.Title)));
        var group=d.Choice("Parent group",groups,groups.FirstOrDefault(g=>g.Id==c.GroupId)??groups[0]);
        var body=d.TextField(c.Kind==CardKind.Sticky?"Note":"Workspace notes / description",c.Body,true);
        var tags=d.TextField("Tags   ·   separate with commas, nest with >",string.Join(", ",c.Tags));
        if(c.Kind==CardKind.Link){url=d.TextField("Web address",c.Link??"");d.Validate(()=>WebAddress(url.Text)==null?"Enter an HTTP or HTTPS address.":null);}
        if(portal)
        {
            var boards=vm.State.Nodes.Where(n=>n.Board!=null).Select(n=>new Pick(n.Id,n.Name)).ToList();
            if(c.TargetBoard==null)boards.Insert(0,new(null,"No linked board"));
            dest=d.Choice("Linked board",boards,boards.First(n=>n.Id==c.TargetBoard));
        }
        if(!d.Ask())return;vm.Edit("Edit card",_=>{
            c.Title=title.Text.Trim();if(c.Body!=body.Text)c.RichText=null;c.Body=body.Text;c.Color=color.Hex;c.Tags=WorkspaceOps.ParseTags(tags.Text).ToList();
            var graph=new BoardGraph(vm.Board);
            if(font!=null && c.TextSize!=EditorDialog.Number(font))
            {
                c.FontSize=EditorDialog.Number(font);
                if(!preserveLayout)foreach(var child in vm.Board.Cards.Where(x=>x.GroupId==c.Id))graph.Enclose(child);
            }
            var parent=((Pick)group.SelectedItem).Id;
            if(preserveLayout)graph.SetGroup(c,parent);
            else if(c.GroupId!=parent)graph.AssignParent(c,parent);
            if(opacity!=null)c.Opacity=EditorDialog.Number(opacity);if(border!=null)c.BorderColor=border.Text;if(url!=null)c.Link=url.Text.Trim();if(dest?.SelectedItem is Pick n)c.TargetBoard=n.Id;
        });
    }
    private void EditString(ThreadLink t)
    {
        var d=new EditorDialog(this,"String properties");var label=d.TextField("Label",t.Label);var color=d.TextField("Color",t.Color);
        d.Validate(()=>EditorDialog.ValidColor(color.Text)?null:"Enter a six-digit hex color.");
        var shape=d.Choice("Style",Enum.GetValues<StringShape>(),t.Shape);var direction=d.Choice("Direction",Enum.GetValues<Direction>(),t.Direction);
        var orientation=d.Choice("Orientation",Enum.GetValues<ConnectionOrientation>(),t.Orientation);
        var pattern=d.Choice("Pattern",Enum.GetValues<StringPattern>(),t.Pattern);var thick=d.NumberField("Thickness",t.Thickness,.5,16);var opacity=d.NumberField("Opacity",t.Opacity,.05,1);
        var sag=d.NumberField("String sag",t.Sag,0,400);var bend=d.NumberField("Curvature",t.Bend,.05,.95);
        if(d.Ask())vm.Edit("Edit string",_=>{t.Label=label.Text;t.Color=color.Text;t.Shape=(StringShape)shape.SelectedItem;t.Orientation=(ConnectionOrientation)orientation.SelectedItem;t.Direction=(Direction)direction.SelectedItem;t.Pattern=(StringPattern)pattern.SelectedItem;t.Thickness=EditorDialog.Number(thick);t.Opacity=EditorDialog.Number(opacity);t.Sag=EditorDialog.Number(sag);t.Bend=EditorDialog.Number(bend);});
    }
}
