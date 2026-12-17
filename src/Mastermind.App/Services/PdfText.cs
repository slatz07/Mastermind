using System.Runtime.InteropServices;
using System.Text;

namespace Mastermind.App;

public sealed partial class PdfSlideRenderer
{
    internal static IReadOnlyList<SlideWord> Words(string file,PdfView view)
        =>ReadDocument<IReadOnlyList<SlideWord>>(file,(document,count)=>{
            int number=view.Number;
            if(number<1||number>count||!(view.Top>=0&&view.Top<view.Bottom&&view.Bottom<=1))return [];
            var page=Native.FPDF_LoadPage(document,number-1);
            if(page==0)return [];
            try
            {
                PageAspect(page,number,view.Top,view.Bottom,view.ImportedAspect);
                var text=Native.FPDFText_LoadPage(page);
                if(text==0)return [];
                try {return ExtractWords(page,text,view);}
                finally {Native.FPDFText_ClosePage(text);}
            }
            finally {Native.FPDF_ClosePage(page);}
        });

    private static List<SlideWord> ExtractWords(nint page,nint text,PdfView view)
    {
        // Use the same crop box, origin and rotation as the PDFium bitmap renderer.
        const int units=1_000_000;
        Vec Transform(double x,double y)
        {
            Native.FPDF_PageToDevice(page,0,0,units,units,0,x,y,out var dx,out var dy);
            return new(Math.Clamp((double)dx/units,0,1),
                Math.Clamp(((double)dy/units-view.Top)/(view.Bottom-view.Top),0,1));
        }

        var words=new List<SlideWord>();
        var buffer=new StringBuilder();
        Box bounds=default;
        void Flush()
        {
            if(buffer.Length==0)return;
            words.Add(new(buffer.ToString(),bounds));
            buffer.Clear();
        }
        var count=Native.FPDFText_CountChars(text);
        for(int i=0;i<count;i++)
        {
            if(!Rune.TryCreate((int)Native.FPDFText_GetUnicode(text,i),out var rune)||
                Rune.IsWhiteSpace(rune)||Rune.IsControl(rune)||
                Native.FPDFText_GetCharBox(text,i,out double left,out double right,out double bottom,out double top)==0)
            {
                Flush();
                continue;
            }
            var glyph=Box.From(Transform(left,top),Transform(right,bottom));
            if(glyph.W<=0||glyph.H<=0){Flush();continue;}
            bounds=buffer.Length==0?glyph:Box.Union(bounds,glyph);
            buffer.Append(rune.ToString());
        }
        Flush();
        return words;
    }

    private static partial class Native
    {
        [DllImport(Library)] internal static extern nint FPDFText_LoadPage(nint page);
        [DllImport(Library)] internal static extern void FPDFText_ClosePage(nint text);
        [DllImport(Library)] internal static extern int FPDFText_CountChars(nint text);
        [DllImport(Library)] internal static extern uint FPDFText_GetUnicode(nint text,int index);
        [DllImport(Library)] internal static extern int FPDFText_GetCharBox(nint text,int index,out double left,out double right,out double bottom,out double top);
        [DllImport(Library)] internal static extern int FPDF_PageToDevice(nint page,int x,int y,int w,int h,int rotate,double px,double py,out int dx,out int dy);
    }
}
