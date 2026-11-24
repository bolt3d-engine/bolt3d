using System.Diagnostics;

namespace Bolt.Blitz;

/// <summary>The graphics state of one run (gxGraphics plus the globals of bbgraphics.cpp): the display canvas, the current
/// buffer, the drawing colours, the text cursor, the gamma ramp and the images and fonts that Graphics frees. Made by
/// <see cref="BlitzRuntime.Graphics"/> on a host with a window; its members are used by the command classes.
///
/// Drawing: <see cref="DrawInto"/> hands out the host's open <see cref="Frame"/> aimed at a canvas; draw on it straight
/// away (a later present ends that frame). Presenting: <see cref="Present"/> applies the present rule; the host calls it at
/// its pump points and Flip calls it with force.</summary>
public sealed class BlitzGraphics : IDisposable
{
    /// <summary>The least time between two presents made at pump points (the plan's present rule).</summary>
    internal const int PresentIntervalMs = 16;

    readonly BlitzRuntime runtime;
    readonly IDisplayHost host;
    readonly List<int> owned = new();               // handles of images and fonts, freed by Graphics
    readonly ushort[] gamma = new ushort[3 * 256];  // gxGraphics::_gammaRamp: red, green, blue
    readonly Stopwatch sinceStart = Stopwatch.StartNew();
    long lastPresentMs = long.MinValue / 2;
    BlitzFont? defaultFont, font;
    RenderTarget? scrollSpare;   // the display's size: Print's scroll draws the shifted display here, then swaps
    RenderTarget? lineCopy;      // Input's copy of the line behind the typed text (bbInput p_canvas)
    RenderTarget? copySpare;     // CopyRect within one surface on the GPU goes through here
    bool disposed;

    internal BlitzGraphics(BlitzRuntime runtime, IDisplayHost host)
    {
        this.runtime = runtime;
        this.host = host;
    }

    /// <summary>The display's front buffer, FrontBuffer(). Its surface is the display surface, which the window shows.</summary>
    internal BlitzCanvas Display { get; private set; } = null!;

    /// <summary>The display's back buffer, BackBuffer(): in a window, a second canvas over the same surface as
    /// <see cref="Display"/> (same pixels, its own origin and viewport).</summary>
    internal BlitzCanvas Back { get; private set; } = null!;

    /// <summary>The canvas drawing commands draw on (SetBuffer).</summary>
    internal BlitzCanvas Current { get; private set; } = null!;

    /// <summary>The handle last given to SetBuffer: what GraphicsBuffer() returns.</summary>
    internal int CurrentHandle { get; private set; }

    internal int FrontHandle { get; private set; }
    internal int BackHandle { get; private set; }

    /// <summary>Drawing colour as Color packs it, 0xAARRGGBB with no masking (curr_color); drawing forces alpha 0xFF.</summary>
    internal int Color { get; set; }

    /// <summary>Cls colour, packed as <see cref="Color"/> (curr_clsColor).</summary>
    internal int ClsColor { get; set; }

    /// <summary>The text cursor of Print, Write and Input, in pixels of the display (curs_x, curs_y).</summary>
    internal int CursorX { get; set; }
    internal int CursorY { get; set; }

    /// <summary>The current font (SetFont); the default font after Graphics and FreeFont of the current one.</summary>
    internal BlitzFont Font
    {
        get => font ??= DefaultFont;
        set => font = value;
    }

    /// <summary>The run's default font (gxGraphics def_font), made on first use; Graphics does not free it.</summary>
    internal BlitzFont DefaultFont => defaultFont ??= BlitzFont.CreateDefault();

    /// <summary>True when the display changed since it was last presented.</summary>
    internal bool IsDirty { get; private set; }

    /// <summary>Graphics, EndGraphics and the start of the run: frees every image and font of the run, (re)opens the
    /// display at <paramref name="width"/> x <paramref name="height"/> and resets colours, gamma and the buffer
    /// (bbruntime graphics()).</summary>
    internal void Open(int width, int height)
    {
        host.EndFrame();
        FreeOwned();
        FreeScratch();
        if (Display is not null)
        {
            runtime.Handles.Remove(FrontHandle);
            runtime.Handles.Remove(BackHandle);
            Back.Dispose();
            Display.Dispose();
            Display = Back = null!;
        }
        host.OpenWindow(width, height);
        Display = CreateCanvas(width, height);
        Back = new BlitzCanvas(Display.Surface, ownsSurface: false);
        FrontHandle = runtime.Handles.Add(Display);
        BackHandle = runtime.Handles.Add(Back);
        for (var k = 0; k < 256; k++)
            gamma[k] = gamma[256 + k] = gamma[512 + k] = (ushort)k;
        ClsColor = 0;
        Color = unchecked((int)0xFFFFFFFF);
        font = null;   // the default font, made when first needed
        SetBuffer(FrontHandle);
        IsDirty = true;
    }

