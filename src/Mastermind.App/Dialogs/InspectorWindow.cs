using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Mastermind.App;
internal sealed class InspectorWindow:Window
{
    private readonly WorkspaceViewModel vm;
    private Card card;
    private sealed class HighlightImage(InspectorWindow viewer):Image
    {
        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if(Source!=null&&viewer.card.Kind==CardKind.Slide)
                HighlightSession.Draw(dc,viewer.card,new Rect(RenderSize),viewer.highlight);
        }
    }
    private readonly HighlightImage image;
    private HighlightSession? highlight;
    private readonly ScrollViewer viewport=new(){HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
        HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,Background=Theme.Get("CanvasPaper"),BorderThickness=new(0),Padding=new(0)};
    private readonly PdfPreviewCache pdfPreviews;
    private BitmapSource? original;
    private readonly StackPanel properties=new(){Margin=new(16)};
    private TextBox speaker=null!,annotation=null!,tags=null!;
    private double zoom=1;
    private Point? drag;private double sx,sy;
    public InspectorWindow(Window owner,WorkspaceViewModel model,Card initial)
    {
        Style=(Style)FindResource(typeof(Window));
        Owner=owner;vm=model;card=initial;Title="Slide inspection";Width=Math.Min(1300,SystemParameters.WorkArea.Width);Height=Math.Min(840,SystemParameters.WorkArea.Height);
        WindowStartupLocation=WindowStartupLocation.CenterOwner;MinWidth=680;MinHeight=410;ShowInTaskbar=false;
        var root=new DockPanel();Content=root;var top=new DockPanel{Margin=new(12,8,12,8)};DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        var tools=new StackPanel{Orientation=Orientation.Horizontal};top.Children.Add(tools);
        void Button(string name,Action action){var b=new Button{Content=name};b.Click+=(_,_)=>{try{action();}catch(Exception e){MessageBox.Show(this,e.Message,"Mastermind");}};tools.Children.Add(b);}
        Button("‹ Previous",()=>Step(-1));Button("Next ›",()=>Step(1));Button("−",()=>SetZoom(zoom/1.25));Button("＋",()=>SetZoom(zoom*1.25));Button("Fit preview",()=>SetZoom(1));Button("Full screen",()=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized);
        Button("Save changes",Save);Button("Close",Close);
        var right=new ScrollViewer{Content=properties,Width=285,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};DockPanel.SetDock(right,Dock.Right);root.Children.Add(right);
        pdfPreviews=new(vm.Vault,()=>SetZoom(zoom));
        image=new(this){Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
        viewport.Content=image;root.Children.Add(viewport);
        DpiChanged+=(_,_)=>SetZoom(zoom);
        Closed+=(_,_)=>{DetachHighlight();pdfPreviews.BeginFrame();};
        viewport.SizeChanged+=(_,_)=>SetZoom(zoom);viewport.PreviewMouseWheel+=(_,e)=>{SetZoom(zoom*Math.Pow(1.15,e.Delta/120d));e.Handled=true;};
        // The image handles text drags first. Other drags bubble to the viewport for panning.
        image.MouseLeftButtonDown+=(_,e)=>{
            if(highlight is not {Active:true} session)return;
            e.Handled=true;
            session.Begin(e.GetPosition(image),new Rect(image.RenderSize));
            if(session.Dragging&&!image.CaptureMouse())session.CancelDrag();
        };
        image.MouseMove+=(_,e)=>{
            if(highlight is {Dragging:true} session)session.Extend(e.GetPosition(image),new Rect(image.RenderSize));
        };
        image.MouseLeftButtonUp+=(_,e)=>{
            if(!image.IsMouseCaptured)return;
            e.Handled=true;
            try {highlight?.Finish(e.GetPosition(image),new Rect(image.RenderSize));}
            finally {image.ReleaseMouseCapture();}
        };
        image.LostMouseCapture+=(_,_)=>highlight?.CancelDrag();
        viewport.MouseLeftButtonDown+=(_,e)=>{drag=e.GetPosition(viewport);sx=viewport.HorizontalOffset;sy=viewport.VerticalOffset;viewport.CaptureMouse();};
        viewport.PreviewMouseMove+=(_,e)=>{if(drag is Point p){var current=e.GetPosition(viewport);viewport.ScrollToHorizontalOffset(sx+p.X-current.X);viewport.ScrollToVerticalOffset(sy+p.Y-current.Y);}};
        viewport.PreviewMouseLeftButtonUp+=(_,_)=>{if(drag!=null)viewport.ReleaseMouseCapture();};
        viewport.LostMouseCapture+=(_,_)=>drag=null;
        Closing+=(_,e)=>{if(!ResolveChanges())e.Cancel=true;};
        PreviewKeyDown+=(_,e)=>{
            if(e.Key!=Key.Escape)return;
            e.Handled=true;
            if(highlight is {Active:true} session)session.Stop();
            else Close();
        };
        ShowCard();
    }
    private void HighlightChanged()
    {
        var active=highlight?.Active==true;
        image.Cursor=active?Cursors.IBeam:null;
        if(!active&&image.IsMouseCaptured)image.ReleaseMouseCapture();
    }
    private void DetachHighlight()
    {
        if(highlight==null)return;
        highlight.Stop();
        highlight.Changed-=HighlightChanged;
        highlight=null;
    }
    private bool ResolveChanges()
    {
        if(speaker.Text==(card.EditedNotes??card.SpeakerNotes)&&annotation.Text==card.Body&&tags.Text==string.Join(", ",card.Tags))return true;
        var result=MessageBox.Show(this,"Save your changes to this card?","Mastermind",MessageBoxButton.YesNoCancel);if(result==MessageBoxResult.Yes)Save();return result!=MessageBoxResult.Cancel;
    }
    private void Save()
    {
        vm.Edit("Edit slide notes",_=>{card.EditedNotes=speaker.Text==card.SpeakerNotes?null:speaker.Text;card.Body=annotation.Text;card.Tags=WorkspaceOps.ParseTags(tags.Text).ToList();});
    }
    private void Step(int direction)
    {
        var slides=vm.Board.Cards.Where(c=>c.Kind==card.Kind&&c.SourceId==card.SourceId && c.Page?.Source==card.Page?.Source).OrderBy(c=>c.SlideNumber).ToList();
        var i=slides.IndexOf(card)+direction;if(i<0||i>=slides.Count||!ResolveChanges())return;card=slides[i];ShowCard();
    }
    private void SetZoom(double value)
    {
        zoom=Math.Clamp(value,.25,5);
        pdfPreviews.BeginFrame();
        if(original==null || viewport.ActualWidth<1 || viewport.ActualHeight<1)return;
        var fit=Images.Fit(new Rect(viewport.RenderSize),(double)original.PixelWidth/original.PixelHeight);
        image.Width=fit.Width*zoom;image.Height=fit.Height*zoom;
        var pixels=image.Width*VisualTreeHelper.GetDpi(image).DpiScaleX;
        image.Source=PdfView.From(card) is PdfView page?pdfPreviews.Get(page,original,pixels):original;
    }
    private void ShowCard()
    {
        DetachHighlight();
        Title=card.Title+" — Mastermind";properties.Children.Clear();image.Source=original=null;
        if(card.Asset!=null&&File.Exists(vm.Vault.Resolve(card.Asset)))image.Source=original=Images.Read(vm.Vault.Resolve(card.Asset));
        else properties.Children.Add(new TextBlock{Text="The managed image is missing. Refresh the source presentation to restore it.",TextWrapping=TextWrapping.Wrap});
        properties.Children.Add(new TextBlock{Text=card.Title,FontSize=22,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
        var src=vm.State.Sources.FirstOrDefault(s=>s.Id==card.SourceId);properties.Children.Add(EditorDialog.Caption(src==null?card.FileName??"Image":Path.GetFileName(src.Path)+"  ·  Slide "+card.SlideNumber));
        if(card.Kind==CardKind.Slide&&original!=null)
        {
            highlight=new HighlightSession(vm,card,image.InvalidateVisual);
            highlight.Changed+=HighlightChanged;
            properties.Children.Add(highlight.Controls());
        }
        if(card.Page is DocumentPage page)
        {
            if(page.Comments.Length>0)properties.Children.Add(EditorDialog.Caption("Page comments"));
            foreach(var comment in page.Comments)properties.Children.Add(new TextBlock{Text=comment,Foreground=Theme.Get("StaticInk"),TextWrapping=TextWrapping.Wrap,Margin=new(0,4,0,8)});
        }
        else
        {
            properties.Children.Add(EditorDialog.Caption("Original speaker notes"));properties.Children.Add(new TextBlock{Text=card.SpeakerNotes.Length>0?card.SpeakerNotes:"No source notes.",Foreground=Theme.Get("StaticInk"),TextWrapping=TextWrapping.Wrap});
        }
        TextBox Box(string label,string value,bool multi){properties.Children.Add(EditorDialog.Caption(label));var b=EditorDialog.Input(value,multi);properties.Children.Add(b);return b;}
        speaker=Box("Speaker notes for export",card.EditedNotes??card.SpeakerNotes,true);annotation=Box("Workspace annotations",card.Body,true);tags=Box("Tags",string.Join(", ",card.Tags),false);
        var graph=new BoardGraph(vm.Board);var related=graph.Connected([card.Id],1);related.Remove(card.Id);properties.Children.Add(EditorDialog.Caption("Connected objects"));
        foreach(var id in related)properties.Children.Add(new TextBlock{Text=graph.Items[id].Title,TextWrapping=TextWrapping.Wrap});
        if(card.Kind==CardKind.Slide&&card.SourceVersion!=null)
        {
            var b=new Button{Content="Save presentation copy with notes…",Margin=new(0,12,0,0)};properties.Children.Add(b);
            b.Click+=(_,_)=>{try{Save();var d=new Microsoft.Win32.SaveFileDialog{Filter="PowerPoint presentation|*.pptx",FileName=Path.GetFileNameWithoutExtension(src?.Path??"Presentation")+"-notes.pptx"};if(d.ShowDialog(this)!=true)return;
                var file=vm.Vault.Resolve(card.SourceVersion);
                var changes=vm.Board.Cards.Where(c=>c.SourceVersion==card.SourceVersion&&c.EditedNotes!=null).GroupBy(c=>c.SlideKey!).ToDictionary(g=>g.Key,g=>g.Last().EditedNotes!);
                if(card.EditedNotes!=null)changes[card.SlideKey!]=card.EditedNotes;
                NotesCopy.Write(d.FileName,file,changes,Demo.DeckPath,vm.State.Sources.Select(s=>s.Path));
            }catch(Exception ex){MessageBox.Show(this,ex.Message,"Mastermind");}};
        }
        SetZoom(1);
    }
}
