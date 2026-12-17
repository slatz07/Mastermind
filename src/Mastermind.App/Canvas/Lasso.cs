using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Mastermind.App;

public sealed partial class BoardSurface
{
    private readonly List<Vec> lasso=[];
    private bool lassoAdds;
    private bool IsLasso=>gesture is "rightLasso" or "lasso";

    internal void BeginLasso(Vec at,bool right,bool additive)
    {
        lasso.Clear();lasso.Add(at);
        gesture=right?"rightLasso":"lasso";
        dragged=false;lassoAdds=additive;
        CaptureMouse();
    }

    internal void ExtendLasso(Vec at)
    {
        var delta=at-lasso[^1];
        var threshold=dragged?1.5:Math.Max(4,SystemParameters.MinimumHorizontalDragDistance);
        if((delta.X*delta.X+delta.Y*delta.Y)*Cam.Zoom*Cam.Zoom<threshold*threshold)return;
        lasso.Add(at);dragged=true;Cursor=Cursors.Cross;InvalidateVisual();
    }

    private StreamGeometry LassoPath()
    {
        var shape=new StreamGeometry{FillRule=FillRule.EvenOdd};
        using(var path=shape.Open())
        {
            path.BeginFigure(Pt(lasso[0]),true,true);
            for(int i=1;i<lasso.Count;i++)path.LineTo(Pt(lasso[i]),true,true);
        }
        shape.Freeze();return shape;
    }
    private void DrawLasso(DrawingContext dc)
    {
        if(lasso.Count<2)return;
        var stroke=PenOf(Theme.Get("CanvasAccent"),1.7/Cam.Zoom);
        stroke.DashStyle=DashStyles.Dash;
        dc.DrawGeometry(Theme.Get("CanvasTint"),stroke,LassoPath());
    }

    internal void FinishLasso(Vec at)
    {
        ExtendLasso(at);
        var origin=lasso[0];
        bool menu=gesture=="rightLasso" && !dragged;
        var selection=lassoAdds?Selected.ToHashSet():new HashSet<Guid>();
        if(lasso.Count>=3)
        {
            var path=LassoPath();
            var area=path.Bounds;
            foreach(var c in cards.Query(new(area.X,area.Y,area.Width,area.Height)))
            {
                // Expanded backgrounds shouldn't pull unseen members into the selection.
                if(c.Kind==CardKind.Group && !c.Collapsed)continue;
                if(path.FillContains(Pt(c.Bounds.Center),.05/Cam.Zoom,ToleranceType.Absolute))selection.Add(c.Id);
            }
        }
        EndGesture();InvalidateVisual();
        if(menu){OpenContextAt(origin);return;}
        SetTool(BoardTool.Hand);Select(selection);
    }

    private void OpenContextAt(Vec at)
    {
        var card=Hit(at);
        var pin=HitPin(card,at);
        var edge=pin==null && (card==null || card.Kind==CardKind.Group && !card.Collapsed)?HitThread(at):null;
        if(edge!=null){Select([]);SelectedThread=edge;SelectionChanged?.Invoke();}
        else if(card==null)Select([]);
        else
        {
            if(!Selected.Contains(card.Id) || card.Kind is CardKind.Group or CardKind.Portal or CardKind.NumberBubble or CardKind.Sticky or CardKind.Text or CardKind.Stamp
                || card.Page!=null || SelectedPin!=null || pin!=null)Select([card.Id]);
            if(pin!=null){SelectedPin=pin;SelectionChanged?.Invoke();}
        }
        MenuRequested?.Invoke(at);
    }

    internal static bool GroupFillLocked(Card card,Vec at)
    {
        if(card.Kind!=CardKind.Group || card.Collapsed || card.Opacity<=0)return false;
        // The six-dot grip is an explicit move control. Every other part of the
        // colored surface can be clicked to fit without translating its members.
        return !new Box(card.X+6,card.Y+7,25,30).Contains(at);
    }
}