    /// <summary>A new canvas cleared to opaque black (the colour a new gxCanvas is cleared to).</summary>
    internal BlitzCanvas CreateCanvas(int width, int height)
    {
        var canvas = new BlitzCanvas(width, height, FlushDrawing);
        try
        {
            host.FrameFor(canvas.Target).Clear(Bolt.Color.Black);
        }
        catch
        {
            canvas.Dispose();
            throw;
        }
        return canvas;
    }

    /// <summary>The canvas of a buffer handle; "Buffer does not exist" for anything else.</summary>
    internal BlitzCanvas Canvas(int handle) =>
        runtime.Handles.TryGet<BlitzCanvas>(handle, out var canvas) && !canvas.IsDisposed
            ? canvas
            : throw new BlitzRuntimeException("Buffer does not exist");

    /// <summary>SetBuffer (bbSetBuffer): the current canvas, its origin and viewport reset, the text cursor at (0,0).</summary>
    internal void SetBuffer(int handle)
    {
        var canvas = Canvas(handle);
        Current = canvas;
        CurrentHandle = handle;
        CursorX = CursorY = 0;
        canvas.ResetDrawState();
    }

    /// <summary>The host's open frame, aimed at <paramref name="canvas"/>, with no scissor and alpha blending. Draw on it
    /// at once: it stays valid until the next present, Graphics, or DrawInto of another canvas. Pixels written on the CPU
    /// are uploaded first and the canvas's CPU copy becomes stale (see <see cref="BlitzCanvas"/>). Drawing on the display
    /// marks it dirty.</summary>
    internal Frame DrawInto(BlitzCanvas canvas)
    {
        if (IsDisplay(canvas))
            IsDirty = true;
        canvas.PrepareGpuDraw();
        return host.FrameFor(canvas.Target);
    }

    /// <summary>Scratch list for the rasteriser: a command fills it and hands it to <see cref="Fill"/>, which empties it.</summary>
    internal List<RasterRect> Runs { get; } = new();

    /// <summary>Shapes covering at most this many pixels go into a canvas's valid CPU copy instead of the GPU.</summary>
    internal const int CpuFillLimit = 16384;

    /// <summary>Whether small shapes, pixel writes, small image draws and copies may go into a canvas's valid CPU copy
    /// (the policy of <see cref="Fill"/>, <see cref="DrawImage"/> and <see cref="CopyPixels"/>). Always on, except in
    /// tests that make every such draw take the GPU path (<see cref="WindowHost.GpuDrawingOnly"/>).</summary>
    internal bool CpuShortcuts { get; set; } = true;

    /// <summary>Quads sent to the GPU by <see cref="Fill"/> (for measurements).</summary>
    internal long QuadsDrawn { get; private set; }

    /// <summary>Fills the rectangles (already clipped, from <see cref="Raster"/>) with an opaque colour, then empties the
    /// list. The policy: when the canvas's CPU copy is valid (a pixel was read since the last GPU drawing) and the shape
    /// covers at most <see cref="CpuFillLimit"/> pixels, it is written into that copy, so Plot/ReadPixel loops never wait
    /// for the GPU; otherwise each rectangle is one quad on the GPU (batched; no scissor change).</summary>
    internal void Fill(BlitzCanvas canvas, List<RasterRect> runs, int rgb)
    {
        if (runs.Count == 0)
            return;
        var color = GraphicsCommands.Opaque(rgb);
        try
        {
            if (CpuShortcuts && canvas.CpuValid && CoveredPixels(runs) <= CpuFillLimit)
            {
                int top = int.MaxValue, bottom = int.MinValue;
                foreach (var r in runs)
                {
                    top = Math.Min(top, r.Y);
                    bottom = Math.Max(bottom, r.Y + r.Height);
                }
                var pixels = canvas.WritePixels(top, bottom);
                var width = canvas.Width;
                foreach (var r in runs)
                    for (var row = r.Y; row < r.Y + r.Height; row++)
                        pixels.Slice(row * width + r.X, r.Width).Fill(color);
                if (IsDisplay(canvas))
                    IsDirty = true;
                return;
            }
            var frame = DrawInto(canvas);
            foreach (var r in runs)
                frame.DrawRectangle(new Rect(r.X, r.Y, r.Width, r.Height), color);
            QuadsDrawn += runs.Count;
        }
        finally
        {
            runs.Clear();
        }
    }

