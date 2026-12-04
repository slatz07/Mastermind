using System.IO.Compression;
using System.Xml.Linq;
using static Mastermind.PowerPoint.PresentationPackage;

namespace Mastermind.PowerPoint;

public sealed record ExportItem(string Package,string SlideKey,string? Notes=null,string? Picture=null,string? Title=null);
public static class DeckExporter
{
    internal static void SetNotes(XDocument doc,string notes)
    {
        var body=NotesBody(doc)??throw new InvalidDataException("This notes page uses a custom placeholder. Choose image-based export to include edited notes.");
        body.Elements(A+"p").Remove();
        foreach(var line in notes.Replace("\r","").Split('\n'))body.Add(new XElement(A+"p",new XElement(A+"r",new XElement(A+"t",line))));
    }

    public static void Write(string destination,IReadOnlyList<ExportItem> path,IEnumerable<string>? protectedFiles=null,string? notesTemplate=null)
    {
        if(path.Count==0)throw new InvalidOperationException("Add a slide to the presentation path.");
        destination=Path.GetFullPath(destination);
        if(path.Select(s=>s.Package).Concat(protectedFiles??[]).Any(p=>Path.GetFullPath(p).Equals(destination,StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Choose a new filename to preserve the original presentation.");
        var tmp=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
        var packages=new Dictionary<string,PresentationPackage>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach(var file in path.Select(s=>s.Package).Distinct(StringComparer.OrdinalIgnoreCase))packages[file]=new(file);
            using(var zip=ZipFile.Open(tmp,ZipArchiveMode.Create))
            {
                var writer=new Writer(zip,packages,notesTemplate);
                writer.Write(path);
            }
            using(var check=new PresentationPackage(tmp))
                if(check.Slides.Count!=path.Count)throw new InvalidDataException("Export verification failed.");
            File.Move(tmp,destination,true);
        }
        finally {foreach(var package in packages.Values)package.Dispose();File.Delete(tmp);}
    }
    private sealed class Writer(ZipArchive zip,Dictionary<string,PresentationPackage> packages,string? notesTemplate)
    {
        private readonly Dictionary<(PresentationPackage,string),string> shared=[];
        private readonly Dictionary<(PresentationPackage,string),string> selected=[];
        private readonly Dictionary<string,string> content=[];
        private readonly Dictionary<string,string> masters=[];
        private string? notesMaster;
        private int serial;
        private uint masterId=2147483648;
        private string? tableStyles;
        private static string Kind(string type)=>type[(type.LastIndexOf('/')+1)..];
        private static XElement Link(string id,string type,string target,bool external=false)=>new(Rel+"Relationship",new XAttribute("Id",id),new XAttribute("Type",type),new XAttribute("Target",external?target:"/"+target),external?new XAttribute("TargetMode","External"):null);
        private void XmlEntry(string name,XNode xml)
        {
            using var stream=zip.CreateEntry(name,CompressionLevel.Fastest).Open();
            using var sw=new StreamWriter(stream,new System.Text.UTF8Encoding(false));sw.Write(xml.ToString(SaveOptions.DisableFormatting));
        }
        private void Rels(string part,IEnumerable<XElement> links)=>XmlEntry(RelsName(part),new XElement(Rel+"Relationships",links));
        private void CopyBytes(string name,Stream bytes,string type)
        {
            using var output=zip.CreateEntry(name,CompressionLevel.Fastest).Open();bytes.CopyTo(output);content[name]=type;
        }
        public void Write(IReadOnlyList<ExportItem> path)
        {
            var ordered=path.Select((item,i)=>
            {
                var pkg=packages[item.Package];
                var slide=pkg.Slides.SingleOrDefault(s=>s.Key==item.SlideKey)??throw new InvalidDataException("A slide is missing from its archived source.");
                var part=$"ppt/slides/slide{i+1}.xml";selected.TryAdd((pkg,slide.Part),part);
                return (item,pkg,slide,part);
            }).ToList();
            var basis=ordered[0].pkg;
            if(ordered.Any(e=>Math.Abs(e.pkg.Aspect-basis.Aspect)>.001||e.pkg.Width!=basis.Width||e.pkg.Height!=basis.Height))
                throw new InvalidOperationException("The decks have different page sizes. Choose image-based export to fit them on one page size.");
            foreach(var e in ordered)WriteSlide(e.pkg,e.slide,e.part,e.item);
            var mainLinks=new List<XElement>();var masterList=new XElement(P+"sldMasterIdLst");
            foreach(var (name,id) in masters)
            {
                mainLinks.Add(Link(id,R.NamespaceName+"/slideMaster",name));masterList.Add(new XElement(P+"sldMasterId",new XAttribute("id",masterId++),new XAttribute(R+"id",id)));
            }
            var root=new XElement(P+"presentation",new XAttribute(XNamespace.Xmlns+"p",P),new XAttribute(XNamespace.Xmlns+"a",A),new XAttribute(XNamespace.Xmlns+"r",R),masterList);
            if(notesMaster!=null)
            {
                mainLinks.Add(Link("notes",R.NamespaceName+"/notesMaster",notesMaster));
                root.Add(new XElement(P+"notesMasterIdLst",new XElement(P+"notesMasterId",new XAttribute(R+"id","notes"))));
            }
            var list=new XElement(P+"sldIdLst");var idx=0;
            foreach(var e in ordered)
            {
                string id="slide"+(++idx);mainLinks.Add(Link(id,R.NamespaceName+"/slide",e.part));list.Add(new XElement(P+"sldId",new XAttribute("id",255+idx),new XAttribute(R+"id",id)));
            }
            root.Add(list,new XElement(basis.Main.Root!.Element(P+"sldSz")!),new XElement(basis.Main.Root!.Element(P+"notesSz")!));
            if(basis.Main.Root.Element(P+"defaultTextStyle") is XElement style)root.Add(new XElement(style));
            foreach(var pkg in ordered.Select(e=>e.pkg).Distinct())
            {
                if(pkg.Main.Root!.Element(P+"embeddedFontLst")!=null)throw new InvalidOperationException("This deck embeds fonts. Use image-based export to preserve their appearance.");
                var tables=pkg.Relationships(pkg.MainPart).FirstOrDefault(r=>Kind(r.Type)=="tableStyles");
                if(tables==null)continue;
                var xml=pkg.Xml(tables.Target).ToString(SaveOptions.DisableFormatting);
                if(tableStyles!=null && tableStyles!=xml)throw new InvalidOperationException("These sources use conflicting custom table styles. Use image-based export for this path.");
                if(tableStyles==null){tableStyles=xml;mainLinks.Add(Link("tables",tables.Type,CopyShared(pkg,tables.Target)));}
            }
            var main="ppt/presentation.xml";content[main]="application/vnd.openxmlformats-officedocument.presentationml.presentation.main+xml";
            XmlEntry(main,root);Rels(main,mainLinks);Rels("",[Link("office",R.NamespaceName+"/officeDocument",main)]);
            XmlEntry("[Content_Types].xml",new XElement(Ct+"Types",
                new XElement(Ct+"Default",new XAttribute("Extension","rels"),new XAttribute("ContentType","application/vnd.openxmlformats-package.relationships+xml")),
                content.Select(kv=>new XElement(Ct+"Override",new XAttribute("PartName","/"+kv.Key),new XAttribute("ContentType",kv.Value)))));
        }
        private void WriteSlide(PresentationPackage pkg,PackageSlide slide,string part,ExportItem item)
        {
            var doc=pkg.Xml(slide.Part);var rels=new List<XElement>();var hasNotes=false;
            // An exported occurrence is a new slide, even if a path deliberately revisits it.
            doc.Root!.Element(P+"cSld")?.Element(P+"extLst")?.Elements().Where(e=>e.Descendants().Any(a=>a.Name.LocalName=="creationId")).Remove();
            if(item.Title!=null)doc.Root!.Element(P+"cSld")!.SetAttributeValue("name",item.Title);
            foreach(var r in pkg.Relationships(slide.Part))
            {
                if(!r.External && Kind(r.Type)=="notesSlide")
                {
                    var n=WriteNotes(pkg,r.Target,part,item.Notes);rels.Add(Link(r.Id,r.Type,n));hasNotes=true;
                }
                else if(!r.External && item.Picture!=null && r.Target==slide.FullFrameImage)
                {
                    var name=$"ppt/media/picture{++serial}.jpg";using var image=File.OpenRead(item.Picture);CopyBytes(name,image,"image/jpeg");rels.Add(Link(r.Id,r.Type,name));
                }
                else rels.Add(CopyLink(pkg,r));
            }
            if(!hasNotes && !string.IsNullOrEmpty(item.Notes))
            {
                if(notesTemplate==null)throw new InvalidOperationException("A notes template is needed to add a new notes page.");
                if(!packages.TryGetValue(notesTemplate,out var template))packages[notesTemplate]=template=new(notesTemplate);
                var n=WriteNotes(template,template.Slides[0].NotesPart!,part,item.Notes);var rid="mmNotes";
                while(rels.Any(r=>(string?)r.Attribute("Id")==rid))rid+="x";rels.Add(Link(rid,R.NamespaceName+"/notesSlide",n));
            }
            content[part]=pkg.ContentType(slide.Part);XmlEntry(part,doc);Rels(part,rels);
        }
        private string WriteNotes(PresentationPackage pkg,string old,string slide,string? notes)
        {
            var part=$"ppt/notesSlides/notesSlide{++serial}.xml";var doc=pkg.Xml(old);
            if(notes!=null)SetNotes(doc,notes);
            var links=pkg.Relationships(old).Select(r=>Kind(r.Type)=="slide"?Link(r.Id,r.Type,slide):CopyLink(pkg,r)).ToList();
            content[part]=pkg.ContentType(old);XmlEntry(part,doc);Rels(part,links);return part;
        }
        private XElement CopyLink(PresentationPackage pkg,Relationship r)
        {
            if(r.External)return Link(r.Id,r.Type,r.Target,true);
            if(Kind(r.Type) is "comments" or "commentAuthors" or "threadedComment" or "vbaProject" or "control" or "activeXControl")
                throw new InvalidOperationException("This slide uses comments, macros or interactive controls that require image-based export.");
            if(Kind(r.Type)=="slide")
            {
                if(!selected.TryGetValue((pkg,r.Target),out var target))throw new InvalidOperationException("A slide links to another slide outside the path. Include the linked slide or use image-based export.");
                return Link(r.Id,r.Type,target);
            }
            if(Kind(r.Type)=="notesMaster"&&notesMaster!=null)return Link(r.Id,r.Type,notesMaster);
            return Link(r.Id,r.Type,CopyShared(pkg,r.Target));
        }
        private string CopyShared(PresentationPackage pkg,string old)
        {
            if(shared.TryGetValue((pkg,old),out var already))return already;
            var type=pkg.ContentType(old);var part=$"ppt/resources/r{++serial}"+Path.GetExtension(old);
            shared[(pkg,old)]=part;
            if(type.EndsWith("notesMaster+xml"))notesMaster=part;
            if(type.EndsWith("slideMaster+xml"))
            {
                masters.Add(part,"master"+(masters.Count+1));
                var doc=pkg.Xml(old);
                foreach(var id in doc.Descendants(P+"sldLayoutId"))id.SetAttributeValue("id",masterId++);
                XmlEntry(part,doc);content[part]=type;
            }
            else {using var raw=pkg.OpenPart(old);CopyBytes(part,raw,type);}
            var links=pkg.Relationships(old).Select(r=>CopyLink(pkg,r)).ToList();
            if(links.Count>0)Rels(part,links);return part;
        }
    }
}
