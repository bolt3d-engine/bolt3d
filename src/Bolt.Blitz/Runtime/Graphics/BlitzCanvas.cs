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
    /// (<see cref="BlitzGraphics.CreateCanvas"/> clears them).</summary>
    internal BlitzCanvas(int width, int height) : this(new BlitzSurface(width, height), ownsSurface: true)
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

    /// <summary>The mask colour, $RRGGBB (gxCanvas mask_surf): ReadPixel answers it outside the viewport. Black until
    /// images set it.</summary>
    internal int MaskColor { get; set; }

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
/// (<see cref="SyncGpu"/>).</item>
/// </list>
/// <see cref="Readbacks"/> and <see cref="Uploads"/> count the transfers (for tests and measurements).</summary>
internal sealed class BlitzSurface : IDisposable
{
    Color[]? shadow;
    bool cpuValid;              // the shadow holds the surface's pixels
    bool gpuValid = true;       // the target holds them
    int dirtyTop, dirtyBottom;  // rows of the shadow newer than the target, [top, bottom), while !gpuValid

    internal BlitzSurface(int width, int height)
    {
        Target = RenderTarget.Create(width, height);
        Width = width;
        Height = height;
    }

    internal RenderTarget Target { get; private set; }
    internal int Width { get; }
    internal int Height { get; }
    internal bool IsDisposed { get; private set; }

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

    /// <summary>Before drawing into the target: uploads newer CPU pixels, then the CPU copy is stale.</summary>
    internal void PrepareGpuDraw()
    {
        SyncGpu();
        cpuValid = false;
    }

    /// <summary>Makes the target hold the pixels (uploads the rows written on the CPU), keeping the CPU copy valid:
    /// before a present, or before the texture is sampled.</summary>
    internal void SyncGpu()
    {
        if (gpuValid)
            return;
        var rows = dirtyBottom - dirtyTop;
        if (rows > 0)
        {
            Target.Texture.SetPixels(0, dirtyTop, Width, rows, shadow.AsSpan(dirtyTop * Width, rows * Width));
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
        var old = Target;
        Target = replacement;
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
        Target.Dispose();
    }
}
