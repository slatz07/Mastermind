using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Mastermind.Core;

namespace Mastermind.Storage;

public sealed partial class AssetVault : IAssetVault
{
    public string DirectoryPath { get; }
    public AssetVault(string path) { DirectoryPath=Path.GetFullPath(path);Directory.CreateDirectory(DirectoryPath); }
    [GeneratedRegex("^[a-f0-9]{64}\\.[a-z0-9]{1,12}\\z",RegexOptions.CultureInvariant)]
    private static partial Regex KeyPattern();
    public string Resolve(string key)
    {
        if(!KeyPattern().IsMatch(key))throw new InvalidDataException("Invalid managed asset name.");
        return Path.Combine(DirectoryPath,key);
    }
    public string Put(string file)
    {
        using var stream=File.OpenRead(file);return Put(stream,Path.GetExtension(file));
    }
    public string Put(Stream data,string extension)=>Store(data,extension,null);
    public void Restore(Stream data,string key)
    {
        Resolve(key);
        Store(data,Path.GetExtension(key),key);
    }
    private string Store(Stream data,string extension,string? requiredKey)
    {
        extension=extension.TrimStart('.').ToLowerInvariant();
        if(extension.Length is <1 or >12 || !extension.All(char.IsAsciiLetterOrDigit))extension="bin";
        var temporary=Path.Combine(DirectoryPath,"import-"+Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            string hash;
            using(var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))
            { data.CopyTo(file);file.Position=0;hash=Convert.ToHexStringLower(SHA256.HashData(file)); }
            var key=hash+"."+extension;var target=Resolve(key);
            if(requiredKey!=null && key!=requiredKey)throw new InvalidDataException("An asset failed its integrity check.");
            if(requiredKey!=null && File.Exists(target))
            {
                bool matches;
                using(var existing=File.OpenRead(target))matches=Convert.ToHexStringLower(SHA256.HashData(existing))==hash;
                if(!matches)File.Move(temporary,target,true);
                return key;
            }
            if(!File.Exists(target))
            {
                try { File.Move(temporary,target); }
                catch(IOException) when(File.Exists(target)) { }
            }
            return key;
        }
        finally { File.Delete(temporary); }
    }
}
