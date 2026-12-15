using System.Numerics;
using Bolt.Graphics.Gpu;
using StbTrueTypeSharp;

namespace Bolt;

/// <summary>
/// Whole-pixel spacing of one character. <see cref="Advance"/> is how far the pen moves; <see cref="Left"/> and
/// <see cref="Right"/> are where the character's ink starts and ends (exclusive), measured from the pen, so a
/// <see cref="Left"/> below 0 or a <see cref="Right"/> beyond <see cref="Advance"/> means the ink overhangs its cell.
/// A character with no ink has both at 0.
/// </summary>
public readonly record struct GlyphMetrics(int Advance, int Left, int Right);

/// <summary>One baked character: where it is in the atlas, where to draw it relative to the pen at the top of the line,
/// how far the pen moves, and the same in whole pixels.</summary>
internal readonly record struct Glyph(Rect Source, Vector2 Offset, float Advance, GlyphMetrics Metrics);

/// <summary>
/// A font baked into one atlas texture at a fixed pixel size: Latin-1 (U+0020 to U+00FF) plus the other characters of
/// Windows-1252 (the euro sign, curly quotes and so on), and the font's own "missing"
/// glyph. A character the font lacks is handled differently by the two levels of API: the text calls
/// (<see cref="Frame.DrawText(Font, string, Vector2, Color)"/>, <see cref="MeasureText"/>) use the glyph of '?' (and
/// skip the character when the font has no '?' either), while the per-character calls (<see cref="Frame.DrawGlyph"/>,
/// <see cref="GetMetrics"/>) use the font's own missing glyph, so a layout of your own sees exactly what the font draws.
/// Every font also has whole-pixel metrics (<see cref="CellHeight"/>, <see cref="Ascent"/>, <see cref="GetMetrics"/>) for
/// laying text out on a pixel grid. Dispose it when done; <see cref="Default"/> belongs to the library and ignores Dispose.
/// </summary>
public sealed class Font : GraphicsResource
{
    private const int FirstChar = 0x20, LastChar = 0xFF;

    /// <summary>The largest size or cell height a loader accepts, in pixels: far beyond any use, and the point past which
    /// baking a font would only exhaust memory.</summary>
    private const int MaxPixels = 2048;

    private static Font? s_default;
    private static IGpuDevice? s_defaultDevice;

    private readonly Dictionary<char, Glyph> _glyphs;
    private readonly Glyph _missing;
    private readonly bool _isDefault;
    private readonly Texture _atlas;

    private Font(Texture atlas, Dictionary<char, Glyph> glyphs, Glyph missing, float size, float lineHeight, int cellHeight,
        int ascent, bool isDefault)
    {
        _atlas = atlas;
        _glyphs = glyphs;
        _missing = missing;
        Size = size;
        LineHeight = lineHeight;
        CellHeight = cellHeight;
        Ascent = ascent;
        _isDefault = isDefault;
    }

    /// <summary>The pixel height the font was baked at (for a cell-height load, its pixels per em).</summary>
    public float Size { get; }

    /// <summary>The distance in pixels between the tops of two lines.</summary>
    public float LineHeight { get; }

    /// <summary>The height of a line's cell in whole pixels: ascent plus descent, as Windows reports it when the font was
    /// loaded by cell height (see <see cref="LoadForCellHeight"/>), else the rounded <see cref="Size"/>.</summary>
    public int CellHeight { get; }

    /// <summary>Whole pixels from the top of a line's cell down to its baseline.</summary>
    public int Ascent { get; }

    /// <summary>The first row of an underline, in whole pixels from the top of the cell, placed as Windows places it: the
    /// font's own underline position (post table) below the baseline, rounded; for a bitmap font, the row under the
    /// baseline. Clamped into the cell.</summary>
    public int UnderlineTop { get; private set; }

