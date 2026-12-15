namespace Mastermind.Core;

public interface IAssetVault
{
    string Put(string file);
    string Put(Stream data,string extension);
    void Restore(Stream data,string key);
    string Resolve(string key);
}
public static class AssetReferences
{
    public static IEnumerable<string> All(Workspace workspace) => workspace.Nodes.Where(n=>n.Board!=null)
        .SelectMany(n=>n.Board!.Cards).SelectMany(c=>new[]{c.Asset,c.Thumbnail,c.SourceVersion,c.Page?.Source})
        .Concat(workspace.Sources.Select(s=>s.Version))
        .Where(s=>!string.IsNullOrWhiteSpace(s)).Select(s=>s!).Distinct(StringComparer.Ordinal);
}
