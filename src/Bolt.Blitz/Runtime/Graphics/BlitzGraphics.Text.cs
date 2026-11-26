namespace Bolt.Blitz;

/// <summary>Text on canvases and on the display: Text, Print and Write with the display's scroll, Input's saved line and
/// cursor, and the close prompt's copy of the display.</summary>
public sealed partial class BlitzGraphics
{
    /// <summary>The colour text is drawn in: gxFont::render draws a colour of 0 (black, ignoring alpha) as $000010, so
    /// its colour-keyed blit does not drop it.</summary>
    internal static Color TextColor(int rgb) => GraphicsCommands.Opaque((rgb & 0xFFFFFF) == 0 ? 0x10 : rgb);

    /// <summary>Draws text with the current font in <paramref name="rgb"/>, the cell's top-left at (x, y) of the canvas
    /// (no origin applied here), clipped to <paramref name="clip"/>; only the glyphs' ink is drawn (gxCanvas::text).</summary>
    internal void DrawText(BlitzCanvas canvas, int x, int y, string text, ClipRect clip, int rgb, BlitzFont? font = null)
    {
        font ??= Font;
        if (text.Length == 0 || clip.IsEmpty || x >= clip.Right || y >= clip.Bottom || (long)y + font.Height <= clip.Top)
            return;
        var frame = DrawInto(canvas);
        frame.Scissor = new Rect(clip.Left, clip.Top, clip.Width, clip.Height);
        font.Draw(frame, x, y, text, TextColor(rgb), clip);
    }

    /// <summary>The whole display as a clip rectangle: Print, Write and Input ignore origin and viewport.</summary>
    internal ClipRect WholeDisplay => new(0, 0, Display.Width, Display.Height);

    /// <summary>startPrinting: when the cell at the cursor would pass the bottom of the display, scrolls the display up
    /// by exactly the overflow, fills the freed strip with the cls colour, and moves the cursor up with it.</summary>
    internal void StartPrinting(BlitzFont font)
    {
        var dy = TextConsole.ScrollAmount(CursorY, font.Height, Display.Height);
        if (dy <= 0)
            return;
        CursorY = Display.Height - font.Height;
        ScrollDisplay(dy);
    }

    /// <summary>Print and Write on the display (bbPrint, bbWrite): scroll if needed, draw at the cursor in the current
    /// font and colour, then a new line (x 0, y plus the font height) or x plus the text's width.</summary>
    internal void Print(string text, bool newLine, BlitzFont? font = null, int? rgb = null)
    {
        font ??= Font;
        StartPrinting(font);
        DrawText(Display, CursorX, CursorY, text, WholeDisplay, rgb ?? Color, font);
        if (newLine)
        {
            CursorX = 0;
            CursorY += font.Height;
        }
        else
            CursorX = (int)Math.Min(int.MaxValue, (long)CursorX + font.StringWidth(text));
    }

    /// <summary>Scrolls the display surface up by <paramref name="dy"/> pixels and fills the bottom strip with the cls
    /// colour, on the GPU: the shifted display is drawn into a spare target of the same size, which then becomes the
    /// display's target (the old one is the next spare). No pixel is read back.</summary>
    internal void ScrollDisplay(int dy)
    {
        var surface = Display.Surface;
        int w = surface.Width, h = surface.Height;
        surface.PrepareGpuDraw();
        scrollSpare ??= RenderTarget.Create(w, h, surface.HasDepth);   // it becomes the display's target
        var f = host.FrameFor(scrollSpare);
        f.Blend = BlendMode.None;
        if (dy < h)
            f.DrawTexture(surface.Target.Texture, new Rect(0, dy, w, h - dy), new Rect(0, 0, w, h - dy));
        var strip = Math.Min(dy, h);
        f.DrawRectangle(new Rect(0, h - strip, w, strip), GraphicsCommands.Opaque(ClsColor));
        if (surface.HasDepth)
            f.ClearDepth();   // the spare's depth is older than its new pixels: a camera that keeps depth must not test against it
        scrollSpare = surface.SwapTarget(scrollSpare);
        Scrolls++;
    }

    /// <summary>How many times Print scrolled the display (for measurements).</summary>
    internal int Scrolls { get; private set; }

    /// <summary>Input: keeps a copy of display rows [y, y + height) (bbInput's p_canvas), to redraw the line under the
    /// typed text.</summary>
    internal void SaveLine(int y, int height)
    {
        var surface = Display.Surface;
        if (lineCopy is null || lineCopy.Width != surface.Width || lineCopy.Height != height)
        {
            if (lineCopy is not null)
            {
                host.PrepareToFree();   // the last line drawn may still be a pending quad sampling it
                lineCopy.Dispose();
            }
            lineCopy = RenderTarget.Create(surface.Width, height);
        }
        surface.SyncGpu();
        var f = host.FrameFor(lineCopy);
        f.Blend = BlendMode.None;
        f.Clear(Bolt.Color.Black);
        f.DrawTexture(surface.Target.Texture, new Rect(0, y, surface.Width, height), new Rect(0, 0, surface.Width, height));
    }

    /// <summary>Input: puts columns [x, x + width) of the saved line back on the display at row <paramref name="y"/>.</summary>
    internal void RestoreLine(int x, int y, int width)
    {
        if (lineCopy is null || width <= 0)
            return;
        var f = DrawInto(Display);
        f.Blend = BlendMode.None;
        f.DrawTexture(lineCopy.Texture, new Rect(x, 0, width, lineCopy.Height), new Rect(x, y, width, lineCopy.Height));
    }

    /// <summary>A copy of the whole display in a new render target (the close prompt puts it back with
    /// <see cref="RestoreDisplay"/>); free it with <see cref="FreeCopy"/>.</summary>
    internal RenderTarget CopyDisplay()
    {
        var surface = Display.Surface;
        surface.SyncGpu();
        var copy = RenderTarget.Create(surface.Width, surface.Height);
        var f = host.FrameFor(copy);
        f.Blend = BlendMode.None;
        var all = new Rect(0, 0, surface.Width, surface.Height);
        f.DrawTexture(surface.Target.Texture, all, all);
        return copy;
    }

    internal void RestoreDisplay(RenderTarget copy)
    {
        var f = DrawInto(Display);
        f.Blend = BlendMode.None;
        var all = new Rect(0, 0, copy.Width, copy.Height);
        f.DrawTexture(copy.Texture, all, all);
    }

    internal void FreeCopy(RenderTarget copy)
    {
        host.PrepareToFree();
        copy.Dispose();
    }

    /// <summary>Fills a rectangle of the display with an opaque colour (Input's block cursor).</summary>
    internal void FillDisplay(int x, int y, int width, int height, int rgb)
    {
        if (width <= 0 || height <= 0)
            return;
        DrawInto(Display).DrawRectangle(new Rect(x, y, width, height), GraphicsCommands.Opaque(rgb));
    }
}
