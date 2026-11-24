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

    /// <summary>True when the display changed since it was last presented.</summary>
    internal bool IsDirty { get; private set; }

    /// <summary>Graphics, EndGraphics and the start of the run: frees every image and font of the run, (re)opens the
    /// display at <paramref name="width"/> x <paramref name="height"/> and resets colours, gamma and the buffer
    /// (bbruntime graphics()).</summary>
    internal void Open(int width, int height)
    {
        host.EndFrame();
        FreeOwned();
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
        SetBuffer(FrontHandle);
        IsDirty = true;
    }

    /// <summary>A new canvas cleared to opaque black (the colour a new gxCanvas is cleared to).</summary>
    internal BlitzCanvas CreateCanvas(int width, int height)
    {
        var canvas = new BlitzCanvas(width, height);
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
            if (canvas.CpuValid && CoveredPixels(runs) <= CpuFillLimit)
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

    bool IsDisplay(BlitzCanvas canvas) => ReferenceEquals(canvas.Surface, Display.Surface);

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
        Back?.Dispose();
        Display?.Dispose();
    }
}
