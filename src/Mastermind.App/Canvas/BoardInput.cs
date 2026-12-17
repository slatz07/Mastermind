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
    private Guid? clickedGroup;
    public event Action<Card>? NumberEditRequested;
    private Vec Screen(MouseEventArgs e){var p=e.GetPosition(this);return new(p.X,p.Y);}
    internal Card? Hit(Vec world,bool groupsOnly=false)
    {
        return cards.Query(new Box(world.X-8/Cam.Zoom,world.Y-8/Cam.Zoom,16/Cam.Zoom,16/Cam.Zoom))
            .Where(c=>c.Bounds.Pad(4/Cam.Zoom).Contains(world) || c.Kind==CardKind.Stamp && Selected.Contains(c.Id) && HitStampHandle(c.Bounds,world))
            .Where(c=>!groupsOnly || (c.Kind==CardKind.Group&&!c.Collapsed))
            .OrderByDescending(c=>c.Kind!=CardKind.Group||c.Collapsed)
            .ThenByDescending(c=>c.Kind==CardKind.Group&&!c.Collapsed?depth.GetValueOrDefault(c.Id):0)
            .ThenByDescending(c=>c.Z).ThenByDescending(c=>order[c.Id]).FirstOrDefault();
    }
    private Pin? HitPin(Card? c,Vec world)=>c==null||c.Collapsed?null:c.Pins.LastOrDefault(p=>Math.Abs(c.X+p.U*c.Width-world.X)<9/Cam.Zoom&&Math.Abs(c.Y+p.V*c.Height-world.Y)<9/Cam.Zoom);
    private ThreadLink? HitThread(Vec world)
    {
        var threshold=8/Cam.Zoom;
        return threads.Query(new Box(world.X-threshold,world.Y-threshold,threshold*2,threshold*2)).LastOrDefault(t=>graph.TryLine(t,out var a,out var b)&&Route(t,a,b).StrokeContains(PenOf(Brushes.Black,threshold*2),Pt(world)));
    }
    private ThreadLink NewLine()
    {
        if(Tool!=BoardTool.Connection)return new();
        return new(){IsConnection=true,Shape=ConnectionShape,Orientation=Orientation,
            Direction=ConnectionShape==StringShape.Straight?Direction.Forward:Direction.Undirected};
    }
    internal void PlaceBubble(Vec at)
    {
        var group=Hit(at,true)??(IsolatedGroup is Guid root?graph.Items[root]:null);
        var bubble=new Card{Kind=CardKind.NumberBubble,Title=B.NextBubble.ToString(),Width=46,Height=46,
            X=at.X-23,Y=at.Y-23,GroupId=group?.Id,Z=B.Cards.Select(c=>c.Z).DefaultIfEmpty().Max()+1};
        Vm.Edit("Place number bubble",_=>{B.Cards.Add(bubble);B.NextBubble++;});
        Select([bubble.Id]);
    }
    internal void Connect(Endpoint end)
    {
        if(pending==null){pending=end;Hint?.Invoke("Choose the other card or pin.");}
        else if(pending.Value!=end)
        {
            var line=NewLine();line.From=pending.Value;line.To=end;
            Vm.Edit("Connect objects",_=>B.Threads.Add(line));
            SetTool(BoardTool.Hand);Select([]);SelectedThread=line;SelectionChanged?.Invoke();Hint?.Invoke("Connected.");
        }
        InvalidateVisual();
    }
    protected override void OnMouseWheel(MouseWheelEventArgs e){base.OnMouseWheel(e);if(Vm==null)return;if(!IsLasso && gesture!="highlight")ZoomAt(Screen(e),Math.Pow(1.16,e.Delta/120d));e.Handled=true;}
    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);if(Vm==null)return;Focus();StopFit();
        if(gesture!=""){e.Handled=true;return;}
        startScreen=Screen(e);pointer=startWorld=Cam.ToWorld(startScreen);startCamera=new(Cam.X,Cam.Y);dragged=false;
        if(e.ChangedButton==MouseButton.Right || e.ChangedButton==MouseButton.Left && Tool==BoardTool.Lasso && !Keyboard.IsKeyDown(Key.Space))
        {
            clickedGroup=null;
            BeginLasso(pointer,e.ChangedButton==MouseButton.Right,(Keyboard.Modifiers&(ModifierKeys.Control|ModifierKeys.Shift))!=0);
            e.Handled=true;return;
        }
        var card=Hit(pointer);
        // A group can move under the pointer as the camera starts fitting it.
        if(e.ClickCount==2 && e.ChangedButton==MouseButton.Left && clickedGroup is Guid groupId && graph.Items.TryGetValue(groupId,out var previous))card=previous;
        clickedGroup=null;
        var pin=HitPin(card,pointer);
        var edge=card==null||card.Kind==CardKind.Group&&!card.Collapsed?HitThread(pointer):null;
        if(e.ChangedButton==MouseButton.Middle || (e.ChangedButton==MouseButton.Left&&(Tool==BoardTool.Hand && card==null && edge==null || Keyboard.IsKeyDown(Key.Space))))
        {gesture="pan";CaptureMouse();Cursor=Cursors.ScrollAll;e.Handled=true;return;}
        if(e.ChangedButton!=MouseButton.Left)return;
        e.Handled=true;
        if(Tool==BoardTool.Highlight && TryBeginHighlight(card,pointer))return;
        if(Tool==BoardTool.Stamp){PlaceStamp(pointer);return;}
        if(Tool==BoardTool.NumberBubble){PlaceBubble(pointer);return;}
        if(Tool==BoardTool.Pin)
        {
            if(card!=null){var p=new Pin{U=Math.Clamp((pointer.X-card.X)/card.Width,0,1),V=Math.Clamp((pointer.Y-card.Y)/card.Height,0,1)};
                Vm.Edit("Place pushpin",_=>card.Pins.Add(p));Select([card.Id]);SelectedPin=p;SelectionChanged?.Invoke();}
            SetTool(BoardTool.Hand);return;
        }
        if(Tool is BoardTool.String or BoardTool.Connection)
        {
            if(card!=null)Connect(new(card.Id,pin?.Id));else SetTool(BoardTool.Hand);
            return;
        }
        if(card!=null && Selected.Contains(card.Id) && !card.Collapsed && (card.Kind==CardKind.Stamp
            ? HitStampHandle(card.Bounds,pointer)
            : Math.Abs(pointer.X-card.Bounds.Right)<=9/Cam.Zoom && Math.Abs(pointer.Y-card.Bounds.Bottom)<=9/Cam.Zoom))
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
        if(pin==null && GroupFillLocked(card,pointer))
        {
            gesture="groupFill";CaptureMouse();return;
        }
        gesture=pin==null?"move":"pin";startBounds=card.Bounds;before=Codec.Write(Vm.State);
        moving.Clear();foreach(var id in graph.WithMembers(Selected)){var c=graph.Items[id];moving[id]=new(c.X,c.Y);}
        CaptureMouse();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);if(Vm==null)return;var screen=Screen(e);pointer=Cam.ToWorld(screen);
        if(IsLasso){ExtendLasso(pointer);e.Handled=true;return;}
        if(gesture=="highlight"){ExtendHighlight(pointer);e.Handled=true;return;}
        if(gesture.Length==0)
        {
            var over=Hit(pointer);
            if(Tool is BoardTool.Hand or BoardTool.Select)
            {
                if(over?.Kind==CardKind.Stamp && Selected.Contains(over.Id) && HitStampHandle(over.Bounds,pointer))
                    Cursor=(pointer.X<over.Bounds.Center.X)==(pointer.Y<over.Bounds.Center.Y)?Cursors.SizeNWSE:Cursors.SizeNESW;
                else if(over is {Kind:CardKind.Group,Collapsed:false,Opacity:>0})
                    Cursor=GroupFillLocked(over,pointer)?Cursors.Arrow:Cursors.SizeAll;
                else Cursor=ToolCursor;
            }
            var next=over?.Id;if(hover!=next||pending!=null){hover=next;InvalidateVisual();}return;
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
        {
            if(target.Kind==CardKind.Stamp)ResizeStamp(target,startBounds,startWorld,delta);
            else if(target.Kind==CardKind.NumberBubble)target.Width=target.Height=Math.Max(28,startBounds.W+delta.X);
            else {target.Width=Math.Max(104,startBounds.W+delta.X);target.Height=Math.Max(64,startBounds.H+delta.Y);}
        }
        else if(gesture=="pin"&&target!=null&&dragPin!=null)
        {dragPin.U=Math.Clamp((pointer.X-target.X)/target.Width,0,1);dragPin.V=Math.Clamp((pointer.Y-target.Y)/target.Height,0,1);}
        InvalidateVisual();
    }
    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);if(Vm==null||gesture=="")return;
        var mode=gesture;
        if(IsLasso)
        {
            e.Handled=true;
            if(e.ChangedButton==(mode=="rightLasso"?MouseButton.Right:MouseButton.Left))FinishLasso(Cam.ToWorld(Screen(e)));
            return;
        }
        if(e.ChangedButton==MouseButton.Right || mode!="pan" && e.ChangedButton!=MouseButton.Left)return;
        if(mode=="highlight"){FinishHighlight(Cam.ToWorld(Screen(e)));e.Handled=true;return;}
        if(mode=="marquee" && dragged)
        {
            var bounds=Box.From(startWorld,pointer);Select(cards.Query(bounds).Where(c=>c.Bounds.Intersects(bounds)&&c.Kind!=CardKind.Group).Select(c=>c.Id).Concat(originalSelection).ToArray());
        }
        if(mode=="move" && dragged)CompleteMove(moving.Keys.ToHashSet(),Keyboard.Modifiers.HasFlag(ModifierKeys.Alt));
        if(mode is "move" or "groupFill" && !dragged && target!=null && Selected.Count>1 && (Keyboard.Modifiers&(ModifierKeys.Control|ModifierKeys.Shift))==0)
            Select([target.Id]);
        if(mode=="resize" && dragged && target?.GroupId!=null)graph.Enclose(target);
        var focus=mode is "move" or "groupFill" && !dragged && Selected.Count==1 && target?.Kind==CardKind.Group?target:null;
        var editNumber=mode=="move" && !dragged && Selected.Count==1 && target?.Kind==CardKind.NumberBubble
            && Keyboard.Modifiers==ModifierKeys.None?target:null;
        var old=before;EndGesture();if(old!=null && dragged)Vm.History.Commit(mode,old);else InvalidateVisual();
        if(mode=="pan" && !dragged && Tool==BoardTool.Hand && e.ChangedButton==MouseButton.Left)Select([]);
        if(Tool==BoardTool.Select && mode!="pan")SetTool(BoardTool.Hand);
        if(focus!=null){clickedGroup=focus.Id;FitGroup(focus);}
        if(editNumber!=null)NumberEditRequested?.Invoke(editNumber);
    }
    private bool RaisedWhileDragging(Card c)=>gesture=="move" && dragged && moving.ContainsKey(c.Id)
        && target?.Kind is CardKind.Portal or CardKind.Group;

    // Only change the layer once the drag is committed. Cancelling a drag
    // leaves the original order intact, and Undo restores the whole move.
    internal void CompleteMove(IReadOnlySet<Guid> moved,bool keepMembership)
    {
        bool raise=false;
        foreach(var id in Selected)
        {
            var c=graph.Items[id];
            if(c.GroupId is Guid parentId && moved.Contains(parentId))continue;
            var nearby=cards.Query(c.Bounds).Where(other=>!moved.Contains(other.Id)).ToList();
            if(c.Kind is CardKind.Portal or CardKind.Group && nearby.Any(other=>
                other.Kind==c.Kind && other.Bounds.Intersects(c.Bounds.Pad(-.1)) &&
                (other.Z>c.Z || other.Z==c.Z && order[other.Id]>order[id])))raise=true;
            if(keepMembership || id==IsolatedGroup)continue;

            // Partly overlapping groups stay independent. Nest a new subgroup
            // when it is placed inside a larger frame, keeping card drops magnetic.
            var parent=nearby.Where(g=>g.Kind==CardKind.Group && !g.Collapsed && g.Bounds.Contains(c.Bounds.Center) &&
                (c.Kind!=CardKind.Group || c.GroupId==g.Id || ContainsGroup(g.Bounds,c.Bounds)))
                .OrderByDescending(g=>depth.GetValueOrDefault(g.Id)).ThenByDescending(g=>g.Z).ThenByDescending(g=>order[g.Id]).FirstOrDefault();
            graph.SetGroup(c,parent?.Id??IsolatedGroup);
            if(c.Kind==CardKind.Group && c.GroupId.HasValue)graph.Enclose(c);
        }
        if(!raise)return;
        int z=B.Cards.Max(c=>c.Z);
        foreach(var c in B.Cards.Where(c=>moved.Contains(c.Id)).OrderBy(c=>c.Z))c.Z=++z;
    }
    private static bool ContainsGroup(Box frame,Box child)=>frame.W>child.W && frame.H>child.H
        && frame.Contains(new(child.X,child.Y)) && frame.Contains(new(child.Right,child.Bottom));
    private void EndGesture()
    {
        gesture="";before=null;moving.Clear();lasso.Clear();highlighter?.CancelDrag();
        guideX=guideY=null;target=null;dragPin=null;
        if(IsMouseCaptured)ReleaseMouseCapture();
        Cursor=ToolCursor;
    }
    public void CancelGesture()
    {
        if(before!=null&&dragged&&target!=null)
        {
            if(gesture=="move")foreach(var (id,p) in moving){var c=graph.Items[id];c.X=p.X;c.Y=p.Y;}
            if(gesture=="resize"){target.X=startBounds.X;target.Y=startBounds.Y;target.Width=startBounds.W;target.Height=startBounds.H;}
            if(gesture=="pin"&&dragPin!=null){var old=Codec.Read<Workspace>(before).Board.Cards.First(c=>c.Id==target.Id).Pins.First(p=>p.Id==dragPin.Id);dragPin.U=old.U;dragPin.V=old.V;}
        }
        pending=null;EndGesture();InvalidateVisual();
    }
    protected override void OnLostMouseCapture(MouseEventArgs e){base.OnLostMouseCapture(e);if(gesture.Length!=0)CancelGesture();}
    protected override void OnMouseLeave(MouseEventArgs e){base.OnMouseLeave(e);hover=null;InvalidateVisual();}
}
