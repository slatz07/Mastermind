namespace Mastermind.App;

internal sealed record EvidenceFile(CardKind Kind, string Asset, string? Thumbnail, string FileName, string Description);

internal static class EvidenceReader
{
    public static async Task<EvidenceFile> Read(string path, IAssetVault vault, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        var asset = await Task.Run(() => vault.Put(path), cancel).ConfigureAwait(false);
        var stored = vault.Resolve(asset);
        var extension = Path.GetExtension(path).ToLowerInvariant();
        var kind = extension switch
        {
            ".jpg" or ".jpeg" or ".png" or ".bmp" or ".gif" or ".tif" or ".tiff" => CardKind.Image,
            ".pdf" => CardKind.Pdf,
            _ => CardKind.File
        };
        string? preview = null;
        var details = $"{Math.Max(1, new FileInfo(stored).Length / 1024):N0} KB";
        if (kind is CardKind.Image or CardKind.Pdf)
        {
            var temp = Path.GetTempFileName();
            try
            {
                if (kind == CardKind.Pdf)
                {
                    var pages = await PdfSlideRenderer.Thumbnail(stored, temp, cancel).ConfigureAwait(false);
                    details += pages == 1 ? " · 1 page" : $" · {pages} pages";
                }
                else
                    await Task.Run(() => Images.Thumbnail(stored, temp), cancel).ConfigureAwait(false);
                using var image = File.OpenRead(temp);
                preview = vault.Put(image, kind == CardKind.Pdf ? ".png" : ".jpg");
            }
            catch (Exception ex) when (kind == CardKind.Pdf && ex is not OperationCanceledException
                && ex is (System.Runtime.InteropServices.COMException or InvalidDataException or UnauthorizedAccessException or ArgumentException))
            {
                details += " · Preview unavailable";
            }
            finally { File.Delete(temp); }
        }
        cancel.ThrowIfCancellationRequested();
        return new(kind, asset, preview, Path.GetFileName(path), $"{extension.TrimStart('.').ToUpperInvariant()} file · {details}");
    }
}
