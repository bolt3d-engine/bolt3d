namespace Bolt.Blitz;

/// <summary>One drawable Blitz buffer (gxCanvas): the display's front and back buffers now, image frames later. A canvas
/// is a drawing state (origin, viewport, mask colour; reset by SetBuffer) over a <see cref="BlitzSurface"/> that holds the
/// pixels. In a window the front and back buffers are two canvases over one surface (gxRuntime::openWindowedGraphics):
/// they share every pixel but each keeps its own origin and viewport, as Blitz3D 1.98 shows. Colour, cls colour and font
/// are the run's (<see cref="BlitzGraphics"/>). The pixel members forward to the surface.</summary>
internal sealed class BlitzCanvas : IDisposable
{
    readonly bool ownsSurface;
    bool disposed;

    /// <summary>A canvas over a new surface of its own; its pixels are undefined until cleared
    /// (<see cref="BlitzGraphics.CreateCanvas"/> clears them). <paramref name="beforeUpload"/>: see
    /// <see cref="BlitzSurface"/>.</summary>
    internal BlitzCanvas(int width, int height, Action beforeUpload)
        : this(new BlitzSurface(width, height, beforeUpload), ownsSurface: true)
    {
    }

    /// <summary>A canvas over a surface it may share with others; <paramref name="ownsSurface"/>: disposing the canvas
    /// disposes the surface.</summary>
    internal BlitzCanvas(BlitzSurface surface, bool ownsSurface)
    {
        Surface = surface;
        this.ownsSurface = ownsSurface;
        ResetDrawState();
    }

    internal BlitzSurface Surface { get; }
    internal RenderTarget Target => Surface.Target;
    internal int Width => Surface.Width;
    internal int Height => Surface.Height;

    /// <summary>Added to the coordinates of drawing commands (Origin).</summary>
    internal int OriginX { get; set; }
    internal int OriginY { get; set; }

    /// <summary>The rectangle drawing is clipped to, in canvas pixels; not moved by the origin (Viewport). Always inside
    /// the canvas; empty when a Viewport lay wholly outside it.</summary>
    internal ClipRect Viewport { get; set; }

    /// <summary>The origin and viewport, as the rasteriser takes them.</summary>
    internal DrawArea Area => new(OriginX, OriginY, Viewport);

    /// <summary>The mask colour, $RRGGBB (gxCanvas mask_surf): ReadPixel answers it outside the viewport. Black for the
    /// display; an image frame's canvas follows the image's (MaskImage).</summary>
    internal int MaskColor { get; set; }

    /// <summary>The handle (gxCanvas handle_x/y): zero for the display; an image frame's canvas follows the image's
    /// (HandleImage). Blits from this canvas land moved up and left by it (GrabImage from an image buffer, CopyRect).</summary>
    internal int HandleX { get; set; }
    internal int HandleY { get; set; }

    internal bool IsDisposed => disposed || Surface.IsDisposed;

    /// <summary>What SetBuffer does to the canvas (bbSetBuffer): origin (0,0), viewport the whole canvas.</summary>
    internal void ResetDrawState()
    {
        OriginX = OriginY = 0;
        Viewport = new ClipRect(0, 0, Width, Height);
    }

    internal bool CpuValid => Surface.CpuValid;
    internal ReadOnlySpan<Color> Pixels => Surface.Pixels;
    internal Span<Color> WritePixels(int top, int bottom) => Surface.WritePixels(top, bottom);
    internal void PrepareGpuDraw() => Surface.PrepareGpuDraw();
    internal void SyncGpu() => Surface.SyncGpu();

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        if (ownsSurface)
            Surface.Dispose();
    }
}

/// <summary>The pixels of one or more canvases: a GPU <see cref="Target"/> and a CPU copy (the shadow, one
/// <see cref="Color"/> per pixel, top row first), kept coherent lazily. Either or both can be valid:
/// <list type="bullet">
/// <item>GPU drawing (<see cref="BlitzGraphics.DrawInto"/>) first uploads the shadow if it holds newer pixels
/// (<see cref="PrepareGpuDraw"/>), then marks the shadow stale.</item>
/// <item>A pixel read (<see cref="Pixels"/>) reads the whole target back once if the shadow is stale; reads after that
/// are array reads until the next GPU drawing.</item>
/// <item>A write into the shadow (<see cref="WritePixels"/>) marks the GPU side stale; the touched rows are uploaded
/// before the next GPU drawing into the surface, before it is presented, and before anything samples its texture
/// (<see cref="SyncGpu"/>). Quads already batched that sample the texture must draw the pixels it held when they were
/// batched, so every upload first calls the surface's <c>beforeUpload</c> (the run's
/// <see cref="BlitzGraphics.FlushDrawing"/>): only an actual upload flushes, never an ordinary draw.</item>
/// </list>
/// A surface made over pixels (<see cref="BlitzSurface(int, int, Color[], Action)"/>, an image frame used as a buffer) starts with
/// only the CPU copy; its render target is made the first time GPU drawing or sampling needs it.
/// <see cref="Readbacks"/> and <see cref="Uploads"/> count the transfers (for tests and measurements); <see cref="Version"/>
/// changes whenever the pixels may have.</summary>
internal sealed class BlitzSurface : IDisposable
{
    readonly Action beforeUpload;   // sends the open frame's pending drawing before an upload changes the texture
    Color[]? shadow;
    RenderTarget? target;
    bool cpuValid;              // the shadow holds the surface's pixels
    bool gpuValid = true;       // the target holds them
    int dirtyTop, dirtyBottom;  // rows of the shadow newer than the target, [top, bottom), while !gpuValid