    internal bool IsDisplay(BlitzCanvas canvas) => ReferenceEquals(canvas.Surface, Display.Surface);

    static long CoveredPixels(List<RasterRect> runs)
    {
        long sum = 0;
        foreach (var r in runs)
            sum += (long)r.Width * r.Height;
        return sum;
    }

    /// <summary>Marks the display as changed, for drawing that does not go through <see cref="DrawInto"/>.</summary>
    internal void MarkDirty() => IsDirty = true;

    /// <summary>The present rule: with <paramref name="force"/> (Flip) the display is shown now; otherwise only when it
    /// changed and at least <see cref="PresentIntervalMs"/> passed since the last present.</summary>
    internal void Present(bool force)
    {
        var now = sinceStart.ElapsedMilliseconds;
        if (!force && (!IsDirty || now - lastPresentMs < PresentIntervalMs))
            return;
        Display.SyncGpu();
        // Presented with blending off: the display's alpha channel is not meaningful (DrawBlock writes alpha 0 where the
        // image has its mask colour), so a transparent window framebuffer must never be requested without revisiting this.
        host.PresentDisplay(Display.Target);
        IsDirty = false;
        lastPresentMs = now;
    }

    /// <summary>Adds an image or font to the run's handles; Graphics and EndGraphics free it.</summary>
    internal int Register(IDisposable item)
    {
        var handle = runtime.Handles.Add(item);
        owned.Add(handle);
        return handle;
    }

    /// <summary>Removes and disposes a registered item (FreeImage, FreeFont). The open frame first sends what it drew so
    /// far and stops drawing into any canvas, so nothing pending uses the freed textures or targets.</summary>
    internal void Release(int handle)
    {
        if (!owned.Remove(handle) || !runtime.Handles.TryGet<IDisposable>(handle, out var item))
            return;
        runtime.Handles.Remove(handle);
        host.PrepareToFree();
        item.Dispose();
    }

    void FreeOwned()
    {
        foreach (var handle in owned.ToList())
            Release(handle);
        owned.Clear();
    }

    /// <summary>SetGamma (gxGraphics::setGamma): stores the ramp entry as a 16-bit value; it has no visible effect.</summary>
    internal void SetGamma(int red, int green, int blue, float destRed, float destGreen, float destBlue)
    {
        gamma[red & 255] = (ushort)(Math.Clamp(destRed, 0f, 255f) * 257f);
        gamma[256 + (green & 255)] = (ushort)(Math.Clamp(destGreen, 0f, 255f) * 257f);
        gamma[512 + (blue & 255)] = (ushort)(Math.Clamp(destBlue, 0f, 255f) * 257f);
    }

    /// <summary>GammaRed, GammaGreen, GammaBlue: a ramp entry back as a float (gxGraphics::getGamma).</summary>
    internal float Gamma(int channel, int index) => gamma[channel * 256 + (index & 255)] / 257.0f;

