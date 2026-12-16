using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows;

namespace Mastermind.App;

public static class Images
{
    internal static Rect Fit(Rect bounds,double aspect)
    {
        var width=Math.Min(bounds.Width,bounds.Height*aspect);
        var height=width/aspect;
        return new(bounds.X+(bounds.Width-width)/2,bounds.Y+(bounds.Height-height)/2,width,height);
    }
    internal static string StorePng(BitmapSource bitmap,IAssetVault vault)
    {
        using var bytes=new MemoryStream();
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
        encoder.Save(bytes);bytes.Position=0;return vault.Put(bytes,".png");
    }
    internal static string StoreThumbnail(BitmapSource bitmap,IAssetVault vault)
    {
        var k=Math.Min(1,Math.Min(504d/bitmap.PixelWidth,1008d/bitmap.PixelHeight));
        return StorePng(new TransformedBitmap(bitmap,new ScaleTransform(k,k)),vault);
    }
    public static BitmapSource Read(string file,int width=0)
    {
        using var stream=File.OpenRead(file);var bitmap=new BitmapImage();
        bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=stream;
        if(width>0)bitmap.DecodePixelWidth=width;
        bitmap.EndInit();bitmap.Freeze();return bitmap;
    }
    public static string Thumbnail(string source,string output)
    {
        var image=Read(source,504);var encoder=new JpegBitmapEncoder{QualityLevel=84};
        encoder.Frames.Add(BitmapFrame.Create(image));using var stream=File.Create(output);encoder.Save(stream);return output;
    }
    public static string FitJpeg(string source,string output,double aspect)
    {
        var image=Read(source);const int width=1600;var height=(int)Math.Round(width/aspect);
        var visual=new DrawingVisual();using(var dc=visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White,null,new Rect(0,0,width,height));
            var k=Math.Min((double)width/image.PixelWidth,(double)height/image.PixelHeight);
            var w=image.PixelWidth*k;var h=image.PixelHeight*k;dc.DrawImage(image,new Rect((width-w)/2,(height-h)/2,w,h));
        }
        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);
        var enc=new JpegBitmapEncoder{QualityLevel=95};enc.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(output);enc.Save(stream);return output;
    }
}
public sealed class ImageCache(IAssetVault vault)
{
    private readonly Dictionary<string,(BitmapSource? Value,LinkedListNode<string> Node)> cache=[];
    private readonly LinkedList<string> recent=[];
    public void RetryMissing()
    {
        foreach(var pair in cache.Where(p=>p.Value.Value==null).ToArray())
        {recent.Remove(pair.Value.Node);cache.Remove(pair.Key);}
    }
    public BitmapSource? Get(string? key,bool originalPixels=false)
    {
        if(key==null)return null;
        if(cache.TryGetValue(key,out var existing)){recent.Remove(existing.Node);recent.AddFirst(existing.Node);return existing.Value;}
        BitmapSource? image=null;
        try {image=Images.Read(vault.Resolve(key),originalPixels?0:520);}
        catch(Exception ex) when(ex is IOException or NotSupportedException or System.Runtime.InteropServices.COMException or FileFormatException or ArgumentException){ }
        cache[key]=(image,recent.AddFirst(key));
        if(recent.Count>96){cache.Remove(recent.Last!.Value);recent.RemoveLast();}
        return image;
    }
}
