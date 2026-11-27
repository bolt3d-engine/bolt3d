using System.IO.Compression;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Small image files the terrain and sprite tests load, written on first use to a temporary folder (both real
/// Blitz3D and Bolt read them by absolute path): 24-bit BMPs and RGBA PNGs made from a pixel function.</summary>
static class TestImageFiles
{
    public static readonly string Folder = Path.Combine(Path.GetTempPath(), "bolt-b3-terrain-sprites");

    /// <summary>A 24-bit BMP of <paramref name="width"/> x <paramref name="height"/>; <paramref name="pixel"/>(x, y) gives
    /// $RRGGBB with y = 0 the top row. Written once (the name says what it holds).</summary>
    public static string Bmp(string name, int width, int height, Func<int, int, int> pixel)
    {
        var path = Path.Combine(Folder, name);
        if (File.Exists(path))
            return path;
        Directory.CreateDirectory(Folder);
        var stride = (width * 3 + 3) & ~3;
        var data = new byte[54 + stride * height];
        void U32(int at, int v) => BitConverter.TryWriteBytes(data.AsSpan(at, 4), v);
        data[0] = (byte)'B'; data[1] = (byte)'M';
        U32(2, data.Length); U32(10, 54); U32(14, 40); U32(18, width); U32(22, height);
        data[26] = 1; data[28] = 24; U32(34, stride * height);
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var rgb = pixel(x, y);
                var at = 54 + (height - 1 - y) * stride + x * 3;   // bottom row first
                data[at] = (byte)rgb; data[at + 1] = (byte)(rgb >> 8); data[at + 2] = (byte)(rgb >> 16);
            }
        File.WriteAllBytes(path, data);
        return path;
    }

    /// <summary>An 8-bit RGBA PNG; <paramref name="pixel"/>(x, y) gives $AARRGGBB with y = 0 the top row.</summary>
    public static string Png(string name, int width, int height, Func<int, int, uint> pixel)
    {
        var path = Path.Combine(Folder, name);
        if (File.Exists(path))
            return path;
        Directory.CreateDirectory(Folder);
        var raw = new MemoryStream();
        for (var y = 0; y < height; y++)
        {
            raw.WriteByte(0);   // filter: none
            for (var x = 0; x < width; x++)
            {
                var argb = pixel(x, y);
                raw.WriteByte((byte)(argb >> 16)); raw.WriteByte((byte)(argb >> 8)); raw.WriteByte((byte)argb); raw.WriteByte((byte)(argb >> 24));
            }
        }
        var compressed = new MemoryStream();
        using (var z = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
            raw.WriteTo(z);
        var file = new MemoryStream();
        file.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
        var header = new byte[13];
        WriteBigEndian(header, 0, (uint)width);
        WriteBigEndian(header, 4, (uint)height);
        header[8] = 8; header[9] = 6;   // 8 bits, RGBA
        Chunk(file, "IHDR", header);
        Chunk(file, "IDAT", compressed.ToArray());
        Chunk(file, "IEND", []);
        File.WriteAllBytes(path, file.ToArray());
        return path;
    }

    static void Chunk(Stream to, string type, byte[] data)
    {
        var length = new byte[4];
        WriteBigEndian(length, 0, (uint)data.Length);
        to.Write(length);
        var body = new byte[4 + data.Length];
        for (var i = 0; i < 4; i++) body[i] = (byte)type[i];
        data.CopyTo(body, 4);
        to.Write(body);
        var crc = new byte[4];
        WriteBigEndian(crc, 0, Crc32(body));
        to.Write(crc);
    }

    static void WriteBigEndian(byte[] to, int at, uint value)
    {
        to[at] = (byte)(value >> 24); to[at + 1] = (byte)(value >> 16); to[at + 2] = (byte)(value >> 8); to[at + 3] = (byte)value;
    }

    static uint Crc32(byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var k = 0; k < 8; k++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }
        return ~crc;
    }
}
