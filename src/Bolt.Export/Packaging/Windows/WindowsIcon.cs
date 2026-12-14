using System.Buffers.Binary;
using StbImageSharp;

namespace Bolt.Export.Packaging.Windows;

/// <summary>Makes a Windows icon (<c>.ico</c>) from a PNG, without any tool: the picture is fitted into a square, scaled
/// down by averaging (alpha-weighted, so transparent pixels do not darken the edges) to each size Explorer and the taskbar
/// ask for, and each size stored as a 32-bit bitmap with its alpha, as every Windows since XP reads them.</summary>
internal static class WindowsIcon
{
    /// <summary>The sizes in the icon: small icons, the taskbar and Explorer's views at 100 % to 200 %.</summary>
    public static readonly int[] Sizes = [16, 20, 24, 32, 40, 48, 64, 256];

    public static void Convert(string png, string ico) => File.WriteAllBytes(ico, Make(File.ReadAllBytes(png)));

    public static byte[] Make(byte[] png)
    {
        var image = ImageResult.FromMemory(png, ColorComponents.RedGreenBlueAlpha);
        var square = Square(image.Data, image.Width, image.Height, out var side);
        var entries = Sizes.Select(size => Bitmap(Scale(square, side, size), size)).ToList();

        using var file = new MemoryStream();
        Span<byte> header = stackalloc byte[6];
        BinaryPrimitives.WriteUInt16LittleEndian(header[2..], 1);                       // an icon
        BinaryPrimitives.WriteUInt16LittleEndian(header[4..], (ushort)entries.Count);
        file.Write(header);
        var offset = 6 + 16 * entries.Count;
        Span<byte> entry = stackalloc byte[16];
        for (var i = 0; i < entries.Count; i++)
        {
            entry.Clear();
            entry[0] = (byte)(Sizes[i] == 256 ? 0 : Sizes[i]);                            // 0 means 256
            entry[1] = entry[0];
            BinaryPrimitives.WriteUInt16LittleEndian(entry[4..], 1);                     // planes
            BinaryPrimitives.WriteUInt16LittleEndian(entry[6..], 32);                    // bits per pixel
            BinaryPrimitives.WriteUInt32LittleEndian(entry[8..], (uint)entries[i].Length);
            BinaryPrimitives.WriteUInt32LittleEndian(entry[12..], (uint)offset);
            file.Write(entry);
            offset += entries[i].Length;
        }
        foreach (var bitmap in entries) file.Write(bitmap);
        return file.ToArray();
    }

    /// <summary>The picture centred in a transparent square as wide as its longer side.</summary>
    static byte[] Square(byte[] rgba, int width, int height, out int side)
    {
        side = Math.Max(width, height);
        if (width == height) return rgba;
        var square = new byte[side * side * 4];
        int left = (side - width) / 2, top = (side - height) / 2;
        for (var y = 0; y < height; y++)
            rgba.AsSpan(y * width * 4, width * 4).CopyTo(square.AsSpan(((top + y) * side + left) * 4));
        return square;
    }

    /// <summary>A square RGBA picture scaled to <paramref name="size"/>: each target pixel the alpha-weighted average of
    /// the source area it covers (a larger icon is made by repeating pixels).</summary>
    internal static byte[] Scale(byte[] rgba, int side, int size)
    {
        var result = new byte[size * size * 4];
        var step = (double)side / size;
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                int x0 = (int)(x * step), x1 = Math.Max(x0 + 1, (int)((x + 1) * step));
                int y0 = (int)(y * step), y1 = Math.Max(y0 + 1, (int)((y + 1) * step));
                double r = 0, g = 0, b = 0, a = 0;
                var count = 0;
                for (var sy = y0; sy < y1; sy++)
                    for (var sx = x0; sx < x1; sx++)
                    {
                        var i = (sy * side + sx) * 4;
                        var alpha = rgba[i + 3];
                        r += rgba[i] * alpha;
                        g += rgba[i + 1] * alpha;
                        b += rgba[i + 2] * alpha;
                        a += alpha;
                        count++;
                    }
                var o = (y * size + x) * 4;
                if (a > 0)
                {
                    result[o] = (byte)Math.Round(r / a);
                    result[o + 1] = (byte)Math.Round(g / a);
                    result[o + 2] = (byte)Math.Round(b / a);
                }
                result[o + 3] = (byte)Math.Round(a / count);
            }
        return result;
    }

    /// <summary>One icon image: a BITMAPINFOHEADER of twice the height (the colour picture and its mask), the pixels
    /// bottom row first as BGRA, then the 1-bit mask, all zero (the alpha says what is transparent).</summary>
    static byte[] Bitmap(byte[] rgba, int size)
    {
        var maskRow = (size + 31) / 32 * 4;
        var bitmap = new byte[40 + size * size * 4 + maskRow * size];
        var header = bitmap.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(header, 40);
        BinaryPrimitives.WriteInt32LittleEndian(header[4..], size);
        BinaryPrimitives.WriteInt32LittleEndian(header[8..], size * 2);
        BinaryPrimitives.WriteUInt16LittleEndian(header[12..], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(header[14..], 32);
        BinaryPrimitives.WriteUInt32LittleEndian(header[20..], (uint)(size * size * 4 + maskRow * size));
        var o = 40;
        for (var y = size - 1; y >= 0; y--)
            for (var x = 0; x < size; x++)
            {
                var i = (y * size + x) * 4;
                bitmap[o++] = rgba[i + 2];
                bitmap[o++] = rgba[i + 1];
                bitmap[o++] = rgba[i];
                bitmap[o++] = rgba[i + 3];
            }
        return bitmap;
    }
}
