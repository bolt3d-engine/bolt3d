namespace Bolt.Blitz;

/// <summary>Text, fonts and the text cursor of bbgraphics.cpp: Text, LoadFont, SetFont, FreeFont, FontWidth, FontHeight,
/// StringWidth, StringHeight, Locate. Print, Write and Input are <see cref="ConsoleCommands"/>; on a window host they
/// draw through <see cref="BlitzGraphics.Print"/>. Metrics confirmed on Blitz3D 1.98 (Bolt.Blitz.SmokeTests TextTests).</summary>
[BlitzCommands]
public static class TextCommands
{
    /// <summary>Text (bbText): draws on the current buffer with its origin and viewport, the cell's top-left at (x, y),
    /// moved left by half the string's width and up by half the font's height (integer division) when centred.</summary>
    [BlitzCommand] public static void Text(BlitzRuntime runtime, int x, int y, string text, int centre_x = 0, int centre_y = 0)
    {
        var graphics = runtime.Graphics;
        var font = graphics.Font;
        if (centre_x != 0)
            x -= font.StringWidth(text) / 2;
        if (centre_y != 0)
            y -= font.Height / 2;
        var canvas = graphics.Current;
        graphics.DrawText(canvas, unchecked(x + canvas.OriginX), unchecked(y + canvas.OriginY), text, canvas.Viewport,
            graphics.Color);
    }

    /// <summary>LoadFont (gxGraphics::loadFont): a name with "." is a font file (BlitzPath rules), else a family; height is
    /// the cell height in pixels. An unknown family falls back to a substitute face, as GDI does, so this returns 0
    /// only when no font at all could be made.</summary>
    [BlitzCommand] public static int LoadFont(BlitzRuntime runtime, string fontname, int height = 12, int bold = 0,
        int italic = 0, int underline = 0)
    {
        var graphics = runtime.Graphics;
        var isFile = fontname.Contains('.');
        var name = isFile ? BlitzPath.ResolveForReading(runtime, fontname) : fontname;
        var font = BlitzFont.Load(name, isFile, height, bold != 0, italic != 0, underline != 0);
        return font is null ? 0 : graphics.Register(font);
    }

    /// <summary>SetFont: the font of Text, Print, Write, Input and the metrics; kept across SetBuffer.</summary>
    [BlitzCommand] public static void SetFont(BlitzRuntime runtime, int font) =>
        runtime.Graphics.Font = Font(runtime, font);

    /// <summary>FreeFont: the current font is replaced by the default first.</summary>
    [BlitzCommand] public static void FreeFont(BlitzRuntime runtime, int font)
    {
        var graphics = runtime.Graphics;
        var f = Font(runtime, font);
        if (ReferenceEquals(graphics.Font, f))
            graphics.Font = graphics.DefaultFont;
        graphics.Release(font);
    }

    [BlitzCommand] public static int FontWidth(BlitzRuntime runtime) => runtime.Graphics.Font.Width;
    [BlitzCommand] public static int FontHeight(BlitzRuntime runtime) => runtime.Graphics.Font.Height;
    [BlitzCommand] public static int StringWidth(BlitzRuntime runtime, string @string) => runtime.Graphics.Font.StringWidth(@string);

    /// <summary>StringHeight: the font's height, whatever the string (newlines are not lines here).</summary>
    [BlitzCommand] public static int StringHeight(BlitzRuntime runtime, string @string) => runtime.Graphics.Font.Height;

    /// <summary>Locate: the Print cursor, in pixels, clamped to the display.</summary>
    [BlitzCommand] public static void Locate(BlitzRuntime runtime, int x, int y)
    {
        var graphics = runtime.Graphics;
        (graphics.CursorX, graphics.CursorY) = TextConsole.Locate(x, y, graphics.Display.Width, graphics.Display.Height);
    }

    static BlitzFont Font(BlitzRuntime runtime, int handle)
    {
        _ = runtime.Graphics;   // "This command needs a window" before anything else
        return runtime.Handles.TryGet<BlitzFont>(handle, out var font) && !font.IsDisposed
            ? font
            : throw new BlitzRuntimeException("Font does not exist");
    }
}
