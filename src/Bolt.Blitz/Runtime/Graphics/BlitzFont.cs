namespace Bolt.Blitz;

/// <summary>A Blitz font (gxFont): an engine <see cref="Font"/> that rasterises the glyphs, plus Blitz's own whole-pixel
/// layout: an advance for each character code 0-255 and a cell height. Everything Blitz positions (the Print cursor,
/// StringWidth, Text centring, where each glyph goes) uses these integers, never the engine's fractional measure.
///
/// Advances follow gxGraphics::loadFont: each character's GDI advance, widened by any ink that overhangs its cell on
/// the left or right (the glyph is drawn shifted right by the left overhang); the five codes Windows-1252 leaves
/// undefined, and characters the face lacks, are 0 wide; codes below 32 and 127 are drawn and spaced as the face's
/// missing glyph. Text is 1-bit (monochrome atlas), as Blitz draws it with font smoothing off.</summary>
internal sealed class BlitzFont : IDisposable
{
    /// <summary>The tallest cell this host bakes; taller requests are baked (and reported) at this height.</summary>
    internal const int MaxHeight = 200;

    /// <summary>The default font's cell height and advance: GDI's bitmap "Courier" (coure.fon) for CreateFont("courier",
    /// 12), as Blitz3D 1.98 reports it (FontHeight 13, every StringWidth 8 per character).</summary>
    const int DefaultHeight = 13, DefaultAdvance = 8;

    readonly Font font;
    readonly bool ownsFont;
    readonly int[] widths = new int[256];
    readonly int[] shifts = new int[256];   // left overhang: the glyph is drawn this far right of the pen
    readonly char[] chars = new char[256];

    BlitzFont(Font font, bool ownsFont, int height, bool underline, int[]? fixedWidths)
    {
        this.font = font;
        this.ownsFont = ownsFont;
        Height = height;
        Underline = underline;
        for (var code = 0; code < 256; code++)
        {
            var b = (byte)code;
            var c = code < 32 || code == 127 ? '\0' : Windows1252.ToChar(b);
            chars[code] = c;
            var m = font.GetMetrics(c);
            shifts[code] = Math.Max(0, -m.Left);
            if (fixedWidths is not null)
                widths[code] = fixedWidths[code];
            else if (Windows1252.IsUndefined(b) || (c != '\0' && !font.HasGlyph(c)))
                widths[code] = 0;
            else
                widths[code] = m.Advance + shifts[code] + Math.Max(0, m.Right - m.Advance);
        }
        Width = widths.Max();
    }

    /// <summary>FontHeight: the cell height in pixels (tmHeight); Print's line height.</summary>
    internal int Height { get; }

    /// <summary>FontWidth: the widest advance of the 256 character codes. Exact for the default font (8). Blitz3D returns
    /// GDI's tmMaxCharWidth instead, which for TrueType fonts is far wider (Arial 24: 56, ours 21). The closest formula
    /// found, the head table's bounding-box width (xMax - xMin) scaled to the size and rounded, reproduces 17 of 20 probed
    /// fonts but not Arial 48 or Tahoma 16/32, where GDI renders at a size one or two pixels per em above the one the
    /// VDMX rule picks (task D4 report, fix round 1), so the widest advance is kept.</summary>
    internal int Width { get; }

    internal bool Underline { get; }

    internal bool IsDisposed { get; private set; }

    /// <summary>Whether Input can type the code: a character from the space on that the font gives a width
    /// (gxFont::isPrintable is the font's character range; a zero-width code would be typed invisibly).</summary>
    internal bool IsPrintable(int code) => code is >= 32 and <= 255 && (code == 32 || widths[code] > 0);

    /// <summary>The advance of one character code (0-255).</summary>
    internal int CharWidth(int code) => widths[code & 0xFF];

    /// <summary>StringWidth: the sum of the advances (gxFont::getWidth), each character taken as its low byte.</summary>
    internal int StringWidth(string text)
    {
        var sum = 0;
        foreach (var c in text)
            sum += widths[c & 0xFF];
        return sum;
    }

