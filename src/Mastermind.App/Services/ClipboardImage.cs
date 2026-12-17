using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Mastermind.App;

internal static class ClipboardImage
{
    private const int DibV5=17; // Windows CF_DIBV5 has no named WPF DataFormats constant.

    internal static BitmapSource? Read(IDataObject data)
    {
        // Browsers often supply a URL and HTML alongside the pixels. Prefer PNG for transparency.
        foreach(var format in new[]{"PNG","image/png","image/jpeg","image/gif","image/bmp","image/webp",
            DataFormats.Bitmap,DataFormats.Dib,DataFormats.GetDataFormat(DibV5).Name})
        {
            try
            {
                var convert=format==DataFormats.Bitmap;
                if(!data.GetDataPresent(format,convert))continue;
                var value=data.GetData(format,convert);
                if(value is BitmapSource bitmap)return bitmap;
                var bytes=value switch
                {
                    byte[] buffer=>buffer,
                    MemoryStream memory=>memory.ToArray(),
                    Stream stream=>ReadStream(stream),
                    _=>null
                };
                if(bytes==null||bytes.Length==0)continue;
                if(format=="PNG" || format.StartsWith("image/",StringComparison.Ordinal))
                {
                    using var input=new MemoryStream(bytes,false);
                    return BitmapDecoder.Create(input,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0];
                }
                if(ReadDib(bytes) is { } dib)return dib;
            }
            catch(Exception ex) when(ex is IOException or NotSupportedException or InvalidOperationException
                or ArgumentException or FormatException or ExternalException)
            {
                // A bad or unavailable representation need not invalidate the other image formats.
            }
        }
        return null;
    }

    private static byte[] ReadStream(Stream stream)
    {
        var original=stream.CanSeek?stream.Position:0;
        try
        {
            if(stream.CanSeek)stream.Position=0;
            using var copy=new MemoryStream();
            stream.CopyTo(copy);
            return copy.ToArray();
        }
        finally { if(stream.CanSeek)stream.Position=original; }
    }

    private static BitmapSource? ReadDib(byte[] dib)
    {
        // CF_DIB and CF_DIBV5 omit the 14-byte file header needed by the WPF BMP decoder.
        if(dib.Length<40)return null;
        var header=BitConverter.ToUInt32(dib,0);
        if(header<40||header>dib.Length)return null;
        var depth=BitConverter.ToUInt16(dib,14);
        var compression=BitConverter.ToUInt32(dib,16);
        var colors=BitConverter.ToUInt32(dib,32);
        if(colors==0&&depth<=8)colors=1u<<depth;
        var masks=header==40?compression switch{3=>12,6=>16,_=>0}:0;
        var offset=header+4L*colors+masks;
        if(offset>=dib.Length)return null;
        using var bmp=new MemoryStream(dib.Length+14);
        using var writer=new BinaryWriter(bmp);
        writer.Write((ushort)0x4D42);
        writer.Write(dib.Length+14);
        writer.Write(0);
        writer.Write((int)offset+14);
        writer.Write(dib);
        bmp.Position=0;
        return new BmpBitmapDecoder(bmp,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0];
    }
}
