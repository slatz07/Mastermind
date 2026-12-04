namespace Mastermind.Core;

public sealed record RenderedSlide(string Key,int Number,string Title,string Notes,double Aspect,string Image,string Thumbnail);
public sealed record DeckResult(string SourcePath,string Version,long LastWrite,List<RenderedSlide> Slides,string Provider);
public sealed record ImportLayout(LayoutKind Kind=LayoutKind.Grid,int Columns=3,double Width=292,double Spacing=36);
public static class SlideImport
{
    public static Vec Position(int index,ImportLayout layout,Vec start,double maxHeight)
    {
        var cols=Math.Max(1,layout.Columns);var dx=layout.Width+layout.Spacing;var dy=maxHeight+layout.Spacing;
        return start + (layout.Kind switch
        {
            LayoutKind.Horizontal => new Vec(index*dx,0), LayoutKind.Vertical => new Vec(0,index*dy),
            LayoutKind.Deck => new Vec(index*6,index*6), _ => new Vec((index%cols)*dx,(index/cols)*dy)
        });
    }
    public static List<Card> Apply(Workspace w,DeckSource source,DeckResult result,Board board,ImportLayout layout,Vec origin,Guid? group=null,
        IReadOnlyDictionary<string,string>? remap=null,bool refresh=false,IReadOnlySet<string>? addKeys=null,IReadOnlySet<string>? detachKeys=null)
    {
        if(result.Slides.Count==0)throw new InvalidDataException("The presentation contains no slides.");
        var incoming=result.Slides.ToDictionary(s=>s.Key);
        var existing=board.Cards.Where(c=>c.SourceId==source.Id && !c.SourceDetached).ToList();
        if(detachKeys!=null) foreach(var archived in existing.Where(c=>c.SlideKey!=null && detachKeys.Contains(c.SlideKey)))
        {
            archived.SourceDetached=true;
            archived.SourceRemoved=true;
        }
        existing.RemoveAll(c=>c.SourceDetached);
        var byKey=existing.Where(c=>c.SlideKey!=null).ToLookup(c=>remap!=null&&remap.TryGetValue(c.SlideKey!,out var key)?key:c.SlideKey!);
        if(refresh)foreach(var c in existing)
        {
            var key=remap!=null && remap.TryGetValue(c.SlideKey!,out var k)?k:c.SlideKey!;
            if(!incoming.ContainsKey(key))c.SourceRemoved=true;
        }
        var newItems=new List<Card>();
        var maxHeight=result.Slides.Max(s=>layout.Width/s.Aspect)+36;
        foreach(var slide in result.Slides)
        {
            var matches=byKey[slide.Key].ToList();
            if(matches.Count==0)
            {
                if(addKeys!=null && !addKeys.Contains(slide.Key))continue;
                var p=Position(newItems.Count,layout,origin,maxHeight);
                var c=new Card{Kind=CardKind.Slide,Width=layout.Width,Height=layout.Width/slide.Aspect+36,X=p.X,Y=p.Y,GroupId=group,Z=board.Cards.Count};
                board.Cards.Add(c);newItems.Add(c);matches.Add(c);
            }
            foreach(var c in matches)
            {
                c.SourceId=source.Id;c.SlideKey=slide.Key;c.SourceVersion=result.Version;c.SlideNumber=slide.Number;c.Asset=slide.Image;c.Thumbnail=slide.Thumbnail;
                if(c.SourceTitle==null || c.Title==c.SourceTitle)c.Title=slide.Title;
                c.SourceRemoved=false;c.SpeakerNotes=slide.Notes;c.SourceTitle=slide.Title;c.Aspect=slide.Aspect;
            }
        }
        if(group is Guid g && newItems.Count>0)
        {
            var container=board.Cards.First(c=>c.Id==g);
            var extent=newItems.Select(c=>c.Bounds).Append(container.Bounds).Aggregate(Box.Union);
            container.Width=Math.Max(container.Width,extent.Right-container.X+24);container.Height=Math.Max(container.Height,extent.Bottom-container.Y+24);
        }
        source.Path=result.SourcePath;source.Version=result.Version;source.LastWriteUtc=result.LastWrite;
        source.SlideKeys=result.Slides.Select(s=>s.Key).ToList();
        if(!refresh && w.Nodes.FirstOrDefault(n=>ReferenceEquals(n.Board,board)) is Node owner && !source.ImportedBoards.Contains(owner.Id))
            source.ImportedBoards.Add(owner.Id);
        if(w.Sources.All(s=>s.Id!=source.Id))w.Sources.Add(source);
        return newItems;
    }
}