    /// <summary>Draws the string with its cell's top-left at (x, y), glyphs at whole-pixel advances, only the ink (the
    /// background is untouched), clipped by the frame's scissor. Characters wholly outside <paramref name="clip"/> are
    /// skipped and drawing stops past its right edge, so a very long string costs only what shows.</summary>
    internal void Draw(Frame frame, int x, int y, string text, Color color, ClipRect clip)
    {
        long pen = x;
        foreach (var c in text)
        {
            if (pen >= clip.Right)
                break;
            var code = c & 0xFF;
            var w = widths[code];
            if (w > 0 && pen + w + Height > clip.Left)   // Height: room for ink overhanging the right of a narrow cell
                frame.DrawGlyph(font, chars[code], (int)pen + shifts[code], y, color);
            pen += w;
        }
        if (Underline && pen > x)   // GDI's underline (Blitz3D bakes it into the glyphs), as wide as the string
            frame.DrawRectangle(new Rect(x, y + font.UnderlineTop, (float)(pen - x), font.UnderlineThickness), color);
    }

    // ----- loading -----

    /// <summary>The default font: the Windows bitmap Courier (exact); off Windows the engine's built-in pixel font
    /// (ProggyClean), drawn for this 13-pixel cell. Every outline font tried there (Courier, Courier New, Menlo) loses
    /// strokes when cut to whole pixels at this size: the left stem of "m", the crossbar of "e". All but the first are
    /// spaced with Blitz3D's fixed table (8 pixels a character).</summary>
    internal static BlitzFont CreateDefault()
    {
        var fixedWidths = new int[256];
        for (var code = 0; code < 256; code++)
            fixedWidths[code] = Windows1252.IsUndefined((byte)code) ? 0 : DefaultAdvance;
        if (WindowsBitmapCourier(12) is { } courier)
            return new BlitzFont(courier, true, DefaultHeight, false, fixedWidths);
        if (!OperatingSystem.IsWindows()
            && TryLoad(() => Font.LoadBuiltInForCellHeight(DefaultHeight, monochrome: true)) is { } pixelFont)
            return new BlitzFont(pixelFont, true, DefaultHeight, false, fixedWidths);
        // A stand-in comes before Courier New itself: at this size Courier New's thin strokes nearly vanish without GDI's
        // hinting, and the stand-ins are nearer to the bitmap font's weight.
        if (Substitute("courier", DefaultHeight, false, false) is { } likeCourier)
            return new BlitzFont(likeCourier, true, DefaultHeight, false, fixedWidths);
        if (TryLoad(() => Font.LoadSystemForCellHeight("Courier New", DefaultHeight, monochrome: true)) is { } courierNew)
            return new BlitzFont(courierNew, true, DefaultHeight, false, fixedWidths);
        return new BlitzFont(Font.Default, false, DefaultHeight, false, fixedWidths);
    }

    /// <summary>LoadFont (gxGraphics::loadFont): <paramref name="name"/> with a "." is a font file (already resolved to a
    /// full path by the caller), else a family name. <paramref name="height"/> is the cell height in pixels; 0 or below
    /// asks by em height as GDI does (0 = GDI's default of 20). An unknown family or unreadable file falls back to Arial
    /// at that height, as GDI substitutes a face; null only when nothing at all could be loaded.</summary>
    internal static BlitzFont? Load(string name, bool isFile, int height, bool bold, bool italic, bool underline)
    {
        var cell = CellHeight(height);
        Font? font = null;
        if (isFile)
        {
            font = TryLoad(() => Font.LoadForCellHeight(name, cell, 0, monochrome: true))
                ?? TryLoad(() => Font.LoadBitmapFont(name, cell));
        }
        else if (name.Trim().Equals("courier", StringComparison.OrdinalIgnoreCase))
            font = WindowsBitmapCourier(cell);
        else if (name.Trim().Length > 0)
            font = TryLoad(() => Font.LoadSystemForCellHeight(name, cell, bold, italic, monochrome: true));
        font ??= Substitute(name, cell, bold, italic);
        font ??= TryLoad(() => Font.LoadSystemForCellHeight("Arial", cell, bold, italic, monochrome: true));
        font ??= Substitute("Arial", cell, bold, italic) ?? AnyFont(cell, bold, italic);
        if (font is null)
            return null;
        return new BlitzFont(font, true, font.CellHeight, underline, null);
    }

