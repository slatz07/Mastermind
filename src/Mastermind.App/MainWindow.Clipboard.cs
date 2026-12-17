using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Mastermind.App;

public partial class MainWindow
{
    [DllImport("user32.dll")]
    private static extern uint GetClipboardSequenceNumber();

    private uint copiedAtSequence;

    internal void PasteClipboard(uint sequence,Func<IDataObject?> read)
    {
        // Board copies stay private. A newer Windows image takes precedence over that selection.
        BitmapSource? image=null;
        if(clipboard==null||sequence!=copiedAtSequence)
        {
            try { if(read() is { } data)image=ClipboardImage.Read(data); }
            catch(ExternalException) { Notice("The clipboard is busy. Try pasting again.");return; }
        }
        if(image==null){Paste(clipboard);return;}

        var scale=Math.Min(320d/image.PixelWidth,320d/image.PixelHeight);
        var width=Math.Max(90,image.PixelWidth*scale+2);
        var height=Math.Max(80,image.PixelHeight*scale+37);
        var center=Surface.Viewport.Center;
        var card=new Card
        {
            Kind=CardKind.Image,Title="Pasted image",FileName="Pasted image.png",Color="#657A80",
            Asset=Images.StorePng(image,vm.Vault),Thumbnail=Images.StoreThumbnail(image,vm.Vault),
            Body=$"{image.PixelWidth} × {image.PixelHeight} px",Width=width,Height=height,
            X=center.X-width/2,Y=center.Y-height/2,Z=NextLayer()
        };
        var owner=Surface.IsolatedGroup;
        vm.Edit("Paste image",w=>{
            w.Board.Cards.Add(card);
            SlideImport.Place(w.Board,[card],owner);
        });
        if(OutlinePanel.IsVisible)ToggleOutline();
        if(owner==null&&Surface.IsIsolated)Surface.Isolate(0);
        if(Surface.Filter.Count>0){Surface.Filter.Clear();Surface.RefreshStyle();ShowTags();}
        Surface.Select([card.Id]);
        if(!Surface.Viewport.Contains(card.Bounds.Center))Surface.Fit(true);
        Surface.Focus();
    }
}
