using System.IO.Compression;
using System.Xml.Linq;
using Mastermind.Core;
using Mastermind.PowerPoint;
using Mastermind.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Mastermind.Tests;

[TestClass]
public class PowerPointTests
{
    private static string Sample=>Path.Combine(AppContext.BaseDirectory,"Samples","Working-memory.pptx");
    private sealed class Scratch : IDisposable
    {
        public string Root {get;}=Directory.CreateTempSubdirectory("Mastermind-test-").FullName;
        public void Dispose()=>Directory.Delete(Root,true);
    }
    [TestMethod] public async Task RealPresentationImportsEverySlideWithOriginalPixelsAndNotes()
    {
        using var temp=new Scratch();var vault=new AssetVault(temp.Root);
        var service=new ImportService(vault,[new EmbeddedImageRenderer()],(src,_)=>src);
        var result=await service.ReadAsync(Sample);var w=Workspace.Empty();var src=new DeckSource();
        var added=SlideImport.Apply(w,src,result,w.Board,new(),default);
        Assert.AreEqual(3,added.Count);Assert.AreEqual(16d/9,added[0].Aspect,.0001);Assert.IsTrue(added[0].SpeakerNotes.Contains("sequence"));
        Assert.AreEqual("Working memory",added[0].Title);Assert.IsTrue(new FileInfo(vault.Resolve(added[0].Asset!)).Length>30000);
        var backup=Path.Combine(temp.Root,"test.mindboard");PortableProject.Write(backup,w,vault);
        var restored=PortableProject.Read(backup,new AssetVault(Path.Combine(temp.Root,"restored")));Assert.AreEqual(Codec.Write(w),Codec.Write(restored));
    }
    [TestMethod] public void ReorderRemoveAndAddPreserveSlideIdentityAndAnnotations()
    {
        var w=Workspace.Empty();var source=new DeckSource();
        RenderedSlide S(string id,int n)=>new(id,n,id,"notes",1.5,"full","thumb");
        var first=new DeckResult("deck.pptx","v1",1,[S("a",1),S("b",2),S("c",3)],"test");
        var cards=SlideImport.Apply(w,source,first,w.Board,new(),default);var a=cards[0];var b=cards[1];
        a.X=999;a.Body="mine";a.Pins.Add(new());a.Tags.Add("test");a.EditedNotes="edited";
        var edge=new ThreadLink{From=new(a.Id,a.Pins[0].Id),To=new(b.Id)};w.Board.Threads.Add(edge);
        var second=first with {Version="v2",Slides=[S("c",1),S("a",2),S("d",3)]};
        SlideImport.Apply(w,source,second,w.Board,new(),default,refresh:true);
        Assert.AreEqual(2,a.SlideNumber);Assert.AreEqual(999,a.X);Assert.AreEqual("mine",a.Body);Assert.AreEqual("edited",a.EditedNotes);
        Assert.IsTrue(b.SourceRemoved);Assert.AreEqual("v1",b.SourceVersion);Assert.AreEqual(b.Id,edge.To.CardId);Assert.AreEqual(4,w.Board.Cards.Count);
    }
    [TestMethod] public void EditableExportPreservesNativeTextMixedSourcesNotesAndSequence()
    {
        using var temp=new Scratch();var second=Path.Combine(temp.Root,"second.pptx");File.Copy(Sample,second);
        using(var zip=ZipFile.Open(second,ZipArchiveMode.Update))
        {
            var entry=zip.GetEntry("ppt/slides/slide2.xml")!;
            XDocument xml;using(var input=entry.Open())xml=XDocument.Load(input);
            var p=PresentationPackage.P;var a=PresentationPackage.A;
            xml.Descendants(p+"spTree").First().Add(new XElement(p+"sp",new XElement(p+"nvSpPr",new XElement(p+"cNvPr",new XAttribute("id",12),new XAttribute("name","Editable text")),new XElement(p+"cNvSpPr"),new XElement(p+"nvPr")),new XElement(p+"spPr"),new XElement(p+"txBody",new XElement(a+"bodyPr"),new XElement(a+"lstStyle"),new XElement(a+"p",new XElement(a+"r",new XElement(a+"t","Retained native text"))))));
            entry.Delete();using var output=zip.CreateEntry("ppt/slides/slide2.xml").Open();xml.Save(output);
        }
        byte[] before=File.ReadAllBytes(second);using var pkg=new PresentationPackage(Sample);
        var dest=Path.Combine(temp.Root,"path.pptx");
        DeckExporter.Write(dest,[new(second,pkg.Slides[1].Key,"My revised notes"),new(Sample,pkg.Slides[0].Key),new(Sample,pkg.Slides[0].Key)]);
        using var outputDeck=new PresentationPackage(dest);Assert.AreEqual(3,outputDeck.Slides.Count);
        Assert.AreEqual("Selective attention",outputDeck.Slides[0].Title);Assert.AreEqual("Working memory",outputDeck.Slides[1].Title);
        Assert.AreEqual("My revised notes",outputDeck.Slides[0].Notes);
        Assert.IsTrue(outputDeck.Xml(outputDeck.Slides[0].Part).Descendants(PresentationPackage.A+"t").Any(e=>e.Value=="Retained native text"));
        CollectionAssert.AreEqual(before,File.ReadAllBytes(second));
        Assert.ThrowsException<InvalidOperationException>(()=>DeckExporter.Write(second,[new(second,pkg.Slides[0].Key)]));
    }
    [TestMethod] public async Task FailedOrCancelledImportLeavesSavedWorkspaceIntact()
    {
        using var temp=new Scratch();var vault=new AssetVault(Path.Combine(temp.Root,"assets"));var store=new WorkspaceStore(temp.Root);var w=Workspace.Empty();store.Save(w);
        var importer=new ImportService(vault,[],(p,_)=>p);
        await Assert.ThrowsExceptionAsync<RendererUnavailableException>(()=>importer.ReadAsync(Sample));
        await Assert.ThrowsExceptionAsync<TaskCanceledException>(()=>importer.ReadAsync(Sample,cancel:new CancellationToken(true)));
        Assert.AreEqual(Codec.Write(w),Codec.Write(store.Load()!));
    }
    [TestMethod] public void ConflictingSavesAreRejectedAndKeepTheCommittedRevision()
    {
        using var temp=new Scratch();var first=new WorkspaceStore(temp.Root);var w=Workspace.Empty();first.Save(w);
        var other=new WorkspaceStore(temp.Root);var stale=other.Load()!;w.Active.Name="Committed";first.Save(w);
        stale.Active.Name="Stale";Assert.ThrowsException<IOException>(()=>other.Save(stale));Assert.AreEqual("Committed",new WorkspaceStore(temp.Root).Load()!.Active.Name);
    }

