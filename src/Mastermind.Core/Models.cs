using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mastermind.Core;

public enum NodeKind { Project, Folder, Board }
public enum CardKind { Slide, Sticky, Text, Group, Portal, Image, Pdf, File, Link, NumberBubble }
public enum StringShape { Yarn, Straight, Curve, Bracket, Brace }
public enum ConnectionOrientation { Horizontal, Vertical }
public enum StringPattern { Solid, Dashed, Dotted }
public enum Direction { Undirected, Forward, Both }
public enum LayoutKind { Grid, Horizontal, Vertical, Deck, InsideGroup }
public enum Appearance { Paper, Midnight, Cork, Blackboard, Corporate }

public readonly record struct Vec(double X, double Y)
{
    public static Vec operator +(Vec a, Vec b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec operator -(Vec a, Vec b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec operator *(Vec a, double s) => new(a.X * s, a.Y * s);
}
public readonly record struct Box(double X, double Y, double W, double H)
{
    public double Right => X + W;
    public double Bottom => Y + H;
    public Vec Center => new(X + W / 2, Y + H / 2);
    public bool Contains(Vec p) => p.X >= X && p.X <= Right && p.Y >= Y && p.Y <= Bottom;
    public bool Intersects(Box b) => X <= b.Right && Right >= b.X && Y <= b.Bottom && Bottom >= b.Y;
    public Box Pad(double n) => new(X - n, Y - n, W + 2*n, H + 2*n);
    public static Box From(Vec a, Vec b) => new(Math.Min(a.X,b.X), Math.Min(a.Y,b.Y), Math.Abs(b.X-a.X), Math.Abs(b.Y-a.Y));
    public static Box Union(Box a, Box b) => new(Math.Min(a.X,b.X), Math.Min(a.Y,b.Y), Math.Max(a.Right,b.Right)-Math.Min(a.X,b.X), Math.Max(a.Bottom,b.Bottom)-Math.Min(a.Y,b.Y));
}
public sealed class Camera
{
    public const double MinimumZoom = .001;
    public double X { get; set; }
    public double Y { get; set; }
    public double Zoom { get; set; } = 1;
    public bool Initialized { get; set; }
    public Vec ToWorld(Vec p) => new(X + p.X / Zoom, Y + p.Y / Zoom);
    public Vec ToScreen(Vec p) => new((p.X-X)*Zoom,(p.Y-Y)*Zoom);
    public void ZoomAt(Vec screen, double factor)
    {
        var anchor = ToWorld(screen);
        Zoom = Math.Clamp(Zoom * factor, MinimumZoom, 6);
        X = anchor.X - screen.X / Zoom;
        Y = anchor.Y - screen.Y / Zoom;
        Initialized = true;
    }
    public void Fit(Box bounds, double width, double height)
    {
        if (width < 20 || height < 20) return;
        Zoom = Math.Clamp(Math.Min(width / Math.Max(1,bounds.W), height / Math.Max(1,bounds.H)), MinimumZoom, 1.35);
        X = bounds.Center.X - width / (2*Zoom);
        Y = bounds.Center.Y - height / (2*Zoom);
        Initialized = true;
    }
}
public sealed class Pin
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public double U { get; set; } = .5;
    public double V { get; set; } = .5;
    public string Color { get; set; } = "#B93246";
}
public sealed record DocumentPage(string Source, string[] Comments, double PdfTop=0, double PdfBottom=1);
public sealed class Card
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public CardKind Kind { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string? RichText { get; set; }
    public string? FontColor { get; set; }
    public double? FontSize { get; set; }
    public DocumentPage? Page { get; set; }
    public string Color { get; set; } = "#B93246";
    public string BorderColor { get; set; } = "#B93246";
    public double Opacity { get; set; } = .12;
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; } = 260;
    public double Height { get; set; } = 170;
    public int Z { get; set; }
    public Guid? GroupId { get; set; }
    public bool Collapsed { get; set; }
    public Guid? TargetBoard { get; set; }
    public List<string> Tags { get; set; } = [];
    public List<Pin> Pins { get; set; } = [];
    public string? Asset { get; set; }
    public string? Thumbnail { get; set; }
    public string? FileName { get; set; }
    public string? Link { get; set; }
    public Guid? SourceId { get; set; }
    public string? SlideKey { get; set; }
    public string? SourceTitle { get; set; }
    public string? SourceVersion { get; set; }
    public int SlideNumber { get; set; }
    public string SpeakerNotes { get; set; } = "";
    public string? EditedNotes { get; set; }
    public double Aspect { get; set; } = 16d/9;
    public bool SourceRemoved { get; set; }
    public bool SourceDetached { get; set; }
    [JsonIgnore] public double TextSize => FontSize ?? (Kind switch { CardKind.Group=>15, CardKind.Sticky=>18, _=>13 });
    [JsonIgnore] public Box Bounds => Collapsed && Kind == CardKind.Group ? new(X,Y,Math.Min(Width,255),Math.Max(68,40+TextSize*1.4)) : new(X,Y,Width,Height);
}
public readonly record struct Endpoint(Guid CardId, Guid? PinId = null);
public sealed class ThreadLink
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Endpoint From { get; set; }
    public Endpoint To { get; set; }
    public string Label { get; set; } = "";
    public string Color { get; set; } = "#B93246";
    public double Thickness { get; set; } = 2.5;
    public double Opacity { get; set; } = .95;
    public double Bend { get; set; } = .35;
    public double Sag { get; set; } = 40;
    public StringShape Shape { get; set; } = StringShape.Yarn;
    public ConnectionOrientation Orientation { get; set; }
    public bool IsConnection { get; set; }
    // Ordinary strings follow their endpoints. Edit Ties can also explicitly unassign a string.
    public bool OverrideGroup { get; set; }
    public Guid? GroupId { get; set; }
    public StringPattern Pattern { get; set; }
    public Direction Direction { get; set; }
}
public sealed class SlidePath
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Presentation path";
    public List<Guid> Cards { get; set; } = [];
}
public sealed class Board
{
    public int NextBubble { get; set; } = 1;
    public List<Card> Cards { get; set; } = [];
    public List<ThreadLink> Threads { get; set; } = [];
    public List<SlidePath> Paths { get; set; } = [];
    public Camera Camera { get; set; } = new();
}
public sealed class Node
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? Parent { get; set; }
    public NodeKind Kind { get; set; } = NodeKind.Board;
    public string Name { get; set; } = "Untitled board";
    public Board? Board { get; set; }
    public bool Expanded { get; set; } = true;
    public override string ToString() => Name;
}
public sealed class DeckSource
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Path { get; set; } = "";
    public string Version { get; set; } = "";
    public long LastWriteUtc { get; set; }
    public List<string> SlideKeys { get; set; } = [];
    public List<Guid> ImportedBoards { get; set; } = [];
}
public sealed class Preferences
{
    public Appearance Theme { get; set; }
    public bool Grid { get; set; } = true;
    public bool Snap { get; set; } = true;
    public bool WatchSources { get; set; }
    public bool CheckForAppUpdates { get; set; } = true;
    public bool HideUnmatchedTags { get; set; }
    public List<Guid> RecentBoards { get; set; } = [];
}
public sealed class Workspace
{
    public List<Node> Nodes { get; set; } = [];
    public List<DeckSource> Sources { get; set; } = [];
    public Guid ActiveBoard { get; set; }
    public Preferences Settings { get; set; } = new();
    [JsonIgnore] public Node Active => Nodes.First(n => n.Id == ActiveBoard);
    [JsonIgnore] public Board Board => Active.Board!;
    public static Workspace Empty(string name = "My workspace")
    {
        var root = new Node { Kind = NodeKind.Project, Name = name };
        var first = new Node { Parent = root.Id, Name = "Untitled board", Board = new() };
        return new Workspace { Nodes = [root,first], ActiveBoard = first.Id };
    }
}
public static class Codec
{
    public static readonly JsonSerializerOptions Options = new() { Converters = { new JsonStringEnumConverter() } };
    public static string Write<T>(T value) => JsonSerializer.Serialize(value, Options);
    public static T Read<T>(string json) => JsonSerializer.Deserialize<T>(json,Options) ?? throw new InvalidDataException("Empty workspace record.");
    public static T Clone<T>(T value) => Read<T>(Write(value));
}
