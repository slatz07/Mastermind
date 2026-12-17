using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Mastermind.App;
using Mastermind.Core;
using Mastermind.PowerPoint;
using Mastermind.Storage;

namespace Mastermind.DesktopChecks;
internal static partial class Program
{
    [STAThread] private static int Main(string[] args)
    {
        var arg=Array.IndexOf(args,"--workspace");
        if(arg<0||arg+1==args.Length)throw new ArgumentException("Supply --workspace and an isolated test directory.");
        var root=Path.GetFullPath(args[arg+1]);var office=Array.IndexOf(args,"--office-check");if(office>=0)return OfficeChecks.Run(args[office+1],root);
        var sample=Array.IndexOf(args,"--make-sample");
        if(sample>=0)
        {
            var vault=new AssetVault(Path.Combine(root,"assets"));
            var workspace=Demo.CreateAsync(new ImportService(vault,[new EmbeddedImageRenderer()],Images.Thumbnail)).GetAwaiter().GetResult();
            workspace.Sources[0].Path=Demo.BundledSource;workspace.Sources[0].LastWriteUtc=0;
            PortableProject.Write(args[sample+1],workspace,vault);
            return 0;
        }
        Velopack.VelopackApp.Build().SetAutoApplyOnStartup(false).Run();
        var app=new App.App();app.InitializeComponent();int exit=1;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(160)};
        timer.Tick+=async(_,_)=>{
            if(app.MainWindow is not MainWindow win||!win.IsLoaded)return;timer.Stop();
            try{await Verify(win,root);exit=0;}
            catch(Exception ex){Console.Error.WriteLine(ex);}
            finally{app.Shutdown(exit);}
        };
        timer.Start();app.Run();return exit;
    }
    private static IEnumerable<T> Children<T>(DependencyObject d) where T:DependencyObject
    {
        for(var i=0;i<VisualTreeHelper.GetChildrenCount(d);i++){var c=VisualTreeHelper.GetChild(d,i);if(c is T typed)yield return typed;foreach(var child in Children<T>(c))yield return child;}
    }
    private static void Test(bool result,string label){if(!result)throw new Exception(label);Console.WriteLine("PASS "+label);}
    private static void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));
    private static async Task Verify(MainWindow win,string root)
    {
        win.Width=1320;win.Height=830;win.UpdateLayout();
        var vm=(WorkspaceViewModel)win.DataContext;var surface=(BoardSurface)win.FindName("Surface");
        var initial=Codec.Clone(vm.State);var rootBoard=vm.State.ActiveBoard;
        surface.Fit();win.UpdateLayout();
        Test(vm.Board.Cards.Count(c=>c.Kind==CardKind.Slide)==3 && vm.Board.Threads.Count==3,"First-run sample opens in the real main window");
        var bitmap=new RenderTargetBitmap((int)win.ActualWidth,(int)win.ActualHeight,96,96,PixelFormats.Pbgra32);bitmap.Render(win);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bitmap));using(var f=File.Create(Path.Combine(root,"workspace-preview.png")))enc.Save(f);
        void Act(string tag)=>Click(Children<Button>(win).First(b=>Equals(b.Tag,tag)));
        var zoom=vm.Board.Camera.Zoom;Act("plus");Test(vm.Board.Camera.Zoom>zoom,"Zoom toolbar updates world camera");Act("fit");
        Act("outline");Test(((FrameworkElement)win.FindName("OutlinePanel")).IsVisible,"Outline view opens");Act("outline");
        var originalCount=vm.Board.Cards.Count;
        async Task Dialog(Action open,Action<Window> apply)
        {
            Exception? failure=null;
            var editTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
            editTimer.Tick+=(_,_)=>{var d=Application.Current.Windows.OfType<Window>().LastOrDefault(w=>w!=win&&w.IsVisible);if(d==null)return;editTimer.Stop();try{apply(d);}catch(Exception e){failure=e;d.Close();}};
            editTimer.Start();open();editTimer.Stop();await Dispatcher.Yield();if(failure!=null)throw failure;
        }
        Test(surface.Tool==BoardTool.Hand,"Hand is active when the application opens");
        var toolbar=(WrapPanel)win.FindName("Toolbar");
        Test(toolbar.Children.Cast<FrameworkElement>().Select(b=>b is Border?"|":b.Tag?.ToString()??"mode").SequenceEqual(
            ["hand","select","string","lasso","|","connection","elements","|","pin","|","group","arrange","mode"]),
            "The Lasso and Pin tools have the original toolbar dividers");
        Act("elements");
        var elements=PresentationSource.CurrentSources.OfType<PresentationSource>().SelectMany(p=>Children<ContextMenu>(p.RootVisual)).First();
        var entries=elements.Items.OfType<MenuItem>().ToArray();
        Test(entries.Select(m=>m.Header.ToString()).SequenceEqual(["Text Card","Number Bubble","Sticky Note","Web Link","Board Portal","Pin","Attach Files…"]),"Elements menu offers file attachments after Pin");
        elements.IsOpen=false;
        await Dialog(()=>entries[2].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent,entries[2])),d=>{
            var boxes=Children<TextBox>(d).ToArray();boxes[0].Text="Smoke-test note";boxes[1].Text="Created through the editor.";
            Click(Children<Button>(d).First(b=>b.IsDefault));
        });
        Test(vm.Board.Cards.Count==originalCount+1&&surface.Primary?.Title=="Smoke-test note","Add-note dialog commits a real card");
        Act("undo");Test(vm.Board.Cards.Count==originalCount,"Undo toolbar removes new note");Act("redo");Test(vm.Board.Cards.Count==originalCount+1,"Redo toolbar restores new note");
        var slide=vm.Board.Cards.First(c=>c.Kind==CardKind.Slide);surface.Select([slide.Id]);win.UpdateLayout();
        await Dialog(()=>Click(Children<Button>(win).First(b=>b.Content is string content&&content.StartsWith("View Slide"))),d=>{
            var boxes=Children<TextBox>(d).ToArray();boxes[1].Text="Checked in full slide inspection.";Click(Children<Button>(d).First(b=>Equals(b.Content,"Save changes")));d.Close();
        });
        Test(slide.Body=="Checked in full slide inspection.","Full slide inspector saves workspace annotations");
        var portal=vm.Board.Cards.First(c=>c.Kind==CardKind.Portal);surface.Select([portal.Id]);win.UpdateLayout();
        Click(Children<Button>(win).First(b=>b.Content is string title&&title.StartsWith("Open linked board")));
        Test(vm.State.ActiveBoard==portal.TargetBoard,"Portal opens nested board");Act("back");Test(vm.State.ActiveBoard==rootBoard,"Back restores the parent board");
        await Dialog(()=>Act("paths"),d=>{Test(Children<ListBox>(d).Count()==2,"Path builder loads saved steps and available slides");d.Close();});
        var vault=vm.Vault;var deckfile=Path.Combine(root,"verified-editable.pptx");
        DeckExporter.Write(deckfile,vm.Board.Paths[0].Cards.Select(id=>{var c=vm.Board.Cards.First(c=>c.Id==id);return new ExportItem(vault.Resolve(c.SourceVersion!),c.SlideKey!);}).Reverse().ToList());
        using(var deck=new PresentationPackage(deckfile))Test(deck.Slides[0].Title=="Retrieval cues","Saved path exports in reversed order");
        await vm.FlushAsync();Test(new WorkspaceStore(root).Load()!.Board.Cards.Any(c=>c.Title=="Smoke-test note"),"Autosave persists UI edits to SQLite");
        await VerifyPdfImport(vm, root);
        await VerifyBoardFeatures(win,vm,surface,root,Dialog);
        VerifyConnections();
        VerifyTextCards(surface);
        await VerifyPdfClarity(win,vm,surface,root);
        await VerifyInteractions(win,vm,surface,root);
        await VerifyBoardStacking(win,vm,surface,root,Dialog);
        VerifyClipboard(win,vm,surface);
        VerifyConnectionLayers(vm,surface);
        await VerifyStamps(win,vm,surface,root,Dialog);
        await VerifySlideText(vm,root);
        await VerifyLasso(win,vm,surface,root);
        await VerifyHighlights(win,vm,surface,root);
        var large=Workspace.Empty("Performance check");for(int i=0;i<1200;i++){var c=new Card{Title="Card "+i,Kind=CardKind.Text,X=(i%40)*320,Y=(i/40)*220};large.Board.Cards.Add(c);if(i>0)large.Board.Threads.Add(new(){From=new(large.Board.Cards[i-1].Id),To=new(c.Id)});}
        vm.Replace(large);vm.Board.Camera.Zoom=1;surface.Center(new(1000,600));win.UpdateLayout();
        var measure=Stopwatch.StartNew();for(int i=0;i<12;i++){surface.Pan(18,8);win.UpdateLayout();bitmap.Render(surface);}measure.Stop();
        Console.WriteLine($"WPF viewport: 1200 cards, 1199 strings, 12 software captures in {measure.ElapsedMilliseconds} ms");
        vm.Replace(initial);await vm.FlushAsync();Console.WriteLine("Desktop checks completed.");
    }

    private static async Task VerifyPdfImport(WorkspaceViewModel vm, string directory)
    {
        var samples = Path.Combine(AppContext.BaseDirectory, "Samples");
        var provider = new PdfSlideRenderer(Path.Combine(samples, "Recall-cues.pdf"));
        var input = Path.Combine(samples, "Recall-cues.pptx");
        var bytes = File.ReadAllBytes(input);
        var result = await vm.Importer.ReadAsync(input, chosenRenderer: provider);
        Test(result.Slides.Select(s => s.Title).SequenceEqual(["Cue", "Recall"]) && result.Slides[0].Notes.Contains("cue"),
            "Paired PDF and editable PowerPoint import with source notes in order");
        var colors = new[] { Color.FromRgb(117,52,70), Color.FromRgb(49,88,91) };
        for (int index = 0; index < result.Slides.Count; index++)
        {
            var image = Images.Read(vm.Vault.Resolve(result.Slides[index].Image));
            var pixels = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
            var sample = new byte[4];
            pixels.CopyPixels(new Int32Rect(8, 200, 1, 1), sample, 4, 0);
            var color = colors[index];
            Test(image.PixelWidth == 1920 && image.PixelHeight == 1080 &&
                Math.Abs(sample[0] - color.B) < 4 && Math.Abs(sample[1] - color.G) < 4 && Math.Abs(sample[2] - color.R) < 4,
                $"PDF preview {index+1} has the correct pixels and dimensions");
        }
        var exported = Path.Combine(directory, "pdf-backed-editable.pptx");
        DeckExporter.Write(exported, result.Slides.AsEnumerable().Reverse().Select(s => new ExportItem(vm.Vault.Resolve(result.Version), s.Key)).ToList());
        using var deck = new PresentationPackage(exported);
        Test(deck.Slides[0].Title == "Recall" && deck.Xml(deck.Slides[0].Part).Descendants(PresentationPackage.A+"t").Any(t => t.Value.Contains("came back")),
            "PDF-backed path exports the original editable text in the selected order");
        Test(bytes.SequenceEqual(File.ReadAllBytes(input)), "Paired import and export preserve the original presentation");
        var evidence=await EvidenceReader.Read(Path.Combine(samples,"Recall-cues.pdf"),vm.Vault,CancellationToken.None);
        Test(evidence.Kind==CardKind.Pdf && evidence.Description.Contains("2 pages") && evidence.Thumbnail!=null &&
            Images.Read(vm.Vault.Resolve(evidence.Thumbnail)).PixelWidth==504,"PDF evidence includes page count and a first-page thumbnail");
        try
        {
            await vm.Importer.ReadAsync(Demo.DeckPath, chosenRenderer: provider);
            throw new Exception("A PDF with the wrong number of pages was accepted.");
        }
        catch (InvalidDataException ex) when (ex.Message.Contains("pages")) { Test(true, "A mismatched PDF is rejected before import"); }
    }
}
