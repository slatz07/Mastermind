using System.IO;
using System.Security.Cryptography;
using Mastermind.App;
using Mastermind.PowerPoint;
using Mastermind.Storage;

namespace Mastermind.DesktopChecks;

internal static class OfficeChecks
{
    public static int Run(string input,string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            var provider=new OfficeRenderer();
            using(var package=new PresentationPackage(input))
                if(!provider.Supports(package))throw new InvalidOperationException("Desktop PowerPoint COM is unavailable in this session.");
            var vault=new AssetVault(Path.Combine(directory,"assets"));
            var service=new ImportService(vault,[provider],Images.Thumbnail);
            var hash=SHA256.HashData(File.ReadAllBytes(input));
            var deck=service.ReadAsync(input).GetAwaiter().GetResult();
            if(deck.Slides.Count==0||deck.Slides[0].Notes.Length==0)throw new InvalidDataException("Office fixture needs a slide with speaker notes.");
            var preview=Images.Read(vault.Resolve(deck.Slides[0].Image));
            if(preview.PixelWidth!=1920||Math.Abs((double)preview.PixelWidth/preview.PixelHeight-deck.Slides[0].Aspect)>.01)throw new InvalidDataException("Incorrect rendered aspect ratio.");
            if(!hash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(input))))throw new InvalidDataException("Source file changed during rendering.");
            Console.WriteLine($"PASS PowerPoint rendered {deck.Slides.Count} slide(s) at {preview.PixelWidth} × {preview.PixelHeight} with notes and preserved source bytes.");
            var exported=Path.Combine(directory,"native-editable.pptx");DeckExporter.Write(exported,deck.Slides.Select(s=>new ExportItem(vault.Resolve(deck.Version),s.Key,s.Notes)).ToList());
            var roundtrip=service.ReadAsync(exported).GetAwaiter().GetResult();
            if(roundtrip.Slides.Count!=deck.Slides.Count)throw new InvalidDataException("Office could not reopen the exported slide sequence.");
            Console.WriteLine("PASS PowerPoint reopened and rendered the editable export.");return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e.ToString());return 1;}
    }
}
