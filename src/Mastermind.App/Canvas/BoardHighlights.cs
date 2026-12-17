using System.Windows;

namespace Mastermind.App;

public sealed partial class BoardSurface
{
    private HighlightSession? highlighter;

    internal HighlightSession Highlighter(Card card)
    {
        if(highlighter?.Slide==card && highlighter.ImageAsset==card.Asset)return highlighter;
        highlighter?.Stop();
        var session=new HighlightSession(Vm,card,InvalidateVisual);
        highlighter=session;
        session.Changed+=()=>{
            if(session.Active){SetTool(BoardTool.Highlight);Focus();}
            else if(Tool==BoardTool.Highlight)SetTool(BoardTool.Hand);
        };
        return session;
    }
    private void CheckHighlightTarget()
    {
        if(highlighter==null)return;
        if(Selected.Count==1 && Primary==highlighter.Slide && SelectedPin==null && highlighter.ImageAsset==highlighter.Slide.Asset)return;
        highlighter.Stop();highlighter=null;
    }
    internal static Rect SlideFit(Card card)
    {
        var preview=new Rect(card.X+1,card.Y+1,card.Width-2,Math.Max(8,card.Height-37));
        return Images.Fit(preview,card.Aspect>0?card.Aspect:16d/9);
    }
    internal bool TryBeginHighlight(Card? card,Vec at)
    {
        if(card==null || highlighter?.Slide!=card || !highlighter.Active)
        {
            SetTool(BoardTool.Hand);return false;
        }
        highlighter.Begin(Pt(at),SlideFit(card));
        if(highlighter.Dragging){gesture="highlight";CaptureMouse();}
        return true;
    }
    internal void ExtendHighlight(Vec at)
    {
        if(highlighter!=null)highlighter.Extend(Pt(at),SlideFit(highlighter.Slide));
    }
    internal void FinishHighlight(Vec at)
    {
        try {if(highlighter!=null)highlighter.Finish(Pt(at),SlideFit(highlighter.Slide));}
        finally {EndGesture();}
    }
}
