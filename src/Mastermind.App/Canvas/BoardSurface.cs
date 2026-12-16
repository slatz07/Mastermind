using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Mastermind.App;

public enum BoardTool { Hand, Select, String, Connection, Pin, NumberBubble }
public sealed partial class BoardSurface : FrameworkElement
{
    public WorkspaceViewModel Vm {get;private set;}=null!;
    private Board B=>Vm.Board;
    private Camera Cam=>B.Camera;
    private BoardGraph graph=null!;
    private SpatialIndex<Card> cards=new();
    private SpatialIndex<ThreadLink> threads=new();
    private ImageCache images=null!;
    private PdfPreviewCache pdfPreviews=null!;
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
    private HashSet<Guid>? groupMembers;
    public Guid? IsolatedGroup {get;private set;}
    public bool IsIsolated=>isolated!=null || IsolatedGroup!=null;
    public StringShape ConnectionShape {get;set;}=StringShape.Curve;
    public ConnectionOrientation Orientation {get;set;}
    public event Action? ToolChanged;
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
        Vm=model;images=new(model.Vault);pdfPreviews=new(model.Vault,InvalidateVisual);
        RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
        Vm.SceneChanged+=Rebuild;Rebuild();
    }
    public void Rebuild()
    {
        StopFit();
        if(lastBoard!=Vm.State.ActiveBoard){Selected.Clear();SelectedThread=null;SelectedPin=null;isolated=null;IsolatedGroup=null;pending=null;Filter.Clear();lastBoard=Vm.State.ActiveBoard;}
        graph=new(B);cards=new();threads=new();depth.Clear();order.Clear();portalPreviews.Clear();images.RetryMissing();
        if(IsolatedGroup is Guid group && !graph.Items.ContainsKey(group))IsolatedGroup=null;
        groupMembers=IsolatedGroup is Guid root?graph.WithMembers([root]):null;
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
        SelectedThread=B.Threads.FirstOrDefault(t=>t.Id==SelectedThread?.Id && IsLinkVisible(t) && graph.TryLine(t,out _,out _));
        SelectedPin=Primary?.Pins.FirstOrDefault(p=>p.Id==SelectedPin?.Id);
        foreach(var item in B.Cards.Where(IsCardVisible))
        {
            cards.Add(item,item.Bounds.Pad(9));
            var parent=item.GroupId;var level=0;while(parent.HasValue){level++;parent=graph.Items[parent.Value].GroupId;}depth[item.Id]=level;
        }
        foreach(var t in B.Threads)if(IsLinkVisible(t) && graph.TryLine(t,out var a,out var b))threads.Add(t,LinkBounds(t,a,b));
        InvalidateVisual();SceneChanged?.Invoke();SelectionChanged?.Invoke();CameraChanged?.Invoke();
    }
    public void SetTool(BoardTool tool)
    {
        CancelGesture();Tool=tool;pending=null;Cursor=tool switch{BoardTool.Hand=>Cursors.Hand,BoardTool.Select=>Cursors.Arrow,_=>Cursors.Cross};ToolChanged?.Invoke();InvalidateVisual();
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
        if(groupMembers!=null && !groupMembers.Contains(c.Id))IsolatedGroup=null;
        isolated=null;Filter.Clear();
        var parents=graph.Parents(c).Where(g=>g.Collapsed).ToArray();
        if(parents.Length>0)Vm.Edit("Reveal group",_=>{foreach(var parent in parents)parent.Collapsed=false;});
        else Rebuild();
        Select([c.Id]);
        if(c.Kind==CardKind.Group)FitGroup(c);else Fit(true);
    }
    public void Isolate(int depth)
    {
        isolated=depth==0?null:graph.Connected(Selected,depth);IsolatedGroup=null;Rebuild();
    }
    public void IsolateGroup(Card group)
    {
        isolated=null;Filter.Clear();IsolatedGroup=group.Id;
        if(group.Collapsed)Vm.Edit("Expand group",_=>group.Collapsed=false);
        FocusCard(group);
    }
    public void RevealImports(IEnumerable<Card> cards)
    {
        Filter.Clear();Isolate(0);Select(cards.Select(c=>c.Id));SetTool(BoardTool.Hand);Fit(true);
    }
    public void RefreshStyle()=>Rebuild();
    public bool IsCardVisible(Card card)=>graph.IsVisible(card) && (filtered==null || filtered.Contains(card.Id)) && (groupMembers==null || groupMembers.Contains(card.Id));
    private bool IsLinkVisible(ThreadLink t)=>(filtered==null || filtered.Contains(t.From.CardId) && filtered.Contains(t.To.CardId))
        && (groupMembers==null || graph.Owner(t) is Guid owner && groupMembers.Contains(owner));
    public Box Viewport=>Vm==null?default:new(Cam.X,Cam.Y,ActualWidth/Cam.Zoom,ActualHeight/Cam.Zoom);
    public Box? ContentBounds=>Vm==null?null:Bounds(B.Cards.Where(IsCardVisible));
    private static Box? Bounds(IEnumerable<Card> items)
    {
        Box? result=null;foreach(var item in items)result=result.HasValue?Box.Union(result.Value,item.Bounds):item.Bounds;return result;
    }
    public void Fit(bool selected=false)
    {
        var b=selected?Bounds(B.Cards.Where(c=>Selected.Contains(c.Id))):ContentBounds;
        if(b.HasValue)Cam.Fit(IncludeLinkBounds(b.Value,selected?Selected:null).Pad(32),ActualWidth,ActualHeight);else{Cam.X=-40;Cam.Y=-40;Cam.Zoom=1;Cam.Initialized=true;}
        CameraUpdated();
    }
    public void Zoom(double factor)=>ZoomAt(new(ActualWidth/2,ActualHeight/2),factor);
    public void Center(Vec center){Cam.X=center.X-ActualWidth/(2*Cam.Zoom);Cam.Y=center.Y-ActualHeight/(2*Cam.Zoom);CameraUpdated();}
    public void Pan(double x,double y){Cam.X+=x/Cam.Zoom;Cam.Y+=y/Cam.Zoom;CameraUpdated();}
    private void ZoomAt(Vec screen,double factor){Cam.ZoomAt(screen,factor);CameraUpdated();}
    private DispatcherTimer? fitTimer;
    private void StopFit(){fitTimer?.Stop();fitTimer=null;}
    private void FitGroup(Card group)
    {
        StopFit();
        var members=graph.WithMembers([group.Id]);
        var area=Bounds(B.Cards.Where(c=>members.Contains(c.Id)&&IsCardVisible(c)))??group.Bounds;
        area=IncludeLinkBounds(area,members);
        var dest=new Camera();dest.Fit(area.Pad(32),ActualWidth,ActualHeight);
        var start=Viewport.Center;var zoom=Cam.Zoom;
        var clock=System.Diagnostics.Stopwatch.StartNew();
        fitTimer=new DispatcherTimer(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(16)};
        fitTimer.Tick+=(_,_)=>{
            var time=Math.Min(1,clock.Elapsed.TotalMilliseconds/280);
            var ease=time*time*(3-2*time);
            var center=start+(area.Center-start)*ease;
            Cam.Zoom=time==1?dest.Zoom:zoom*Math.Pow(dest.Zoom/zoom,ease);
            Cam.X=center.X-ActualWidth/(2*Cam.Zoom);Cam.Y=center.Y-ActualHeight/(2*Cam.Zoom);
            if(time==1)CameraUpdated();else {InvalidateVisual();CameraChanged?.Invoke();}
        };
        fitTimer.Start();
    }
    private void CameraUpdated(){StopFit();Cam.Initialized=true;Vm.Dirty();InvalidateVisual();CameraChanged?.Invoke();}
    private bool exporting;
    private bool Dim(Card c)=>!exporting && ((isolated!=null&&!isolated.Contains(c.Id))||(Filter.Count>0&&!Filter.Any(t=>WorkspaceOps.MatchesTag(c,t))));
    private static Point Pt(Vec v)=>new(v.X,v.Y);
    private static Rect RectOf(Box b)=>new(b.X,b.Y,b.W,b.H);
    private static Pen PenOf(Brush b,double n){var p=new Pen(b,n){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};return p;}
    private static (Vec C1,Vec C2) Handles(ThreadLink t,Vec a,Vec b)
    {
        var delta=b-a;
        return t.Shape switch {
            StringShape.Straight=>(a+delta*(1d/3),a+delta*(2d/3)),
            StringShape.Curve when t.Orientation==ConnectionOrientation.Vertical
                =>(a+new Vec(0,delta.Y*t.Bend),b-new Vec(0,delta.Y*t.Bend)),
            StringShape.Curve=>(a+new Vec(delta.X*t.Bend,0),b-new Vec(delta.X*t.Bend,0)),
            _=>(a+delta*.30+new Vec(0,t.Sag), b-delta*.30+new Vec(0,t.Sag))
        };
    }
    internal static StreamGeometry Curve(ThreadLink t,Vec a,Vec b)
    {
        var line=new StreamGeometry();
        using(var ctx=line.Open())
        {
            ctx.BeginFigure(Pt(a),false,false);
            if(t.Shape is StringShape.Bracket or StringShape.Brace || t.Shape==StringShape.Curve && t.IsConnection)
            {
                // Draw in local coordinates. When the two anchors line up across
                // the spine, bend on the opposite side instead of losing the cusp.
                var horizontal=t.Orientation==ConnectionOrientation.Horizontal;
                var delta=b-a;
                var aligned=horizontal?Math.Abs(delta.X)<Math.Abs(delta.Y)*.2:Math.Abs(delta.Y)<Math.Abs(delta.X)*.2;
                if(aligned)horizontal=!horizontal;
                var sign=aligned?-1:1;
                Vec Local(Vec p)=>horizontal?new(p.X,sign*p.Y):new(p.Y,sign*p.X);
                var start=Local(a);var end=Local(b);
                var span=end.X-start.X;
                var reach=Math.Clamp(Math.Abs(span)*.18,18,56);
                var y=Math.Min(start.Y,end.Y)-reach;
                Point P(double x,double v)=>horizontal?new(x,sign*v):new(sign*v,x);
                if(t.Shape==StringShape.Curve)
                {
                    var arc=Math.Min(95,reach*t.Bend*3);
                    ctx.BezierTo(P(start.X+span*.3,start.Y-arc),P(end.X-span*.3,end.Y-arc),Pt(b),true,false);
                }
                else if(t.Shape==StringShape.Bracket)
                {
                    ctx.LineTo(P(start.X,y),true,false);ctx.LineTo(P(end.X,y),true,false);ctx.LineTo(Pt(b),true,false);
                }
                else
                {
                    var mid=start.X+span*.5;var radius=Math.CopySign(Math.Min(reach,Math.Abs(span)*.18),span);
                    ctx.QuadraticBezierTo(P(start.X,y),P(start.X+radius,y),true,false);
                    ctx.LineTo(P(mid-radius,y),true,false);
                    ctx.QuadraticBezierTo(P(mid,y),P(mid,y-reach*.55),true,false);
                    ctx.QuadraticBezierTo(P(mid,y),P(mid+radius,y),true,false);
                    ctx.LineTo(P(end.X-radius,y),true,false);
                    ctx.QuadraticBezierTo(P(end.X,y),Pt(b),true,false);
                }
            }
            else
            {
                var (c1,c2)=Handles(t,a,b);
                ctx.BezierTo(Pt(c1),Pt(c2),Pt(b),true,false);
            }
        }
        line.Freeze();return line;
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
        pdfPreviews.BeginFrame();
        dc.PushTransform(new MatrixTransform(Cam.Zoom,0,0,Cam.Zoom,-Cam.X*Cam.Zoom,-Cam.Y*Cam.Zoom));
        var view=Viewport;var paper=RectOf(view);
        if(Vm.State.Settings.Theme==Appearance.Cork && Cam.Zoom>=.08)dc.DrawRectangle(Theme.CorkGrain,null,paper);
        if(Vm.State.Settings.Grid)
        {
            double step=Cam.Zoom<.4?80:24;
            while(step*Cam.Zoom<6)step*=4;
            var dots=new DrawingGroup();
            using(var d=dots.Open())d.DrawEllipse(Theme.Get("Dot"),null,new Point(1.5,1.5),1.05/Cam.Zoom,1.05/Cam.Zoom);
            var tile=new DrawingBrush(dots){TileMode=TileMode.Tile,Stretch=Stretch.None,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,step,step),ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,step,step)};
            dc.DrawRectangle(tile,null,paper);
        }
        var visible=cards.Query(view);foreach(var id in moving.Keys)if(graph.Items.TryGetValue(id,out var c)&&IsCardVisible(c))visible.Add(c);
        foreach(var g in visible.Where(c=>c.Kind==CardKind.Group&&!c.Collapsed).OrderBy(c=>depth.GetValueOrDefault(c.Id)).ThenBy(c=>c.Z).ThenBy(c=>order[c.Id]))DrawCard(dc,g);
        var links=threads.Query(view);if(moving.Count>0)links.UnionWith(B.Threads.Where(t=>IsLinkVisible(t)&&(moving.ContainsKey(t.From.CardId)||moving.ContainsKey(t.To.CardId))));
        foreach(var t in links)if(graph.TryLine(t,out var a,out var b))DrawLink(dc,t,a,b);
        foreach(var c in visible.Where(c=>c.Kind!=CardKind.Group||c.Collapsed).OrderBy(c=>c.Z).ThenBy(c=>order[c.Id]))DrawCard(dc,c);
        if(pending is Endpoint e && graph.Items.TryGetValue(e.CardId,out var start))
        {
            dc.DrawGeometry(null,PenOf(Theme.Get("Accent"),2),PreviewLine(e,start));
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
        var line=Route(t,a,b);if(!exporting && SelectedThread?.Id==t.Id)dc.DrawGeometry(null,PenOf(Theme.Alpha(t.Color,.22),pen.Thickness+8),line);
        if(t.Shape==StringShape.Yarn)dc.DrawGeometry(null,PenOf(Theme.Alpha("#3C2026",.15),pen.Thickness+1.5),line);
        dc.DrawGeometry(null,pen,line);
        if(t.Direction==Direction.Undirected && t.Label.Length==0){dc.Pop();return;}
        var path=PathGeometry.CreateFromGeometry(line);
        Vec Along(double fraction){path.GetPointAtFractionLength(fraction,out var p,out _);return new(p.X,p.Y);}
        void Arrow(Vec tip,Vec prev)
        {
            var d=tip-prev;var length=Math.Sqrt(d.X*d.X+d.Y*d.Y);if(length<.01)return;
            d=d*(9/length);var n=new Vec(-d.Y,d.X)*.5;
            dc.DrawLine(pen,Pt(tip),Pt(tip-d+n));dc.DrawLine(pen,Pt(tip),Pt(tip-d-n));
        }
        if(t.Direction!=Direction.Undirected)Arrow(b,Along(.98));
        if(t.Direction==Direction.Both)Arrow(a,Along(.02));
        if(t.Label.Length>0)
        {
            var m=Along(.5);double width=Math.Min(185,Math.Max(36,t.Label.Length*7+14));
            dc.DrawRoundedRectangle(Theme.Get("Panel"),PenOf(Theme.Get("Line"),1),new Rect(m.X-width/2,m.Y-10,width,21),6,6);
            Text(dc,t.Label,new(m.X-width/2+6,m.Y-8),11,Theme.Get("Ink"),width-12,18);
        }
        dc.Pop();
    }
    private void DrawCard(DrawingContext dc,Card c)
    {
        var box=c.Bounds;var r=RectOf(box);var ink=Theme.Get("Ink");var muted=Theme.Get("Muted");var border=Theme.Get("Line");
        bool selected=!exporting && Selected.Contains(c.Id);dc.PushOpacity(Dim(c)?.19:1);
        if(c.Kind==CardKind.NumberBubble)
        {
            dc.DrawEllipse(Theme.Brush(c.Color),PenOf(Brushes.White,2),Pt(box.Center),r.Width/2,r.Height/2);
            var label=new FormattedText(c.Title,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                new Typeface("Segoe UI Semibold"),r.Width/Math.Max(2.3,c.Title.Length*.85),Theme.Contrast(c.Color),VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(label,new(r.Left+(r.Width-label.Width)/2,r.Top+(r.Height-label.Height)/2));
        }
        else if(c.Kind==CardKind.Group&&!c.Collapsed)
        {
            var outline=PenOf(Theme.Alpha(c.BorderColor,.5),1.35);outline.DashStyle=DashStyles.Dash;
            dc.DrawRoundedRectangle(Theme.Alpha(c.Color,c.Opacity),outline,r,12,12);
            dc.DrawEllipse(Theme.Brush(c.Color),null,new Point(r.Left+19,r.Top+22),4,4);
            Text(dc,c.Title,new(r.Left+32,r.Top+11),c.TextSize,c.Opacity>=.3?Theme.Contrast(c.Color,c.Opacity):ink,r.Width-52,c.TextSize*1.45,true);
        }
        else
        {
            bool hot=!exporting && hover==c.Id;
            var shadow=new Rect(r.X+1,r.Y+(hot?5:3),r.Width,r.Height);
            dc.DrawRoundedRectangle(Theme.Alpha("#38212B",hot?.16:.09),null,shadow,8,8);
            var fill=c.Kind==CardKind.Sticky?Theme.Brush(c.Color):Theme.Get("Panel");
            dc.DrawRoundedRectangle(fill,PenOf(border,1),r,8,8);
            if(c.Kind is CardKind.Slide or CardKind.Image || (c.Kind==CardKind.Pdf && c.Thumbnail!=null))
            {
                var preview=new Rect(r.X+1,r.Y+1,r.Width-2,Math.Max(8,r.Height-37));
                var pdf=PdfView.From(c);
                var radius=pdf.HasValue?0:6;
                dc.PushClip(new RectangleGeometry(preview,radius,radius));dc.DrawRectangle(Theme.Get("Rail"),null,preview);
                var image=exporting && c.Kind==CardKind.Slide && c.Asset!=null && File.Exists(Vm.Vault.Resolve(c.Asset))
                    ? Images.Read(Vm.Vault.Resolve(c.Asset),Math.Clamp((int)(c.Width*exportScale),64,1800))
                    : images.Get(c.Thumbnail??c.Asset,pdf.HasValue && c.Thumbnail!=null);
                if(image!=null)
                {
                    var fit=Images.Fit(preview,pdf?.ImportedAspect??(double)image.PixelWidth/image.PixelHeight);
                    if(pdf is PdfView page)
                    {
                        if(exporting)
                        {
                            var width=(int)Math.Clamp(Math.Ceiling(fit.Width*exportScale),1,6500);
                            if(width>image.PixelWidth)image=page.Render(Vm.Vault,width)??image;
                        }
                        else image=pdfPreviews.Get(page,image,fit.Width*Cam.Zoom*VisualTreeHelper.GetDpi(this).DpiScaleX);
                    }
                    dc.DrawImage(image,fit);
                }
                else Text(dc,"Preview unavailable",new(r.X+14,r.Y+14),13,muted,preview.Width-22);
                dc.Pop();dc.DrawLine(PenOf(border,1),new(r.X,r.Bottom-36),new(r.Right,r.Bottom-36));
                Text(dc,c.Kind==CardKind.Slide?c.SlideNumber.ToString("00"):c.Kind==CardKind.Pdf?"PDF":"IMG",new(r.X+11,r.Bottom-26),11,Theme.Get("Accent"),32,18,true);
                Text(dc,c.Title,new(r.X+43,r.Bottom-28),13,ink,r.Width-57,23,true);
                if(c.SourceRemoved)Text(dc,"Archived",new(r.X+8,r.Y+5),12,Brushes.White,100,20,true);
            }
            else if(c.Kind==CardKind.Sticky)
            {
                var noteInk=c.FontColor!=null?Theme.Brush(c.FontColor):Theme.Contrast(c.Color);
                var size=c.FontSize??10.5;
                Text(dc,c.Title,new(r.X+15,r.Y+12),size,noteInk,r.Width-30,size*1.45,true);
                var top=Math.Max(42,20+size*1.45);
                Text(dc,c.Body,new(r.X+15,r.Y+top),c.TextSize,noteInk,r.Width-30,r.Height-top-4,false,"Georgia");
            }
            else if(c.Kind==CardKind.Text)DrawTextCard(dc,c);
            else
            {
                var tag=c.Kind switch{CardKind.Portal=>"↗   LINKED BOARD",CardKind.Group=>"▦   COLLAPSED GROUP",CardKind.Pdf=>"PDF   DOCUMENT",CardKind.Link=>"↗   WEB LINK",_=>"▤   ATTACHMENT"};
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
                var size=c.FontSize??17;var top=40+size*1.45;
                if(c.FontColor!=null)ink=muted=Theme.Brush(c.FontColor);
                Text(dc,c.Title,new(r.X+16,r.Y+32),size,ink,r.Width-28-previewWidth,size*1.45,true);
                Text(dc,c.Body.Length>0?c.Body:c.FileName??c.Link??"",new(r.X+16,r.Y+top),c.TextSize,muted,r.Width-30,r.Height-top-8);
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
            dc.DrawEllipse(Theme.Brush(p.Color),PenOf(!exporting && SelectedPin?.Id==p.Id?Theme.Get("Ink"):Brushes.White,1.35),pos,5.3,5.3);
            dc.DrawEllipse(Theme.Alpha("#FFFFFF",.55),null,new(pos.X-1.45,pos.Y-1.55),1.5,1.5);
        }
        dc.Pop();
    }
}