    /// <summary>How many rows an underline is: the font's underline thickness rounded, at least 1 (1 for a bitmap font).</summary>
    public int UnderlineThickness { get; private set; } = 1;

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
                s_default = Bake(BuiltInFontData(), Sizing.Pixels(13, false), "ProggyClean", isDefault: true);
                s_defaultDevice = device;
            }
            return s_default;
        }
    }

    /// <summary>The built-in font (ProggyClean, the one <see cref="Default"/> uses) as a font of its own, sized by cell
    /// height as <see cref="LoadForCellHeight"/> sizes a file. ProggyClean is drawn pixel by pixel for a 13-pixel cell,
    /// so at that height with <paramref name="monochrome"/> every stroke lands on whole pixels. The caller owns it.</summary>
    public static Font LoadBuiltInForCellHeight(int cellHeight, bool monochrome = false)
    {
        CheckPixels(cellHeight, nameof(cellHeight), "cell height");
        return Bake(BuiltInFontData(), Sizing.Cell(cellHeight, monochrome), "ProggyClean", isDefault: false);
    }

    /// <summary>The built-in font (ProggyClean) at a pixel height of a line, as <see cref="Load"/> sizes a file. The
    /// caller owns it.</summary>
    internal static Font LoadBuiltIn(float size)
    {
        CheckPixels(size, nameof(size), "font size");
        return Bake(BuiltInFontData(), Sizing.Pixels(size, false), "ProggyClean", isDefault: false);
    }

    /// <summary>The GUI's font, Inter (regular, or semi-bold with <paramref name="semibold"/>), embedded in Bolt, at a
    /// pixel height of a line as <see cref="Load"/> sizes a file. Themes name it <c>gui</c> and <c>gui-semibold</c>.
    /// Inter is under the SIL Open Font License 1.1; every exported app's <c>LICENSES.txt</c> carries its notice. The
    /// caller owns it.</summary>
    public static Font LoadGui(float size, bool semibold = false)
    {
        CheckPixels(size, nameof(size), "font size");
        return Bake(GuiFontData(semibold), Sizing.Pixels(size, false), semibold ? "Inter SemiBold" : "Inter",
            isDefault: false);
    }

    // The embedded fonts' bytes, read from the assembly once (Inter is about 410 KB a weight) and shared by every bake:
    // baking only reads them.
    private static readonly Lazy<byte[]> s_interRegular = new(() => EmbeddedFontData("Bolt.Inter-Regular.ttf"));
    private static readonly Lazy<byte[]> s_interSemibold = new(() => EmbeddedFontData("Bolt.Inter-SemiBold.ttf"));
    private static readonly Lazy<byte[]> s_proggyClean = new(() => EmbeddedFontData("Bolt.ProggyClean.ttf"));

    internal static byte[] GuiFontData(bool semibold) => semibold ? s_interSemibold.Value : s_interRegular.Value;

    internal static byte[] BuiltInFontData() => s_proggyClean.Value;

    private static byte[] EmbeddedFontData(string resource)
    {
        using var stream = typeof(Font).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"The font {resource} is missing from the Bolt assembly.");
        var data = new byte[stream.Length];
        stream.ReadExactly(data);
        return data;
    }

    /// <summary>
    /// Loads a TrueType (.ttf) file; <paramref name="size"/> is the pixel height of a line of text, from just above 0 to
    /// 2048. <paramref name="faceIndex"/> picks the face inside a .ttc collection (0 for a plain .ttf). With
    /// <paramref name="monochrome"/> every atlas pixel is either fully on or off (coverage of half or more counts as
    /// ink), so text has hard edges and no blur.
    /// </summary>
    /// <exception cref="InvalidDataException">The file is not a font that can be read, or its glyphs do not fit one
    /// texture of the graphics device (see <see cref="Texture.MaxSize"/>): load it at a smaller size.</exception>
    public static Font Load(string path, float size, int faceIndex = 0, bool monochrome = false)
    {
        CheckPixels(size, nameof(size), "font size");
        return Bake(ReadFontFile(path, faceIndex), Sizing.Pixels(size, monochrome), path, isDefault: false, faceIndex);
    }

    private static void CheckPixels(float value, string parameter, string what)
    {
        if (!(value > 0) || value > MaxPixels)
            throw new ArgumentOutOfRangeException(parameter, value,
                $"The {what} must be greater than 0 and at most {MaxPixels} pixels.");
    }

    /// <summary>
    /// Loads one face of a TrueType file sized so that a line's cell (ascent plus descent) is <paramref name="cellHeight"/>
    /// whole pixels, the way Windows sizes a font asked for by cell height: the pixels-per-em comes from the font's VDMX
    /// table when it has one, and the advances from its hdmx table when it has one for that size (else rounded).
    /// <see cref="CellHeight"/> is then the line Windows reports for it: the VDMX row's line, which can be a pixel or so
    /// shorter than asked (Arial asked for 48 gets 47), else <paramref name="cellHeight"/>. With <paramref name="monochrome"/> every atlas pixel
    /// is either fully on or off (coverage of half or more counts as ink), so text has hard edges and no blur.
    /// </summary>
    public static Font LoadForCellHeight(string path, int cellHeight, int faceIndex = 0, bool monochrome = false)
    {
        CheckPixels(cellHeight, nameof(cellHeight), "cell height");
        return Bake(ReadFontFile(path, faceIndex), Sizing.Cell(cellHeight, monochrome), path, isDefault: false, faceIndex);
    }

    private static byte[] ReadFontFile(string path, int faceIndex)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (faceIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(faceIndex), faceIndex, "The face index must be 0 or more.");
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"Font file '{fullPath}' was not found. Check the path.", fullPath);
        return File.ReadAllBytes(fullPath);
    }

    /// <summary>
    /// Loads an installed font by family name (case and surrounding spaces ignored), or returns null when the family
    /// is not installed, or when its file has since vanished or cannot be loaded as a font. If the family lacks the
    /// requested style, its nearest style is used; the size and <paramref name="monochrome"/> are as for
    /// <see cref="Load(string, float, int, bool)"/>. Also null when the font cannot be baked into one texture of the
    /// graphics device.
    /// </summary>
    public static Font? LoadSystem(string family, float size, bool bold = false, bool italic = false, bool monochrome = false)
    {
        ArgumentNullException.ThrowIfNull(family);
        return LoadSystem(SystemFonts.All, family, size, bold, italic, monochrome);
    }

    /// <summary>The lookup behind <see cref="LoadSystem(string, float, bool, bool, bool)"/>, on any list of faces.</summary>
    internal static Font? LoadSystem(IReadOnlyList<SystemFont> fonts, string family, float size, bool bold, bool italic,
        bool monochrome = false)
    {
        CheckPixels(size, nameof(size), "font size");
        if (SystemFonts.Match(fonts, family, bold, italic) is not { } f) return null;
        try { return Load(f.Path, size, f.FaceIndex, monochrome); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>
    /// <see cref="LoadForCellHeight"/> for an installed family (found as <see cref="LoadSystem(string, float, bool, bool, bool)"/>
    /// finds it), or null when the family is not installed or its file cannot be loaded or baked.
    /// </summary>
    public static Font? LoadSystemForCellHeight(string family, int cellHeight, bool bold = false, bool italic = false,
        bool monochrome = false)
    {
        ArgumentNullException.ThrowIfNull(family);
        CheckPixels(cellHeight, nameof(cellHeight), "cell height");
        if (SystemFonts.Match(SystemFonts.All, family, bold, italic) is not { } f) return null;
        try { return LoadForCellHeight(f.Path, cellHeight, f.FaceIndex, monochrome); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>
    /// Loads a Windows bitmap font (a .fon file, or a single .fnt resource). Such a file holds fixed sizes; the face with
    /// the tallest cell not above <paramref name="cellHeight"/> is used, or the smallest when all are taller. Its pixels
    /// are 1-bit, so text drawn with it has hard edges. Character codes are read as Windows-1252.
    /// </summary>
    /// <exception cref="InvalidDataException">The file holds no raster font face.</exception>
    public static Font LoadBitmapFont(string path, int cellHeight)
    {
        CheckPixels(cellHeight, nameof(cellHeight), "cell height");
        var data = ReadFontFile(path, 0);
        var faces = BitmapFontReader.Read(data);
        if (faces.Count == 0) throw new InvalidDataException($"'{path}' is not a Windows bitmap font that could be read.");
        var face = faces.Where(f => f.Height <= cellHeight).OrderByDescending(f => f.Height).FirstOrDefault()
            ?? faces.OrderBy(f => f.Height).First();
        return BakeBitmap(face);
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

    /// <summary>How a TrueType face is sized: by line height in (fractional) pixels as stb_truetype does, or by whole-pixel
    /// cell height as Windows does.</summary>
    private readonly record struct Sizing(float Size, int CellHeight, bool Monochrome)
    {
        public static Sizing Pixels(float size, bool monochrome) => new(size, 0, monochrome);
        public static Sizing Cell(int cellHeight, bool monochrome) => new(0, cellHeight, monochrome);
        public bool ByCell => CellHeight > 0;
    }

    /// <summary>The characters every font bakes: Latin-1 from the space on, and the rest of Windows-1252.</summary>
    private static IEnumerable<int> Characters()
    {
        for (int cp = FirstChar; cp <= LastChar; cp++) yield return cp;
        for (int code = 0x80; code <= 0x9F; code++)
            if (Windows1252.ToChar((byte)code) is var c && c >= 0x100) yield return c;
    }

    private sealed record Bitmap(char C, byte[] Pixels, int W, int H, Vector2 Offset, float Advance, GlyphMetrics Metrics);

    private static unsafe Font Bake(byte[] data, Sizing sizing, string name, bool isDefault, int faceIndex = 0)
    {
        long face = FontFaceReader.FaceOffset(data, faceIndex);
        if (face < 0 && faceIndex == 0) throw new InvalidDataException(NotReadable(name));
        if (face < 0)
            throw new ArgumentOutOfRangeException(nameof(faceIndex), faceIndex,
                $"'{name}' has no face {faceIndex}. Use 0 for a plain .ttf, or a smaller index for a .ttc collection.");
        if (!LooksLikeFont(data, face)) throw new InvalidDataException(NotReadable(name));
        var bitmaps = new List<Bitmap>();
        Bitmap missing;
        float lineHeight, size;
        int cellHeight, ascentPx, unitsPerEm = 2048;
        float emScale = 1;
        try
        {
            var info = new StbTrueType.stbtt_fontinfo();
            fixed (byte* p = data)
            {
                if (StbTrueType.stbtt_InitFont(info, p, (int)face) == 0) throw new InvalidDataException(NotReadable(name));
                int ascent, descent, lineGap;
                StbTrueType.stbtt_GetFontVMetrics(info, &ascent, &descent, &lineGap);
                float scale, baseline;
                byte[]? hdmx = null;
                if (sizing.ByCell)
                {
                    var line = FontTables.ReadLineMetrics(data, face) ?? throw new InvalidDataException(NotReadable(name));
                    var (ppem, ascentPixels, linePixels) = FontTables.ChooseSize(FontTables.ReadVdmx(data, face), line, sizing.CellHeight);
                    scale = StbTrueType.stbtt_ScaleForMappingEmToPixels(info, ppem);
                    hdmx = FontTables.ReadHdmx(data, face, ppem);
                    baseline = ascentPixels;
                    cellHeight = linePixels;

                    lineHeight = cellHeight;
                    size = ppem;
                }
                else
                {
                    scale = StbTrueType.stbtt_ScaleForPixelHeight(info, sizing.Size);
                    baseline = MathF.Round(ascent * scale);
                    lineHeight = (ascent - descent + lineGap) * scale;
                    cellHeight = Math.Max(1, (int)MathF.Round((ascent - descent) * scale));
                    size = sizing.Size;
                }
                if (!(lineHeight > 0) || !(scale > 0)) throw new InvalidDataException(NotReadable(name));
                ascentPx = (int)baseline;
                emScale = scale;
                unitsPerEm = FontTables.ReadLineMetrics(data, face)?.UnitsPerEm ?? 2048;

                Bitmap Render(int glyph, char c)
                {
                    int advance, bearing;
                    StbTrueType.stbtt_GetGlyphHMetrics(info, glyph, &advance, &bearing);
                    int x0, y0, x1, y1;
                    StbTrueType.stbtt_GetGlyphBitmapBox(info, glyph, scale, scale, &x0, &y0, &x1, &y1);
                    int w = Math.Max(0, x1 - x0), h = Math.Max(0, y1 - y0);
                    var pixels = new byte[w * h];
                    if (w > 0 && h > 0)
                    {
                        fixed (byte* o = pixels)
                            StbTrueType.stbtt_MakeGlyphBitmap(info, o, w, h, w, scale, scale, glyph);
                        if (sizing.Monochrome)
                            for (int i = 0; i < pixels.Length; i++) pixels[i] = pixels[i] >= 128 ? (byte)255 : (byte)0;
                    }
                    int whole = hdmx != null && glyph < hdmx.Length ? hdmx[glyph] : (int)MathF.Round(advance * scale);
                    float adv = sizing.ByCell ? whole : advance * scale;
                    // The ink's extent from the outline's own box, rounded (the bitmap box above is padded to whole pixels).
                    int bx0, by0, bx1, by1;
                    var metrics = w > 0 && h > 0 && StbTrueType.stbtt_GetGlyphBox(info, glyph, &bx0, &by0, &bx1, &by1) != 0
                        ? new GlyphMetrics(whole, (int)MathF.Round(bx0 * scale), (int)MathF.Round(bx1 * scale))
                        : new GlyphMetrics(whole, 0, 0);
                    return new Bitmap(c, pixels, w, h, new Vector2(x0, baseline + y0), adv, metrics);
                }

                foreach (int cp in Characters())
                {
                    int glyph = StbTrueType.stbtt_FindGlyphIndex(info, cp);
                    if (glyph == 0) continue;
                    bitmaps.Add(Render(glyph, (char)cp));
                }
                missing = Render(0, '\0');
            }
        }
        catch (Exception e) when (e is not InvalidDataException and not OutOfMemoryException)
        {
            throw new InvalidDataException(NotReadable(name), e);
        }
        if (bitmaps.Count == 0) throw new InvalidDataException(NotReadable(name));
        var font = Pack(bitmaps, missing, size, lineHeight, cellHeight, ascentPx, isDefault);
        var (position, thickness) = FontTables.ReadUnderline(data, face) ?? (-unitsPerEm / 8, unitsPerEm / 14);
        font.UnderlineThickness = Math.Max(1, (int)MathF.Round(thickness * emScale));
        font.UnderlineTop = Math.Clamp(ascentPx - (int)MathF.Round(position * emScale), 0, Math.Max(0, cellHeight - 1));
        return font;
    }

    private static Font BakeBitmap(BitmapFace face)
    {
        Bitmap Glyph(int index, char c)
        {
            int w = face.Widths[index], h = face.Height;
            var pixels = new byte[w * h];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = face.Bits[index][i] ? (byte)255 : (byte)0;
            return new Bitmap(c, pixels, w, h, Vector2.Zero, w, new GlyphMetrics(w, 0, w));
        }

        var bitmaps = new List<Bitmap>();
        for (int i = 0; i < face.Widths.Length; i++)
        {
            int code = face.FirstChar + i;
            if (code > 0xFF) break;
            char c = Windows1252.ToChar((byte)code);
            if (c < FirstChar) continue;
            bitmaps.Add(Glyph(i, c));
        }
        var missing = Glyph(face.DefaultChar - face.FirstChar, '\0');
        if (bitmaps.Count == 0) bitmaps.Add(missing with { C = ' ' });
        var font = Pack(bitmaps, missing, face.Height, face.Height, face.Height, face.Ascent, isDefault: false);
        font.UnderlineTop = Math.Min(face.Ascent + 1, face.Height - 1);
        return font;
    }

    private static Font Pack(List<Bitmap> bitmaps, Bitmap missing, float size, float lineHeight, int cellHeight, int ascent,
        bool isDefault)
    {
        var all = new List<Bitmap>(bitmaps) { missing };
        // The atlas is one texture: at most the cap below, and at most what this device can make.
        GraphicsDevice.CheckThread();
        int limit = Math.Min(8192, Texture.MaxSize);
        string tooLarge = $"The font is too large to bake into one texture: its glyphs need more than {limit} pixels in a " +
            $"side (the limit is 8192 or the device's Texture.MaxSize, {Texture.MaxSize}, whichever is smaller). Load it at a smaller size.";
        // Shelf-pack with a one pixel gap; widen the atlas until it is not taller than wide.
        int atlasW = Math.Min(128, limit), atlasH;
        List<(int X, int Y)> spots;
        while (true)
        {
            spots = new(all.Count);
            int x = 1, y = 1, rowH = 0;
            foreach (var b in all)
            {
                if (x + b.W + 1 > atlasW && x > 1) { x = 1; y += rowH + 1; rowH = 0; }
                spots.Add((x, y));
                x += b.W + 1;
                rowH = Math.Max(rowH, b.H);
            }
            atlasH = y + rowH + 1;
            if ((atlasH <= atlasW && all.All(b => b.W + 2 <= atlasW)) || atlasW >= limit) break;
            atlasW = Math.Min(atlasW * 2, limit);   // a limit that is not a power of two is reached exactly, never passed
        }
        if (atlasH > limit || all.Any(b => b.W + 2 > atlasW)) throw new InvalidDataException(tooLarge);

        var atlas = new Color[atlasW * atlasH];
        Array.Fill(atlas, new Color(255, 255, 255, 0));
        var glyphs = new Dictionary<char, Glyph>();
        Glyph missingGlyph = default;
        for (int i = 0; i < all.Count; i++)
        {
            var b = all[i];
            var (sx, sy) = spots[i];
            for (int row = 0; row < b.H; row++)
                for (int col = 0; col < b.W; col++)
                    atlas[(sy + row) * atlasW + sx + col] = new Color(255, 255, 255, b.Pixels[row * b.W + col]);
            var g = new Glyph(new Rect(sx, sy, b.W, b.H), b.Offset, b.Advance, b.Metrics);
            if (i == all.Count - 1) missingGlyph = g;
            else glyphs[b.C] = g;
        }

        var texture = Texture.Create(atlasW, atlasH, atlas);
        return new Font(texture, glyphs, missingGlyph, size, lineHeight, cellHeight, ascent, isDefault);
    }

    /// <summary>The width of the widest line and the height of all lines. A character the font lacks counts as '?' (as in
    /// <see cref="Frame.DrawText(Font, string, Vector2, Color)"/>), or as nothing when the font has no '?' either. Needs no GPU access.</summary>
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

    /// <summary>True when the font has its own glyph for the character (else it is drawn as the missing glyph).</summary>
    public bool HasGlyph(char c) => _glyphs.ContainsKey(c);

    /// <summary>The whole-pixel metrics of the character, or of the font's own missing glyph when it has none for it (not
    /// the '?' that <see cref="MeasureText"/> uses): the metrics of what <see cref="Frame.DrawGlyph"/> draws.</summary>
    public GlyphMetrics GetMetrics(char c) => _glyphs.TryGetValue(c, out var g) ? g.Metrics : _missing.Metrics;

    internal bool TryGetGlyph(char c, out Glyph glyph) => _glyphs.TryGetValue(c, out glyph);

    /// <summary>The character's glyph, or the font's missing glyph.</summary>
    internal Glyph GlyphOrMissing(char c) => _glyphs.TryGetValue(c, out var g) ? g : _missing;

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

/// <summary>The Windows-1252 code page ("ANSI" on Western Windows): byte codes 0x80 to 0x9F hold the euro sign, curly
/// quotes, dashes and a few letters; every other code is the Latin-1 character of the same number.</summary>
internal static class Windows1252
{
    // 0x80..0x9F; the five codes Windows-1252 leaves undefined map to the C1 control of the same number.
    private static readonly char[] s_high =
    [
        '€', '\u0081', '‚', 'ƒ', '„', '…', '†', '‡',
        'ˆ', '‰', 'Š', '‹', 'Œ', '\u008D', 'Ž', '\u008F',
        '\u0090', '‘', '’', '“', '”', '•', '–', '—',
        '˜', '™', 'š', '›', 'œ', '\u009D', 'ž', 'Ÿ',
    ];

    /// <summary>The character a Windows-1252 byte stands for.</summary>
    public static char ToChar(byte code) => code is >= 0x80 and <= 0x9F ? s_high[code - 0x80] : (char)code;

    /// <summary>True for the five codes Windows-1252 does not define (0x81, 0x8D, 0x8F, 0x90, 0x9D).</summary>
    public static bool IsUndefined(byte code) => code is 0x81 or 0x8D or 0x8F or 0x90 or 0x9D;
}
