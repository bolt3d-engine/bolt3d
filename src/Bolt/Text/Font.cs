using System.Numerics;
using Bolt.Graphics.Gpu;
using StbTrueTypeSharp;

namespace Bolt;

/// <summary>One baked character: where it is in the atlas, where to draw it relative to the pen, and how far the pen moves.</summary>
internal readonly record struct Glyph(Rect Source, Vector2 Offset, float Advance);

/// <summary>
/// A TrueType font baked into one atlas texture (U+0020 to U+00FF) at a fixed pixel size.
/// Dispose it when done; <see cref="Default"/> belongs to the library and ignores Dispose.
/// </summary>
public sealed class Font : GraphicsResource
{
    private const int FirstChar = 0x20, LastChar = 0xFF;

    private static Font? s_default;
    private static IGpuDevice? s_defaultDevice;

    private readonly Dictionary<char, Glyph> _glyphs;
    private readonly bool _isDefault;
    private readonly Texture _atlas;

    private Font(Texture atlas, Dictionary<char, Glyph> glyphs, float size, float lineHeight, bool isDefault)
    {
        _atlas = atlas;
        _glyphs = glyphs;
        Size = size;
        LineHeight = lineHeight;
        _isDefault = isDefault;
    }

    /// <summary>The pixel height the font was baked at.</summary>
    public float Size { get; }

    /// <summary>The distance in pixels between the tops of two lines.</summary>
    public float LineHeight { get; }

    internal Texture Atlas
    {
        get { ThrowIfDisposed(); return _atlas; }
    }

    /// <summary>ProggyClean at 13 px, created on first use. The library owns it; Dispose does nothing.</summary>
    public static Font Default
    {
        get
        {
            GraphicsDevice.CheckThread();
            var device = GraphicsDevice.Require();
            if (s_default != null && !ReferenceEquals(s_defaultDevice, device))
            {
                // Its GPU objects died with the old device; forget them without freeing anything.
                s_default._atlas.Abandon();
                s_default.Abandon();
                s_default = null;
            }
            if (s_default == null)
            {
                using var stream = typeof(Font).Assembly.GetManifestResourceStream("Bolt.ProggyClean.ttf")
                    ?? throw new InvalidOperationException("The built-in font is missing from the Bolt assembly.");
                var data = new byte[stream.Length];
                stream.ReadExactly(data);
                s_default = Bake(data, 13, "ProggyClean", isDefault: true);
                s_defaultDevice = device;
            }
            return s_default;
        }
    }

    /// <summary>Loads a TrueType (.ttf) file; <paramref name="size"/> is the pixel height of a line of text.</summary>
    public static Font Load(string path, float size) => Load(path, size, 0);

