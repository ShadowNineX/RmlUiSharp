using System.Buffers.Binary;

namespace RmlUiSharp;

// Linked only into backends that need the reference renderer's TGA support.
internal static class Tga
{
    internal static (byte[] Pixels, int Width, int Height)? Load(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        using var stream = RmlUi.OpenTexture(source);
        if (stream is null) return null;
        Span<byte> header = stackalloc byte[18];
        if (stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) != header.Length ||
            header[1] != 0 || header[2] != 2 || header[16] is not (24 or 32) || (header[17] & 0xC0) != 0)
            return null;

        var width = BinaryPrimitives.ReadUInt16LittleEndian(header[12..]);
        var height = BinaryPrimitives.ReadUInt16LittleEndian(header[14..]);
        int channels = header[16] / 8;
        long count = (long)width * height;
        if (count == 0 || count > 256 * 1024 * 1024 / 4) return null;
        if (stream.CanSeek && stream.Length - stream.Position < header[0] + count * channels) return null;

        Span<byte> id = stackalloc byte[header[0]];
        if (stream.ReadAtLeast(id, id.Length, throwOnEndOfStream: false) != id.Length) return null;
        var pixels = new byte[(int)count * 4];
        var row = new byte[width * channels];
        for (int y = 0; y < height; y++)
        {
            if (stream.ReadAtLeast(row, row.Length, throwOnEndOfStream: false) != row.Length) return null;
            int destY = (header[17] & 32) != 0 ? y : height - y - 1;
            for (int x = 0; x < width; x++)
            {
                int destX = (header[17] & 16) != 0 ? width - x - 1 : x;
                int i = channels * x;
                int j = (destY * width + destX) * 4;
                byte alpha = channels == 4 ? row[i + 3] : byte.MaxValue;
                pixels[j] = (byte)(row[i + 2] * alpha / 255);
                pixels[j + 1] = (byte)(row[i + 1] * alpha / 255);
                pixels[j + 2] = (byte)(row[i] * alpha / 255);
                pixels[j + 3] = alpha;
            }
        }
        return (pixels, width, height);
    }
}
