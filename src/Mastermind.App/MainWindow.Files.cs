using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Mastermind.App;
public partial class MainWindow
{
    private async Task<T> ProgressTask<T>(string title,Func<IProgress<string>,CancellationToken,Task<T>> action)
    {
        using var cancel=new CancellationTokenSource();
        var win=new Window{Title=title,Owner=this,Width=405,Height=175,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false};
        var panel=new StackPanel{Margin=new(20,16,20,10)};win.Content=panel;
        var label=new TextBlock{Text=title,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap};panel.Children.Add(label);
        panel.Children.Add(new ProgressBar{IsIndeterminate=true,Height=5,Margin=new(0,14,0,9),Foreground=Theme.Get("Action")});
        var stop=new Button{Content="Cancel",HorizontalAlignment=HorizontalAlignment.Right};panel.Children.Add(stop);
        bool finished=false;void Cancel(){cancel.Cancel();label.Text="Cancelling…";stop.IsEnabled=false;}
        win.Closing+=(_,e)=>{if(!finished){e.Cancel=true;Cancel();}};stop.Click+=(_,_)=>Cancel();
        busy=true;win.Show();IsEnabled=false;
        try{return await action(new Progress<string>(s=>{if(!finished&&!cancel.IsCancellationRequested)label.Text=s;}),cancel.Token);}
        finally{finished=true;IsEnabled=true;win.Close();busy=false;Activate();}
    }
    private async Task<DeckResult> ReadSource(string path, string title, bool usePdf = false)
    {
        if (!usePdf)
        {
            try { return await ProgressTask(title, (progress, cancel) => vm.Importer.ReadAsync(path, progress, cancel)); }
            catch (RendererUnavailableException ex) when (Path.GetExtension(path).Equals(".pptx", StringComparison.OrdinalIgnoreCase))
            {
                if (!Confirm(ex.Message + "\n\nUse a PDF exported from this version of the presentation for slide previews?"))
                    throw new OperationCanceledException();
            }
        }
        var picker = new OpenFileDialog
        {
            Title = "Choose the PDF from this deck, in the same slide order (one page per slide)",
            Filter = "One-slide-per-page PDF|*.pdf",
            FileName = Path.GetFileNameWithoutExtension(path) + ".pdf",
            InitialDirectory = Path.GetDirectoryName(path)
        };
        if (picker.ShowDialog(this) != true) throw new OperationCanceledException();
        var renderer = new PdfSlideRenderer(picker.FileName);
        return await ProgressTask(title, (progress, cancel) => vm.Importer.ReadAsync(path, progress, cancel, renderer));
    }

