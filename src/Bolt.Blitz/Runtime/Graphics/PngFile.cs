using System.Buffers.Binary;
using System.IO.Compression;

namespace Bolt.Blitz;

/// <summary>A minimal PNG encoder for the run control's shots: 8-bit RGB, no interlacing, one IDAT chunk compressed with
/// zlib, filter type 0 on every row. Pure.</summary>
internal static class PngFile
{
    static readonly uint[] CrcTable = BuildCrcTable();

    /// <summary>The PNG file of <paramref name="width"/> x <paramref name="height"/> pixels given top row first (alpha
    /// ignored: a shot is what the screen shows).</summary>
    internal static byte[] Encode(ReadOnlySpan<Color> pixels, int width, int height)
    {
        if (width < 1 || height < 1 || pixels.Length < (long)width * height)
            throw new ArgumentException("The pixels must be width * height, both at least 1.");
        var raw = new byte[checked((long)(width * 3 + 1) * height)];
        var o = 0;
        for (var y = 0; y < height; y++)
        {
            raw[o++] = 0;
            foreach (var p in pixels.Slice(y * width, width))
            {
                raw[o++] = p.R;
                raw[o++] = p.G;
                raw[o++] = p.B;
            }
        }
        using var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionLevel.Fastest, leaveOpen: true))
            z.Write(raw);

        using var file = new MemoryStream();
        file.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8;   // bits per channel
        header[9] = 2;   // RGB
        Chunk(file, "IHDR", header);
        Chunk(file, "IDAT", packed.ToArray());
        Chunk(file, "IEND", []);
        return file.ToArray();
    }

    static void Chunk(Stream file, string type, ReadOnlySpan<byte> data)
    {
        Span<byte> four = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(four, data.Length);
        file.Write(four);
        var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
        file.Write(typeBytes);
        file.Write(data);
        var crc = Crc(Crc(0xFFFFFFFFu, typeBytes), data) ^ 0xFFFFFFFFu;
        BinaryPrimitives.WriteUInt32BigEndian(four, crc);
        file.Write(four);
    }

    static uint Crc(uint crc, ReadOnlySpan<byte> data)
    {
        foreach (var b in data)
            crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc;
    }

    static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[n] = c;
        }
        return table;
    }
}
