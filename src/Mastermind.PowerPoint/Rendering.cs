using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Mastermind.Core;

namespace Mastermind.PowerPoint;

public sealed class RendererUnavailableException(string message, Exception? cause = null)
    : InvalidOperationException(message, cause);

public interface ISlideRenderer
{
    string Name {get;}
    bool Supports(PresentationPackage source);
    List<string> Render(PresentationPackage source,string sourceFile,string destination,IProgress<string>? progress,CancellationToken cancel);
}
public sealed class EmbeddedImageRenderer : ISlideRenderer
{
    public string Name=>"Original full-slide images";
    public bool Supports(PresentationPackage source)=>source.Slides.Count>0 && source.Slides.All(s=>s.FullFrameImage!=null);
    public List<string> Render(PresentationPackage source,string sourceFile,string destination,IProgress<string>? progress,CancellationToken cancel)
    {
        var images=new List<string>();
        foreach(var slide in source.Slides)
        {
            cancel.ThrowIfCancellationRequested();progress?.Report($"Reading slide {slide.Number} of {source.Slides.Count}…");
            var file=Path.Combine(destination,slide.Number+".jpg");using var input=source.OpenPart(slide.FullFrameImage!);
            using var output=File.Create(file);input.CopyTo(output);images.Add(file);
        }
        return images;
    }
}
[SupportedOSPlatform("windows")]
public sealed class OfficeRenderer : ISlideRenderer
{
    public string Name=>"Microsoft PowerPoint";
    public bool Supports(PresentationPackage source)=>Type.GetTypeFromProgID("PowerPoint.Application")!=null;
    // Only close the presentation we opened. Users may already have a running PowerPoint instance.
    private static T WithDeck<T>(string file,Func<dynamic,T> work)
    {
        var type=Type.GetTypeFromProgID("PowerPoint.Application")??throw new RendererUnavailableException("Desktop PowerPoint is unavailable in this Windows session.");
        dynamic? app=null, decks=null, deck=null;
        try
        {
            try
            {
                app=Activator.CreateInstance(type)??throw new RendererUnavailableException("PowerPoint could not start in this Windows session.");
            }
            catch(Exception ex) when(ex is COMException or UnauthorizedAccessException)
            {
                throw new RendererUnavailableException("Windows could not start desktop PowerPoint. Open PowerPoint in your Windows account and check that it can open the presentation.",ex);
            }
            decks=app.Presentations;
            int previous=app.AutomationSecurity;
            try {app.AutomationSecurity=3;deck=decks.Open(Path.GetFullPath(file),-1,0,0);}
            finally {app.AutomationSecurity=previous;}
            return work(deck!);
        }
        finally
        {
            try {if(deck!=null)deck.Close();}
            finally {Release(deck);Release(decks);Release(app);}
        }
    }
    private static void Release(object? o){if(o!=null&&Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}
    public static void ConvertLegacy(string input,string copy)=>WithDeck<bool>(input,d=>{d.SaveCopyAs(copy,24);return true;});
    public List<string> Render(PresentationPackage source,string sourceFile,string destination,IProgress<string>? progress,CancellationToken cancel)
        =>WithDeck<List<string>>(sourceFile,d=>
        {
            var images=new List<string>();dynamic slides=d.Slides;
            try
            {
                if((int)slides.Count!=source.Slides.Count)throw new InvalidDataException("PowerPoint reported an inconsistent slide count.");
                foreach(var s in source.Slides)
                {
                    cancel.ThrowIfCancellationRequested();progress?.Report($"Rendering slide {s.Number} of {source.Slides.Count}…");
                    var f=Path.Combine(destination,s.Number+".png");dynamic slide=slides.Item(s.Number);
                    try {slide.Export(f,"PNG",1920,Math.Max(1,(int)Math.Round(1920/source.Aspect)));}
                    finally {Release(slide);}
                    if(!File.Exists(f)||new FileInfo(f).Length==0)throw new IOException("PowerPoint returned an empty preview for slide "+s.Number);
                    images.Add(f);
                }
            }
            finally { Release(slides); }
            return images;
        });
}
public sealed class ImportService(IAssetVault assets,IReadOnlyList<ISlideRenderer> providers,Func<string,string,string> thumbnail)
{
    public Task<DeckResult> ReadAsync(string path,IProgress<string>? progress=null,CancellationToken cancel=default,ISlideRenderer? chosenRenderer=null)
    {
        var tcs=new TaskCompletionSource<DeckResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var worker=new Thread(()=>
        {
            try {tcs.SetResult(Read(path,progress,cancel,chosenRenderer));}
            catch(OperationCanceledException) {tcs.TrySetCanceled(cancel);}
            catch(Exception ex){tcs.TrySetException(ex);}
        }){IsBackground=true,Name="Mastermind slide import"};
        if(OperatingSystem.IsWindows())worker.SetApartmentState(ApartmentState.STA);worker.Start();return tcs.Task;
    }
    private DeckResult Read(string path,IProgress<string>? progress,CancellationToken cancel,ISlideRenderer? chosenRenderer)
    {
        var full=Path.GetFullPath(path);var ext=Path.GetExtension(full).ToLowerInvariant();
        if(ext is not (".ppt" or ".pptx"))throw new InvalidDataException("Choose a .ppt or .pptx presentation.");
        var temp=Directory.CreateTempSubdirectory("Mastermind-deck-").FullName;
        try
        {
            cancel.ThrowIfCancellationRequested();progress?.Report("Reading presentation…");
            var stamp=File.GetLastWriteTimeUtc(full).Ticks;var input=Path.Combine(temp,"source"+ext);File.Copy(full,input);
            if(ext==".ppt")
            {
                if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException("Legacy conversion requires desktop PowerPoint.");
                var copy=Path.Combine(temp,"converted.pptx");OfficeRenderer.ConvertLegacy(input,copy);input=copy;
            }
            using var package=new PresentationPackage(input);
            if(package.Slides.Count==0)throw new InvalidDataException("The presentation contains no slides.");
            var provider=chosenRenderer??providers.FirstOrDefault(p=>p.Supports(package))??throw new RendererUnavailableException("This deck needs a slide renderer. Open it with desktop PowerPoint or choose a matching PDF export.");
            var images=provider.Render(package,input,temp,progress,cancel);
            if(images.Count!=package.Slides.Count)throw new InvalidDataException("The renderer did not return every slide.");
            var slides=new List<RenderedSlide>();
            foreach(var s in package.Slides)
            {
                cancel.ThrowIfCancellationRequested();var file=images[s.Number-1];
                var thumb=thumbnail(file,Path.Combine(temp,s.Number+"-thumb.jpg"));
                slides.Add(new(s.Key,s.Number,s.Title,s.Notes,package.Aspect,assets.Put(file),assets.Put(thumb)));
            }
            cancel.ThrowIfCancellationRequested();
            return new(full,assets.Put(input),stamp,slides,provider.Name);
        }
        finally {Directory.Delete(temp,true);}
    }
}
