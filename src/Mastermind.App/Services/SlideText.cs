using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace Mastermind.App;

internal sealed record SlideWord(string Text,Box Bounds);

internal static class SlideText
{
    // Snapshot the card before starting work. Bounds use the visible image's top-left
    // origin and stay independent of board zoom, display DPI and the card caption.
    internal static Task<IReadOnlyList<SlideWord>> ReadAsync(Card card,IAssetVault vault)
    {
        var pdf=PdfView.From(card);
        var asset=card.Kind==CardKind.Pdf?null:card.Asset;
        return Task.Run(async ()=>
        {
            if(pdf is PdfView page)
            {
                try
                {
                    var words=PdfSlideRenderer.Words(vault.Resolve(page.Source),page);
                    if(words.Count!=0)return words;
                }
                catch(Exception ex) when(Unavailable(ex)) { /* Use the saved page or slice below. */ }
            }
            try
            {
                // PowerPoint, Word and TXT slides retain the final rendered pixels. Use
                // those exact pixels so wrapped lines and horizontal slices stay aligned.
                var image=asset!=null?Images.Read(vault.Resolve(asset)):pdf?.Render(vault,1920);
                if(image!=null)return await RecognizeAsync(image);
            }
            catch(Exception ex) when(Unavailable(ex)) { /* Missing image or local OCR support. */ }
            return Array.Empty<SlideWord>();
        });
    }

    private static bool Unavailable(Exception ex)=>ex is IOException or InvalidDataException or UnauthorizedAccessException
        or ArgumentException or InvalidOperationException or NotSupportedException or FormatException or COMException;

    private static async Task<IReadOnlyList<SlideWord>> RecognizeAsync(BitmapSource image)
    {
        var engine=OcrEngine.TryCreateFromUserProfileLanguages();
        if(engine==null&&OcrEngine.AvailableRecognizerLanguages.FirstOrDefault() is { } installed)
            engine=OcrEngine.TryCreateFromLanguage(installed);
        if(engine==null)return [];

        var scale=(double)OcrEngine.MaxImageDimension/Math.Max(image.PixelWidth,image.PixelHeight);
        if(scale<1)image=new TransformedBitmap(image,new ScaleTransform(scale,scale));
        int width=image.PixelWidth,height=image.PixelHeight;
        var pixels=new byte[checked(width*height)];
        new FormatConvertedBitmap(image,PixelFormats.Gray8,null,0).CopyPixels(pixels,width,0);
        using var bitmap=SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(),BitmapPixelFormat.Gray8,width,height,BitmapAlphaMode.Ignore);
        var result=await engine.RecognizeAsync(bitmap);
        var words=new List<SlideWord>();
        foreach(var line in result.Lines)
        foreach(var word in line.Words)
        {
            var r=word.BoundingRect;
            var bounds=Box.From(new(Math.Clamp(r.X/width,0,1),Math.Clamp(r.Y/height,0,1)),
                new(Math.Clamp((r.X+r.Width)/width,0,1),Math.Clamp((r.Y+r.Height)/height,0,1)));
            if(bounds.W>0&&bounds.H>0&&!string.IsNullOrWhiteSpace(word.Text))words.Add(new(word.Text,bounds));
        }
        return words;
    }
}
