using System.Buffers.Binary;

namespace Bolt;

/// <summary>
/// Reads the TrueType tables that say how a font is sized and spaced on a pixel grid, as Windows uses them: <c>head</c>
/// (units per em), <c>OS/2</c> and <c>hhea</c> (the line's ascent and descent), <c>VDMX</c> (which pixels-per-em gives which
/// line height) and <c>hdmx</c> (whole-pixel advances per pixels-per-em). Every reader returns null or an empty result for a
/// missing, truncated or malformed table; none throws.
/// </summary>
internal static class FontTables
{
    /// <summary>One row of a VDMX group: at <paramref name="Ppem"/> pixels per em the font's glyphs reach
    /// <paramref name="YMax"/> pixels above the baseline and <paramref name="YMin"/> (negative) below it.</summary>
    internal readonly record struct VdmxEntry(int Ppem, int YMax, int YMin)
    {
        public int Height => YMax - YMin;
    }

    /// <summary>The vertical metrics a cell-height load needs: units per em and the line's ascent and descent in font
    /// units (OS/2 winAscent/winDescent, or hhea's when there is no OS/2 table), both positive.</summary>
    internal readonly record struct LineMetrics(int UnitsPerEm, int Ascent, int Descent);

    /// <summary>The table's offset and length in the face, or null when it is missing or lies outside the data.</summary>
    internal static (int Offset, int Length)? Find(byte[] data, long face, string tag)
    {
        if (face < 0 || face + 12 > data.Length) return null;
        int count = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan((int)face + 4));
        for (int i = 0; i < count; i++)
        {
            long e = face + 12 + i * 16L;
            if (e + 16 > data.Length) return null;
            if (System.Text.Encoding.ASCII.GetString(data, (int)e, 4) != tag) continue;
            long offset = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan((int)e + 8));
            long length = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan((int)e + 12));
            if (offset + length > data.Length) return null;
            return ((int)offset, (int)length);
        }
        return null;
    }

    internal static LineMetrics? ReadLineMetrics(byte[] data, long face)
    {
        if (Find(data, face, "head") is not { Length: >= 54 } head) return null;
        int upem = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(head.Offset + 18));
        if (upem <= 0) return null;
        if (Find(data, face, "OS/2") is { Length: >= 78 } os2)
        {
            int a = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(os2.Offset + 74));
            int d = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(os2.Offset + 76));
            if (a + d > 0) return new LineMetrics(upem, a, d);
        }
        if (Find(data, face, "hhea") is { Length: >= 36 } hhea)
        {
            int a = BinaryPrimitives.ReadInt16BigEndian(data.AsSpan(hhea.Offset + 4));
            int d = -BinaryPrimitives.ReadInt16BigEndian(data.AsSpan(hhea.Offset + 6));
            if (a + d > 0) return new LineMetrics(upem, a, d);
        }
        return null;
    }

    /// <summary>
    /// The VDMX rows for a square pixel grid: the first ratio group that covers 1:1 (or matches any ratio), in the
    /// table's order. Empty when the face has no usable VDMX table.
    /// </summary>
    internal static IReadOnlyList<VdmxEntry> ReadVdmx(byte[] data, long face)
    {
        var rows = new List<VdmxEntry>();
        if (Find(data, face, "VDMX") is not { Length: >= 6 } t) return rows;
        var s = data.AsSpan(t.Offset, t.Length);
        int ratios = BinaryPrimitives.ReadUInt16BigEndian(s[4..]);
        if (6 + ratios * 6 > s.Length) return rows;
        for (int r = 0; r < ratios; r++)
        {
            int x = s[6 + r * 4 + 1], y0 = s[6 + r * 4 + 2], y1 = s[6 + r * 4 + 3];
            bool square = (x == 0 && y0 == 0 && y1 == 0) || (x > 0 && y0 <= x && x <= y1);
            if (!square) continue;
            int group = BinaryPrimitives.ReadUInt16BigEndian(s[(6 + ratios * 4 + r * 2)..]);
            if (group + 4 > s.Length) return rows;
            int count = BinaryPrimitives.ReadUInt16BigEndian(s[group..]);
            for (int i = 0; i < count; i++)
            {
                int e = group + 4 + i * 6;
                if (e + 6 > s.Length) break;
                rows.Add(new VdmxEntry(BinaryPrimitives.ReadUInt16BigEndian(s[e..]),
                    BinaryPrimitives.ReadInt16BigEndian(s[(e + 2)..]), BinaryPrimitives.ReadInt16BigEndian(s[(e + 4)..])));
            }
            return rows;
        }
        return rows;
    }

    /// <summary>
    /// The pixels-per-em, ascent and line height for a line asked to be <paramref name="cellHeight"/> pixels high, as
    /// Windows picks them: of the VDMX rows whose line fits, those with the tallest line, and of these the smallest size;
    /// the line is then that row's (it can be shorter than asked: Arial asked for 48 gets 47). When the VDMX group stops
    /// below the cell, or no row fits, the size is the cell scaled by the em over the font's line (rounded, at least 1)
    /// and the line is the cell. These rules reproduce GDI's tmHeight for every font probed on Windows 11 (Arial,
    /// Courier New, Verdana, Times New Roman, Tahoma, Consolas, Georgia, Segoe UI).
    /// </summary>
    internal static (int Ppem, int Ascent, int Height) ChooseSize(IReadOnlyList<VdmxEntry> vdmx, LineMetrics line, int cellHeight)
    {
        VdmxEntry? best = null;
        int tallest = 0;
        foreach (var row in vdmx)
        {
            tallest = Math.Max(tallest, row.Height);
            if (row.Ppem <= 0 || row.Height > cellHeight) continue;
            if (best is not { } b || row.Height > b.Height || (row.Height == b.Height && row.Ppem < b.Ppem)) best = row;
        }
        if (best is { } chosen && cellHeight <= tallest) return (chosen.Ppem, chosen.YMax, chosen.Height);
        int total = line.Ascent + line.Descent;
        int ppem = (int)Math.Clamp(Math.Round((double)cellHeight * line.UnitsPerEm / total), 1, 4096);
        return (ppem, (int)Math.Round((double)ppem * line.Ascent / line.UnitsPerEm), cellHeight);
    }

    /// <summary>The underline's position (top of the line, negative = below the baseline) and thickness in font units,
    /// from the post table, or null without one.</summary>
    internal static (int Position, int Thickness)? ReadUnderline(byte[] data, long face)
    {
        if (Find(data, face, "post") is not { Length: >= 12 } post) return null;
        return (BinaryPrimitives.ReadInt16BigEndian(data.AsSpan(post.Offset + 8)),
            BinaryPrimitives.ReadInt16BigEndian(data.AsSpan(post.Offset + 10)));
    }

    /// <summary>The hdmx record for <paramref name="ppem"/>: one whole-pixel advance per glyph index, or null when the face
    /// has none for that size.</summary>
    internal static byte[]? ReadHdmx(byte[] data, long face, int ppem)
    {
        if (Find(data, face, "hdmx") is not { Length: >= 8 } t) return null;
        var s = data.AsSpan(t.Offset, t.Length);
        int records = BinaryPrimitives.ReadInt16BigEndian(s[2..]);
        long size = BinaryPrimitives.ReadUInt32BigEndian(s[4..]);
        if (records <= 0 || size < 2) return null;
        for (int i = 0; i < records; i++)
        {
            long r = 8 + i * size;
            if (r + size > s.Length) return null;
            if (s[(int)r] == ppem) return s.Slice((int)r + 2, (int)size - 2).ToArray();
        }
        return null;
    }
}
