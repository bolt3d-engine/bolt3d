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
    /// <see cref="BlitzSurface"/>; <paramref name="depth"/>: the surface's target has a depth buffer.</summary>
    internal BlitzCanvas(int width, int height, Action beforeUpload, bool depth = false)
        : this(new BlitzSurface(width, height, beforeUpload, depth), ownsSurface: true)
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

    internal BlitzSurface Surface { get; private set; }

    /// <summary>Points a canvas that does not own its surface at another surface of the same size, keeping its drawing
    /// state (origin, viewport, mask, handle): the buffer of a cube texture following SetCubeFace, as
    /// gxCanvas::setCubeFace changes only the canvas's surface.</summary>
    internal void UseSurface(BlitzSurface surface)
    {
        if (ownsSurface)
            throw new InvalidOperationException("A canvas that owns its surface keeps it.");
        if (surface.Width != Width || surface.Height != Height)
            throw new ArgumentException("The surface must have the canvas's size.", nameof(surface));
        Surface = surface;
        if (LockCount > 0)
            surface.MakeCpuValid();
    }

    /// <summary>LockBuffer nesting, kept on the canvas as gxCanvas locked_cnt (so a lock taken before a cube texture's
    /// buffer changed face is released by the UnlockBuffer after it). A hint only: every pixel command works without a
    /// lock.</summary>
    internal int LockCount { get; private set; }

    /// <summary>LockBuffer: the first lock makes the CPU copy valid, so the fast pixel commands that follow index the array
    /// directly.</summary>
    internal void Lock()
    {
        if (LockCount++ == 0)
            Surface.MakeCpuValid();
    }

    /// <summary>UnlockBuffer: nothing is uploaded here (the CPU pixels reach the GPU before the next GPU drawing, present or
    /// sampling). Unlocking more often than locked leaves the count at 0.</summary>
    internal void Unlock()
    {
        if (LockCount > 0)
            LockCount--;
    }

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

    internal bool IsDisposed => disposed || Surface.IsDisposed || Alive?.Invoke() == false;

    /// <summary>For a canvas over pixels that can go away without it (a texture buffer): false once they are gone, and
    /// from then on the canvas counts as disposed for its buffer handle. Null for every other canvas.</summary>
    internal Func<bool>? Alive { get; init; }

    /// <summary>True for a buffer whose pixels keep their alpha (the texture buffer of a texture with an alpha channel):
    /// WritePixel and WritePixelFast store the alpha given, ReadPixel and ReadPixelFast return the alpha stored. Every
    /// other buffer reads alpha $FF.</summary>
    internal bool KeepsAlpha { get; init; }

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
