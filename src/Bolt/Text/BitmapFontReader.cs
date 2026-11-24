using System.Buffers.Binary;

namespace Bolt;

/// <summary>One face of a Windows bitmap font: a fixed pixel height and a 1-bit bitmap per character.</summary>
/// <param name="Height">The line (cell) height in pixels.</param>
/// <param name="Ascent">Pixels from the top of the cell to the baseline.</param>
/// <param name="FirstChar">The first character code the face has.</param>
/// <param name="DefaultChar">The code drawn for characters the face does not have.</param>
/// <param name="Widths">The width of each character from <paramref name="FirstChar"/> on, in pixels.</param>
/// <param name="Bits">Per character, <c>Height</c> rows of <c>Width</c> pixels, row by row, true where ink is.</param>
internal sealed record BitmapFace(int Height, int Ascent, int FirstChar, int DefaultChar, int[] Widths, bool[][] Bits);

/// <summary>
/// Reads Windows bitmap fonts: a raw .fnt resource (versions 2 and 3) or a .fon file, which is a 16-bit (NE) executable
/// holding several .fnt resources, usually one per size. Raster fonts only; vector fonts and anything malformed yield no
/// face, never an exception other than <see cref="IOException"/> from reading the file.
/// </summary>
internal static class BitmapFontReader
{
    const int RtFont = 0x8008;

    /// <summary>The most pixels one face may hold (all its glyphs together): far above any real bitmap font.</summary>
    const long MaxPixels = 4 << 20;

    /// <summary>Every raster face in the bytes of a .fon or .fnt file.</summary>
    public static IReadOnlyList<BitmapFace> Read(byte[] data)
    {
        var faces = new List<BitmapFace>();
        try
        {
            if (data.Length >= 0x40 && data[0] == 'M' && data[1] == 'Z')
            {
                foreach (var (offset, length) in NeFontResources(data))
                    if (ReadFnt(data.AsSpan(offset, length)) is { } face) faces.Add(face);
            }
            else if (ReadFnt(data) is { } face)
                faces.Add(face);
        }
        catch (ArgumentOutOfRangeException) { /* truncated: keep what was read */ }
        return faces;
    }

    static IEnumerable<(int Offset, int Length)> NeFontResources(byte[] d)
    {
        var found = new List<(int, int)>();
        int ne = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(0x3C));
        if (ne <= 0 || ne + 0x40 > d.Length || d[ne] != 'N' || d[ne + 1] != 'E') return found;
        int table = ne + BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(ne + 0x24));
        int shift = BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(table));
        if (shift > 16) return found;
        int p = table + 2;
        while (p + 8 <= d.Length)
        {
            int type = BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(p));
            if (type == 0) break;
            int count = BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(p + 2));
            p += 8;
            for (int i = 0; i < count; i++, p += 12)
            {
                if (p + 12 > d.Length) return found;
                if (type != RtFont) continue;
                long offset = (long)BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(p)) << shift;
                long length = (long)BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(p + 2)) << shift;
                if (offset + length <= d.Length) found.Add(((int)offset, (int)length));
                else if (offset < d.Length) found.Add(((int)offset, d.Length - (int)offset));
            }
        }
        return found;
    }

    /// <summary>One .fnt resource, or null when it is not a raster font this reader understands.</summary>
    internal static BitmapFace? ReadFnt(ReadOnlySpan<byte> f)
    {
        if (f.Length < 118) return null;
        int version = BinaryPrimitives.ReadUInt16LittleEndian(f);
        if (version != 0x200 && version != 0x300) return null;
        int type = BinaryPrimitives.ReadUInt16LittleEndian(f[66..]);
        if ((type & 1) != 0) return null;   // a vector font
        int ascent = BinaryPrimitives.ReadUInt16LittleEndian(f[74..]);
        int height = BinaryPrimitives.ReadUInt16LittleEndian(f[88..]);
        int first = f[95], last = f[96], defaultChar = first + f[97];
        if (height <= 0 || height > 1024 || last < first) return null;
        int entry = version == 0x200 ? 4 : 6;
        int tableStart = version == 0x200 ? 118 : 148;
        int count = last - first + 1;
        if (tableStart + (long)count * entry > f.Length) return null;
        long pixels = 0;
        for (int i = 0; i < count; i++)
            pixels += BinaryPrimitives.ReadUInt16LittleEndian(f[(tableStart + i * entry)..]) * (long)height;
        if (pixels > MaxPixels) return null;   // a crafted header must not make us allocate hundreds of megabytes
        var widths = new int[count];
        var bits = new bool[count][];
        for (int i = 0; i < count; i++)
        {
            int e = tableStart + i * entry;
            int width = BinaryPrimitives.ReadUInt16LittleEndian(f[e..]);
            long offset = version == 0x200 ? BinaryPrimitives.ReadUInt16LittleEndian(f[(e + 2)..])
                : BinaryPrimitives.ReadUInt32LittleEndian(f[(e + 2)..]);
            if (width > 1024) return null;
            widths[i] = width;
            var glyph = new bool[width * height];
            // Columns of 8 pixels, each stored as `height` bytes top to bottom; the high bit is the leftmost pixel.
            for (int col = 0; col < width; col++)
            {
                for (int row = 0; row < height; row++)
                {
                    long at = offset + (col / 8) * (long)height + row;
                    if (at >= f.Length) return null;
                    glyph[row * width + col] = (f[(int)at] & (0x80 >> (col % 8))) != 0;
                }
            }
            bits[i] = glyph;
        }
        if (defaultChar > last) defaultChar = first;
        return new BitmapFace(height, Math.Min(ascent, height), first, defaultChar, widths, bits);
    }
}
