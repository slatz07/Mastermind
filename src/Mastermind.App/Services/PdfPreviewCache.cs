using System.Windows.Media.Imaging;

namespace Mastermind.App;

internal readonly record struct PdfView(string Source,int Number,double Top,double Bottom,double? ImportedAspect,string? SavedImage)
{
    internal static PdfView? From(Card card)
    {
        if(card.Kind==CardKind.Pdf && card.Asset is string attachment)
            return new PdfView(attachment,1,0,1,null,null);
        if(card.Page is DocumentPage p && p.Source.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase))
            return new PdfView(p.Source,card.SlideNumber,p.PdfTop,p.PdfBottom,card.Aspect,card.Asset);
        return null;
    }

    internal BitmapSource? Render(IAssetVault vault,int width)
    {
        try {return PdfSlideRenderer.Preview(vault.Resolve(Source),Number,width,Top,Bottom,ImportedAspect);}
        catch(Exception ex) when(Unavailable(ex))
        {
            // Missing managed source or older sliced page. Never substitute a whole page for a slice.
            if(SavedImage==null)return null;
            try {return Images.Read(vault.Resolve(SavedImage));}
            catch(Exception fallback) when(Unavailable(fallback)){return null;}
        }
    }
    private static bool Unavailable(Exception ex)=>ex is IOException or InvalidDataException or UnauthorizedAccessException
        or ArgumentException or NotSupportedException or System.Runtime.InteropServices.COMException;
}

// A thumbnail paints immediately. Only the current frame can request sharper
// pages, with one serialized PDFium worker and a bounded budget per viewport.
internal sealed class PdfPreviewCache(IAssetVault vault,Action repaint)
{
    private const long PixelBudget=24_000_000;
    private readonly Dictionary<PdfView,(int Width,BitmapSource? Image)> rendered=[];
    private readonly Dictionary<PdfView,int> requested=[];
    private long pixels;
    private bool busy;

    internal void BeginFrame()
    {
        requested.Clear();
        pixels=0;
    }

    internal BitmapSource Get(PdfView page,BitmapSource fallback,double displayPixels)
    {
        if(displayPixels<=fallback.PixelWidth)return fallback;
        // Quantize widths to reduce repeated native work during wheel zoom and resize.
        int width=(int)Math.Ceiling(Math.Min(8192,displayPixels)/128)*128;
        if(requested.TryGetValue(page,out int other))width=Math.Max(width,other);
        var area=Math.Min(16000000L,(long)width*width*fallback.PixelHeight/fallback.PixelWidth);
        if(other==0 && (requested.Count>=32 || pixels+area>PixelBudget))return fallback;
        if(other==0)pixels+=area;
        requested[page]=width;
        rendered.TryGetValue(page,out var current);
        if(current.Width<width && !busy) _=RefreshAsync();
        return current.Image??fallback;
    }

    private async Task RefreshAsync()
    {
        busy=true;
        try
        {
            await Task.Delay(80);
            foreach(var key in rendered.Keys.Where(k=>!requested.ContainsKey(k)).ToArray())rendered.Remove(key);
            foreach(var (page,width) in requested.ToArray())
            {
                if(!requested.ContainsKey(page) || rendered.GetValueOrDefault(page).Width>=width)continue;
                var bitmap=await Task.Run(()=>page.Render(vault,width));
                if(!requested.ContainsKey(page))continue;
                // Check actual memory too, since earlier zoom levels and archived
                // crops can be larger than the current frame's estimated cost.
                rendered.Remove(page);
                static long Size(BitmapSource? image)=>image==null?0:(long)image.PixelWidth*image.PixelHeight;
                if(rendered.Values.Sum(entry=>Size(entry.Image))+Size(bitmap)>PixelBudget)bitmap=null;
                rendered[page]=(width,bitmap);
            }
        }
        finally {busy=false;}
        if(requested.Count>0)repaint();
    }
}
