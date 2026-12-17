using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Mastermind.App;
using Mastermind.Core;

namespace Mastermind.DesktopChecks;

internal static partial class Program
{
    private static void VerifyClipboard(MainWindow win,WorkspaceViewModel vm,BoardSurface surface)
    {
        // Only in-memory data objects and simulated clipboard sequence numbers are used here.
        var workspace=Workspace.Empty("Clipboard check");
        var note=new Card{Kind=CardKind.Sticky,Title="Internal copy"};
        workspace.Board.Cards.Add(note);
        vm.Replace(workspace);
        var pixels=BitmapSource.Create(2,1,96,96,PixelFormats.Bgra32,null,new byte[]{0,0,255,255,0,0,0,0},8);
        var fallback=BitmapSource.Create(1,1,96,96,PixelFormats.Bgr24,null,new byte[]{0,255,0},3);
        using var png=new MemoryStream();
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(pixels));
        encoder.Save(png);
        var browser=new DataObject();
        browser.SetText("https://example.invalid/preview.png");
        browser.SetData(DataFormats.Html,"<img src='https://example.invalid/preview.png'>");
        browser.SetImage(fallback);
        browser.SetData("PNG",png,false);

        surface.Select([note.Id]);
        win.Copy(10);
        win.PasteClipboard(10,()=>throw new Exception("A fresh card copy should not read the system clipboard"));
        Test(vm.Board.Cards.Count==2&&surface.Primary is {Kind:CardKind.Sticky} copy&&copy.Id!=note.Id&&copy.Title==note.Title,
            "Internal copy and paste wins over older clipboard images");
        vm.History.Undo();
        win.PasteClipboard(11,()=>browser);
        var image=surface.Primary!;
        Test(vm.Board.Cards.Count==2&&image.Kind==CardKind.Image&&image.FileName=="Pasted image.png"&&
            image.Link==null&&File.Exists(vm.Vault.Resolve(image.Thumbnail!)),
            "New browser image takes precedence over stale cards, HTML and URLs, and creates a selected local attachment");
        var saved=Images.Read(vm.Vault.Resolve(image.Asset!));
        var actual=new byte[8];
        new FormatConvertedBitmap(saved,PixelFormats.Bgra32,null,0).CopyPixels(actual,8,0);
        Test(saved.PixelWidth==2&&saved.PixelHeight==1&&actual[2]==255&&actual[7]==0,
            "PNG paste preserves original dimensions and transparency over the bitmap fallback");
        vm.History.Undo();
        Test(vm.Board.Cards.Count==1,"Image paste undoes in a single step");
        vm.History.Redo();
        Test(vm.Board.Cards.Single(c=>c.Id==image.Id).Asset==image.Asset,"Redo restores the local image");

        var mime=new DataObject();
        mime.SetData("image/png",png.ToArray(),false);
        Test(ClipboardImage.Read(mime)?.PixelWidth==2,"Browser MIME PNG bytes decode directly");
        using var jpeg=new MemoryStream();
        var jpegEncoder=new JpegBitmapEncoder();
        jpegEncoder.Frames.Add(BitmapFrame.Create(fallback));jpegEncoder.Save(jpeg);
        var photo=new DataObject();
        photo.SetData("image/jpeg",jpeg.ToArray(),false);
        Test(ClipboardImage.Read(photo)?.PixelWidth==1,"Browser JPEG bytes decode without a bitmap fallback");
        var bitmap=new DataObject();
        bitmap.SetData("PNG",new byte[]{1,2,3},false);
        bitmap.SetImage(fallback);
        Test(ClipboardImage.Read(bitmap)?.PixelWidth==1,"Malformed PNG falls back to a WPF bitmap");
        using var bmp=new MemoryStream();
        var bmpEncoder=new BmpBitmapEncoder();
        bmpEncoder.Frames.Add(BitmapFrame.Create(fallback));
        bmpEncoder.Save(bmp);
        var dib=new DataObject();
        dib.SetData(DataFormats.Dib,new MemoryStream(bmp.ToArray()[14..]),false);
        Test(ClipboardImage.Read(dib)?.PixelWidth==1,"Raw Windows DIB images paste without a bitmap file header");
        var text=new DataObject();
        text.SetText("https://example.invalid/only-a-link.png");
        win.PasteClipboard(12,()=>text);
        Test(surface.Primary?.Kind==CardKind.Sticky,"URL-only data does not replace the private board clipboard");
    }
}
