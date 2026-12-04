namespace Mastermind.Core;

public sealed class SourceRefresh
{
    private readonly DeckSource source;
    private readonly DeckResult incoming;
    private readonly List<Node> boards;
    private readonly HashSet<Guid> importedBoards;
    private readonly HashSet<string> ambiguous;
    public IReadOnlyList<Card> Review { get; }
    public IReadOnlyList<RenderedSlide> Candidates { get; }

    public SourceRefresh(Workspace workspace, DeckSource source, DeckResult incoming, IEnumerable<string>? archivedKeys = null)
    {
        this.source = source;
        this.incoming = incoming;
        boards = workspace.Nodes.Where(n => n.Board != null && (source.ImportedBoards.Contains(n.Id) ||
            n.Board.Cards.Any(c => c.SourceId == source.Id))).ToList();
        var prior = boards.SelectMany(n => n.Board!.Cards)
            .Where(c => c.SourceId == source.Id && c.SlideKey != null && !c.SourceDetached)
            .OrderBy(c => c.SourceRemoved).DistinctBy(c => c.SlideKey).ToList();
        var keys = source.SlideKeys.Count > 0 ? source.SlideKeys.ToHashSet() :
            (archivedKeys ?? prior.Where(c => !c.SourceRemoved).Select(c => c.SlideKey!)).ToHashSet();
        // Early workspaces predate explicit import membership. A complete deck is evidence of an import.
        importedBoards = source.ImportedBoards.Count > 0 ? source.ImportedBoards.ToHashSet() :
            boards.Where(n => keys.IsSubsetOf(n.Board!.Cards.Where(c => c.SourceId == source.Id).Select(c => c.SlideKey!)))
                  .Select(n => n.Id).ToHashSet();
        if (source.ImportedBoards.Count == 0 && boards.Count == 1) importedBoards.Add(boards[0].Id);

        var slides = incoming.Slides.ToDictionary(s => s.Key);
        var relocated = !string.Equals(source.Path, incoming.SourcePath, StringComparison.OrdinalIgnoreCase);
        ambiguous = prior.Where(c =>
        {
            if (!c.SlideKey!.StartsWith("sid:", StringComparison.Ordinal) ||
                !slides.TryGetValue(c.SlideKey, out var s) || c.Asset == s.Image) return false;
            var oldTitle = c.SourceTitle ?? c.Title;
            return relocated || oldTitle != s.Title || oldTitle == "Slide " + c.SlideNumber;
        }).Select(c => c.SlideKey!).ToHashSet();
        Review = prior.Where(c => ambiguous.Contains(c.SlideKey!) || !slides.ContainsKey(c.SlideKey!)).ToList();
        Candidates = incoming.Slides.Where(s => ambiguous.Contains(s.Key) || !keys.Contains(s.Key)).ToList();
    }

    public void Apply(Workspace workspace, IReadOnlyDictionary<string,string> matches)
    {
        var candidateKeys = Candidates.Select(s => s.Key).ToHashSet();
        var reviewKeys = Review.Select(c => c.SlideKey!).ToHashSet();
        if (!matches.Keys.All(reviewKeys.Contains) || !matches.Values.All(candidateKeys.Contains) ||
            matches.Values.Distinct().Count() != matches.Count)
            throw new InvalidOperationException("Choose a different replacement for each matched slide.");
        var detach = ambiguous.Where(key => !matches.ContainsKey(key)).ToHashSet();
        var additions = candidateKeys.Except(matches.Values).ToHashSet();
        source.ImportedBoards = importedBoards.ToList();
        foreach (var node in boards)
        {
            var board = node.Board!;
            var origin = board.Cards.Count == 0 ? default : new Vec(board.Cards.Max(c => c.Bounds.Right) + 44, board.Cards.Min(c => c.Y));
            SlideImport.Apply(workspace, source, incoming, board, new(), origin, remap: matches, refresh: true,
                addKeys: importedBoards.Contains(node.Id) ? additions : EmptyKeys, detachKeys: detach);
        }
    }
    private static readonly HashSet<string> EmptyKeys = [];
}