    internal BlitzSurface(int width, int height, Action beforeUpload)
    {
        this.beforeUpload = beforeUpload;
        target = RenderTarget.Create(width, height);
        Width = width;
        Height = height;
    }

    /// <summary>A surface over <paramref name="pixels"/> (width x height, top row first), which becomes its CPU copy and
    /// stays the same array for the surface's life (an image frame shares it). No render target is made until GPU drawing
    /// into the surface, or a use of <see cref="Target"/>, needs one; it is then filled from the CPU copy.</summary>
    internal BlitzSurface(int width, int height, Color[] pixels, Action beforeUpload)
    {
        if (pixels.Length != width * height)
            throw new ArgumentException("The pixels must be width * height.", nameof(pixels));
        this.beforeUpload = beforeUpload;
        Width = width;
        Height = height;
        shadow = pixels;
        cpuValid = true;
        gpuValid = false;
        (dirtyTop, dirtyBottom) = (0, height);
    }

    /// <summary>The render target, made (and filled from the CPU copy) if the surface has none yet.</summary>
    internal RenderTarget Target
    {
        get
        {
            if (target is null)
                SyncGpu();
            return target!;
        }
    }

    /// <summary>True once the surface has a render target.</summary>
    internal bool HasTarget => target is not null;

    internal int Width { get; }
    internal int Height { get; }
    internal bool IsDisposed { get; private set; }

    /// <summary>Changes every time the pixels may change (GPU drawing, a CPU write, a swap): a cache of the pixels is
    /// current while this equals the value it was made at.</summary>
    internal int Version { get; private set; }

    /// <summary>True while the CPU copy holds the pixels: pixel writes and small shapes can then go straight into it.</summary>
    internal bool CpuValid => cpuValid;

    /// <summary>How many times the target was read back into the CPU copy.</summary>
    internal int Readbacks { get; private set; }

    /// <summary>How many times the CPU copy was uploaded to the target.</summary>
    internal int Uploads { get; private set; }

    /// <summary>The pixels on the CPU, top row first, read back from the target if GPU drawing happened since. Read only:
    /// write through <see cref="WritePixels"/>.</summary>
    internal ReadOnlySpan<Color> Pixels
    {
        get
        {
            EnsureCpu();
            return shadow;
        }
    }

    /// <summary>The CPU copy for writing rows <paramref name="top"/> to <paramref name="bottom"/> (exclusive): read back
    /// first if stale, then those rows are marked newer than the target.</summary>
    internal Span<Color> WritePixels(int top, int bottom)
    {
        EnsureCpu();
        Version++;
        if (gpuValid)
        {
            gpuValid = false;
            (dirtyTop, dirtyBottom) = (top, bottom);
        }
        else
        {
            dirtyTop = Math.Min(dirtyTop, top);
            dirtyBottom = Math.Max(dirtyBottom, bottom);
        }
        return shadow;
    }

    /// <summary>LockBuffer nesting (gxCanvas locked_cnt). A hint only: every pixel command works without a lock.</summary>
    internal int LockCount { get; private set; }

    /// <summary>LockBuffer: the first lock makes the CPU copy valid (one readback if GPU drawing happened), so the fast pixel
    /// commands that follow index the array directly.</summary>
    internal void Lock()
    {
        if (LockCount++ == 0)
            EnsureCpu();
    }

    /// <summary>UnlockBuffer: nothing is uploaded here (the CPU pixels reach the GPU before the next GPU drawing, present or
    /// sampling). Unlocking more often than locked leaves the count at 0.</summary>
    internal void Unlock()
    {
        if (LockCount > 0)
            LockCount--;
    }

    /// <summary>Before drawing into the target: uploads newer CPU pixels, then the CPU copy is stale.</summary>
    internal void PrepareGpuDraw()
    {
        SyncGpu();
        cpuValid = false;
        Version++;
    }

    /// <summary>Makes the target hold the pixels (uploads the rows written on the CPU), keeping the CPU copy valid:
    /// before a present, or before the texture is sampled. Pending drawing is sent first, so quads batched before the
    /// upload that sample this texture draw the pixels they were batched with.</summary>
    internal void SyncGpu()
    {
        if (gpuValid)
            return;
        var rows = dirtyBottom - dirtyTop;
        if (target is null)
            target = RenderTarget.Create(Width, Height);   // new: nothing pending can sample it yet
        else if (rows > 0)
            beforeUpload();
        if (rows > 0)
        {
            target.Texture.SetPixels(0, dirtyTop, Width, rows, shadow.AsSpan(dirtyTop * Width, rows * Width));
            Uploads++;
        }
        gpuValid = true;
    }

    /// <summary>Puts <paramref name="replacement"/> (same size, already holding this surface's new pixels) in place of
    /// the target and returns the old one, for the caller to reuse or free. The CPU copy becomes stale. Used by Print's
    /// scroll, which draws the shifted display into a second target and swaps instead of copying back.</summary>
    internal RenderTarget SwapTarget(RenderTarget replacement)
    {
        if (replacement.Width != Width || replacement.Height != Height)
            throw new ArgumentException("The replacement target must have the surface's size.", nameof(replacement));
        SyncGpu();
        cpuValid = false;
        Version++;
        var old = Target;
        target = replacement;
        return old;
    }

    void EnsureCpu()
    {
        if (cpuValid)
            return;
        shadow ??= new Color[checked(Width * Height)];
        Target.ReadPixels(0, 0, Width, Height, shadow);
        Readbacks++;
        cpuValid = true;
    }

    public void Dispose()
    {
        if (IsDisposed)
            return;
        IsDisposed = true;
        shadow = null;
        target?.Dispose();
    }
}
