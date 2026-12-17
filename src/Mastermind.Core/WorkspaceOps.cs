namespace Mastermind.Core;

public static class WorkspaceOps
{
    public static Workspace BoardExport(Workspace source,bool includeLinks=false)
    {
        var copy=Workspace.Empty(source.Active.Name);
        var root=copy.Nodes[0];
        copy.Nodes=[root];copy.ActiveBoard=source.ActiveBoard;
        copy.Settings=new Preferences{Theme=source.Settings.Theme,Grid=source.Settings.Grid,Snap=source.Settings.Snap};
        var ids=new HashSet<Guid>{source.ActiveBoard};
        var pending=new Queue<Guid>();pending.Enqueue(source.ActiveBoard);
        while(pending.TryDequeue(out var id))
        {
            var node=Codec.Clone(source.Nodes.Single(n=>n.Id==id));
            node.Parent=root.Id;copy.Nodes.Add(node);
            foreach(var card in node.Board!.Cards)
            {
                if(card.TargetBoard is not Guid target)continue;
                if(!includeLinks && target!=source.ActiveBoard)card.TargetBoard=null;
                else if(ids.Add(target))pending.Enqueue(target);
            }
        }
        var used=copy.Nodes.Where(n=>n.Board!=null).SelectMany(n=>n.Board!.Cards).Select(c=>c.SourceId).ToHashSet();
        copy.Sources=Codec.Clone(source.Sources.Where(s=>used.Contains(s.Id)).ToList());
        foreach(var deck in copy.Sources)deck.ImportedBoards.RemoveAll(id=>!ids.Contains(id));
        Validate(copy);
        return copy;
    }
    public static IEnumerable<Node> Ancestors(Workspace w, Node n)
    {
        var byId=w.Nodes.ToDictionary(x=>x.Id);
        for (Node? current=n; current!=null; current=current.Parent.HasValue ? byId[current.Parent.Value] : null) yield return current;
    }
    public static void Reparent(Workspace w, Node node, Node target)
    {
        if(node.Kind==NodeKind.Project || Ancestors(w,target).Any(n=>n.Id==node.Id))
            throw new InvalidOperationException("A project stays at the root. A folder or board must have a parent outside its own branch.");
        node.Parent=target.Id;
    }
    public static void MoveBeside(Workspace w,Node node,Node sibling,bool after)
    {
        if(node.Id==sibling.Id)return;
        if(sibling.Parent is not Guid parent)throw new InvalidOperationException("Choose a board or folder inside a project.");
        Reparent(w,node,w.Nodes.First(n=>n.Id==parent));
        w.Nodes.Remove(node);
        w.Nodes.Insert(w.Nodes.IndexOf(sibling)+(after?1:0),node);
    }
    public static List<Node> Branch(Workspace w, Guid root)
    {
        var children=w.Nodes.ToLookup(n=>n.Parent);
        var stack=new Stack<Node>(w.Nodes.Where(n=>n.Id==root));
        var result=new List<Node>();
        while(stack.TryPop(out var n)) { result.Add(n); foreach(var c in children[n.Id]) stack.Push(c); }
        return result;
    }
    public static void DeleteBranch(Workspace w, Guid root)
    {
        var ids=Branch(w,root).Select(n=>n.Id).ToHashSet();
        if(!w.Nodes.Any(n=>n.Board!=null && !ids.Contains(n.Id))) throw new InvalidOperationException("Keep at least one board in your workspace.");
        w.Nodes.RemoveAll(n=>ids.Contains(n.Id));
        foreach(var source in w.Sources)source.ImportedBoards.RemoveAll(ids.Contains);
        foreach(var c in w.Nodes.Where(n=>n.Board!=null).SelectMany(n=>n.Board!.Cards))
            if(c.TargetBoard.HasValue && ids.Contains(c.TargetBoard.Value)) c.TargetBoard=null;
        if(ids.Contains(w.ActiveBoard)) w.ActiveBoard=w.Nodes.First(n=>n.Board!=null).Id;
    }
    public static Node DuplicateBranch(Workspace w, Node root)
    {
        var branch=Branch(w,root.Id);
        var map=branch.ToDictionary(n=>n.Id,_=>Guid.NewGuid());
        foreach(var source in w.Sources)source.ImportedBoards.AddRange(source.ImportedBoards.Where(map.ContainsKey).Select(id=>map[id]).ToList());
        foreach(var n in branch)
        {
            var copy=Codec.Clone(n);
            copy.Id=map[n.Id];
            if(copy.Parent is Guid p && map.ContainsKey(p))copy.Parent=map[p];
            if(n.Id==root.Id)copy.Name+=" (copy)";
            if(n.Board!=null)
            {
                var clip=CardClipboard.Capture(n.Board,n.Board.Cards.Select(c=>c.Id));
                copy.Board=new Board { Camera=Codec.Clone(n.Board.Camera),NextBubble=n.Board.NextBubble };
                var ids=clip.Paste(copy.Board,new Vec(0,0));
                foreach(var c in copy.Board.Cards)
                    if(c.TargetBoard is Guid t && map.TryGetValue(t,out var newTarget)) c.TargetBoard=newTarget;
                foreach(var path in n.Board.Paths)copy.Board.Paths.Add(new SlidePath { Name=path.Name,Cards=path.Cards.Select(id=>ids[id]).ToList() });
            }
            w.Nodes.Add(copy);
        }
        return w.Nodes.First(n=>n.Id==map[root.Id]);
    }
    public static string[] ParseTags(string text) => text.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
        .Select(tag=>string.Join(" > ",tag.Split('>',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries)))
        .Where(t=>t.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    public static bool MatchesTag(Card c, string prefix) => c.Tags.Any(t=>t.Equals(prefix,StringComparison.OrdinalIgnoreCase)||t.StartsWith(prefix+" > ",StringComparison.OrdinalIgnoreCase));
    public static void Validate(Workspace w)
    {
        void Require(bool ok,string detail) { if(!ok)throw new InvalidDataException("Invalid workspace. "+detail); }
        var nodes=w.Nodes.ToDictionary(n=>n.Id);
        var objectIds=new HashSet<Guid>();
        var sourceIds=w.Sources.Select(s=>s.Id).ToHashSet();
        Require(sourceIds.Count==w.Sources.Count,"Duplicate presentation source.");
        Require(nodes.TryGetValue(w.ActiveBoard,out var current) && current.Board!=null,"The active board is missing.");
        foreach(var n in w.Nodes)
        {
            Require(n.Id!=Guid.Empty && !string.IsNullOrWhiteSpace(n.Name),"A workspace node is unnamed.");
            Require((n.Kind==NodeKind.Project)==(n.Parent==null) && (n.Kind==NodeKind.Board)==(n.Board!=null),"The hierarchy is inconsistent.");
            var seen=new HashSet<Guid>{n.Id};
            for(var p=n.Parent;p.HasValue;p=nodes[p.Value].Parent) Require(nodes.ContainsKey(p.Value)&&seen.Add(p.Value),"Circular or missing parent.");
            if(n.Board is not Board b) continue;
            var items=b.Cards.ToDictionary(c=>c.Id);
            Require(b.NextBubble>=1,"Invalid number bubble counter.");
            Require(double.IsFinite(b.Camera.X)&&double.IsFinite(b.Camera.Y)&&b.Camera.Zoom is >=Camera.MinimumZoom and <=6,"Invalid camera.");
            foreach(var c in b.Cards)
            {
                Require(c.Id!=Guid.Empty && objectIds.Add(c.Id),"Duplicate or empty card identifier.");
                Require(c.FontSize is null or (>=6 and <=96),"Invalid text size.");
                Require(c.Kind!=CardKind.Stamp || Enum.IsDefined(c.StampShape),"Invalid stamp shape.");
                Require(c.Highlights!=null && c.Highlights.All(h=>h is {Regions.Count:>0} && Enum.IsDefined(h.Color)
                    && h.Regions.All(r=>r.X>=0 && r.Y>=0 && r.W>0 && r.H>0 && r.Right<=1.000001 && r.Bottom<=1.000001)),
                    "Invalid slide highlight.");
                if(c.SourceId is Guid sourceId)Require(sourceIds.Contains(sourceId) && !string.IsNullOrEmpty(c.SlideKey),"Missing slide source or identity.");
                Require(double.IsFinite(c.X)&&double.IsFinite(c.Y)&&double.IsFinite(c.Width)&&double.IsFinite(c.Height)&&c.Width>=20&&c.Height>=20,"Invalid card size or position.");
                seen.Clear(); seen.Add(c.Id);
                for(var p=c.GroupId;p.HasValue;p=items[p.Value].GroupId)
                    Require(items.TryGetValue(p.Value,out var g)&&g.Kind==CardKind.Group&&seen.Add(p.Value),"Invalid group membership.");
                Require(c.Pins.All(p=>p.Id!=Guid.Empty && objectIds.Add(p.Id) && p.U is >=0 and <=1 && p.V is >=0 and <=1),"Invalid pin.");
                if(c.TargetBoard is Guid target) Require(nodes.TryGetValue(target,out var t)&&t.Board!=null,"Missing portal destination.");
            }
            bool EndpointExists(Endpoint e) => items.TryGetValue(e.CardId,out var c) && (!e.PinId.HasValue||c.Pins.Any(p=>p.Id==e.PinId));
            Require(b.Threads.All(t=>t.Id!=Guid.Empty && objectIds.Add(t.Id) && EndpointExists(t.From)&&EndpointExists(t.To)),"Invalid string identity or endpoint.");
            Require(b.Threads.All(t=>t.GroupId==null || items.TryGetValue(t.GroupId.Value,out var owner) && owner.Kind==CardKind.Group),"Invalid string group.");
            Require(b.Paths.All(path=>path.Cards.All(id=>items.TryGetValue(id,out var c)&&c.Kind==CardKind.Slide)),"A path contains a missing slide.");
        }
    }
}
public sealed class CardClipboard
{
    public List<Card> Cards { get; set; }=[];
    public List<ThreadLink> Threads { get; set; }=[];
    public static CardClipboard Capture(Board b,IEnumerable<Guid> selection)
    {
        var ids=new BoardGraph(b).WithMembers(selection);
        return Codec.Clone(new CardClipboard { Cards=b.Cards.Where(c=>ids.Contains(c.Id)).ToList(),Threads=b.Threads.Where(t=>ids.Contains(t.From.CardId)&&ids.Contains(t.To.CardId)).ToList() });
    }
    public Dictionary<Guid,Guid> Paste(Board b,Vec offset)
    {
        var copy=Codec.Clone(this);
        var items=copy.Cards.ToDictionary(c=>c.Id,_=>Guid.NewGuid());
        var pins=copy.Cards.SelectMany(c=>c.Pins).ToDictionary(p=>p.Id,_=>Guid.NewGuid());
        foreach(var c in copy.Cards)
        {
            c.Id=items[c.Id]; c.X+=offset.X; c.Y+=offset.Y;
            c.GroupId=c.GroupId is Guid parent && items.TryGetValue(parent,out var group) ? group : null;
            foreach(var p in c.Pins)p.Id=pins[p.Id];
            b.Cards.Add(c);
        }
        Endpoint Map(Endpoint e) => new(items[e.CardId],e.PinId is Guid p?pins[p]:null);
        foreach(var t in copy.Threads)
        {
            t.Id=Guid.NewGuid(); t.From=Map(t.From);t.To=Map(t.To);
            t.GroupId=t.GroupId is Guid parent && items.TryGetValue(parent,out var group) ? group : null;
            b.Threads.Add(t);
        }
        return items;
    }
}
public sealed class History(Workspace workspace)
{
    private readonly List<(string Name,string Before,string After)> undo=[];
    private readonly Stack<(string Name,string Before,string After)> redo=[];
    public Workspace State { get; private set; }=workspace;
    public bool CanUndo=>undo.Count!=0;
    public bool CanRedo=>redo.Count!=0;
    public event Action? Changed;
    public void Edit(string name,Action<Workspace> operation)
    {
        var before=Codec.Write(State);
        try { operation(State); Commit(name,before); }
        catch { State=Codec.Read<Workspace>(before);Changed?.Invoke();throw; }
    }
    public void Commit(string name,string before)
    {
        WorkspaceOps.Validate(State);
        var after=Codec.Write(State);
        if(after==before)return;
        undo.Add((name,before,after)); if(undo.Count>40)undo.RemoveAt(0);
        redo.Clear(); Changed?.Invoke();
    }
    public void Undo()
    {
        if(!CanUndo)return;
        var step=undo[^1];undo.RemoveAt(undo.Count-1);redo.Push(step);State=Codec.Read<Workspace>(step.Before);Changed?.Invoke();
    }
    public void Redo()
    {
        if(!redo.TryPop(out var step))return;
        undo.Add(step);State=Codec.Read<Workspace>(step.After);Changed?.Invoke();
    }
}
