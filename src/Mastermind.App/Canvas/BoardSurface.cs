using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Mastermind.App;

public enum BoardTool { Select, Hand, String, Pin }
public sealed partial class BoardSurface : FrameworkElement
{
    public WorkspaceViewModel Vm {get;private set;}=null!;
    private Board B=>Vm.Board;
    private Camera Cam=>B.Camera;
    private BoardGraph graph=null!;
    private SpatialIndex<Card> cards=new();
    private SpatialIndex<ThreadLink> threads=new();
    private ImageCache images=null!;
    private readonly Dictionary<Guid,int> depth=[];
    private readonly Dictionary<Guid,int> order=[];
    private readonly Dictionary<Guid,DrawingBrush> portalPreviews=[];
    public HashSet<Guid> Selected {get;}=[];
    public ThreadLink? SelectedThread {get;private set;}
    public Pin? SelectedPin {get;private set;}
    public Card? Primary=>Vm==null?null:B.Cards.LastOrDefault(c=>Selected.Contains(c.Id));
    public HashSet<string> Filter {get;}=new(StringComparer.OrdinalIgnoreCase);
    private HashSet<Guid>? filtered;
    private HashSet<Guid>? isolated;
    public bool IsIsolated=>isolated!=null;
    public BoardTool Tool{get;private set;}
    public event Action? SelectionChanged,CameraChanged,SceneChanged;
    public event Action<Card>? Activated;
    public event Action<Vec>? MenuRequested;
    public event Action<string>? Hint;
    private Guid? hover;
    private Endpoint? pending;
    private Vec pointer;
    private double? guideX,guideY;
    private Guid lastBoard;
    public BoardSurface(){Focusable=true;ClipToBounds=true;SnapsToDevicePixels=false;AllowDrop=true;}
    public void Attach(WorkspaceViewModel model)
    {
        Vm=model;images=new(model.Vault);Vm.SceneChanged+=Rebuild;Rebuild();
    }
    public void Rebuild()
    {
        if(lastBoard!=Vm.State.ActiveBoard){Selected.Clear();SelectedThread=null;SelectedPin=null;isolated=null;pending=null;Filter.Clear();lastBoard=Vm.State.ActiveBoard;}
        graph=new(B);cards=new();threads=new();depth.Clear();order.Clear();portalPreviews.Clear();images.RetryMissing();
        for(int i=0;i<B.Cards.Count;i++)order[B.Cards[i].Id]=i;
        if(pending is Endpoint p && (!graph.Items.TryGetValue(p.CardId,out var owner) ||
            (p.PinId.HasValue && owner.Pins.All(pin=>pin.Id!=p.PinId))))pending=null;
        filtered=null;
        if(Vm.State.Settings.HideUnmatchedTags && Filter.Count>0)
        {
            filtered=[];
            foreach(var item in B.Cards.Where(c=>Filter.Any(t=>WorkspaceOps.MatchesTag(c,t))))
                for(Card? at=item;at!=null && filtered.Add(at.Id);at=at.GroupId is Guid g?graph.Items[g]:null){}
        }
        Selected.IntersectWith(B.Cards.Where(IsCardVisible).Select(c=>c.Id));
        SelectedThread=B.Threads.FirstOrDefault(t=>t.Id==SelectedThread?.Id);
        SelectedPin=Primary?.Pins.FirstOrDefault(p=>p.Id==SelectedPin?.Id);
        foreach(var item in B.Cards.Where(IsCardVisible))
        {
            cards.Add(item,item.Bounds.Pad(9));
            var parent=item.GroupId;var level=0;while(parent.HasValue){level++;parent=graph.Items[parent.Value].GroupId;}depth[item.Id]=level;
        }
        foreach(var t in B.Threads)if((filtered==null || filtered.Contains(t.From.CardId) && filtered.Contains(t.To.CardId)) && graph.TryLine(t,out var a,out var b))threads.Add(t,LinkBounds(t,a,b));
        InvalidateVisual();SceneChanged?.Invoke();SelectionChanged?.Invoke();CameraChanged?.Invoke();
    }
    public void SetTool(BoardTool tool)
    {
        CancelGesture();Tool=tool;pending=null;Cursor=tool switch{BoardTool.Hand=>Cursors.Hand,BoardTool.String or BoardTool.Pin=>Cursors.Cross,_=>Cursors.Arrow};InvalidateVisual();
    }
    public void Select(IEnumerable<Guid> ids)
    {
        Selected.Clear();Selected.UnionWith(ids);SelectedThread=null;SelectedPin=null;SelectionChanged?.Invoke();InvalidateVisual();
        System.Windows.Automation.AutomationProperties.SetName(this,Primary is Card c?$"Visual board, {c.Kind}, {c.Title}":"Visual board");
    }
    public void SelectAdjacent(int step)
    {
        var available=B.Cards.Where(IsCardVisible).ToList();
        if(available.Count==0)return;
        var index=Primary is Card selected?available.IndexOf(selected):step>0?-1:0;
        var next=available[(index+available.Count+step)%available.Count];
        Select([next.Id]);if(!Viewport.Contains(next.Bounds.Center))Center(next.Bounds.Center);
    }
    public void FocusCard(Card c)
    {
        if(filtered!=null && !filtered.Contains(c.Id))Filter.Clear();
        for(var p=c.GroupId;p.HasValue;p=graph.Items[p.Value].GroupId)graph.Items[p.Value].Collapsed=false;
        Rebuild();Select([c.Id]);Fit(true);
    }
    public void Isolate(int depth)
    {
        isolated=depth==0?null:graph.Connected(Selected,depth);InvalidateVisual();SelectionChanged?.Invoke();
    }
    public void RefreshStyle()=>Rebuild();
    public bool IsCardVisible(Card card)=>graph.IsVisible(card) && (filtered==null || filtered.Contains(card.Id));
    public Box Viewport=>Vm==null?default:new(Cam.X,Cam.Y,ActualWidth/Cam.Zoom,ActualHeight/Cam.Zoom);
    public Box? ContentBounds=>Vm==null?null:Bounds(B.Cards.Where(IsCardVisible));
    private static Box? Bounds(IEnumerable<Card> items)
    {
        Box? result=null;foreach(var item in items)result=result.HasValue?Box.Union(result.Value,item.Bounds):item.Bounds;return result;
    }
    public void Fit(bool selected=false)
    {
        var b=selected?Bounds(B.Cards.Where(c=>Selected.Contains(c.Id))):ContentBounds;
        if(b.HasValue)Cam.Fit(b.Value.Pad(32),ActualWidth,ActualHeight);else{Cam.X=-40;Cam.Y=-40;Cam.Zoom=1;Cam.Initialized=true;}
        CameraUpdated();
    }
    public void Zoom(double factor)=>ZoomAt(new(ActualWidth/2,ActualHeight/2),factor);
    public void Center(Vec center){Cam.X=center.X-ActualWidth/(2*Cam.Zoom);Cam.Y=center.Y-ActualHeight/(2*Cam.Zoom);CameraUpdated();}
    public void Pan(double x,double y){Cam.X+=x/Cam.Zoom;Cam.Y+=y/Cam.Zoom;CameraUpdated();}
    private void ZoomAt(Vec screen,double factor){Cam.ZoomAt(screen,factor);CameraUpdated();}
    private void CameraUpdated(){Cam.Initialized=true;Vm.Dirty();InvalidateVisual();CameraChanged?.Invoke();}
    private bool Dim(Card c)=>(isolated!=null&&!isolated.Contains(c.Id))||(Filter.Count>0&&!Filter.Any(t=>WorkspaceOps.MatchesTag(c,t)));
    private static Point Pt(Vec v)=>new(v.X,v.Y);
    private static Rect RectOf(Box b)=>new(b.X,b.Y,b.W,b.H);
    private static Pen PenOf(Brush b,double n){var p=new Pen(b,n){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};return p;}
    private static Box LinkBounds(ThreadLink t,Vec a,Vec b)=>Box.From(a,b).Pad(Math.Max(60,Math.Abs(t.Sag)+32));
    private static (Vec C1,Vec C2) Handles(ThreadLink t,Vec a,Vec b)
    {
        var delta=b-a;
        return t.Shape switch {
            StringShape.Straight=>(a+delta*(1d/3),a+delta*(2d/3)),
            StringShape.Curve=>(a+new Vec(delta.X*Math.Clamp(t.Bend,.05,.95),0),b-new Vec(delta.X*Math.Clamp(t.Bend,.05,.95),0)),
            _=>(a+delta*.30+new Vec(0,t.Sag), b-delta*.30+new Vec(0,t.Sag))
        };
    }
    private static StreamGeometry Curve(ThreadLink t,Vec a,Vec b)
    {
        var (c1,c2)=Handles(t,a,b);var line=new StreamGeometry();
        using(var ctx=line.Open()){ctx.BeginFigure(Pt(a),false,false);ctx.BezierTo(Pt(c1),Pt(c2),Pt(b),true,false);}line.Freeze();return line;
    }
    private void Text(DrawingContext dc,string text,Vec at,double size,Brush ink,double width,double height=100,bool bold=false,string? face=null)
    {
        if(width<3||height<size||string.IsNullOrEmpty(text))return;
        var f=new FormattedText(text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,new Typeface(new FontFamily(face??"Segoe UI"),
            FontStyles.Normal,bold?FontWeights.SemiBold:FontWeights.Normal,FontStretches.Normal),size,ink,VisualTreeHelper.GetDpi(this).PixelsPerDip)
            { MaxTextWidth=width,MaxTextHeight=height,Trimming=TextTrimming.CharacterEllipsis };
        dc.DrawText(f,Pt(at));
    }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);dc.DrawRectangle(Theme.Get("CanvasPaper"),null,new Rect(0,0,ActualWidth,ActualHeight));
        if(Vm==null||ActualWidth<1||ActualHeight<1)return;
        dc.PushTransform(new MatrixTransform(Cam.Zoom,0,0,Cam.Zoom,-Cam.X*Cam.Zoom,-Cam.Y*Cam.Zoom));
        var view=Viewport;var paper=RectOf(view);
        if(Vm.State.Settings.Theme==Appearance.Cork)dc.DrawRectangle(Theme.CorkGrain,null,paper);
        if(Vm.State.Settings.Grid)
        {
            double step=Cam.Zoom<.4?80:24;var dots=new DrawingGroup();
            using(var d=dots.Open())d.DrawEllipse(Theme.Get("Dot"),null,new Point(1.5,1.5),1.05/Cam.Zoom,1.05/Cam.Zoom);
            var tile=new DrawingBrush(dots){TileMode=TileMode.Tile,Stretch=Stretch.None,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,step,step),ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,step,step)};
            dc.DrawRectangle(tile,null,paper);
        }
        var visible=cards.Query(view).ToHashSet();foreach(var id in moving.Keys)if(graph.Items.TryGetValue(id,out var c))visible.Add(c);
        foreach(var g in visible.Where(c=>c.Kind==CardKind.Group&&!c.Collapsed).OrderBy(c=>depth.GetValueOrDefault(c.Id)))DrawCard(dc,g);
        var links=threads.Query(view);if(moving.Count>0)links.UnionWith(B.Threads.Where(t=>moving.ContainsKey(t.From.CardId)||moving.ContainsKey(t.To.CardId)));
        foreach(var t in links)if(graph.TryLine(t,out var a,out var b))DrawLink(dc,t,a,b);
        foreach(var c in visible.Where(c=>c.Kind!=CardKind.Group||c.Collapsed).OrderBy(c=>c.Z).ThenBy(c=>order[c.Id]))DrawCard(dc,c);
        if(pending is Endpoint e && graph.Items.TryGetValue(e.CardId,out var start))
        {
            var a=start.Bounds.Center;var pin=start.Pins.FirstOrDefault(p=>p.Id==e.PinId);if(pin!=null)a=new(start.X+pin.U*start.Width,start.Y+pin.V*start.Height);
            dc.DrawGeometry(null,PenOf(Theme.Get("Accent"),2),Curve(new(),a,pointer));
        }
        if(gesture=="marquee")dc.DrawRectangle(Theme.Alpha("#AE4657",.10),PenOf(Theme.Get("Accent"),1/Cam.Zoom),RectOf(Box.From(startWorld,pointer)));
        if(guideX is double x)dc.DrawLine(PenOf(Theme.Get("Accent"),1/Cam.Zoom),new(x,view.Y),new(x,view.Bottom));
        if(guideY is double y)dc.DrawLine(PenOf(Theme.Get("Accent"),1/Cam.Zoom),new(view.X,y),new(view.Right,y));
        dc.Pop();
        if(B.Cards.Count==0)
        {
            Text(dc,"Start your board",new(40,44),28,Theme.Get("Ink"),400,48,true);
            Text(dc,"Drop a PowerPoint here or add your first card.",new(41,94),15,Theme.Get("Muted"),420,52);
        }
    }
    private void DrawLink(DrawingContext dc,ThreadLink t,Vec a,Vec b)
    {
        var faint=Dim(graph.Items[t.From.CardId])&&Dim(graph.Items[t.To.CardId]);dc.PushOpacity(faint?.17:Math.Clamp(t.Opacity,.05,1));
        var pen=PenOf(Theme.Brush(t.Color),Math.Clamp(t.Thickness,.5,16));
        if(t.Pattern!=StringPattern.Solid)pen.DashStyle=t.Pattern==StringPattern.Dashed?DashStyles.Dash:DashStyles.Dot;
        var line=Curve(t,a,b);if(SelectedThread?.Id==t.Id)dc.DrawGeometry(null,PenOf(Theme.Alpha(t.Color,.22),pen.Thickness+8),line);
        if(t.Shape==StringShape.Yarn)dc.DrawGeometry(null,PenOf(Theme.Alpha("#3C2026",.15),pen.Thickness+1.5),line);
        dc.DrawGeometry(null,pen,line);var (c1,c2)=Handles(t,a,b);
        void Arrow(Vec tip,Vec prev)
        {
            var d=tip-prev;var length=Math.Sqrt(d.X*d.X+d.Y*d.Y);if(length<.01)return;
            d=d*(9/length);var n=new Vec(-d.Y,d.X)*.5;
            dc.DrawLine(pen,Pt(tip),Pt(tip-d+n));dc.DrawLine(pen,Pt(tip),Pt(tip-d-n));
        }
        if(t.Direction!=Direction.Undirected)Arrow(b,c2);
        if(t.Direction==Direction.Both)Arrow(a,c1);
        if(t.Label.Length>0)
        {
            var m=(a+c1*3+c2*3+b)*.125;double width=Math.Min(185,Math.Max(36,t.Label.Length*7+14));
            dc.DrawRoundedRectangle(Theme.Get("Panel"),PenOf(Theme.Get("Line"),1),new Rect(m.X-width/2,m.Y-10,width,21),6,6);
            Text(dc,t.Label,new(m.X-width/2+6,m.Y-8),11,Theme.Get("Ink"),width-12,18);
        }
        dc.Pop();
    }
    private void DrawCard(DrawingContext dc,Card c)
    {
        var box=c.Bounds;var r=RectOf(box);var ink=Theme.Get("Ink");var muted=Theme.Get("Muted");var border=Theme.Get("Line");
        bool selected=Selected.Contains(c.Id);dc.PushOpacity(Dim(c)?.19:1);
        if(c.Kind==CardKind.Group&&!c.Collapsed)
        {
            var outline=PenOf(Theme.Alpha(c.BorderColor,.5),1.35);outline.DashStyle=DashStyles.Dash;
            dc.DrawRoundedRectangle(Theme.Alpha(c.Color,c.Opacity),outline,r,12,12);
            dc.DrawEllipse(Theme.Brush(c.Color),null,new Point(r.Left+19,r.Top+22),4,4);
            Text(dc,c.Title,new(r.Left+32,r.Top+11),15,ink,r.Width-52,29,true);
        }
        else
        {
            var shadow=new Rect(r.X+1,r.Y+(hover==c.Id?5:3),r.Width,r.Height);
            dc.DrawRoundedRectangle(Theme.Alpha("#38212B",hover==c.Id?.16:.09),null,shadow,8,8);
            var fill=c.Kind==CardKind.Sticky?Theme.Brush(c.Color):Theme.Get("Panel");
            dc.DrawRoundedRectangle(fill,PenOf(border,1),r,8,8);
            if(c.Kind is CardKind.Slide or CardKind.Image || (c.Kind==CardKind.Pdf && c.Thumbnail!=null))
            {
                var preview=new Rect(r.X+1,r.Y+1,r.Width-2,Math.Max(8,r.Height-37));
                dc.PushClip(new RectangleGeometry(preview,6,6));dc.DrawRectangle(Theme.Get("Rail"),null,preview);
                var image=images.Get(c.Thumbnail??c.Asset);
                if(image!=null)
                {
                    var scale=Math.Min(preview.Width/image.PixelWidth,preview.Height/image.PixelHeight);var w=image.PixelWidth*scale;var h=image.PixelHeight*scale;
                    dc.DrawImage(image,new Rect(preview.X+(preview.Width-w)/2,preview.Y+(preview.Height-h)/2,w,h));
                }
                else Text(dc,"Preview unavailable",new(r.X+14,r.Y+14),13,muted,preview.Width-22);
                dc.Pop();dc.DrawLine(PenOf(border,1),new(r.X,r.Bottom-36),new(r.Right,r.Bottom-36));
                Text(dc,c.Kind==CardKind.Slide?c.SlideNumber.ToString("00"):c.Kind==CardKind.Pdf?"PDF":"IMG",new(r.X+11,r.Bottom-26),11,Theme.Get("Accent"),32,18,true);
                Text(dc,c.Title,new(r.X+43,r.Bottom-28),13,ink,r.Width-57,23,true);
                if(c.SourceRemoved)Text(dc,"Archived",new(r.X+8,r.Y+5),12,Brushes.White,100,20,true);
            }
            else if(c.Kind==CardKind.Sticky)
            {
                var noteInk=Theme.Brush("#3F362D");
                Text(dc,c.Title.ToUpperInvariant(),new(r.X+15,r.Y+13),10.5,noteInk,r.Width-30,22,true);
                Text(dc,c.Body,new(r.X+15,r.Y+42),18,noteInk,r.Width-30,r.Height-46,false,"Georgia");
            }
            else
            {
                var tag=c.Kind switch{CardKind.Portal=>"↗   LINKED BOARD",CardKind.Group=>"▦   COLLAPSED GROUP",CardKind.Pdf=>"PDF   DOCUMENT",CardKind.Link=>"↗   WEB LINK",CardKind.File=>"▤   ATTACHMENT",_=>"¶   TEXT CARD"};
                dc.DrawRoundedRectangle(Theme.Brush(c.Color),null,new Rect(r.X+1,r.Y+9,3,r.Height-18),2,2);
                Text(dc,tag,new(r.X+16,r.Y+10),10,Theme.Get("Accent"),r.Width-28,16,true);
                double previewWidth=0;
                if(c.Kind==CardKind.Portal && c.TargetBoard is Guid id && r.Width>=145)
                {
                    if(!portalPreviews.TryGetValue(id,out var preview) && Vm.State.Nodes.FirstOrDefault(n=>n.Id==id)?.Board is Board destination)
                    {
                        preview=new DrawingBrush(Minimap.DrawOverview(destination)){Stretch=Stretch.Uniform};preview.Freeze();portalPreviews[id]=preview;
                    }
                    if(preview!=null)
                    {
                        previewWidth=64;var frame=new Rect(r.Right-68,r.Top+10,56,Math.Min(48,r.Height-20));
                        dc.DrawRoundedRectangle(Theme.Get("CanvasPaper"),PenOf(border,1),frame,4,4);
                        frame.Inflate(-5,-5);dc.DrawRectangle(preview,null,frame);
                    }
                }
                Text(dc,c.Title,new(r.X+16,r.Y+32),17,ink,r.Width-28-previewWidth,29,true);
                Text(dc,c.Body.Length>0?c.Body:c.FileName??c.Link??"",new(r.X+16,r.Y+64),13,muted,r.Width-30,r.Height-72);
            }
        }
        if(selected)
        {
            dc.DrawRoundedRectangle(null,PenOf(Theme.Get("Accent"),2/Cam.Zoom),r,8,8);
            dc.DrawRectangle(Theme.Get("Panel"),PenOf(Theme.Get("Accent"),1.6/Cam.Zoom),new Rect(r.Right-5/Cam.Zoom,r.Bottom-5/Cam.Zoom,9/Cam.Zoom,9/Cam.Zoom));
        }
        if(!c.Collapsed)foreach(var p in c.Pins)
        {
            var pos=new Point(c.X+c.Width*p.U,c.Y+c.Height*p.V);
            dc.DrawEllipse(Theme.Alpha("#51222A",.17),null,new(pos.X+1.4,pos.Y+2),5.6,5.6);
            dc.DrawEllipse(Theme.Brush(p.Color),PenOf(SelectedPin?.Id==p.Id?Theme.Get("Ink"):Brushes.White,1.35),pos,5.3,5.3);
            dc.DrawEllipse(Theme.Alpha("#FFFFFF",.55),null,new(pos.X-1.45,pos.Y-1.55),1.5,1.5);
        }
        dc.Pop();
    }
}
