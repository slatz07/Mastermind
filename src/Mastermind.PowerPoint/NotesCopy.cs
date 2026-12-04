using System.IO.Compression;
using System.Xml.Linq;
using static Mastermind.PowerPoint.PresentationPackage;

namespace Mastermind.PowerPoint;

public static class NotesCopy
{
    public static void Write(string destination, string source, IReadOnlyDictionary<string,string> edits,
        string notesTemplate, IEnumerable<string> protectedSources)
    {
        destination = Path.GetFullPath(destination);
        if (protectedSources.Append(source).Append(notesTemplate).Any(p => string.Equals(Path.GetFullPath(p), destination, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Choose a new filename for the presentation copy.");
        var stage = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using var original = new PresentationPackage(source);
            if (edits.Keys.Except(original.Slides.Select(s => s.Key)).Any())
                throw new InvalidDataException("An edited slide is missing from the selected source version.");
            File.Copy(source, stage);
            using (var archive = ZipFile.Open(stage, ZipArchiveMode.Update))
            {
                var changes = new Dictionary<string,XDocument>();
                var used = archive.Entries.Select(e => e.FullName).ToHashSet(StringComparer.OrdinalIgnoreCase);
                XDocument Edit(string part)
                {
                    if (!changes.TryGetValue(part, out var doc))
                        changes[part] = doc = original.Xml(part);
                    return doc;
                }
                string Allocate(string prefix)
                {
                    for (int number = 1; ; number++)
                    {
                        var name = $"{prefix}{number}.xml";
                        if (used.Add(name)) return name;
                    }
                }
                void AddPart(string part, XDocument xml, string type)
                {
                    changes.Add(part, xml);
                    Edit("[Content_Types].xml").Root!.Add(new XElement(Ct+"Override",
                        new XAttribute("PartName", "/"+part), new XAttribute("ContentType", type)));
                }
                string Relate(string part, string kind, string target)
                {
                    var name = RelsName(part);
                    if (!used.Contains(name)) { used.Add(name); changes[name] = new(new XElement(Rel+"Relationships")); }
                    var root = Edit(name).Root!;
                    var ids = root.Elements().Select(e => (string?)e.Attribute("Id")).ToHashSet();
                    var count = 1;
                    while (ids.Contains("mm"+count)) count++;
                    var id = "mm"+count;
                    root.Add(new XElement(Rel+"Relationship", new XAttribute("Id",id),
                        new XAttribute("Type",R.NamespaceName+"/"+kind), new XAttribute("Target","/"+target)));
                    return id;
                }
                var master = original.Relationships(original.MainPart).Find(r => !r.External && r.Type.EndsWith("/notesMaster"))?.Target;
                using var template = new PresentationPackage(notesTemplate);
                var example = template.Slides.First(s => s.NotesPart != null).NotesPart!;
                string Master()
                {
                    if (master != null) return master;
                    var sampleMaster = template.Relationships(example).Single(r => r.Type.EndsWith("/notesMaster")).Target;
                    var sampleTheme = template.Relationships(sampleMaster).Single(r => r.Type.EndsWith("/theme"));
                    var theme = Allocate("ppt/theme/theme");
                    AddPart(theme, template.Xml(sampleTheme.Target), template.ContentType(sampleTheme.Target));
                    master = Allocate("ppt/notesMasters/notesMaster");
                    AddPart(master, template.Xml(sampleMaster), template.ContentType(sampleMaster));
                    Relate(master, "theme", theme);
                    var relation = Relate(original.MainPart, "notesMaster", master);
                    var root = Edit(original.MainPart).Root!;
                    var list = new XElement(P+"notesMasterIdLst",new XElement(P+"notesMasterId",new XAttribute(R+"id",relation)));
                    if (root.Element(P+"sldMasterIdLst") is XElement slides) slides.AddAfterSelf(list);
                    else root.AddFirst(list);
                    return master;
                }
                foreach (var slide in original.Slides.Where(s => edits.ContainsKey(s.Key)))
                {
                    XDocument doc;
                    if (slide.NotesPart != null) doc = Edit(slide.NotesPart);
                    else
                    {
                        var part = Allocate("ppt/notesSlides/notesSlide");
                        AddPart(part, doc = template.Xml(example), template.ContentType(example));
                        Relate(slide.Part, "notesSlide", part);
                        Relate(part, "slide", slide.Part);
                        Relate(part, "notesMaster", Master());
                    }
                    DeckExporter.SetNotes(doc, edits[slide.Key]);
                }
                foreach (var (part, doc) in changes)
                {
                    archive.GetEntry(part)?.Delete();
                    using var output = archive.CreateEntry(part).Open();
                    doc.Save(output, SaveOptions.DisableFormatting);
                }
            }
            using (var verified = new PresentationPackage(stage))
            {
                if (!verified.Slides.Select(s => s.Key).SequenceEqual(original.Slides.Select(s => s.Key)) ||
                    verified.Slides.Any(s => edits.TryGetValue(s.Key, out var note) && s.Notes != note.Replace("\r","")))
                    throw new InvalidDataException("The notes copy could not be verified.");
            }
            File.Move(stage, destination, true);
        }
        finally { File.Delete(stage); }
    }
}
