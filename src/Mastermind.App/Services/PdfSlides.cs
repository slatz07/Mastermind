using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]

namespace Mastermind.App;

public sealed partial class PdfSlideRenderer(string pdfFile) : ISlideRenderer
{
    private const int ImportWidth=1680;
    public string Name => "Selected PDF export";
    public bool Supports(PresentationPackage source) => true;

    public List<string> Render(PresentationPackage source, string sourceFile, string destination,
        IProgress<string>? progress, CancellationToken cancel)
    {
        return ReadDocument(pdfFile, (document, count) =>
        {
            if (count != source.Slides.Count)
                throw new InvalidDataException($"The PDF has {count} pages and the presentation has {source.Slides.Count} slides. Export one page per slide, including hidden slides.");
            var images = new List<string>(count);
            foreach (var slide in source.Slides)
            {
                cancel.ThrowIfCancellationRequested();
                progress?.Report($"Reading PDF page {slide.Number} of {count}…");
                var file = Path.Combine(destination, $"page-{slide.Number}.png");
                RenderPage(document, slide.Number, file, 1920, source.Aspect);
                images.Add(file);
            }
            return images;
        });
    }

    internal static Task<int> Thumbnail(string pdfFile, string output, CancellationToken cancel = default) =>
        Task.Run(() => ReadDocument(pdfFile, (document, count) =>
        {
            cancel.ThrowIfCancellationRequested();
            RenderPage(document, 1, output, 504, null);
            return count;
        }), cancel);

    internal static void ReadPages(string pdfFile,string output,Action<int,string> receive,
        IProgress<string>? progress,CancellationToken cancel)
    {
        ReadDocument(pdfFile,(document,count)=>{
            for(int number=1;number<=count;number++)
            {
                cancel.ThrowIfCancellationRequested();
                progress?.Report($"Rendering page {number} of {count}…");
                RenderPage(document,number,output,ImportWidth,null);
                receive(number,output);
            }
            return count;
        });
    }

    // PDFium requires serialized calls. The mapped bytes must outlive the document.
    private static readonly object Gate = new();
    private static T ReadDocument<T>(string path, Func<nint,int,T> read)
    {
        using var file = File.OpenRead(path);
        if (file.Length == 0) throw new InvalidDataException("The PDF is empty.");
        using var mapping = MemoryMappedFile.CreateFromFile(file, null, 0, MemoryMappedFileAccess.Read, HandleInheritability.None, true);
        using var view = mapping.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
        lock (Gate)
        {
            Native.FPDF_InitLibrary();
            try
            {
                var address = view.SafeMemoryMappedViewHandle.DangerousGetHandle() + (nint)view.PointerOffset;
                var document = Native.FPDF_LoadMemDocument64(address, (nuint)file.Length, 0);
                if (document == 0) throw new InvalidDataException("The PDF could not be opened. Choose a readable, unencrypted PDF.");
                try
                {
                    int count = Native.FPDF_GetPageCount(document);
                    if (count < 1) throw new InvalidDataException("The PDF has no readable pages.");
                    return read(document, count);
                }
                finally { Native.FPDF_CloseDocument(document); }
            }
            finally { Native.FPDF_DestroyLibrary(); }
        }
    }

