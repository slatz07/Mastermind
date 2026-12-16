using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Mastermind.App;
using Mastermind.Core;

namespace Mastermind.DesktopChecks;

internal static partial class Program
{
    private static async Task VerifyPdfClarity(MainWindow win,WorkspaceViewModel vm,BoardSurface surface,string root)
    {
        var wide=Images.Fit(new Rect(20,10,200,300),2);
        var tall=Images.Fit(new Rect(20,10,200,300),.5);
        Test(wide==new Rect(20,110,200,100) && tall==new Rect(45,10,150,300),
            "PDF fit centers both page orientations and preserves all edges");
        var file=Path.Combine(AppContext.BaseDirectory,"Samples","Recall-cues.pdf");
        var page=(await DocumentImporter.ReadAsync(file,vm.Vault))[0];
        var attached=new Card{Kind=CardKind.Pdf,Asset=page.Page!.Source};
        var thumb=Images.Read(vm.Vault.Resolve(page.Thumbnail!));
        var ready=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var previews=new PdfPreviewCache(vm.Vault,()=>ready.TrySetResult());
        var attachment=PdfView.From(attached)!.Value;
        previews.BeginFrame();previews.Get(attachment,thumb,1400);
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(10));
        previews.BeginFrame();
        var detailed=previews.Get(attachment,thumb,1400);
        Test(detailed.IsFrozen && detailed.PixelWidth>=1400 && Math.Abs((double)detailed.PixelWidth/detailed.PixelHeight-16d/9)<.01,
            "An enlarged PDF attachment receives a native-resolution page");

        var viewer=new InspectorWindow(win,vm,page){Width=960,Height=610};
        try
        {
            viewer.Show();viewer.UpdateLayout();
            var image=Children<Image>(viewer).First(i=>i.Source is BitmapSource);
            void Command(string label)=>Click(Children<Button>(viewer).First(b=>Equals(b.Content,label)));
            var initial=image.Width;
            viewer.Width+=120;viewer.UpdateLayout();
            Test(image.Width>initial && Math.Abs(image.Width/image.Height-page.Aspect)<.001,"Resizing the PDF viewer refits the whole page");
            for(int n=0;n<6;n++)Command("＋");
            for(int n=0;n<200 && ((BitmapSource)image.Source).PixelWidth<=1680;n++)await Task.Delay(40);
            Test(((BitmapSource)image.Source).PixelWidth>1680,"Zooming in regenerates PDF text and graphics beyond the imported raster");
            Command("Fit preview");viewer.UpdateLayout();
            var scroll=Children<ScrollViewer>(viewer).First(v=>v.Content==image);
            Test(scroll.ScrollableWidth<1 && scroll.ScrollableHeight<1,"Fit preview removes horizontal and vertical cropping after zoom");
            Capture(viewer,Path.Combine(root,"pdf-fit.png"));
        }
        finally {viewer.Close();}

        var board=new Board{Cards=[page]};
        var lower=PageSlicer.Split(board,page,[200],vm.Vault)[1];
        var nested=PageSlicer.Split(board,lower,[450],vm.Vault)[0];
        var slice=PdfView.From(nested)!.Value.Render(vm.Vault,3360)!;
        Test(slice.PixelWidth==3360 && slice.PixelHeight==900 && Math.Abs(nested.Page!.PdfTop-200d/945)<.001,
            "Nested PDF slices retain the same page region at double resolution");
        nested.Page=Codec.Read<Mastermind.Core.DocumentPage>(Codec.Write(new {nested.Page!.Source,nested.Page.Comments}));
        Test(nested.Page.PdfTop==0 && nested.Page.PdfBottom==1,"Loading a pre-0.3 document defaults to the full page");
        var archived=PdfView.From(nested)!.Value.Render(vm.Vault,3360)!;
        Test(archived.PixelWidth==1680 && archived.PixelHeight==450,"Legacy PDF slices use their exact archived crop");
    }
}
