namespace Mastermind.Core;

// A large container or a long string goes in the overflow set instead of filling thousands of bins.
public sealed class SpatialIndex<T> where T:notnull
{
    private const double Size=512;
    private readonly Dictionary<(long,long),List<T>> cells=[];
    private readonly Dictionary<T,Box> boxes=[];
    private readonly List<T> broad=[];
    private static long Cell(double d)=>(long)Math.Floor(d/Size);
    public void Add(T item, Box b)
    {
        boxes[item]=b;
        var x0=Cell(b.X);var x1=Cell(b.Right);var y0=Cell(b.Y);var y1=Cell(b.Bottom);
        if(x1-x0>32||y1-y0>32){broad.Add(item);return;}
        for(var x=x0;x<=x1;x++)for(var y=y0;y<=y1;y++)
        {
            if(!cells.TryGetValue((x,y),out var bin))cells[(x,y)]=bin=[];
            bin.Add(item);
        }
    }
    public HashSet<T> Query(Box b)
    {
        var found=new HashSet<T>();
        var x0=Cell(b.X);var x1=Cell(b.Right);var y0=Cell(b.Y);var y1=Cell(b.Bottom);
        if(x1-x0>64||y1-y0>64)return boxes.Where(p=>p.Value.Intersects(b)).Select(p=>p.Key).ToHashSet();
        foreach(var item in broad)if(boxes[item].Intersects(b))found.Add(item);
        for(var x=x0;x<=x1;x++)for(var y=y0;y<=y1;y++)
            if(cells.TryGetValue((x,y),out var bin))foreach(var item in bin)if(boxes[item].Intersects(b))found.Add(item);
        return found;
    }
}
