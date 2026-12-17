using System.IO;
using Mastermind.App;
using Mastermind.Core;
using Mastermind.PowerPoint;
using Windows.Media.Ocr;

namespace Mastermind.DesktopChecks;

internal static partial class Program
{
    private static async Task VerifySlideText(WorkspaceViewModel vm,string root)
    {
        static bool WithinImage(SlideWord item)=>item.Bounds is {X:>=0,Y:>=0,W:>0,H:>0,Right:<=1,Bottom:<=1};
        var vault=vm.Vault;
        var sample=Path.Combine(AppContext.BaseDirectory,"Samples","Recall-cues.pdf");
        var pages=await DocumentImporter.ReadAsync(sample,vault);
        var words=await SlideText.ReadAsync(pages[0],vault);
        Test(words.Select(w=>w.Text).SequenceEqual(["COGNITION","LAB","Cue","What","helped","you","remember?"])
            &&words.All(WithinImage),"PDF words are selectable individually in reading order");
        var cue=words.Single(w=>w.Text=="Cue").Bounds;
        Test(cue.X is >.06 and <.09&&cue.Y is >.34 and <.4&&cue.Bottom is >.47 and <.51,
            "Text geometry uses the displayed page's top-left origin");
        var second=await SlideText.ReadAsync(pages[1],vault);
        Test(second.Any(w=>w.Text=="Recall")&&!second.Any(w=>w.Text=="Cue"),"Text extraction uses the correct PDF page");

        var board=new Board();
        board.Cards.Add(pages[0]);
        var height=Images.Read(vault.Resolve(pages[0].Asset!)).PixelHeight;
        int cut=(int)(height*.55);
        var pieces=PageSlicer.Split(board,pages[0],[cut],vault);
        var upper=await SlideText.ReadAsync(pieces[0],vault);
        var lower=await SlideText.ReadAsync(pieces[1],vault);
        var y=words.Single(w=>w.Text=="What").Bounds.Y;
        Test(upper.Select(w=>w.Text).SequenceEqual(["COGNITION","LAB","Cue"])&&
            lower.Select(w=>w.Text).SequenceEqual(["What","helped","you","remember?"])&&
            Math.Abs(lower[0].Bounds.Y-(y*height-cut)/(height-cut))<.001&&lower.All(WithinImage),
            "Horizontal slices clip and rescale PDF word positions to the visible image");

        if(!OcrEngine.AvailableRecognizerLanguages.Any(l=>l.LanguageTag.StartsWith("en",StringComparison.OrdinalIgnoreCase)))
        {
            Console.WriteLine("English OCR sample checks skipped because no English recognizer is installed.");
            return;
        }
        using var deck=new PresentationPackage(Demo.DeckPath);
        using var jpg=deck.OpenPart(deck.Slides[0].FullFrameImage!);
        var slide=new Card{Kind=CardKind.Slide,Asset=vault.Put(jpg,".jpg")};
        var recognized=await SlideText.ReadAsync(slide,vault);
        Test(recognized.Count>=2&&recognized.All(WithinImage),"Local Windows OCR locates text on the image-only sample deck");

        var txt=Path.Combine(root,"highlight-sample.txt");
        File.WriteAllText(txt,"Highlight this sentence on the page.");
        var page=(await DocumentImporter.ReadAsync(txt,vault))[0];
        var line=await SlideText.ReadAsync(page,vault);
        Test(line.Count>=4&&line[0].Bounds.Y<.1&&line.All(WithinImage),"TXT page words align with the rendered line");
    }
}
