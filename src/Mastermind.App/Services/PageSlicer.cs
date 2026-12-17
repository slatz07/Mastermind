using System.Windows;
using System.Windows.Media.Imaging;

namespace Mastermind.App;

internal static class PageSlicer
{
    // The immutable source and old previews remain in the vault for Undo and Redo.
    public static List<Card> Split(Board board,Card original,IReadOnlyCollection<int> cuts,IAssetVault vault)
    {
        if(original.Page==null || original.Asset==null || !board.Cards.Contains(original))throw new InvalidOperationException("Choose a document slide to slice.");
        var bitmap=Images.Read(vault.Resolve(original.Asset));
        var height=bitmap.PixelHeight;
        if(cuts.Count==0 || cuts.Any(y=>y<=0 || y>=height))throw new ArgumentException("Place a cut inside the page.");
        int[] edges=[0,..cuts.Distinct().Order(),height];
        var parts=new List<Card>();
        double top=original.Y;
        var scale=Math.Min((original.Width-2)/bitmap.PixelWidth,Math.Max(8,original.Height-37)/height);
        var inset=1+(Math.Max(8,original.Height-37)-height*scale)/2;
        var pinParts=new Dictionary<Guid,Guid>();
        for(int i=0;i<edges.Length-1;i++)
        {
            int start=edges[i],end=edges[i+1];
            var crop=new CroppedBitmap(bitmap,new Int32Rect(0,start,bitmap.PixelWidth,end-start));
            var part=Codec.Clone(original);
            if(original.Page.Source.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase))
            {
                var page=original.Page;
                double At(int row)=>page.PdfTop+(page.PdfBottom-page.PdfTop)*row/height;
                part.Page=page with {PdfTop=At(start),PdfBottom=At(end)};
            }
            if(i!=0)part.Id=Guid.NewGuid();
            part.Title=original.Title+" · "+(i+1);
            part.Asset=Images.StorePng(crop,vault);part.Thumbnail=Images.StoreThumbnail(crop,vault);
            part.Aspect=(double)crop.PixelWidth/crop.PixelHeight;
            part.Highlights.Clear();
            foreach(var mark in original.Highlights)
            {
                var regions=new List<Box>();
                foreach(var r in mark.Regions)
                {
                    var first=Math.Max(start,r.Y*height);
                    var last=Math.Min(end,r.Bottom*height);
                    if(last>first)regions.Add(new(r.X,(first-start)/(end-start),r.W,(last-first)/(end-start)));
                }
                if(regions.Count>0)part.Highlights.Add(new(mark.Color,regions));
            }
            part.Height=Math.Max(45,part.Width/part.Aspect+36);
            part.Y=top;top+=part.Height+12;
            part.Pins.Clear();
            foreach(var pin in original.Pins)
            {
                var y=Math.Clamp((pin.V*original.Height-inset)/scale,0,height-.001);
                if(y<start || y>=end)continue;
                var copy=Codec.Clone(pin);
                copy.V=(1+(y-start)/(end-start)*(part.Height-37))/part.Height;
                part.Pins.Add(copy);pinParts.Add(pin.Id,part.Id);
            }
            parts.Add(part);
        }
        var index=board.Cards.IndexOf(original);
        board.Cards.RemoveAt(index);board.Cards.InsertRange(index,parts);
        Endpoint Remap(Endpoint e)=>e.CardId==original.Id && e.PinId is Guid pin?new(pinParts[pin],pin):e;
        foreach(var line in board.Threads){line.From=Remap(line.From);line.To=Remap(line.To);}
        foreach(var path in board.Paths)
            path.Cards=path.Cards.SelectMany(id=>id==original.Id?parts.Select(c=>c.Id):[id]).ToList();
        // Keep the first piece anchored. Leave room for captions even on a dense board.
        var lower=parts.Skip(1).ToArray();
        foreach(var piece in lower)piece.Y+=12;
        SlideImport.Place(board,lower,original.GroupId);
        return parts;
    }
}
