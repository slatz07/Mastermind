using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace Mastermind.App;

public partial class MainWindow
{
    private void ShowImported(List<Card> added)
    {
        if(OutlinePanel.IsVisible)ToggleOutline();
        Surface.RevealImports(added);Surface.Focus();ShowTags();
    }

    private async Task ImportDocument(bool text)
    {
        var picker=new OpenFileDialog{Title=text?"Import TXT":"Import PDF or DOCX",
            Filter=text?"Plain text|*.txt":"PDF or Word documents|*.pdf;*.docx"};
        if(picker.ShowDialog(this)!=true)return;
        var pages=await ProgressTask("Importing document",(progress,token)=>DocumentImporter.ReadAsync(picker.FileName,vm.Vault,progress,token));
        AddPages(pages);
        Notice($"{pages.Count} slide(s) imported. Right-click a page to slice it.");
        await vm.FlushAsync();
    }

    internal void AddPages(List<Card> pages)
    {
        var group=Surface.Primary?.Kind==CardKind.Group?Surface.Primary:null;
        var layout=new ImportLayout(Width:290);
        var origin=group==null?DropPoint:new Vec(group.X+24,group.Y+Math.Max(55,group.TextSize*1.5+24));
        var height=pages.Max(c=>c.Height);
        vm.Edit("Import document",w=>{
            var layer=NextLayer();
            for(int i=0;i<pages.Count;i++)
            {
                var pos=SlideImport.Position(i,layout,origin,height);
                pages[i].X=pos.X;pages[i].Y=pos.Y;pages[i].Z=layer++;
            }
            w.Board.Cards.AddRange(pages);
            SlideImport.Place(w.Board,pages,group?.Id);
        });
        ShowImported(pages);
    }

    private void Slice(Card page)
    {
        if(page.Page==null || page.Asset==null)return;
        var image=Images.Read(vm.Vault.Resolve(page.Asset));
        var dialog=new EditorDialog(this,"Slice","Click the page to add a horizontal cut. Click a line again to remove it.",Math.Min(810,SystemParameters.WorkArea.Width-50));
        var cuts=new SortedSet<int>();
        var info=new TextBlock{Text=page.Title,Margin=new(0,5,0,8),TextTrimming=TextTrimming.CharacterEllipsis};
        dialog.Fields.Children.Add(info);
        var canvas=new Canvas{Width=image.PixelWidth,Height=image.PixelHeight,Cursor=Cursors.Cross,
            Background=new ImageBrush(image){Stretch=Stretch.Fill}};
        double DisplayScale()=>Math.Max(.01,Math.Min((dialog.Width-94)/image.PixelWidth,(dialog.MaxHeight-270)/image.PixelHeight));
        var zoom=new Viewbox{Child=canvas,Height=image.PixelHeight*DisplayScale(),Stretch=Stretch.Uniform};
        dialog.Fields.Children.Add(zoom);
        var preview=new Line{Stroke=Brushes.DodgerBlue,StrokeDashArray=new DoubleCollection{5,3},X2=image.PixelWidth,
            StrokeThickness=2/DisplayScale(),IsHitTestVisible=false,Visibility=Visibility.Hidden};
        void Redraw()
        {
            canvas.Children.Clear();
            foreach(var y in cuts)
            {
                foreach(var (brush,width) in new[]{(Brushes.White,4),(Brushes.Crimson,2)})
                    canvas.Children.Add(new Line{X2=image.PixelWidth,Y1=y,Y2=y,Stroke=brush,StrokeThickness=width/DisplayScale(),IsHitTestVisible=false});
            }
            canvas.Children.Add(preview);info.Text=cuts.Count==0?page.Title:$"{page.Title}     ·     {cuts.Count+1} slides";
        }
        canvas.MouseMove+=(_,e)=>{preview.Y1=preview.Y2=e.GetPosition(canvas).Y;preview.Visibility=Visibility.Visible;};
        canvas.MouseLeave+=(_,_)=>preview.Visibility=Visibility.Hidden;
        canvas.MouseLeftButtonDown+=(_,e)=>{
            int y=(int)Math.Round(e.GetPosition(canvas).Y);
            int close=cuts.FirstOrDefault(at=>Math.Abs(at-y)*DisplayScale()<6);
            if(close>0)cuts.Remove(close);else if(y>0 && y<image.PixelHeight)cuts.Add(y);
            Redraw();
        };
        var tools=new WrapPanel{Margin=new(0,8,0,0)};dialog.Fields.Children.Add(tools);
        var clear=new Button{Content="Clear cuts"};clear.Click+=(_,_)=>{cuts.Clear();Redraw();};tools.Children.Add(clear);
        var enlarge=new CheckBox{Content="Zoom to page width",Margin=new(12,8,0,0)};tools.Children.Add(enlarge);
        enlarge.Click+=(_,_)=>zoom.Height=enlarge.IsChecked==true?image.PixelHeight*(dialog.ActualWidth-94)/image.PixelWidth:image.PixelHeight*DisplayScale();
        Redraw();
        dialog.Validate(()=>cuts.Count==0?"Add a cut inside the page.":null);
        if(!dialog.Ask("Slice"))return;
        List<Card> parts=[];
        vm.Edit("Slice page",w=>parts=PageSlicer.Split(w.Board,page,cuts,vm.Vault));
        Surface.Select(parts.Select(c=>c.Id));Surface.Fit(true);
    }
}
