using System.Buffers.Binary;
using System.Text;

namespace Bolt;

/// <summary>An installed font face: which file, which face inside it, and what it is called.</summary>
/// <param name="Path">The font file.</param>
/// <param name="FaceIndex">The face inside the file; 0 unless the file is a .ttc collection.</param>
/// <param name="Family">The family name as the font states it, for example "Arial".</param>
/// <param name="Bold">True when the face is bold.</param>
/// <param name="Italic">True when the face is italic or oblique.</param>
public readonly record struct SystemFont(string Path, int FaceIndex, string Family, bool Bold, bool Italic);

/// <summary>
/// Finds fonts installed on the computer by family name: in the Windows fonts folders, and on Linux and macOS in the
/// usual system and per-user font folders with everything below them. The folders are scanned once, on first use,
/// reading just the font headers.
/// </summary>
public static class SystemFonts
{
    private static readonly Lazy<IReadOnlyList<SystemFont>> s_all = new(Scan, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>Every installed face found in the system and per-user font folders. Scanned once, on first use.</summary>
    public static IReadOnlyList<SystemFont> All => s_all.Value;

    /// <summary>
    /// The installed face of <paramref name="family"/> that best matches the style, or null when the family is not
    /// installed. Case and surrounding spaces in the name are ignored. When the family has
    /// no face with exactly that style, the nearest one is returned, preferring regular.
    /// </summary>
    public static SystemFont? Find(string family, bool bold = false, bool italic = false)
    {
        ArgumentNullException.ThrowIfNull(family);
        return Match(All, family, bold, italic);
    }

    /// <summary>The matching rule behind <see cref="Find"/>, on any list of faces.</summary>
    internal static SystemFont? Match(IReadOnlyList<SystemFont> fonts, string family, bool bold, bool italic)
    {
        var wanted = family.Trim();
        SystemFont? best = null;
        int bestScore = int.MaxValue;
        foreach (var f in fonts)
        {
            if (!string.Equals(f.Family.Trim(), wanted, StringComparison.OrdinalIgnoreCase)) continue;
            // Each wrong flag costs 4; on a tie the plainer face wins (regular, then bold, then italic).
            int score = (f.Bold != bold ? 4 : 0) + (f.Italic != italic ? 4 : 0) + (f.Bold ? 2 : 0) + (f.Italic ? 1 : 0);
            if (score < bestScore) { best = f; bestScore = score; }
        }
        return best;
    }

    /// <summary>Reads the font folders now; <see cref="All"/> caches the result of this.</summary>
    internal static IReadOnlyList<SystemFont> Scan()
    {
        if (OperatingSystem.IsWindows())
            return Scan(
            [
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Fonts"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts"),
            ], FontFaceReader.Read);
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string[] folders = OperatingSystem.IsMacOS()
            ? ["/System/Library/Fonts", "/Library/Fonts", Path.Combine(home, "Library", "Fonts")]
            : ["/usr/share/fonts", "/usr/local/share/fonts", Path.Combine(home, ".local", "share", "fonts"), Path.Combine(home, ".fonts")];
        return Scan(folders, FontFaceReader.Read, withSubfolders: true);
    }

    /// <summary>
    /// Scans the given folders with the given face reader. Whatever one file or folder throws is skipped, because the
    /// result is cached for the whole process and one bad file must not break font lookup.
    /// </summary>
    internal static IReadOnlyList<SystemFont> Scan(IEnumerable<string> folders, Func<Stream, IReadOnlyList<FontFaceInfo>> read,
        bool withSubfolders = false)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = withSubfolders, IgnoreInaccessible = true, AttributesToSkip = 0 };
        var found = new List<SystemFont>();
        foreach (var folder in folders)
        {
            string[] files;
            try
            {
                if (!Directory.Exists(folder)) continue;
                files = withSubfolders ? Directory.GetFiles(folder, "*", options) : Directory.GetFiles(folder);
            }
            catch (Exception e) when (IsRecoverable(e)) { continue; }
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (var file in files)
            {
                var ext = Path.GetExtension(file);
                if (!ext.Equals(".ttf", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".otf", StringComparison.OrdinalIgnoreCase)
                    && !ext.Equals(".ttc", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
                        bufferSize: 4096);
                    foreach (var face in read(stream))
                        found.Add(new SystemFont(file, face.Index, face.Family, face.Bold, face.Italic));
                }
                catch (Exception e) when (IsRecoverable(e)) { /* unreadable or unparseable: skip this file */ }
            }
        }
        return found;
    }

    private static bool IsRecoverable(Exception e) => e is not OutOfMemoryException;
}

/// <summary>One face found by <see cref="FontFaceReader"/>; <c>Offset</c> is where its table directory starts in the file.</summary>
internal readonly record struct FontFaceInfo(int Index, long Offset, string Family, bool Bold, bool Italic);

/// <summary>
/// Reads the family name and style of every face in a .ttf, .otf or .ttc, touching only the table directory and the
/// <c>name</c>, <c>OS/2</c> and <c>head</c> tables. Anything malformed or truncated yields fewer faces, never an exception.
/// </summary>
internal static class FontFaceReader
{
    private const int MaxNameTable = 4 << 20;