    /// <summary>
    /// Loads one face of a font file; <paramref name="faceIndex"/> picks the face inside a .ttc collection
    /// (0 for a plain .ttf).
    /// </summary>
    public static Font Load(string path, float size, int faceIndex)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (faceIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(faceIndex), faceIndex, "The face index must be 0 or more.");
        if (!(size > 0))
            throw new ArgumentOutOfRangeException(nameof(size), size, "The font size must be greater than 0 pixels.");
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"Font file '{fullPath}' was not found. Check the path.", fullPath);
        return Bake(File.ReadAllBytes(fullPath), size, path, isDefault: false, faceIndex);
    }

    /// <summary>
    /// Loads an installed font by family name (case and surrounding spaces ignored), or returns null when the family
    /// is not installed, or when its file has since vanished or cannot be loaded as a font. If the family lacks the
    /// requested style, its nearest style is used. Windows only for now.
    /// </summary>
    public static Font? LoadSystem(string family, float size, bool bold = false, bool italic = false)
    {
        ArgumentNullException.ThrowIfNull(family);
        return LoadSystem(SystemFonts.All, family, size, bold, italic);
    }

    /// <summary>The lookup behind <see cref="LoadSystem(string, float, bool, bool)"/>, on any list of faces.</summary>
    internal static Font? LoadSystem(IReadOnlyList<SystemFont> fonts, string family, float size, bool bold, bool italic)
    {
        if (!(size > 0))
            throw new ArgumentOutOfRangeException(nameof(size), size, "The font size must be greater than 0 pixels.");
        if (SystemFonts.Match(fonts, family, bold, italic) is not { } f) return null;
        try { return Load(f.Path, size, f.FaceIndex); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { return null; }
    }

    private static string NotReadable(string path) => $"'{path}' is not a TrueType font that could be read.";

    /// <summary>
    /// stb_truetype does no bounds checking, so a file that is not a font could crash the process. Check the sfnt
    /// header and that every table lies inside the file and the tables the reader needs exist.
    /// </summary>
    private static bool LooksLikeFont(byte[] d, long face)
    {
        if (face < 0 || face + 12 > d.Length) return false;
        uint magic = (uint)(d[face] << 24 | d[face + 1] << 16 | d[face + 2] << 8 | d[face + 3]);
        if (magic != 0x00010000 && magic != 0x74727565 /* true */ && magic != 0x4F54544F /* OTTO */) return false;
        int count = d[face + 4] << 8 | d[face + 5];
        if (count == 0 || face + 12 + count * 16L > d.Length) return false;
        var tags = new HashSet<string>();
        for (int i = 0; i < count; i++)
        {
            long e = face + 12 + i * 16;
            long offset = (uint)(d[e + 8] << 24 | d[e + 9] << 16 | d[e + 10] << 8 | d[e + 11]);
            long length = (uint)(d[e + 12] << 24 | d[e + 13] << 16 | d[e + 14] << 8 | d[e + 15]);
            if (offset + length > d.Length) return false;
            tags.Add(System.Text.Encoding.ASCII.GetString(d, (int)e, 4));
        }
        foreach (var required in new[] { "head", "hhea", "hmtx", "maxp", "cmap" })
            if (!tags.Contains(required)) return false;
        return tags.Contains("glyf") && tags.Contains("loca") || tags.Contains("CFF ");
    }

    private static unsafe Font Bake(byte[] data, float size, string name, bool isDefault, int faceIndex = 0)
    {
        long face = FontFaceReader.FaceOffset(data, faceIndex);
        if (face < 0 && faceIndex == 0) throw new InvalidDataException(NotReadable(name));
        if (face < 0)
            throw new ArgumentOutOfRangeException(nameof(faceIndex), faceIndex,
                $"'{name}' has no face {faceIndex}. Use 0 for a plain .ttf, or a smaller index for a .ttc collection.");
        if (!LooksLikeFont(data, face)) throw new InvalidDataException(NotReadable(name));
        var glyphs = new Dictionary<char, Glyph>();
        var bitmaps = new List<(char C, byte[] Pixels, int W, int H, Vector2 Offset, float Advance)>();
        float lineHeight;
        try
        {
            var info = new StbTrueType.stbtt_fontinfo();
            fixed (byte* p = data)
            {
                if (StbTrueType.stbtt_InitFont(info, p, (int)face) == 0) throw new InvalidDataException(NotReadable(name));
                float scale = StbTrueType.stbtt_ScaleForPixelHeight(info, size);
                int ascent, descent, lineGap;
                StbTrueType.stbtt_GetFontVMetrics(info, &ascent, &descent, &lineGap);
                float baseline = MathF.Round(ascent * scale);
                lineHeight = (ascent - descent + lineGap) * scale;
                if (!(lineHeight > 0)) throw new InvalidDataException(NotReadable(name));

                for (int cp = FirstChar; cp <= LastChar; cp++)
                {
                    if (StbTrueType.stbtt_FindGlyphIndex(info, cp) == 0) continue;
                    int advance, bearing;
                    StbTrueType.stbtt_GetCodepointHMetrics(info, cp, &advance, &bearing);
                    int x0, y0, x1, y1;
                    StbTrueType.stbtt_GetCodepointBitmapBox(info, cp, scale, scale, &x0, &y0, &x1, &y1);
                    int w = Math.Max(0, x1 - x0), h = Math.Max(0, y1 - y0);
                    var pixels = new byte[w * h];
                    if (w > 0 && h > 0)
                        fixed (byte* o = pixels)
                            StbTrueType.stbtt_MakeCodepointBitmap(info, o, w, h, w, scale, scale, cp);
                    bitmaps.Add(((char)cp, pixels, w, h, new Vector2(x0, baseline + y0), advance * scale));
                }
            }
        }
        catch (Exception e) when (e is not InvalidDataException and not OutOfMemoryException)
        {
            throw new InvalidDataException(NotReadable(name), e);
        }
        if (bitmaps.Count == 0) throw new InvalidDataException(NotReadable(name));

        // Shelf-pack with a one pixel gap; widen the atlas until it is not taller than wide.
        int atlasW = 128, atlasH;
        List<(int X, int Y)> spots;
        while (true)
        {
            spots = new(bitmaps.Count);
            int x = 1, y = 1, rowH = 0;
            foreach (var b in bitmaps)
            {
                if (x + b.W + 1 > atlasW && x > 1) { x = 1; y += rowH + 1; rowH = 0; }
                spots.Add((x, y));
                x += b.W + 1;
                rowH = Math.Max(rowH, b.H);
            }
            atlasH = y + rowH + 1;
            if ((atlasH <= atlasW && bitmaps.All(b => b.W + 2 <= atlasW)) || atlasW >= 8192) break;
            atlasW *= 2;
        }

        var atlas = new Color[atlasW * atlasH];
        Array.Fill(atlas, new Color(255, 255, 255, 0));
        for (int i = 0; i < bitmaps.Count; i++)
        {
            var b = bitmaps[i];
            var (sx, sy) = spots[i];
            for (int row = 0; row < b.H; row++)
                for (int col = 0; col < b.W; col++)
                    atlas[(sy + row) * atlasW + sx + col] = new Color(255, 255, 255, b.Pixels[row * b.W + col]);
            glyphs[b.C] = new Glyph(new Rect(sx, sy, b.W, b.H), b.Offset, b.Advance);
        }

        GraphicsDevice.CheckThread();
        var texture = Texture.Create(atlasW, atlasH, atlas);
        return new Font(texture, glyphs, size, lineHeight, isDefault);
    }

    /// <summary>The width of the widest line and the height of all lines. Needs no GPU access.</summary>
    public Vector2 MeasureText(string text)
    {
        if (string.IsNullOrEmpty(text)) return Vector2.Zero;
        float widest = 0, line = 0;
        int lines = 1;
        foreach (char c in text)
        {
            if (c == '\n')
            {
                widest = MathF.Max(widest, line);
                line = 0;
                lines++;
            }
            else if (c != '\r' && TryGetGlyphOrFallback(c, out var g))
                line += g.Advance;
        }
        return new Vector2(MathF.Max(widest, line), lines * LineHeight);
    }

    internal bool TryGetGlyph(char c, out Glyph glyph) => _glyphs.TryGetValue(c, out glyph);

    /// <summary>The glyph for the character, or the one for '?' when the font has none.</summary>
    internal bool TryGetGlyphOrFallback(char c, out Glyph glyph) =>
        _glyphs.TryGetValue(c, out glyph) || _glyphs.TryGetValue('?', out glyph);

    public override void Dispose()
    {
        if (_isDefault) return;
        base.Dispose();
    }

    private protected override void Free(IGpuDevice device) => _atlas.Dispose();

    private protected override string Describe() => $"Font {Size}px";
}
