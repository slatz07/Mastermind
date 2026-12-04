namespace Mastermind.App;

public static class Demo
{
    public static string DeckPath=>Path.Combine(AppContext.BaseDirectory,"Samples","Working-memory.pptx");
    public const string BundledSource="Samples/Working-memory.pptx";
    internal static void LocateBundledSource(Workspace workspace)
    {
        foreach(var source in workspace.Sources.Where(s=>s.Path==BundledSource))
        {
            using var file=File.OpenRead(DeckPath);
            if(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(file))+".pptx"!=source.Version)continue;
            source.Path=DeckPath;source.LastWriteUtc=File.GetLastWriteTimeUtc(DeckPath).Ticks;
        }
    }
    public static async Task<Workspace> CreateAsync(ImportService importer)
    {
        var w=Workspace.Empty("Cognition lab");var root=w.Nodes[0];var top=w.Active;
        var folder=new Node{Kind=NodeKind.Folder,Name="Seminar boards",Parent=root.Id};w.Nodes.Insert(1,folder);
        top.Name="Working memory";top.Parent=folder.Id;
        var detail=new Node{Name="Reading notes",Parent=top.Id,Board=new()};w.Nodes.Add(detail);
        var source=new DeckSource();var imported=await importer.ReadAsync(DeckPath);
        var slides=SlideImport.Apply(w,source,imported,w.Board,new(Width:290),new(24,62));var a=slides[0];var b=slides[1];var c=slides[2];
        a.X=30;a.Y=64;b.X=400;b.Y=64;c.X=399;c.Y=348;
        a.Tags=["Cognition > Memory"];b.Tags=["Cognition > Attention"];c.Tags=["Cognition > Memory","Seminar"];
        a.Body="Compare the opening task with the attention example on slide 2.";
        var group=BoardGraph.Group(w.Board,[a.Id,b.Id],"Core concepts",default);group.Color="#C0616E";group.Opacity=.055;
        var sticky=new Card{Title="Seminar question",Kind=CardKind.Sticky,Body="What happens to a thought when our attention shifts?",X=30,Y=335,Width=265,Height=143,Color="#F3DE9D",Tags=["Seminar"]};
        var portal=new Card{Title="Reading notes",Kind=CardKind.Portal,TargetBoard=detail.Id,X=30,Y=506,Width=265,Height=70,Color="#677C7D"};
        w.Board.Cards.AddRange([sticky,portal]);
        a.Pins.Add(new(){U=.96,V=.50});b.Pins.Add(new(){U=.04,V=.50});
        w.Board.Threads.Add(new(){From=new(a.Id,a.Pins[0].Id),To=new(b.Id,b.Pins[0].Id),Sag=25});
        w.Board.Threads.Add(new(){From=new(b.Id),To=new(c.Id),Sag=15,Direction=Direction.Forward});
        w.Board.Threads.Add(new(){From=new(sticky.Id),To=new(c.Id),Shape=StringShape.Curve,Pattern=StringPattern.Dashed,Color="#AA7750",Bend=.4});
        w.Board.Paths.Add(new(){Name="Seminar walkthrough",Cards=[a.Id,b.Id,c.Id]});
        detail.Board!.Cards.Add(new Card{Kind=CardKind.Text,Title="Observation log",Body="Write down the cue, the recalled thought, and what helped you connect them.",Width=325,Height=195,Color="#698C87"});
        detail.Board.Cards.Add(new Card{Kind=CardKind.Portal,Title="Working memory",TargetBoard=top.Id,X=385,Y=60,Width=240,Height=86});
        return w;
    }
}