    public static IReadOnlyList<FontFaceInfo> Read(Stream stream)
    {
        var faces = new List<FontFaceInfo>();
        try
        {
            stream.Seek(0, SeekOrigin.Begin);
            var header = new byte[12];
            stream.ReadExactly(header);
            var offsets = new List<long>();
            if (BinaryPrimitives.ReadUInt32BigEndian(header) == 0x74746366 /* ttcf */)
            {
                uint count = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(8));
                if (count > 1024) return faces;
                var raw = new byte[count * 4];
                stream.ReadExactly(raw);
                for (int i = 0; i < count; i++) offsets.Add(BinaryPrimitives.ReadUInt32BigEndian(raw.AsSpan(i * 4)));
            }
            else offsets.Add(0);

            var seen = new HashSet<long>();
            for (int i = 0; i < offsets.Count; i++)
            {
                if (!seen.Add(offsets[i])) continue;   // a collection may list one face twice
                try
                {
                    var face = ReadFace(stream, i, offsets[i]);
                    if (face != null) faces.Add(face.Value);
                }
                catch (Exception e) when (e is EndOfStreamException or IOException or ArgumentException or OverflowException) { /* skip this face */ }
            }
        }
        catch (Exception e) when (e is EndOfStreamException or IOException or ArgumentException or OverflowException) { /* keep what was read */ }
        return faces;
    }

    private static FontFaceInfo? ReadFace(Stream stream, int index, long offset)
    {
        if (offset < 0 || offset + 12 > stream.Length) return null;
        stream.Seek(offset, SeekOrigin.Begin);
        var head = new byte[12];
        stream.ReadExactly(head);
        uint magic = BinaryPrimitives.ReadUInt32BigEndian(head);
        if (magic != 0x00010000 && magic != 0x74727565 && magic != 0x4F54544F) return null;
        int tableCount = BinaryPrimitives.ReadUInt16BigEndian(head.AsSpan(4));
        if (tableCount == 0) return null;
        var dir = new byte[tableCount * 16];
        stream.ReadExactly(dir);

        (long Offset, long Length) name = default, os2 = default, headTable = default;
        for (int t = 0; t < tableCount; t++)
        {
            var e = dir.AsSpan(t * 16, 16);
            var entry = (Offset: (long)BinaryPrimitives.ReadUInt32BigEndian(e[8..]), Length: (long)BinaryPrimitives.ReadUInt32BigEndian(e[12..]));
            if (entry.Offset + entry.Length > stream.Length) continue;
            switch (Encoding.ASCII.GetString(e[..4]))
            {
                case "name": name = entry; break;
                case "OS/2": os2 = entry; break;
                case "head": headTable = entry; break;
            }
        }
        if (name.Length < 6 || name.Length > MaxNameTable) return null;

        string? family = ReadFamily(stream, name);
        if (string.IsNullOrWhiteSpace(family)) return null;

        bool bold = false, italic = false;
        var b = new byte[2];
        if (os2.Length >= 64)
        {
            stream.Seek(os2.Offset + 62, SeekOrigin.Begin);   // fsSelection
            stream.ReadExactly(b);
            int sel = BinaryPrimitives.ReadUInt16BigEndian(b);
            italic = (sel & 1) != 0;
            bold = (sel & 32) != 0;
        }
        else if (headTable.Length >= 46)
        {
            stream.Seek(headTable.Offset + 44, SeekOrigin.Begin);   // macStyle
            stream.ReadExactly(b);
            int style = BinaryPrimitives.ReadUInt16BigEndian(b);
            bold = (style & 1) != 0;
            italic = (style & 2) != 0;
        }
        return new FontFaceInfo(index, offset, family.Trim(), bold, italic);
    }

    /// <summary>Name id 1 (family), preferring the Windows Unicode record over the Macintosh one.</summary>
    private static string? ReadFamily(Stream stream, (long Offset, long Length) name)
    {
        var table = new byte[name.Length];
        stream.Seek(name.Offset, SeekOrigin.Begin);
        stream.ReadExactly(table);
        int count = BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(2));
        int storage = BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(4));
        string? fallback = null;
        for (int i = 0; i < count; i++)
        {
            int r = 6 + i * 12;
            if (r + 12 > table.Length) break;
            int platform = BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(r));
            int encoding = BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(r + 2));
            int nameId = BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(r + 6));
            int length = BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(r + 8));
            int start = storage + BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(r + 10));
            if (nameId != 1 || start + length > table.Length) continue;
            if (platform == 3 && (encoding == 1 || encoding == 10))
                return Encoding.BigEndianUnicode.GetString(table, start, length);
            if (platform == 0)
                fallback ??= Encoding.BigEndianUnicode.GetString(table, start, length);
            else if (platform == 1 && encoding == 0)
                fallback ??= Encoding.Latin1.GetString(table, start, length);
        }
        return fallback;
    }

    /// <summary>Where face <paramref name="faceIndex"/> starts in the file bytes, or -1 when the file has no such face.</summary>
    public static long FaceOffset(byte[] data, int faceIndex)
    {
        if (faceIndex < 0 || data.Length < 12) return -1;
        if (BinaryPrimitives.ReadUInt32BigEndian(data) != 0x74746366) return faceIndex == 0 ? 0 : -1;
        uint count = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(8));
        if (faceIndex >= count || 12 + (faceIndex + 1) * 4L > data.Length) return -1;
        return BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(12 + faceIndex * 4));
    }
}
