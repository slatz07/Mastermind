using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Mastermind.App;

public sealed partial class BoardSurface
{
    private DrawingBrush? PortalPreview(Guid id)
    {
        if(portalPreviews.TryGetValue(id,out var preview))return preview;
        if(Vm.State.Nodes.FirstOrDefault(n=>n.Id==id)?.Board is not Board destination)return null;
        preview=new DrawingBrush(Minimap.DrawOverview(destination)){Stretch=Stretch.Uniform};
        preview.Freeze();
        return portalPreviews[id]=preview;
    }

    internal double DrawTextCard(DrawingContext dc,Card card)
    {
        // Work in the card's original design units. A uniform transform scales
        // the entire layout in both directions without changing saved font sizes.
        bool portal=card.Kind==CardKind.Portal;
        var factor=Math.Min(card.Width/260,card.Height/(portal?76:158));
        var w=card.Width/factor;
        var h=card.Height/factor;
        dc.PushTransform(new MatrixTransform(factor,0,0,factor,card.X,card.Y));
        dc.DrawRoundedRectangle(Theme.Brush(card.Color),null,new Rect(1,9,3,h-18),2,2);
        var width=w-32;
        if(portal && card.TargetBoard is Guid id && PortalPreview(id) is DrawingBrush preview)
        {
            var frame=new Rect(w-68,(h-48)/2,56,48);
            dc.DrawRoundedRectangle(Theme.Get("CanvasPaper"),PenOf(Theme.Get("Line"),1),frame,4,4);
            frame.Inflate(-5,-5);
            dc.DrawRectangle(preview,null,frame);
            width-=64;
        }
        Text(dc,portal?"↗   LINKED BOARD":"¶   TEXT CARD",new(16,10),10,Theme.Get("Accent"),width,16,true);

        var dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        FormattedText Format(string text,double size,bool heading)=>new(text,CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,new Typeface(heading?"Segoe UI Semibold":"Segoe UI"),size,
            card.FontColor is string color?Theme.Brush(color):Theme.Get(heading?"Ink":"Muted"),dpi)
            {Trimming=TextTrimming.None};
        var title=Format(card.Title,card.FontSize??17,true);
        var body=card.Body.Length>0?Format(card.Body,card.TextSize,false):null;
        var top=portal && body!=null?26:32;
        var height=h-top-8;
        double BodyTop()=>title.Height+(portal?4:8);
        double Fit(double scale)
        {
            // Measure complete lines in unscaled coordinates. Reflow can change
            // the line count, so the first height ratio is only a lower bound.
            title.MaxTextWidth=width/scale;
            if(body!=null)body.MaxTextWidth=title.MaxTextWidth;
            var usedHeight=body==null?title.Height:BodyTop()+body.Height;
            var usedWidth=Math.Max(title.Width,body?.Width??0);
            return Math.Min(scale,Math.Min(width/Math.Max(1,usedWidth),height/Math.Max(1,usedHeight)));
        }

        var scale=Fit(1);
        if(scale<1)
        {
            double upper=1;
            for(int i=0;i<8;i++)
            {
                var trial=(scale+upper)/2;
                if(Fit(trial)==trial)scale=trial;
                else upper=trial;
            }
            scale=Fit(scale);
        }
        dc.PushTransform(new MatrixTransform(scale,0,0,scale,16,top));
        dc.DrawText(title,new Point());
        if(body!=null)dc.DrawText(body,new Point(0,BodyTop()));
        dc.Pop();
        dc.Pop();
        return scale*factor;
    }
}
