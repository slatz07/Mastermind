using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Mastermind.App;
using Mastermind.Core;
using Mastermind.Storage;

namespace Mastermind.DesktopChecks;

internal static partial class Program
{
    private static void Capture(FrameworkElement view,string file)
    {
        view.UpdateLayout();
        var bitmap=new RenderTargetBitmap((int)view.ActualWidth,(int)view.ActualHeight,96,96,PixelFormats.Pbgra32);
        bitmap.Render(view);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream=File.Create(file);enc.Save(stream);
    }
    private static async Task VerifyBoardFeatures(MainWindow win,WorkspaceViewModel vm,BoardSurface surface,string root,Func<Action,Action<Window>,Task> dialog)
    {
        string FileIn(string name)=>Path.Combine(root,name);
        void Act(string tag)=>Click(Children<Button>(win).First(b=>Equals(b.Tag,tag)));
        void Detail(string text){win.UpdateLayout();Click(Children<Button>(win).First(b=>Equals(b.Content,text)));}
        static void Save(Window d)=>Click(Children<Button>(d).First(b=>b.IsDefault));
        MenuItem[] Menu(string tag)
        {
            Act(tag);
            var menu=PresentationSource.CurrentSources.OfType<PresentationSource>().Where(p=>p.RootVisual!=null)
                .SelectMany(p=>Children<ContextMenu>(p.RootVisual)).First(m=>m.IsOpen);
            var entries=menu.Items.OfType<MenuItem>().ToArray();
            menu.IsOpen=false;return entries;
        }
        var vault=vm.Vault;
        Test(Menu("import").Select(m=>m.Header.ToString()).SequenceEqual(["Import Slides","Import PDF or DOCX","Import TXT"]),"Import menu order");
        var connections=Menu("connection");
        Test(connections.TakeLast(2).Select(c=>c.Header.ToString()).SequenceEqual(["Stamp","Pin"]),"Stamp is directly above Pin in Connection");
        Test(connections.Take(3).Select(m=>m.Header.ToString()).SequenceEqual(["Curve","Bracket","Brace / Curly Bracket"]) &&
            connections.Take(3).All(m=>m.Items.OfType<MenuItem>().Select(i=>i.Header.ToString()).SequenceEqual(["Horizontal","Vertical"])),"Connection orientation submenus");
        var sub=(MenuItem)connections[2].Items[1];sub.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent,sub));
        Test(surface.Tool==BoardTool.Connection && surface.ConnectionShape==StringShape.Brace && surface.Orientation==ConnectionOrientation.Vertical,"Submenu activates a vertical brace");
        Act("hand");
        foreach(var kind in new[]{StringShape.Curve,StringShape.Bracket,StringShape.Brace})
        {
            var line=new ThreadLink{Shape=kind,IsConnection=true};
            var h=BoardSurface.Curve(line,new(0,0),new(130,0));
            line.Orientation=ConnectionOrientation.Vertical;
            var v=BoardSurface.Curve(line,new(0,0),new(130,0));
            Test(h.Bounds.Top<0 && v.Bounds.Bottom>0,"Aligned cards retain distinct orientations for "+kind);
        }
        Click((Button)win.FindName("BoardTitle"));
        var rename=(TextBox)win.FindName("TitleEditor");
        rename.Text="Board & notes";surface.Focus();await Dispatcher.Yield();
        Test(vm.BoardName=="Board & notes" && !rename.IsVisible,"Inline rename commits on focus loss");
        vm.History.Undo();
        var note=vm.Board.Cards.Single(c=>c.Title=="Smoke-test note");
        surface.Select([note.Id]);
        await dialog(()=>Detail("Edit text…"),d=>{
            var editor=Children<RichTextBox>(d).Single();
            editor.Document.Blocks.Clear();editor.AppendText("Edited note");
            Children<TextBox>(d).Single(t=>System.Windows.Automation.AutomationProperties.GetName(t)=="Font size").Text="22";
            Click(Children<Button>(d).Single(b=>Equals(b.ToolTip,"Purple")));
            Save(d);
        });
        Test(note.Body=="Edited note" && note.FontSize==22 && note.FontColor=="#9333EA","Sticky note editor saves font, color and text");
        vm.Edit("Place note",_=>{note.X=760;note.Y=350;});
        var originalGroup=vm.Board.Cards.Single(c=>c.Kind==CardKind.Group);
        surface.Select([originalGroup.Id]);
        await dialog(()=>Detail("Edit Ties…"),d=>{
            var list=Children<ListBox>(d).Single();
            list.SelectedIndex=list.Items.Count-1;
            Click(Children<Button>(d).Single(b=>Equals(b.Content,"Remove from group")));Save(d);
        });
        Test(vm.Board.Threads.Any(t=>t.OverrideGroup && t.GroupId==null),"Edit Ties detaches a string without deleting it");
        vm.History.Undo();
        var group=vm.Board.Cards.First(c=>c.Kind==CardKind.Group);
        var slide=vm.Board.Cards.First(c=>c.GroupId==group.Id);
        surface.IsolateGroup(group);
        Test(!vm.Board.Cards.Any(c=>c.GroupId==null && c!=group && surface.IsCardVisible(c)) && surface.IsCardVisible(slide),"Group isolation actually hides unrelated cards");
        surface.Isolate(0);
        var bubble=Menu("elements")[1];
        bubble.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent,bubble));
        surface.PlaceBubble(new(820,175));surface.PlaceBubble(new(820,236));
        var exit=(Button)win.FindName("ExitBubbles");
        Test(surface.Primary?.Title=="2" && surface.Tool==BoardTool.NumberBubble && exit.IsVisible &&
            ((TextBlock)win.FindName("NextNumber")).Text=="3","Number bubbles stay active and display the next value");
        surface.Fit();Capture(win,FileIn("bubble-mode.png"));
        vm.Edit("Reset",w=>w.Board.NextBubble=1);surface.PlaceBubble(new(820,297));
        Test(surface.Primary?.Title=="1" && surface.Tool==BoardTool.NumberBubble,"Reset affects the next bubble during placement");
        Click(exit);
        Test(!exit.IsVisible && surface.Tool==BoardTool.Hand,"Exit Number Bubbles returns to Hand");
        await vm.FlushAsync();
        Test(new WorkspaceStore(root).Load()!.Board.NextBubble==2,"Per-board numbering survives SQLite reload");
        var other=vm.Board.Cards.Last(c=>c.Kind==CardKind.Slide);
        surface.SetTool(BoardTool.Connection);surface.ConnectionShape=StringShape.Brace;surface.Orientation=ConnectionOrientation.Vertical;
        surface.Connect(new(group.Id));surface.Connect(new(other.Id));
        Test(surface.SelectedThread is {IsConnection:true,Shape:StringShape.Brace,Orientation:ConnectionOrientation.Vertical} && surface.Tool==BoardTool.Hand,"Vertical connection between group and slide returns to Hand");
        surface.Select([group.Id]);surface.Fit();
        VerifyThemeMigration();
        foreach(var theme in Enum.GetValues<Appearance>())
        {
            vm.Edit("Theme",w=>w.Settings.Theme=theme);
            Capture(win,FileIn(theme+".png"));
            VerifyPalette(win,theme);
            if(theme!=Appearance.Midnight)continue;
            Test(((TextBlock)win.FindName("ZoomLabel")).Foreground==Theme.Get("Ink") && win.Foreground==Theme.Get("Ink"),"Midnight uses bright window and zoom text");
            await dialog(()=>Act("settings"),settings=>{
                VerifyAppearancePicker(settings);
                Test(settings.Background==Theme.Get("Panel") && Children<CheckBox>(settings).All(c=>c.Foreground==Theme.Get("Ink")),"Midnight workspace settings use themed controls");
                Capture(settings,FileIn("settings.png"));settings.Close();
            });
            await dialog(()=>Detail("Edit Properties…"),properties=>{
                Capture(properties,FileIn("properties.png"));properties.Close();
            });
            var d=new EditorDialog(win,"Group properties");
            var picker=d.ColorPicker("Group color","#FF0000");
            var opacity=d.OpacityField(.12);
            d.Show();d.UpdateLayout();
            Click(Children<Button>(d).First(b=>Equals(b.ToolTip,"Blue")));
            Test(picker.Hex=="#2563EB","Preset updates HEX");
            Children<TextBox>(picker).Single().Text="#EC4899";
            Test(Children<Button>(picker).Single(b=>Equals(b.ToolTip,"Pink")).BorderBrush==Theme.Get("Ink"),"HEX updates selected swatch");
            Click(Children<Button>(d).First(b=>b.Content is string s && s.StartsWith("Thick")));
            Test(EditorDialog.Number(opacity)==.5,"Group opacity preset updates numeric field");
            Capture(d,FileIn("colors.png"));d.Close();
        }
        vm.Edit("Theme",w=>w.Settings.Theme=Appearance.Paper);
        var snapshot=surface.Snapshot();
        var pdf=FileIn("board.pdf");var word=FileIn("board.docx");
        await Task.Run(()=>{BoardExporter.Write(pdf,snapshot,"Research & study");BoardExporter.Write(word,snapshot,"Research & study");});
        var exported=await DocumentImporter.ReadAsync(pdf,vault);
        Test(exported.Count==1 && Math.Abs(exported[0].Aspect-(double)snapshot.PixelWidth/snapshot.PixelHeight)<.01,"Board PDF reopens with its full aspect ratio");
        using(var zip=ZipFile.OpenRead(word))
            Test(zip.GetEntry("word/media/board.png")?.Length>1000 && zip.GetEntry("word/document.xml")!=null,"Word export has an embedded board image");
        if(Environment.GetCommandLineArgs().Contains("--word-check"))
        {
            var input=FileIn("comments.docx");CreateWordFixture(input);
            var bytes=File.ReadAllBytes(input);
            var doc=await DocumentImporter.ReadAsync(input,vault);
            Test(doc.Count==2 && doc[0].Page!.Comments.Length==0 && doc[1].Page!.Comments.Single().Contains("Second page only") && bytes.SequenceEqual(File.ReadAllBytes(input)),
                "Desktop Word preserves the source and assigns comments only to the right page");
            var check=await DocumentImporter.ReadAsync(word,vault);
            Test(check.Count==1,"Desktop Word opens and renders the exported board on one page");
            File.Copy(vault.Resolve(check[0].Asset!),FileIn("word-render.png"));
        }

        surface.Select([]);
        var pages=await DocumentImporter.ReadAsync(Path.Combine(AppContext.BaseDirectory,"Samples","Recall-cues.pdf"),vault);
        var old=vm.Board.Cards.ToList();
        win.AddPages(pages);
        Test(pages.Count==2 && pages.All(p=>old.All(c=>!p.Bounds.Intersects(c.Bounds))) && surface.Selected.SetEquals(pages.Select(c=>c.Id)),
            "Each standalone PDF page is an unobstructed, selected slide");
        surface.Select([pages[0].Id]);
        await dialog(()=>Detail("Slice…"),d=>{Capture(d,FileIn("slice.png"));d.Close();});
        Test(vm.Board.Cards.Contains(pages[0]),"Cancelling the Slice dialog keeps the original page");
        var file=FileIn("paragraphs.txt");
        File.WriteAllText(file,string.Join(Environment.NewLine,Enumerable.Range(1,70).Select(i=>"Test line "+i+" — Zürich, naïve, résumé")));
        var text=await DocumentImporter.ReadAsync(file,vault);
        Test(text.Count>=2,"Plain text flows onto successive slide pages");
        File.Copy(vault.Resolve(text[0].Asset!),FileIn("text-render.png"));
        win.AddPages(text);
        var page=text[0];var pin=new Pin{V=.85};
        vm.Edit("Add pin and path",w=>{
            page.Pins.Add(pin);w.Board.Threads.Add(new(){From=new(page.Id,pin.Id),To=new(pages[1].Id)});
            w.Board.Paths.Add(new(){Cards=[page.Id,page.Id]});
        });
        var before=Codec.Write(vm.State);List<Card> pieces=[];
        vm.Edit("Slice",w=>pieces=PageSlicer.Split(w.Board,page,[500,1350],vault));
        Test(pieces.Count==3 && pieces.Sum(c=>Images.Read(vault.Resolve(c.Asset!)).PixelHeight)==2112 &&
            vm.Board.Threads.Last().From==new Endpoint(pieces[2].Id,pin.Id) && vm.Board.Paths.Last().Cards.Count==6,
            "Slice conserves pixels and maps pins, attached strings and repeated path entries");
        vm.History.Undo();Test(Codec.Write(vm.State)==before,"One Undo restores the exact pre-slice workspace");
        vm.History.Redo();Test(vm.Board.Cards.Any(c=>c.Id==pieces[2].Id),"Redo restores slices");
        var native=FileIn("board.mindboard");
        PortableProject.Write(native,WorkspaceOps.BoardExport(vm.State),vault);
        var restored=PortableProject.Read(native,new AssetVault(FileIn("restored")));
        Test(restored.Nodes.Count(n=>n.Board!=null)==1 && restored.Board.Cards.Any(c=>c.Page!=null) &&
            restored.Board.Threads.Any(t=>t.Shape==StringShape.Brace),"Native export restores document sources, slices and connections");
    }

    private static void CreateWordFixture(string file)
    {
        using var zip=ZipFile.Open(file,ZipArchiveMode.Create);
        void Part(string path,string xml){using var output=new StreamWriter(zip.CreateEntry(path).Open());output.Write(xml);}
        const string rel="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        const string word="http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        Part("[Content_Types].xml","""
            <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
             <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
             <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
             <Override PartName="/word/comments.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.comments+xml"/>
            </Types>
            """);
        void Relationship(string path,string type,string target)=>Part(path,$"""
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
             <Relationship Id="rId1" Type="{rel}/{type}" Target="{target}"/>
            </Relationships>
            """);
        Relationship("_rels/.rels","officeDocument","word/document.xml");
        Relationship("word/_rels/document.xml.rels","comments","comments.xml");
        Part("word/document.xml",$"""
            <w:document xmlns:w="{word}"><w:body>
             <w:p><w:r><w:t>Page one</w:t><w:br w:type="page"/></w:r></w:p>
             <w:p><w:commentRangeStart w:id="0"/><w:r><w:t>Page two</w:t></w:r>
             <w:commentRangeEnd w:id="0"/><w:r><w:commentReference w:id="0"/></w:r></w:p>
            </w:body></w:document>
            """);
        Part("word/comments.xml",$"""
            <w:comments xmlns:w="{word}"><w:comment w:id="0" w:author="Reviewer">
            <w:p><w:r><w:t>Second page only</w:t></w:r></w:p></w:comment></w:comments>
            """);
    }
}
