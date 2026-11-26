using System.Buffers.Binary;
using System.IO.Compression;

namespace Bolt.SideBySide;

/// <summary>Turns the bytes of a 24-bit uncompressed BMP file (rows bottom-up, BGR, rows padded to 4 bytes) into a PNG file
/// (8-bit RGB, no filtering, zlib from the framework, CRC32 from a table). No NuGet package is involved.</summary>
static class PngWriter
{
    static readonly byte[] Signature = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

    static readonly uint[] CrcTable = MakeCrcTable();

    static uint[] MakeCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[n] = c;
        }
        return table;
    }

    internal static uint Crc32(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        var c = 0xFFFFFFFFu;
        foreach (var b in type) c = CrcTable[(c ^ b) & 0xFF] ^ (c >> 8);
        foreach (var b in data) c = CrcTable[(c ^ b) & 0xFF] ^ (c >> 8);
        return c ^ 0xFFFFFFFFu;
    }

    /// <summary>The PNG file for the BMP file. Throws <see cref="ArgumentException"/> when the bytes are not a 24-bit
    /// uncompressed BMP with positive width and height.</summary>
    public static byte[] FromBmp(ReadOnlySpan<byte> bmp)
    {
        if (bmp.Length < 54 || bmp[0] != 'B' || bmp[1] != 'M')
            throw new ArgumentException("Not a BMP file.");
        var offset = BinaryPrimitives.ReadInt32LittleEndian(bmp[10..]);
        var width = BinaryPrimitives.ReadInt32LittleEndian(bmp[18..]);
        var height = BinaryPrimitives.ReadInt32LittleEndian(bmp[22..]);
        var bits = BinaryPrimitives.ReadInt16LittleEndian(bmp[28..]);
        var compression = BinaryPrimitives.ReadInt32LittleEndian(bmp[30..]);
        if (bits != 24 || compression != 0 || width < 1 || height < 1)
            throw new ArgumentException("Only uncompressed 24-bit BMP files with a positive width and height are supported.");
        var rowSize = ((long)width * 3 + 3) & ~3L;
        if (offset < 54 || offset + rowSize * height > bmp.Length)
            throw new ArgumentException("The BMP file is shorter than its header says.");

        var raw = new byte[((long)width * 3 + 1) * height];
        var o = 0;
        for (var y = 0; y < height; y++)
        {
            raw[o++] = 0; // filter: none
            var row = bmp[(int)(offset + rowSize * (height - 1 - y))..];
            for (var x = 0; x < width; x++, o += 3)
            {
                raw[o] = row[x * 3 + 2];
                raw[o + 1] = row[x * 3 + 1];
                raw[o + 2] = row[x * 3];
            }
        }

        using var png = new MemoryStream();
        png.Write(Signature);
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8; // bit depth
        header[9] = 2; // colour type: RGB
        WriteChunk(png, "IHDR"u8, header);
        using var compressed = new MemoryStream();
        using (var z = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
            z.Write(raw);
        WriteChunk(png, "IDAT"u8, compressed.ToArray());
        WriteChunk(png, "IEND"u8, []);
        return png.ToArray();
    }

    static void WriteChunk(Stream to, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        to.Write(number);
        to.Write(type);
        to.Write(data);
        BinaryPrimitives.WriteUInt32BigEndian(number, Crc32(type, data));
        to.Write(number);
    }
}
