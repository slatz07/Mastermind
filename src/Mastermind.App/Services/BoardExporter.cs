using System.IO.Compression;
using System.Text;
using System.Windows.Media.Imaging;
using System.Xml.Linq;

namespace Mastermind.App;

internal static class BoardExporter
{
    public static void Write(string file,BitmapSource bitmap,string name)
    {
        var staging=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var stream=File.Create(staging))
            {
                switch(Path.GetExtension(file).ToLowerInvariant())
                {
                    case ".pdf": Pdf(stream,bitmap);break;
                    case ".docx": Word(stream,bitmap,name);break;
                    default: throw new InvalidDataException("Choose a PDF or Word destination.");
                }
            }
            File.Move(staging,file,true);
        }
        finally {File.Delete(staging);}
    }

    // Single image XObject on a page with the board's aspect ratio. Cross-reference
    // entries use byte offsets, including the binary JPEG stream.
    private static void Pdf(Stream output,BitmapSource bitmap)
    {
        var jpeg=new JpegBitmapEncoder{QualityLevel=96};
        jpeg.Frames.Add(BitmapFrame.Create(bitmap));
        using var data=new MemoryStream();jpeg.Save(data);
        var offsets=new List<long>();
        void Write(string s)=>output.Write(Encoding.ASCII.GetBytes(s));
        void Begin(){offsets.Add(output.Position);Write($"{offsets.Count} 0 obj\n");}
        int w=bitmap.PixelWidth,h=bitmap.PixelHeight;
        var page=FormattableString.Invariant($"{w*.5:0.##} {h*.5:0.##}");
        var draw=FormattableString.Invariant($"q\n{w*.5:0.##} 0 0 {h*.5:0.##} 0 0 cm\n/Board Do\nQ\n");
        Write("%PDF-1.4\n");output.Write([37,226,227,207,211,10]);
        Begin();Write("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
        Begin();Write("<< /Type /Pages /Count 1 /Kids [3 0 R] >>\nendobj\n");
        Begin();Write($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {page}] /Resources << /XObject << /Board 4 0 R >> >> /Contents 5 0 R >>\nendobj\n");
        Begin();Write($"<< /Type /XObject /Subtype /Image /Width {w} /Height {h} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {data.Length} >>\nstream\n");
        data.WriteTo(output);Write("\nendstream\nendobj\n");
        Begin();Write($"<< /Length {draw.Length} >>\nstream\n{draw}endstream\nendobj\n");
        var xref=output.Position;
        Write("xref\n0 6\n0000000000 65535 f \n");
        foreach(var position in offsets)Write($"{position:0000000000} 00000 n \n");
        Write($"trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
    }

    private static void Word(Stream output,BitmapSource bitmap,string name)
    {
        using var zip=new ZipArchive(output,ZipArchiveMode.Create,true);
        void Xml(string path,string xml)
        {
            using var entry=zip.CreateEntry(path).Open();
            XDocument.Parse(xml).Save(entry,SaveOptions.DisableFormatting);
        }
        Xml("[Content_Types].xml","""
            <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
              <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
              <Default Extension="png" ContentType="image/png"/>
              <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
            </Types>
            """);
        const string rel="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        void Relationship(string file,string type,string target)=>Xml(file,$"""
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="{rel}/{type}" Target="{target}"/>
            </Relationships>
            """);
        Relationship("_rels/.rels","officeDocument","word/document.xml");
        Relationship("word/_rels/document.xml.rels","image","media/board.png");
        bool landscape=bitmap.PixelWidth>=bitmap.PixelHeight;
        int w=landscape?15840:12240,h=landscape?12240:15840;
        var factor=Math.Min((w-1440d)/bitmap.PixelWidth,(h-2300d)/bitmap.PixelHeight)*635;
        int cx=(int)(bitmap.PixelWidth*factor),cy=(int)(bitmap.PixelHeight*factor);
        var title=System.Security.SecurityElement.Escape(name);
        Xml("word/document.xml",$"""
            <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main" xmlns:r="{rel}"
                xmlns:wp="http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing"
                xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main"
                xmlns:pic="http://schemas.openxmlformats.org/drawingml/2006/picture">
              <w:body>
                <w:p><w:pPr><w:spacing w:after="180"/></w:pPr><w:r><w:rPr><w:b/><w:sz w:val="34"/></w:rPr><w:t>{title}</w:t></w:r></w:p>
                <w:p><w:pPr><w:spacing w:after="0"/><w:jc w:val="center"/></w:pPr><w:r><w:drawing>
                  <wp:inline distT="0" distB="0" distL="0" distR="0"><wp:extent cx="{cx}" cy="{cy}"/>
                    <wp:docPr id="1" name="Board" descr="{title}"/>
                    <wp:cNvGraphicFramePr><a:graphicFrameLocks noChangeAspect="1"/></wp:cNvGraphicFramePr>
                    <a:graphic><a:graphicData uri="http://schemas.openxmlformats.org/drawingml/2006/picture">
                      <pic:pic><pic:nvPicPr><pic:cNvPr id="1" name="board.png"/><pic:cNvPicPr/></pic:nvPicPr>
                        <pic:blipFill><a:blip r:embed="rId1"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill>
                        <pic:spPr><a:xfrm><a:off x="0" y="0"/><a:ext cx="{cx}" cy="{cy}"/></a:xfrm>
                          <a:prstGeom prst="rect"><a:avLst/></a:prstGeom></pic:spPr>
                      </pic:pic>
                    </a:graphicData></a:graphic>
                  </wp:inline>
                </w:drawing></w:r></w:p>
                <w:sectPr><w:pgSz w:w="{w}" w:h="{h}" w:orient="{(landscape?"landscape":"portrait")}"/>
                  <w:pgMar w:top="720" w:bottom="720" w:left="720" w:right="720" w:header="360" w:footer="360" w:gutter="0"/></w:sectPr>
              </w:body>
            </w:document>
            """);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        using var bytes=new MemoryStream();png.Save(bytes);
        using var image=zip.CreateEntry("word/media/board.png",CompressionLevel.NoCompression).Open();bytes.WriteTo(image);
    }
}