    private async Task Import(string? file=null)
    {
        if(file==null){var picker=new OpenFileDialog{Title="Import slides",Filter="PowerPoint presentations|*.pptx;*.ppt"};if(picker.ShowDialog(this)!=true)return;file=picker.FileName;}
        var path=Path.GetFullPath(file);var existing=vm.State.Sources.FirstOrDefault(s=>string.Equals(s.Path,path,StringComparison.OrdinalIgnoreCase));
        if(existing!=null && (existing.ImportedBoards.Contains(vm.State.ActiveBoard) ||
            (existing.ImportedBoards.Count==0 && vm.Board.Cards.Any(c=>c.SourceId==existing.Id)))){await Refresh(existing,path);return;}
        var group=Surface.Primary?.Kind==CardKind.Group?Surface.Primary:null;
        var layouts=Enum.GetValues<LayoutKind>().Where(k=>k!=LayoutKind.InsideGroup||group!=null).ToArray();
        var d=new EditorDialog(this,"Import slides",Path.GetFileName(path));
        var kind=d.Choice("Placement",layouts,group==null?LayoutKind.Grid:LayoutKind.InsideGroup);
        var columns=d.NumberField("Grid columns",3,1,30);var width=d.NumberField("Card width",290,120,1400);var spacing=d.NumberField("Spacing",36,0,600);
        var usePdf = Path.GetExtension(path).Equals(".pptx", StringComparison.OrdinalIgnoreCase)
            ? d.Check("Use a matching PDF export for slide previews", false) : null;
        d.Validate(()=>EditorDialog.Number(columns)%1==0?null:"Grid columns must be a whole number.");
        if(!d.Ask("Import"))return;
        var layout=new ImportLayout((LayoutKind)kind.SelectedItem,(int)EditorDialog.Number(columns),EditorDialog.Number(width),EditorDialog.Number(spacing));
        var result=await ReadSource(path,"Importing PowerPoint",usePdf?.IsChecked==true);
        var source=existing??new DeckSource();var g=layout.Kind==LayoutKind.InsideGroup?group:null;
        var origin=g!=null?new Vec(g.X+24,g.Y+Math.Max(55,g.TextSize*1.5+24)):Surface.Viewport.Center;List<Card>? added=null;
        var update=existing!=null && existing.Version!=result.Version?PrepareRefresh(existing,result):null;
        vm.Edit("Import presentation",w=>{update?.Invoke(w);added=SlideImport.Apply(w,source,result,w.Board,layout,origin,g?.Id);});
        if(added!.Count>0)ShowImported(added);
        Notice($"{added.Count} slides imported · {result.Provider}");await vm.FlushAsync();
    }
    private async Task RefreshSource()
    {
        var sources=vm.State.Sources.Where(s=>s.ImportedBoards.Contains(vm.State.ActiveBoard) || vm.Board.Cards.Any(c=>c.SourceId==s.Id)).ToList();
        if(sources.Count==0){Notice("Import a presentation first.");return;}
        var source=sources.FirstOrDefault(s=>s.Id==Surface.Primary?.SourceId)??sources[0];
        if(sources.Count>1 && Surface.Primary?.SourceId==null)
        {
            var d=new EditorDialog(this,"Refresh source presentation");var options=sources.Select(s=>new Pick(s.Id,Path.GetFileName(s.Path))).ToArray();
            var choice=d.Choice("Source",options,options[0]);if(!d.Ask("Refresh"))return;source=sources.First(s=>s.Id==((Pick)choice.SelectedItem).Id);
        }
        var path=source.Path;if(!File.Exists(path))
        {
            var picker=new OpenFileDialog{Title="Locate "+Path.GetFileName(path),Filter="PowerPoint presentations|*.pptx;*.ppt"};
            if(picker.ShowDialog(this)!=true)return;path=picker.FileName;
        }
        await Refresh(source,path);
    }
    private async Task Refresh(DeckSource source,string path)
    {
        var result=await ReadSource(path,"Refreshing slides");
        var prior=vm.Board.Cards.Select(c=>c.Id).ToHashSet();
        vm.Edit("Refresh presentation",PrepareRefresh(source,result));
        var added=vm.Board.Cards.Where(c=>!prior.Contains(c.Id)).ToList();
        if(added.Count>0)ShowImported(added);
        await vm.FlushAsync();
        Notice($"Source refreshed · {result.Slides.Count} slides");
    }
    private Action<Workspace> PrepareRefresh(DeckSource source,DeckResult result)
    {
        List<string>? archivedKeys=null;
        if(source.SlideKeys.Count==0 && File.Exists(vm.Vault.Resolve(source.Version)))
        {
            using var archive=new PresentationPackage(vm.Vault.Resolve(source.Version));
            archivedKeys=archive.Slides.Select(s=>s.Key).ToList();
        }
        var changes=new SourceRefresh(vm.State,source,result,archivedKeys);
        var remap=new Dictionary<string,string>();
        if(changes.Review.Count>0 && changes.Candidates.Count>0)
        {
            var d=new EditorDialog(this,"Match changed slides","Choose a replacement when the slides represent the same content. Leave a card archived to retain its previous image, notes and strings.",520);
            var opts=new List<MatchChoice>{new(null,"Keep archived card")};opts.AddRange(changes.Candidates.Select(s=>new MatchChoice(s.Key,s.Number+" · "+s.Title)));
            var fields=changes.Review.Select(c=>(card:c,field:d.Choice($"Previous slide {c.SlideNumber} · {c.Title}",opts,opts[0]))).ToList();
            d.Validate(()=>{var vals=fields.Select(f=>((MatchChoice)f.field.SelectedItem).Key).Where(k=>k!=null).ToArray();return vals.Length==vals.Distinct().Count()?null:"Each replacement can be assigned once.";});
            if(!d.Ask("Apply refresh"))throw new OperationCanceledException();
            foreach(var (card,field) in fields)if(((MatchChoice)field.SelectedItem).Key is string k)remap[card.SlideKey!]=k;
        }
        return workspace=>changes.Apply(workspace,remap);
    }
    private sealed record MatchChoice(string? Key,string Name){public override string ToString()=>Name;}
    private void CheckSources()
    {
        if(!vm.State.Settings.WatchSources||busy||!IsActive)return;
        foreach(var s in vm.State.Sources)
        {
            if(!File.Exists(s.Path))continue;var stamp=File.GetLastWriteTimeUtc(s.Path).Ticks;
            if(stamp==s.LastWriteUtc||announced.GetValueOrDefault(s.Id)==stamp)continue;
            announced[s.Id]=stamp;Notice(Path.GetFileName(s.Path)+" changed. Open Workspace → Refresh source to review it.");break;
        }
    }
    private void FilesOver(object sender,DragEventArgs e){e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;}
    private async void FilesDropped(object sender,DragEventArgs e)
    {
        if(busy||e.Data.GetData(DataFormats.FileDrop) is not string[] files)return;
        try{var other=new List<string>();foreach(var f in files.Where(File.Exists)){if(Path.GetExtension(f).ToLowerInvariant() is ".ppt" or ".pptx")await Import(f);else other.Add(f);}if(other.Count>0)await AddAttachments(other.ToArray());}
        catch(OperationCanceledException){Notice("Import cancelled.");}catch(Exception ex){Report(ex);}
    }
    private async Task<bool> Backup()
    {
        var d=new SaveFileDialog{Title="Back up portable workspace",FileName="Mastermind-workspace.mindboard",Filter="Mastermind workspace backup|*.mindboard"};
        if(d.ShowDialog(this)!=true)return false;var snapshot=Codec.Clone(vm.State);await Task.Run(()=>PortableProject.Write(d.FileName,snapshot,vm.Vault));Notice("Workspace backup saved.");return true;
    }
    private async Task ExportBoard(string format)
    {
        var name=vm.BoardName;
        var title=string.Concat(name.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c));
        var save=new SaveFileDialog{Title="Export board",FileName=title+"."+format,DefaultExt="."+format,
            Filter=format switch{"mindboard"=>"Mastermind board|*.mindboard","pdf"=>"PDF|*.pdf",_=>"Word document|*.docx"}};
        if(save.ShowDialog(this)!=true)return;
        if(!Path.GetExtension(save.FileName).Equals("."+format,StringComparison.OrdinalIgnoreCase))throw new IOException("Choose a ."+format+" filename.");
        if(format=="mindboard")
        {
            bool include=vm.Board.Cards.Any(c=>c.TargetBoard.HasValue && c.TargetBoard!=vm.State.ActiveBoard) &&
                Confirm("Include boards reachable through portals in this file? Choose No to export only this board and leave its external portals unlinked.");
            var snapshot=WorkspaceOps.BoardExport(vm.State,include);
            await Task.Run(()=>PortableProject.Write(save.FileName,snapshot,vm.Vault));
        }
        else
        {
            var snapshot=Surface.Snapshot();
            await Task.Run(()=>BoardExporter.Write(save.FileName,snapshot,name));
        }
        Notice("Exported "+Path.GetFileName(save.FileName));
    }
    private async Task Restore()
    {
        var d=new OpenFileDialog{Title="Restore portable workspace",Filter="Mastermind workspace backup|*.mindboard"};if(d.ShowDialog(this)!=true)return;
        if(!Confirm($"Restore {Path.GetFileName(d.FileName)} and replace the open workspace? Mastermind will save a recovery copy first."))return;
        var vault=(AssetVault)vm.Vault;var recovery=Path.Combine(Path.GetDirectoryName(vault.DirectoryPath)!,"Before-restore.mindboard");var old=Codec.Clone(vm.State);
        if(string.Equals(Path.GetFullPath(d.FileName),recovery,StringComparison.OrdinalIgnoreCase))
            recovery=Path.ChangeExtension(recovery,$"{Guid.NewGuid():N}.mindboard");
        await ProgressTask("Restoring workspace",async (progress,cancel)=>
        {
            var restored=await Task.Run(()=>PortableProject.Read(d.FileName,vault));
            Demo.LocateBundledSource(restored);
            cancel.ThrowIfCancellationRequested();progress.Report("Saving a recovery copy…");
            await Task.Run(()=>PortableProject.Write(recovery,old,vault));
            cancel.ThrowIfCancellationRequested();await vm.RestoreAsync(restored);return true;
        });
        clipboard=null;back.Clear();forward.Clear();
        if(!vm.Board.Camera.Initialized)Surface.Fit();Notice("Workspace restored.");
    }
    private void ShowPaths()=>new PathWindow(this,vm,Surface.Primary?.Id).ShowDialog();
}
