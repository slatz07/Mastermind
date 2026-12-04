using System.IO.Compression;
using System.Security.Cryptography;
using Mastermind.Core;

namespace Mastermind.Storage;

public static class PortableProject
{
    private const long MaxTotal=8L*1024*1024*1024;
    public static void Write(string file,Workspace w,IAssetVault vault)
    {
        WorkspaceOps.Validate(w);
        var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var zip=ZipFile.Open(tmp,ZipArchiveMode.Create))
            {
                using(var writer=new StreamWriter(zip.CreateEntry("workspace.json").Open()))writer.Write(Codec.Write(w));
                foreach(var key in AssetReferences.All(w))
                {
                    using var input=File.OpenRead(vault.Resolve(key));
                    Verify(input,key);
                    input.Position=0;
                    using var output=zip.CreateEntry("assets/"+key,CompressionLevel.NoCompression).Open();
                    input.CopyTo(output);
                }
            }
            File.Move(tmp,file,true);
        }
        finally {File.Delete(tmp);}
    }
    public static Workspace Read(string file,IAssetVault vault)
    {
        using var zip=ZipFile.OpenRead(file);
        if(zip.Entries.Count>100000 || zip.Entries.Sum(e=>e.Length)>MaxTotal)throw new InvalidDataException("This backup exceeds the workspace import limits.");
        var meta=zip.GetEntry("workspace.json")??throw new InvalidDataException("The backup is missing its workspace.");
        if(meta.Length>128L*1024*1024)throw new InvalidDataException("Workspace metadata is too large.");
        using var reader=new StreamReader(meta.Open());var w=Codec.Read<Workspace>(reader.ReadToEnd());WorkspaceOps.Validate(w);
        var required=AssetReferences.All(w).ToArray();
        var entries=zip.Entries.ToDictionary(e=>e.FullName,StringComparer.Ordinal);
        foreach(var key in required)
        {
            vault.Resolve(key);
            if(!entries.TryGetValue("assets/"+key,out var entry))throw new InvalidDataException("An asset is missing from this backup.");
            using var data=entry.Open();
            Verify(data,key);
        }
        foreach(var key in required)
        {
            using var data=entries["assets/"+key].Open();
            vault.Restore(data,key);
        }
        return w;
    }
    private static void Verify(Stream input,string key)
    {
        if(Convert.ToHexStringLower(SHA256.HashData(input))!=Path.GetFileNameWithoutExtension(key))
            throw new InvalidDataException("An asset failed its integrity check: "+key);
    }
}