    /// <summary>The cell height asked for: positive = itself; 0 or negative = an em height (0 = 20) times a typical line
    /// of 1.15 em, rounded up; at most <see cref="MaxHeight"/>.</summary>
    internal static int CellHeight(int height)
    {
        long cell = height > 0 ? height : (long)Math.Ceiling((height == 0 ? 20 : -(long)height) * 1.15);
        return (int)Math.Clamp(cell, 1, MaxHeight);
    }

    /// <summary>Families that stand in for the fonts Blitz programs name, where Windows' own are not installed: first
    /// the ones drawn to the same widths (Liberation, Arimo, Cousine, Tinos), then the nearest common ones. For Courier
    /// the sturdy monospace faces (DejaVu, Noto, Menlo) come before Apple's Courier and Courier New: their strokes are
    /// thinner than a pixel at the default font's size and break apart when cut to whole pixels.</summary>
    static readonly (string[] Wanted, string[] Instead)[] Substitutes =
    [
        (["arial", "helvetica", "ms sans serif", "microsoft sans serif"],
            ["Arial", "Liberation Sans", "Arimo", "Helvetica", "Helvetica Neue", "DejaVu Sans", "Noto Sans"]),
        (["courier new", "courier", "fixedsys", "terminal", "lucida console", "consolas"],
            ["Liberation Mono", "Cousine", "DejaVu Sans Mono", "Noto Sans Mono", "Menlo", "Courier", "Courier New"]),
        (["times new roman", "times", "ms serif", "georgia"],
            ["Times New Roman", "Liberation Serif", "Tinos", "Times", "DejaVu Serif", "Noto Serif"]),
        (["verdana", "tahoma", "trebuchet ms", "segoe ui", "comic sans ms", "impact", "system"],
            ["Verdana", "DejaVu Sans", "Liberation Sans", "Arimo", "Helvetica", "Noto Sans"]),
    ];

    /// <summary>Off Windows: the first installed stand-in for the family (see <see cref="Substitutes"/>), as GDI gives
    /// another face for a family it does not have. Null on Windows, where the loader's own rule (Arial) is Blitz3D's.</summary>
    static Font? Substitute(string family, int cell, bool bold, bool italic)
    {
        if (OperatingSystem.IsWindows())
            return null;
        var wanted = family.Trim().ToLowerInvariant();
        foreach (var (names, instead) in Substitutes)
        {
            if (Array.IndexOf(names, wanted) < 0)
                continue;
            foreach (var candidate in instead)
                if (TryLoad(() => Font.LoadSystemForCellHeight(candidate, cell, bold, italic, monochrome: true)) is { } font)
                    return font;
        }
        return null;
    }

    /// <summary>Off Windows, when not even a stand-in for Arial is installed: the first installed upright, regular face
    /// that loads, so text shows in some font rather than LoadFont failing.</summary>
    static Font? AnyFont(int cell, bool bold, bool italic)
    {
        if (OperatingSystem.IsWindows())
            return null;
        foreach (var face in SystemFonts.All.Where(f => !f.Bold && !f.Italic).Take(8))
            if (TryLoad(() => Font.LoadSystemForCellHeight(face.Family, cell, bold, italic, monochrome: true)) is { } font)
                return font;
        return null;
    }

    static Font? WindowsBitmapCourier(int cell)
    {
        if (!OperatingSystem.IsWindows())
            return null;
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Fonts", "coure.fon");
        return File.Exists(path) ? TryLoad(() => Font.LoadBitmapFont(path, cell)) : null;
    }

    static Font? TryLoad(Func<Font?> load)
    {
        try
        {
            return load();
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException
                                   or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (IsDisposed)
            return;
        IsDisposed = true;
        if (ownsFont)
            font.Dispose();
    }
}