    [TestMethod] public void RefreshUpdatesCopiedSlidesWithoutRefillingSubsetsOrDeletedCards()
    {
        var w=Workspace.Empty();var source=new DeckSource();
        RenderedSlide Slide(string key,int i)=>new(key,i,key,"notes",1.5,"pixels-"+i,"thumb");
        var first=new DeckResult("lecture.pptx","v1",1,[Slide("a",1),Slide("b",2),Slide("c",3)],"test");
        var cards=SlideImport.Apply(w,source,first,w.Board,new(),default);
        var other=new Node{Parent=w.ActiveBoard,Board=new()};w.Nodes.Add(other);
        CardClipboard.Capture(w.Board,[cards[0].Id]).Paste(other.Board,default);
        w.Board.Cards.Remove(cards[1]);cards[0].Title="My title";var copy=other.Board.Cards.Single();
        var next=first with{Version="v2",Slides=[Slide("c",1),Slide("a",2),Slide("b",3),Slide("new",4)]};
        new SourceRefresh(w,source,next).Apply(w,new Dictionary<string,string>());
        CollectionAssert.AreEquivalent(new[]{"a","c","new"},w.Board.Cards.Select(c=>c.SlideKey).ToArray());
        Assert.AreEqual("My title",cards[0].Title);Assert.AreEqual(2,copy.SlideNumber);
        Assert.AreEqual("v2",copy.SourceVersion);Assert.AreEqual(1,other.Board.Cards.Count);
        WorkspaceOps.Validate(w);
    }
    [TestMethod] public void ReusedSlideIdCanBeArchivedOrMatchedWithoutRedirectingAnOldString()
    {
        var first=new DeckResult("lecture.pptx","old",1,[new("sid:256",1,"Previous","",1.5,"old-image","thumb")],"test");
        var next=first with{Version="new",Slides=[new("sid:256",1,"Replacement","",1.5,"new-image","thumb")]};
        foreach(bool accept in new[]{false,true})
        {
            var w=Workspace.Empty();var source=new DeckSource();var old=SlideImport.Apply(w,source,first,w.Board,new(),default).Single();
            var note=new Card{Kind=CardKind.Sticky};w.Board.Cards.Add(note);w.Board.Threads.Add(new(){From=new(old.Id),To=new(note.Id)});
            var changes=new SourceRefresh(w,source,next);Assert.AreEqual(1,changes.Review.Count);
            var mapping=new Dictionary<string,string>();if(accept)mapping["sid:256"]="sid:256";
            changes.Apply(w,mapping);
            new SourceRefresh(w,source,next).Apply(w,new Dictionary<string,string>());
            Assert.AreEqual(!accept,old.SourceDetached);Assert.AreEqual(!accept,old.SourceRemoved);
            Assert.AreEqual(accept?"new-image":"old-image",old.Asset);Assert.AreEqual(accept?2:3,w.Board.Cards.Count);
            Assert.AreEqual(old.Id,w.Board.Threads[0].From.CardId);WorkspaceOps.Validate(w);
        }
    }
    [TestMethod] public void NotesCopyPreservesPresentationPartsAndCreatesMissingNotes()
    {
        using var temp=new Scratch();var source=Path.Combine(temp.Root,"source.pptx");File.Copy(Sample,source);
        using(var zip=ZipFile.Open(source,ZipArchiveMode.Update))
        {
            var rels=zip.GetEntry("ppt/slides/_rels/slide2.xml.rels")!;
            XDocument doc;using(var input=rels.Open())doc=XDocument.Load(input);
            doc.Root!.Elements().Single(e=>((string)e.Attribute("Type")!).EndsWith("/notesSlide")).Remove();
            rels.Delete();using var output=zip.CreateEntry("ppt/slides/_rels/slide2.xml.rels").Open();doc.Save(output);
        }
        using var original=new PresentationPackage(source);
        var notes=new Dictionary<string,string>{{original.Slides[0].Key,"Revised\nnotes"},{original.Slides[1].Key,"First notes for this slide"}};
        var outputFile=Path.Combine(temp.Root,"notes-copy.pptx");
        NotesCopy.Write(outputFile,source,notes,Sample,[]);
        using var result=new PresentationPackage(outputFile);Assert.AreEqual("Revised\nnotes",result.Slides[0].Notes);
        Assert.AreEqual("First notes for this slide",result.Slides[1].Notes);Assert.AreEqual(original.Slides[2].Notes,result.Slides[2].Notes);
        using var before=ZipFile.OpenRead(source);using var after=ZipFile.OpenRead(outputFile);
        foreach(var old in before.Entries.Where(e=>e.FullName!="[Content_Types].xml" && e.FullName!=original.Slides[0].NotesPart && e.FullName!="ppt/slides/_rels/slide2.xml.rels"))
        {
            using var a=old.Open();using var b=after.GetEntry(old.FullName)!.Open();
            CollectionAssert.AreEqual(System.Security.Cryptography.SHA256.HashData(a),System.Security.Cryptography.SHA256.HashData(b),old.FullName);
        }
    }
    [TestMethod] public async Task RestoreRepairsDamagedCachedAssetsAndRejectsCorruptArchivesBeforeImport()
    {
        using var temp=new Scratch();var vault=new AssetVault(Path.Combine(temp.Root,"assets"));
        var deck=await new ImportService(vault,[new EmbeddedImageRenderer()],(p,_)=>p).ReadAsync(Sample);
        var w=Workspace.Empty();SlideImport.Apply(w,new(),deck,w.Board,new(),default);
        var archive=Path.Combine(temp.Root,"backup.mindboard");PortableProject.Write(archive,w,vault);
        var key=deck.Slides[0].Image;var good=File.ReadAllBytes(vault.Resolve(key));File.WriteAllText(vault.Resolve(key),"damaged");
        PortableProject.Read(archive,vault);CollectionAssert.AreEqual(good,File.ReadAllBytes(vault.Resolve(key)));
        using(var zip=ZipFile.Open(archive,ZipArchiveMode.Update))
        {zip.GetEntry("assets/"+deck.Version)!.Delete();using var bad=new StreamWriter(zip.CreateEntry("assets/"+deck.Version).Open());bad.Write("incomplete");}
        var empty=new AssetVault(Path.Combine(temp.Root,"clean"));
        Assert.ThrowsException<InvalidDataException>(()=>PortableProject.Read(archive,empty));
        Assert.IsFalse(Directory.EnumerateFiles(empty.DirectoryPath).Any());
    }
}
