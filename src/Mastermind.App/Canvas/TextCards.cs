using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Mastermind.App;

public sealed partial class BoardSurface
{
    internal double DrawTextCard(DrawingContext dc,Card card)
    {
        // Shrink proportionally below the initial card size. The saved font remains
        // the maximum, so growing a card or undoing a resize restores the text.
        var r=RectOf(card.Bounds);
        var maximum=Math.Min(1,Math.Min(r.Width/260,r.Height/158));
        var inset=Math.Max(6,16*maximum);
        var width=r.Width-2*inset;
        var height=r.Height-40*maximum;
        dc.DrawRoundedRectangle(Theme.Brush(card.Color),null,new Rect(r.X+1,r.Y+9,3,r.Height-18),2,2);
        Text(dc,"¶   TEXT CARD",new(r.X+inset,r.Y+10*maximum),10*maximum,Theme.Get("Accent"),width,16*maximum,true);

        var dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        FormattedText Format(string text,double size,bool heading)=>new(text,CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,new Typeface(heading?"Segoe UI Semibold":"Segoe UI"),size,
            card.FontColor is string color?Theme.Brush(color):Theme.Get(heading?"Ink":"Muted"),dpi)
            {Trimming=TextTrimming.None};
        var title=Format(card.Title,card.FontSize??17,true);
        var body=card.Body.Length>0?Format(card.Body,card.TextSize,false):null;
        double BodyTop()=>title.Height+8;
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

        var scale=Fit(maximum);
        if(scale<maximum)
        {
            var upper=maximum;
            for(int i=0;i<8;i++)
            {
                var trial=(scale+upper)/2;
                if(Fit(trial)==trial)scale=trial;
                else upper=trial;
            }
            scale=Fit(scale);
        }
        dc.PushTransform(new MatrixTransform(scale,0,0,scale,r.X+inset,r.Y+32*maximum));
        dc.DrawText(title,new Point());
        if(body!=null)dc.DrawText(body,new Point(0,BodyTop()));
        dc.Pop();
        return scale;
    }
}