    private static void RenderPage(nint document, int number, string output, int width, double? expectedAspect)
    {
        var pixels=Rasterize(document,number,width,expectedAspect);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(pixels));
        using var file=File.Create(output);
        encoder.Save(file);
    }

    internal static BitmapSource Preview(string file, int number, int width, double top, double bottom, double? importedAspect)
        =>ReadDocument(file,(document,count)=>{
            if(number<1 || number>count || !(top>=0 && top<bottom && bottom<=1))
                throw new InvalidDataException("The PDF page or slice is unavailable.");
            return Rasterize(document,number,width,null,top,bottom,importedAspect);
        });

    private static double PageAspect(nint page,int number,double top,double bottom,double? importedAspect)
    {
        var aspect=(double)Native.FPDF_GetPageWidthF(page)/Native.FPDF_GetPageHeightF(page);
        if(!double.IsFinite(aspect)||aspect<=0)throw new InvalidDataException($"PDF page {number} has invalid dimensions.");
        // Slices saved before crop bounds were recorded can only be shown
        // faithfully from their saved pixels. Check the original import size.
        if(importedAspect is double saved)
        {
            int originalWidth=Math.Max(1,(int)Math.Min(ImportWidth,8192*aspect));
            int originalHeight=Math.Clamp((int)Math.Round(originalWidth/aspect),1,8192);
            if(Math.Abs(originalWidth/saved-originalHeight*(bottom-top))>.5)
                throw new InvalidDataException("Use the stored image for this legacy slice.");
        }
        return aspect;
    }

    private static BitmapSource Rasterize(nint document,int number,int width,double? expectedAspect,
        double top=0,double bottom=1,double? importedAspect=null)
    {
        var page = Native.FPDF_LoadPage(document, number - 1);
        if (page == 0) throw new InvalidDataException($"PDF page {number} could not be opened.");
        try
        {
            var aspect=PageAspect(page,number,top,bottom,importedAspect);
            if (expectedAspect is double expected && Math.Abs(aspect / expected - 1) > .005)
                throw new InvalidDataException($"PDF page {number} has different proportions from the slide. Choose a slide-sized PDF without handouts or margins.");
            var regionAspect=aspect/(bottom-top);
            var limit=Math.Min(8192,Math.Min(8192*regionAspect,Math.Sqrt(16000000*regionAspect)));
            width=Math.Max(1,(int)Math.Min(width,Math.Min(limit,131072*aspect)));
            int fullHeight=(int)Math.Clamp(Math.Round(width/aspect),1,131072);
            int first=(int)Math.Round(top*fullHeight);
            int height=Math.Clamp((int)Math.Round(bottom*fullHeight)-first,1,8192);
            var bitmap = Native.FPDFBitmap_Create(width, height, 0);
            if (bitmap == 0) throw new IOException("There is insufficient memory for the PDF preview.");
            try
            {
                Native.FPDFBitmap_FillRect(bitmap, 0, 0, width, height, 0xFFFFFFFF);
                Native.FPDF_RenderPageBitmap(bitmap, page, 0, -first, width, fullHeight, 0, 1);
                var stride = Native.FPDFBitmap_GetStride(bitmap);
                var pixels = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null,
                    Native.FPDFBitmap_GetBuffer(bitmap), checked(stride * height), stride);
                pixels.Freeze();
                return pixels;
            }
            finally { Native.FPDFBitmap_Destroy(bitmap); }
        }
        finally { Native.FPDF_ClosePage(page); }
    }

    private static partial class Native
    {
        private const string Library = "pdfium.dll";
        [DllImport(Library)] internal static extern void FPDF_InitLibrary();
        [DllImport(Library)] internal static extern void FPDF_DestroyLibrary();
        [DllImport(Library)] internal static extern nint FPDF_LoadMemDocument64(nint data, nuint length, nint password);
        [DllImport(Library)] internal static extern void FPDF_CloseDocument(nint document);
        [DllImport(Library)] internal static extern int FPDF_GetPageCount(nint document);
        [DllImport(Library)] internal static extern nint FPDF_LoadPage(nint document, int index);
        [DllImport(Library)] internal static extern void FPDF_ClosePage(nint page);
        [DllImport(Library)] internal static extern float FPDF_GetPageWidthF(nint page);
        [DllImport(Library)] internal static extern float FPDF_GetPageHeightF(nint page);
        [DllImport(Library)] internal static extern nint FPDFBitmap_Create(int width, int height, int alpha);
        [DllImport(Library)] internal static extern void FPDFBitmap_Destroy(nint bitmap);
        [DllImport(Library)] internal static extern nint FPDFBitmap_GetBuffer(nint bitmap);
        [DllImport(Library)] internal static extern int FPDFBitmap_GetStride(nint bitmap);
        [DllImport(Library)] internal static extern int FPDFBitmap_FillRect(nint bitmap, int x, int y, int w, int h, uint color);
        [DllImport(Library)] internal static extern void FPDF_RenderPageBitmap(nint bitmap, nint page, int x, int y, int w, int h, int rotate, int flags);
    }
}
