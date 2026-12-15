namespace Mastermind.Core;

public sealed class BoardGraph
{
    public IReadOnlyDictionary<Guid, Card> Items { get; }
    private readonly ILookup<Guid?,Card> children;
    private readonly ILookup<Guid,Guid> neighbors;

    public BoardGraph(Board board)
    {
        Items = board.Cards.ToDictionary(c => c.Id);
        children = board.Cards.ToLookup(c => c.GroupId);
        neighbors = board.Threads.SelectMany(t => new[] { (t.From.CardId,t.To.CardId), (t.To.CardId,t.From.CardId) }).ToLookup(p=>p.Item1,p=>p.Item2);
    }
    public HashSet<Guid> WithMembers(IEnumerable<Guid> roots)
    {
        var seen = new HashSet<Guid>();
        var queue = new Queue<Guid>(roots);
        while (queue.TryDequeue(out var id) && Items.Count > 0)
            if (seen.Add(id)) foreach (var child in children[id]) queue.Enqueue(child.Id);
        return seen;
    }
    public HashSet<Guid> Connected(IEnumerable<Guid> starts, int depth)
    {
        var seen = starts.ToHashSet();
        var layer = seen.ToArray();
        for (var d = 0; d < depth && layer.Length != 0; d++)
            layer = layer.SelectMany(id=>neighbors[id]).Where(seen.Add).ToArray();
        return seen;
    }
    public Card Representative(Card card)
    {
        var visible = card;
        for(var parent = card.GroupId; parent.HasValue; )
        {
            var group = Items[parent.Value];
            if (group.Collapsed) visible = group;
            parent = group.GroupId;
        }
        return visible;
    }
    public bool IsVisible(Card c) => Representative(c).Id == c.Id;
    public IEnumerable<Card> Parents(Card card)
    {
        for(var id=card.GroupId;id.HasValue;id=Items[id.Value].GroupId)yield return Items[id.Value];
    }
    public Guid? Owner(ThreadLink link)
    {
        if(link.OverrideGroup)return link.GroupId;
        var a=Items[link.From.CardId];
        var b=Items[link.To.CardId];
        if(a.GroupId==b.GroupId)return a.GroupId;
        var groups=Parents(a).Prepend(a).Where(c=>c.Kind==CardKind.Group).Select(c=>c.Id).ToHashSet();
        return Parents(b).Prepend(b).FirstOrDefault(c=>groups.Contains(c.Id))?.Id;
    }
    public int CutTies(Board board,Guid group)
    {
        var members=WithMembers([group]);
        return board.Threads.RemoveAll(t=>Owner(t) is Guid id && members.Contains(id));
    }
    public void Enclose(Card member)
    {
        foreach(var parent in Parents(member))
        {
            var margin=member.Bounds.Pad(20);
            var header=Math.Max(24,parent.TextSize*1.5);
            var bounds=Box.Union(new(parent.X,parent.Y,parent.Width,parent.Height),
                new(margin.X,margin.Y-header,margin.W,margin.H+header));
            parent.X=bounds.X;parent.Y=bounds.Y;parent.Width=bounds.W;parent.Height=bounds.H;
            member=parent;
        }
    }
    public bool TryLine(ThreadLink link, out Vec a, out Vec b)
    {
        if(link.OverrideGroup && link.GroupId is Guid id && (Items[id].Collapsed || !IsVisible(Items[id])))
        {a=b=default;return false;}
        var left = Representative(Items[link.From.CardId]);
        var right = Representative(Items[link.To.CardId]);
        a = left.Bounds.Center; b = right.Bounds.Center;
        if (left.Id == right.Id && (left.Id != link.From.CardId || right.Id != link.To.CardId)) return false;
        a = Anchor(left,link.From,b);
        b = Anchor(right,link.To,a);
        return true;
    }
    private static Vec Anchor(Card card, Endpoint end, Vec other)
    {
        var bounds = card.Bounds;
        var pin = card.Id == end.CardId && !card.Collapsed ? card.Pins.Find(p=>p.Id==end.PinId) : null;
        if (pin != null) return new(bounds.X+pin.U*bounds.W,bounds.Y+pin.V*bounds.H);
        var d = other - bounds.Center;
        var scale = Math.Max(Math.Abs(d.X)/(bounds.W/2),Math.Abs(d.Y)/(bounds.H/2));
        return scale < .00001 ? bounds.Center : bounds.Center + d*(1/scale);
    }
    public static Card Group(Board board, IEnumerable<Guid> selected, string name, Vec origin)
    {
        var members = board.Cards.Where(c=>selected.Contains(c.Id)).ToList();
        var ids = members.Select(c=>c.Id).ToHashSet();
        var roots = members.Where(c=>!HasAncestor(c,ids,board)).ToList();
        var bounds = members.Count == 0 ? new Box(origin.X,origin.Y,420,240) : members.Select(c=>c.Bounds).Aggregate(Box.Union).Pad(26);
        var commonParent = roots.Count > 0 && roots.All(c=>c.GroupId == roots[0].GroupId) ? roots[0].GroupId : null;
        var group = new Card { Kind=CardKind.Group,Title=name, X=bounds.X,Y=bounds.Y-24,Width=bounds.W,Height=bounds.H+24,GroupId=commonParent };
        board.Cards.Add(group);
        foreach(var c in roots) c.GroupId=group.Id;
        new BoardGraph(board).Enclose(group);
        return group;
    }
    private static bool HasAncestor(Card c, HashSet<Guid> ids, Board board)
    {
        var parent=c.GroupId;
        while(parent.HasValue) { if(ids.Contains(parent.Value))return true; parent=board.Cards.First(x=>x.Id==parent).GroupId; }
        return false;
    }
    public void SetGroup(Card card, Guid? parent)
    {
        if(parent is Guid p && (!Items.TryGetValue(p,out var group) || group.Kind!=CardKind.Group || WithMembers([card.Id]).Contains(p)))
            throw new InvalidOperationException("Choose a group outside this object's descendants.");
        card.GroupId=parent;
    }
    public void Move(IEnumerable<Guid> selection, Vec delta)
    {
        foreach(var id in WithMembers(selection)) { var c=Items[id]; c.X+=delta.X; c.Y+=delta.Y; }
    }
    public static void Remove(Board board, HashSet<Guid> ids)
    {
        var all = new BoardGraph(board).WithMembers(ids);
        board.Cards.RemoveAll(c=>all.Contains(c.Id));
        board.Threads.RemoveAll(t=>all.Contains(t.From.CardId)||all.Contains(t.To.CardId));
        foreach(var t in board.Threads)if(t.GroupId is Guid owner && all.Contains(owner))t.GroupId=null;
        foreach(var path in board.Paths) path.Cards.RemoveAll(all.Contains);
    }
    public static void RemovePin(Board board, Card c, Guid pin)
    {
        c.Pins.RemoveAll(p=>p.Id==pin);
        board.Threads.RemoveAll(t=>t.From==new Endpoint(c.Id,pin)||t.To==new Endpoint(c.Id,pin));
    }
}
