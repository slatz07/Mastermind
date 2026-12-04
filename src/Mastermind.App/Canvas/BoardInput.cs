using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Mastermind.App;

public sealed partial class BoardSurface
{
    private string gesture="";
    private Vec startWorld,startScreen,startCamera;
    private readonly Dictionary<Guid,Vec> moving=[];
    private HashSet<Guid> originalSelection=[];
    private string? before;
    private Card? target;
    private Pin? dragPin;
    private Box startBounds;
    private bool dragged;
    private Vec Screen(MouseEventArgs e){var p=e.GetPosition(this);return new(p.X,p.Y);}
    private Card? Hit(Vec world,bool groupsOnly=false)
    {
        return cards.Query(new Box(world.X-8/Cam.Zoom,world.Y-8/Cam.Zoom,16/Cam.Zoom,16/Cam.Zoom)).Where(c=>c.Bounds.Pad(4/Cam.Zoom).Contains(world))
            .Where(c=>!groupsOnly || (c.Kind==CardKind.Group&&!c.Collapsed))
            .OrderByDescending(c=>c.Kind!=CardKind.Group||c.Collapsed).ThenByDescending(c=>depth.GetValueOrDefault(c.Id)).ThenByDescending(c=>c.Z).ThenByDescending(c=>order[c.Id]).FirstOrDefault();
    }
    private Pin? HitPin(Card? c,Vec world)=>c==null||c.Collapsed?null:c.Pins.LastOrDefault(p=>Math.Abs(c.X+p.U*c.Width-world.X)<9/Cam.Zoom&&Math.Abs(c.Y+p.V*c.Height-world.Y)<9/Cam.Zoom);
    private ThreadLink? HitThread(Vec world)
    {
        var threshold=8/Cam.Zoom;
        return threads.Query(new Box(world.X-threshold,world.Y-threshold,threshold*2,threshold*2)).LastOrDefault(t=>graph.TryLine(t,out var a,out var b)&&Curve(t,a,b).StrokeContains(PenOf(Brushes.Black,threshold*2),Pt(world)));
    }
    protected override void OnMouseWheel(MouseWheelEventArgs e){base.OnMouseWheel(e);if(Vm==null)return;ZoomAt(Screen(e),Math.Pow(1.16,e.Delta/120d));e.Handled=true;}
    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);if(Vm==null)return;Focus();
        startScreen=Screen(e);pointer=startWorld=Cam.ToWorld(startScreen);startCamera=new(Cam.X,Cam.Y);dragged=false;
        var card=Hit(pointer);var pin=HitPin(card,pointer);
        var edge=card==null||card.Kind==CardKind.Group&&!card.Collapsed?HitThread(pointer):null;
        if(e.ChangedButton==MouseButton.Right)
        {
            if(card==null && edge==null)Select([]);
            if(card!=null && !Selected.Contains(card.Id))Select([card.Id]);
            if(edge!=null){Select([]);SelectedThread=edge;SelectionChanged?.Invoke();}
            if(pin!=null){SelectedPin=pin;SelectionChanged?.Invoke();}
            MenuRequested?.Invoke(pointer);e.Handled=true;return;
        }
        if(e.ChangedButton==MouseButton.Middle || (e.ChangedButton==MouseButton.Left&&(Tool==BoardTool.Hand||Keyboard.IsKeyDown(Key.Space))))
        {gesture="pan";CaptureMouse();Cursor=Cursors.ScrollAll;e.Handled=true;return;}
        if(e.ChangedButton!=MouseButton.Left)return;
        e.Handled=true;
        if(Tool==BoardTool.Pin)
        {
            if(card!=null){var p=new Pin{U=Math.Clamp((pointer.X-card.X)/card.Width,0,1),V=Math.Clamp((pointer.Y-card.Y)/card.Height,0,1)};
                Vm.Edit("Place pushpin",_=>card.Pins.Add(p));Select([card.Id]);SelectedPin=p;SelectionChanged?.Invoke();}return;
        }
        if(Tool==BoardTool.String)
        {
            if(card==null)return;var end=new Endpoint(card.Id,pin?.Id);
            if(pending==null){pending=end;Hint?.Invoke("Choose the other card or pin.");}
            else if(pending.Value!=end){var line=new ThreadLink{From=pending.Value,To=end};Vm.Edit("Connect objects",_=>B.Threads.Add(line));pending=null;Select([]);SelectedThread=line;SelectionChanged?.Invoke();Hint?.Invoke("String connected.");}
            InvalidateVisual();return;
        }
        if(card!=null && Selected.Contains(card.Id) && Math.Abs(pointer.X-card.Bounds.Right)<=9/Cam.Zoom && Math.Abs(pointer.Y-card.Bounds.Bottom)<=9/Cam.Zoom && !card.Collapsed)
        {gesture="resize";target=card;startBounds=card.Bounds;before=Codec.Write(Vm.State);CaptureMouse();return;}
        if(edge!=null && pin==null){Select([]);SelectedThread=edge;SelectionChanged?.Invoke();InvalidateVisual();return;}
        originalSelection=Selected.ToHashSet();bool add=Keyboard.Modifiers.HasFlag(ModifierKeys.Control)||Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        if(card==null)
        {
            if(!add){Select([]);originalSelection.Clear();}gesture="marquee";CaptureMouse();return;
        }
        if(e.ClickCount==2 && pin==null){Select([card.Id]);Activated?.Invoke(card);return;}
        if(add && Selected.Contains(card.Id)){Select(Selected.Where(id=>id!=card.Id).ToArray());return;}
        if(!Selected.Contains(card.Id))Select(add?Selected.Append(card.Id).ToArray():[card.Id]);
        target=card;dragPin=pin;SelectedPin=pin;SelectedThread=null;SelectionChanged?.Invoke();
        gesture=pin==null?"move":"pin";startBounds=card.Bounds;before=Codec.Write(Vm.State);
        moving.Clear();foreach(var id in graph.WithMembers(Selected)){var c=graph.Items[id];moving[id]=new(c.X,c.Y);}
        CaptureMouse();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);if(Vm==null)return;var screen=Screen(e);pointer=Cam.ToWorld(screen);
        if(gesture.Length==0)
        {
            var next=Hit(pointer)?.Id;if(hover!=next||pending!=null){hover=next;InvalidateVisual();}return;
        }
        var delta=pointer-startWorld;dragged|=Math.Abs(screen.X-startScreen.X)+Math.Abs(screen.Y-startScreen.Y)>3;
        if(gesture=="pan"){Cam.X=startCamera.X-(screen.X-startScreen.X)/Cam.Zoom;Cam.Y=startCamera.Y-(screen.Y-startScreen.Y)/Cam.Zoom;CameraUpdated();return;}
        if(!dragged)return;
        if(gesture=="move"&&target!=null)
        {
            var origin=moving[target.Id]+delta;guideX=null;guideY=null;
            if(Vm.State.Settings.Snap && !Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
            {
                origin=new(Math.Round(origin.X/12)*12,Math.Round(origin.Y/12)*12);
                var near=cards.Query(new Box(origin.X-50,origin.Y-50,target.Width+100,target.Height+100).Pad(140));
                foreach(var other in near.Where(c=>!moving.ContainsKey(c.Id)&&c.Kind!=CardKind.Group))
                {
                    if(Math.Abs(origin.X-other.X)<5/Cam.Zoom){origin=new(other.X,origin.Y);guideX=other.X;}
                    if(Math.Abs(origin.Y-other.Y)<5/Cam.Zoom){origin=new(origin.X,other.Y);guideY=other.Y;}
                }
            }
            delta=origin-moving[target.Id];foreach(var (id,old) in moving){var c=graph.Items[id];c.X=old.X+delta.X;c.Y=old.Y+delta.Y;}
        }
        else if(gesture=="resize"&&target!=null)
        { target.Width=Math.Max(104,startBounds.W+delta.X);target.Height=Math.Max(64,startBounds.H+delta.Y); }
        else if(gesture=="pin"&&target!=null&&dragPin!=null)
        {dragPin.U=Math.Clamp((pointer.X-target.X)/target.Width,0,1);dragPin.V=Math.Clamp((pointer.Y-target.Y)/target.Height,0,1);}
        InvalidateVisual();
    }
    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);if(Vm==null||gesture=="")return;
        var mode=gesture;
        if(mode=="marquee" && dragged)
        {
            var bounds=Box.From(startWorld,pointer);Select(cards.Query(bounds).Where(c=>c.Bounds.Intersects(bounds)&&c.Kind!=CardKind.Group).Select(c=>c.Id).Concat(originalSelection).ToArray());
        }
        if(mode=="move"&&dragged&&!Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
        {
            foreach(var id in Selected)
            {
                var c=graph.Items[id];if(c.GroupId.HasValue&&moving.ContainsKey(c.GroupId.Value))continue;
                var parent=cards.Query(new(c.Bounds.Center.X,c.Bounds.Center.Y,1,1)).Where(g=>g.Kind==CardKind.Group&&!g.Collapsed&&!moving.ContainsKey(g.Id)&&g.Bounds.Contains(c.Bounds.Center)).OrderByDescending(g=>depth.GetValueOrDefault(g.Id)).FirstOrDefault();
                graph.SetGroup(c,parent?.Id);
            }
        }
        var old=before;EndGesture();if(old!=null && dragged)Vm.History.Commit(mode,old);else InvalidateVisual();
    }
    private void EndGesture(){gesture="";before=null;moving.Clear();guideX=guideY=null;target=null;dragPin=null;if(IsMouseCaptured)ReleaseMouseCapture();Cursor=Tool==BoardTool.Hand?Cursors.Hand:Tool==BoardTool.Select?Cursors.Arrow:Cursors.Cross;}
    public void CancelGesture()
    {
        if(before!=null&&dragged&&target!=null)
        {
            if(gesture=="move")foreach(var (id,p) in moving){var c=graph.Items[id];c.X=p.X;c.Y=p.Y;}
            if(gesture=="resize"){target.Width=startBounds.W;target.Height=startBounds.H;}
            if(gesture=="pin"&&dragPin!=null){var old=Codec.Read<Workspace>(before).Board.Cards.First(c=>c.Id==target.Id).Pins.First(p=>p.Id==dragPin.Id);dragPin.U=old.U;dragPin.V=old.V;}
        }
        pending=null;EndGesture();InvalidateVisual();
    }
    protected override void OnLostMouseCapture(MouseEventArgs e){base.OnLostMouseCapture(e);if(gesture.Length!=0)CancelGesture();}
    protected override void OnMouseLeave(MouseEventArgs e){base.OnMouseLeave(e);hover=null;InvalidateVisual();}
}
