namespace Bolt.Blitz;

/// <summary>One drawable Blitz surface (gxCanvas): the display now, image frames later. Its pixels live in a
/// <see cref="RenderTarget"/>, drawn through <see cref="BlitzGraphics.DrawInto"/>. Origin and viewport belong to the canvas
/// and are reset by SetBuffer; colour, cls colour and font are the run's (<see cref="BlitzGraphics"/>).</summary>
internal sealed class BlitzCanvas : IDisposable
{
    /// <summary>A new canvas; its pixels are undefined until cleared (<see cref="BlitzGraphics.CreateCanvas"/> clears them).</summary>
    internal BlitzCanvas(int width, int height)
    {
        Target = RenderTarget.Create(width, height);
        Width = width;
        Height = height;
        ResetDrawState();
    }

    internal RenderTarget Target { get; }
    internal int Width { get; }
    internal int Height { get; }

    /// <summary>Added to the coordinates of drawing commands (Origin).</summary>
    internal int OriginX { get; set; }
    internal int OriginY { get; set; }

    /// <summary>The rectangle drawing is clipped to, in canvas pixels; not moved by the origin (Viewport).</summary>
    internal (int X, int Y, int Width, int Height) Viewport { get; set; }

    /// <summary>The viewport as an engine rectangle, for <see cref="Frame.Scissor"/> and fills.</summary>
    internal Rect ViewportRect => new(Viewport.X, Viewport.Y, Viewport.Width, Viewport.Height);

    internal bool IsDisposed { get; private set; }

    /// <summary>What SetBuffer does to the canvas (bbSetBuffer): origin (0,0), viewport the whole canvas.</summary>
    internal void ResetDrawState()
    {
        OriginX = OriginY = 0;
        Viewport = (0, 0, Width, Height);
    }

    public void Dispose()
    {
        if (IsDisposed)
            return;
        IsDisposed = true;
        Target.Dispose();
    }
}
