using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace Mastermind.PowerPoint;

public sealed record Relationship(string Id,string Type,string Target,bool External);
public sealed record PackageSlide(string Key,string Part,int Number,string Title,string Notes,string? NotesPart,string? FullFrameImage);
public sealed class PresentationPackage : IDisposable
{
    public static readonly XNamespace P="http://schemas.openxmlformats.org/presentationml/2006/main";
    public static readonly XNamespace A="http://schemas.openxmlformats.org/drawingml/2006/main";
    public static readonly XNamespace R="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    public static readonly XNamespace Rel="http://schemas.openxmlformats.org/package/2006/relationships";
    public static readonly XNamespace Ct="http://schemas.openxmlformats.org/package/2006/content-types";
    private readonly ZipArchive zip;
    private readonly Dictionary<string,ZipArchiveEntry> entries;
    public readonly List<PackageSlide> Slides=[];
    public long Width {get;}
    public long Height {get;}
    public double Aspect=>(double)Width/Height;
    public string MainPart {get;}
    public XDocument Main {get;}
    private readonly Dictionary<string,string> overrides;
    private readonly Dictionary<string,string> defaults;
    public PresentationPackage(string path)
    {
        zip=ZipFile.OpenRead(path);
        try
        {
            if(zip.Entries.Count>100000 || zip.Entries.Sum(e=>e.Length)>8L*1024*1024*1024)throw new InvalidDataException("The presentation exceeds the supported package size.");
            entries=zip.Entries.Where(e=>!e.FullName.EndsWith('/')).ToDictionary(e=>e.FullName,StringComparer.Ordinal);
            var types=Xml("[Content_Types].xml");
            overrides=types.Root!.Elements(Ct+"Override").ToDictionary(e=>((string)e.Attribute("PartName")!).TrimStart('/'),e=>(string)e.Attribute("ContentType")!);
            defaults=types.Root.Elements(Ct+"Default").ToDictionary(e=>(string)e.Attribute("Extension")!,e=>(string)e.Attribute("ContentType")!,StringComparer.OrdinalIgnoreCase);
            MainPart=Relationships("").SingleOrDefault(r=>r.Type.EndsWith("/officeDocument")&&!r.External)?.Target??throw new InvalidDataException("PowerPoint document part is missing.");
            Main=Xml(MainPart);
            var size=Main.Root!.Element(P+"sldSz")??throw new InvalidDataException("Unsupported PowerPoint schema or missing page dimensions.");
            Width=(long)size.Attribute("cx")!;Height=(long)size.Attribute("cy")!;
            if(Width<=0||Height<=0)throw new InvalidDataException("Invalid slide dimensions.");
            var mainRels=Relationships(MainPart).ToDictionary(r=>r.Id);
            foreach(var s in Main.Root.Element(P+"sldIdLst")?.Elements(P+"sldId")??[])
            {
                var target=mainRels[(string)s.Attribute(R+"id")!].Target;var slide=Xml(target);
                var c=slide.Root!.Element(P+"cSld")!;var number=Slides.Count+1;
                var placeholder=c.Descendants(P+"sp").FirstOrDefault(e=>e.Descendants(P+"ph").Any(p=>(string?)p.Attribute("type") is "title" or "ctrTitle"));
                string title=string.Join(" ",placeholder?.Descendants(A+"t").Select(t=>t.Value)??[]);
                if(string.IsNullOrWhiteSpace(title))title=(string?)c.Attribute("name")??"Slide "+number;
                var creation=c.Element(P+"extLst")?.Descendants().FirstOrDefault(e=>e.Name.LocalName=="creationId" && e.Attribute("val")!=null);
                var key=creation==null?"sid:"+s.Attribute("id")!.Value:"cid:"+creation.Attribute("val")!.Value;
                var rels=Relationships(target);
                var notesPart=rels.FirstOrDefault(r=>r.Type.EndsWith("/notesSlide")&&!r.External)?.Target;
                var notesShape=notesPart==null?null:NotesBody(Xml(notesPart));
                var notes=string.Join("\n",notesShape?.Descendants(A+"p").Select(p=>string.Concat(p.Descendants()
                    .Where(e=>e.Name==A+"t"||e.Name==A+"br").Select(e=>e.Name==A+"br"?"\n":e.Value)))??[]);
                Slides.Add(new(key,target,number,title,notes,notesPart,ExactImage(slide,rels)));
            }
            if(Slides.Select(s=>s.Key).Distinct().Count()!=Slides.Count)throw new InvalidDataException("Duplicate source slide identifiers. Save a repaired copy in PowerPoint before importing.");
        }
        catch {zip.Dispose();throw;}
    }
    public static XElement? NotesBody(XDocument doc)=>doc.Descendants(P+"sp").FirstOrDefault(s=>s.Descendants(P+"ph").Any(p=>(string?)p.Attribute("type")=="body"))?.Element(P+"txBody");
    private string? ExactImage(XDocument slide,List<Relationship> rels)
    {
        var tree=slide.Root!.Element(P+"cSld")!.Element(P+"spTree");
        var content=tree?.Elements().Where(e=>e.Name!=P+"nvGrpSpPr" && e.Name!=P+"grpSpPr").ToList();
        if(content?.Count!=1||content[0].Name!=P+"pic"||slide.Descendants(P+"timing").Any())return null;
        var pic=content[0];var fill=pic.Element(P+"blipFill");var blip=fill?.Element(A+"blip");
        var props=pic.Element(P+"spPr");var xf=props?.Element(A+"xfrm");
        if(blip==null||blip.HasElements||xf==null||xf.HasAttributes||fill!.Element(A+"srcRect")?.HasAttributes==true||
           pic.Descendants(P+"cNvPr").Any(e=>(string?)e.Attribute("hidden") is "1" or "true")||
           fill.Element(A+"stretch")?.Element(A+"fillRect") is not XElement frame ||frame.HasAttributes||
           pic.Element(P+"style")!=null||props!.Elements().Any(e=>e.Name!=A+"xfrm"&&e.Name!=A+"prstGeom")||
           (string?)props.Element(A+"prstGeom")?.Attribute("prst")!="rect")return null;
        var off=xf.Element(A+"off");var ext=xf.Element(A+"ext");
        if((long?)off?.Attribute("x")!=0||(long?)off?.Attribute("y")!=0||(long?)ext?.Attribute("cx")!=Width||(long?)ext?.Attribute("cy")!=Height)return null;
        var media=rels.FirstOrDefault(r=>r.Id==(string?)blip.Attribute(R+"embed")&&!r.External);
        // JPEG is opaque, so no master, layout or background can show through.
        if(media==null||ContentType(media.Target)!="image/jpeg")return null;
        using var jpeg=OpenPart(media.Target);
        return SameJpegAspect(jpeg)?media.Target:null;
    }
    private bool SameJpegAspect(Stream data)
    {
        // A full-frame picture can still be stretched by PowerPoint.
        using var reader=new BinaryReader(data);
        int Word()=>(reader.ReadByte()<<8)|reader.ReadByte();
        if(Word()!=0xFFD8)return false;
        try
        {
            while(reader.ReadByte()==0xFF)
            {
                int marker;do{marker=reader.ReadByte();}while(marker==0xFF);
                if(marker is 0xDA or 0xD9)return false;
                if(marker==0x01 || marker is >=0xD0 and <=0xD7)continue;
                int length=Word();if(length<2)return false;
                if(marker is >=0xC0 and <=0xCF && marker is not (0xC4 or 0xC8 or 0xCC))
                {
                    if(length<7)return false;
                    reader.ReadByte();var height=Word();var width=Word();
                    return height>0 && Math.Abs((double)width/height/Aspect-1)<.001;
                }
                if(reader.ReadBytes(length-2).Length!=length-2)return false;
            }
        }
        catch(EndOfStreamException){return false;}
        return false;
    }
    public string ContentType(string part)=>overrides.TryGetValue(part,out var t)?t:defaults[Path.GetExtension(part).TrimStart('.')];
    public Stream OpenPart(string part)=>entries.TryGetValue(part,out var entry)?entry.Open():throw new InvalidDataException("Missing presentation part: "+part);
    public XDocument Xml(string part)
    {
        using var stream=OpenPart(part);using var reader=XmlReader.Create(stream,new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=64L*1024*1024 });
        return XDocument.Load(reader,LoadOptions.PreserveWhitespace);
    }
    public static string RelsName(string part)
    {
        var i=part.LastIndexOf('/');return part[..(i+1)]+"_rels/"+part[(i+1)..]+".rels";
    }
    public List<Relationship> Relationships(string part)
    {
        var name=RelsName(part);if(!entries.ContainsKey(name))return [];
        return Xml(name).Root!.Elements(Rel+"Relationship").Select(e=>
        {
            var external=(string?)e.Attribute("TargetMode")=="External";var target=(string)e.Attribute("Target")!;
            if(!external)
            {
                var origin=new Uri("http://package/"+part);
                var address=new Uri(origin,target);
                if(address.Host!="package"||address.Scheme!="http")throw new InvalidDataException("Invalid internal part reference.");
                target=Uri.UnescapeDataString(address.AbsolutePath.TrimStart('/'));
            }
            return new Relationship((string)e.Attribute("Id")!,(string)e.Attribute("Type")!,target,external);
        }).ToList();
    }
    public void Dispose()=>zip.Dispose();
}