    /// <summary>Frees the display and every image and font; the window belongs to the host.</summary>
    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        host.EndFrame();
        FreeOwned();
        FreeScratch();
        Back?.Dispose();
        Display?.Dispose();
        defaultFont?.Dispose();
    }

    /// <summary>Frees the text scratch targets; the open frame first sends what it drew (a pending quad may sample them).</summary>
    void FreeScratch()
    {
        if (scrollSpare is not null || lineCopy is not null || copySpare is not null)
            host.PrepareToFree();
        scrollSpare?.Dispose();
        lineCopy?.Dispose();
        copySpare?.Dispose();
        scrollSpare = lineCopy = copySpare = null;
    }

    // ----- text -----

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
        scrollSpare ??= RenderTarget.Create(w, h);
        var f = host.FrameFor(scrollSpare);
        f.Blend = BlendMode.None;
        if (dy < h)
            f.DrawTexture(surface.Target.Texture, new Rect(0, dy, w, h - dy), new Rect(0, 0, w, h - dy));
        var strip = Math.Min(dy, h);
        f.DrawRectangle(new Rect(0, h - strip, w, strip), GraphicsCommands.Opaque(ClsColor));
        scrollSpare = surface.SwapTarget(scrollSpare);
        Scrolls++;
        IsDirty = true;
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

    // ----- images -----

    /// <summary>AutoMidHandle: images made from now on get a mid handle. Set at the start of the run only; Graphics keeps it.</summary>
    internal bool AutoMidHandle { get; set; }

    /// <summary>Image quads sent by <see cref="DrawImage"/> (for measurements).</summary>
    internal long ImageQuads { get; private set; }

    /// <summary>Gives an image frame's canvas a buffer handle (ImageBuffer).</summary>
    internal int AddBuffer(BlitzCanvas canvas) => runtime.Handles.Add(canvas);

    /// <summary>Forgets a buffer handle of a freed image frame; SetBuffer of it then raises "Buffer does not exist".</summary>
    internal void ForgetBuffer(int handle) => runtime.Handles.Remove(handle);

    /// <summary>Sends the open frame's pending drawing to the GPU, before a texture it may sample changes.</summary>
    internal void FlushDrawing() => host.FlushFrame();

    /// <summary>Sends the open frame's pending drawing and stops drawing into any canvas, before textures or render
    /// targets it may use are freed.</summary>
    internal void PrepareToFree() => host.PrepareToFree();

    /// <summary>TFormFilter: transforms sample bilinear (on, the default from the start of the run; Graphics keeps it) or
    /// nearest.</summary>
    internal bool TFormFilter { get; set; } = true;

    /// <summary>THE way image pixels reach a canvas: every DrawImage, DrawBlock, DrawImageRect, DrawBlockRect, TileImage and
    /// TileBlock goes through here (gxCanvas::blit with an image frame as the source), so a smarter batcher or an atlas can
    /// replace this one method. The sub-rectangle (srcX, srcY, width, height) of the frame lands with its top-left at
    /// (x, y) plus the canvas's origin minus the image's handle; it is clipped on the CPU against the canvas's viewport and
    /// the frame (no scissor), and drawn as one textured quad from the image's single texture: alpha-blended for a masked
    /// draw (the mask is baked into the texture's alpha), blending off for a solid one. Draw order is kept: the quad goes
    /// into the open frame's batch after whatever was drawn before it.</summary>
    internal void DrawImage(BlitzCanvas canvas, BlitzImage image, int frame, int x, int y, int srcX, int srcY, int width,
        int height, bool solid)
    {
        if (!Raster.Blit(x, y, srcX, srcY, width, height, canvas.Area, image.HandleX, image.HandleY, image.Width,
                image.Height, out var r))
            return;
        if (CpuShortcuts && canvas.CpuValid && (long)r.Dest.Width * r.Dest.Height <= CpuFillLimit &&
            !ReferenceEquals(image.Frame(frame).Canvas?.Surface, canvas.Surface))
        {
            BlitOnCpu(canvas, image, frame, r, solid);
            return;
        }
        var texture = image.Prepare(frame, out var tx, out var ty);
        var f = DrawInto(canvas);
        f.Blend = solid ? BlendMode.None : BlendMode.Alpha;
        f.DrawTexture(texture, new Rect(tx + r.Source.X, ty + r.Source.Y, r.Source.Width, r.Source.Height),
            new Rect(r.Dest.X, r.Dest.Y, r.Dest.Width, r.Dest.Height));
        ImageQuads++;
    }

    /// <summary>The small-draw policy of <see cref="Fill"/> for images: while the canvas's CPU copy is valid (a pixel was
    /// read since the last GPU drawing), a small image draw is copied into it, masked pixels skipped unless solid, so a loop
    /// of WritePixel, DrawImage and ReadPixel never waits for the GPU (Review Focus 2).</summary>
    void BlitOnCpu(BlitzCanvas canvas, BlitzImage image, int frame, in BlitRects r, bool solid)
    {
        var from = image.CurrentPixels(frame);
        var mask = image.MaskColor;
        int w = r.Dest.Width, h = r.Dest.Height;
        var to = canvas.WritePixels(r.Dest.Y, r.Dest.Y + h);
        for (var row = 0; row < h; row++)
        {
            var src = from.AsSpan((r.Source.Y + row) * image.Width + r.Source.X, w);
            var dst = to.Slice((r.Dest.Y + row) * canvas.Width + r.Dest.X, w);
            for (var x = 0; x < w; x++)
            {
                var p = src[x];
                if (solid || ((p.R << 16) | (p.G << 8) | p.B) != mask)
                    dst[x] = p with { A = 255 };
            }
        }
        if (IsDisplay(canvas))
            IsDirty = true;
        CpuImageDraws++;
    }

    /// <summary>Image draws done on the CPU by the small-draw policy (for tests).</summary>
    internal long CpuImageDraws { get; private set; }

    /// <summary>GPU copies within one surface made by <see cref="CopyPixels"/> (for tests).</summary>
    internal long GpuSelfCopies { get; private set; }

    /// <summary>A solid copy of pixels between canvases (gxCanvas::blit with solid=true and a canvas source: GrabImage,
    /// CopyRect, LoadBuffer), rectangles already clipped by <see cref="Raster.Blit"/>. On the CPU when the canvases' CPU
    /// copies are valid (through a temporary copy, so overlaps within one surface are right); within one surface whose CPU
    /// copy is stale, on the GPU through a spare render target (no readback: a display-to-display scroll stays on the GPU);
    /// between two surfaces otherwise, one blend-off quad sampling the source's render target.</summary>
    internal void CopyPixels(BlitzCanvas source, BlitzCanvas dest, in BlitRects r)
    {
        int w = r.Dest.Width, h = r.Dest.Height;
        var sameSurface = ReferenceEquals(source.Surface, dest.Surface);
        if (sameSurface && (!dest.CpuValid || !CpuShortcuts))
        {
            CopyWithinOnGpu(dest, r);
            return;
        }
        if (CpuShortcuts && (sameSurface || (source.CpuValid && dest.CpuValid)))
        {
            var from = source.Pixels;
            var copy = new Color[w * h];
            for (var row = 0; row < h; row++)
                from.Slice((r.Source.Y + row) * source.Width + r.Source.X, w).CopyTo(copy.AsSpan(row * w, w));
            var to = dest.WritePixels(r.Dest.Y, r.Dest.Y + h);
            for (var row = 0; row < h; row++)
                copy.AsSpan(row * w, w).CopyTo(to.Slice((r.Dest.Y + row) * dest.Width + r.Dest.X, w));
            if (IsDisplay(dest))
                IsDirty = true;
            return;
        }
        source.SyncGpu();
        var f = DrawInto(dest);
        f.Blend = BlendMode.None;
        f.DrawTexture(source.Target.Texture, new Rect(r.Source.X, r.Source.Y, w, h), new Rect(r.Dest.X, r.Dest.Y, w, h));
    }

    /// <summary>A copy within one surface on the GPU: the source rectangle is drawn into a spare target, then back.</summary>
    void CopyWithinOnGpu(BlitzCanvas canvas, in BlitRects r)
    {
        int w = r.Dest.Width, h = r.Dest.Height;
        if (copySpare is null || copySpare.Width < w || copySpare.Height < h)
        {
            var size = (Math.Max(w, copySpare?.Width ?? 0), Math.Max(h, copySpare?.Height ?? 0));
            if (copySpare is not null)
            {
                host.PrepareToFree();   // a pending quad may still sample it
                copySpare.Dispose();
            }
            copySpare = RenderTarget.Create(size.Item1, size.Item2);
        }
        canvas.SyncGpu();
        var spare = host.FrameFor(copySpare);
        spare.Blend = BlendMode.None;
        spare.DrawTexture(canvas.Target.Texture, new Rect(r.Source.X, r.Source.Y, w, h), new Rect(0, 0, w, h));
        var f = DrawInto(canvas);
        f.Blend = BlendMode.None;
        f.DrawTexture(copySpare.Texture, new Rect(0, 0, w, h), new Rect(r.Dest.X, r.Dest.Y, w, h));
        GpuSelfCopies++;
    }

    /// <summary>Fills a rectangle of the display with an opaque colour (Input's block cursor).</summary>
    internal void FillDisplay(int x, int y, int width, int height, int rgb)
    {
        if (width <= 0 || height <= 0)
            return;
        DrawInto(Display).DrawRectangle(new Rect(x, y, width, height), GraphicsCommands.Opaque(rgb));
    }
}
