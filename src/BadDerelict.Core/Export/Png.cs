using System.Buffers.Binary;
using System.IO.Compression;

namespace BadDerelict.Core.Export;

/// <summary>Minimal 8-bit RGB PNG encoder.</summary>
public static class Png
{
    private static readonly uint[] Table = Enumerable.Range(0, 256).Select(i =>
    {
        uint c = (uint)i;
        for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
        return c;
    }).ToArray();

    public static byte[] Encode(int w, int h, byte[] rgb)
    {
        using var ms = new MemoryStream();
        ms.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr, w); BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), h);
        ihdr[8] = 8; ihdr[9] = 2;
        Chunk(ms, "IHDR", ihdr);
        using var z = new MemoryStream();
        using (var d = new ZLibStream(z, CompressionLevel.Optimal, true))
        {
            var row = new byte[w * 3 + 1]; row[0] = 1; // Sub filter: cheap and good for smooth images
            for (int y = 0; y < h; y++)
            {
                for (int i = 0; i < w * 3; i++) row[i + 1] = (byte)(rgb[y * w * 3 + i] - (i >= 3 ? rgb[y * w * 3 + i - 3] : 0));
                d.Write(row);
            }
        }
        Chunk(ms, "IDAT", z.ToArray());
        Chunk(ms, "IEND", []);
        return ms.ToArray();
    }

    private static void Chunk(Stream s, string type, byte[] data)
    {
        var buf = new byte[data.Length + 12];
        BinaryPrimitives.WriteInt32BigEndian(buf, data.Length);
        for (int i = 0; i < 4; i++) buf[4 + i] = (byte)type[i];
        data.CopyTo(buf, 8);
        uint c = 0xFFFFFFFF;
        foreach (byte b in buf.AsSpan(4, data.Length + 4)) c = Table[(c ^ b) & 255] ^ (c >> 8);
        BinaryPrimitives.WriteUInt32BigEndian(buf.AsSpan(data.Length + 8), ~c);
        s.Write(buf);
    }
}
