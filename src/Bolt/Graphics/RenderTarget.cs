using Bolt.Graphics.Gpu;

namespace Bolt;

/// <summary>An off-screen surface to draw into. Owns the <see cref="Texture"/> that receives the colour output.</summary>
/// <remarks>
/// Drawing the texture with <see cref="Frame.DrawTexture(Texture, System.Numerics.Vector2)"/> shows it upright. A custom
/// shader that samples it sees the OpenGL convention: texture coordinate V = 0 is its bottom row
/// (<see cref="Texture.IsBottomUp"/> is true).
/// </remarks>
public sealed class RenderTarget : GraphicsResource
{
    private readonly GpuHandle _handle;

    private RenderTarget(GpuHandle handle, Texture texture)
    {
        _handle = handle;
        Texture = texture;
    }

    /// <summary>The colour output; disposed together with the render target.</summary>
    public Texture Texture { get; }

    public int Width => Texture.Width;

    public int Height => Texture.Height;

    internal GpuHandle Handle
    {
        get { ThrowIfDisposed(); return _handle; }
    }

    public static RenderTarget Create(int width, int height, bool depth = false)
    {
        var texture = Texture.Create(width, height);
        try
        {
            var handle = GraphicsDevice.Require().CreateRenderTarget(texture.Handle, depth);
            return new RenderTarget(handle, texture);
        }
        catch
        {
            texture.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Reads the whole target back: <c>Width * Height</c> pixels, top row first. This waits for the GPU, so avoid calling
    /// it every frame. If a <see cref="Frame"/> is drawing into this target, its pending drawing is flushed first, so the
    /// result includes everything drawn so far.
    /// </summary>
    public Color[] ReadPixels() => Texture.ReadPixels();

    /// <summary>
    /// Reads a rectangle (pixels, top-left origin) into <paramref name="destination"/>, row by row, top row first.
    /// The destination needs at least <c>width * height</c> elements (<see cref="ArgumentException"/> otherwise); a zero
    /// width or height reads nothing. Flushes a <see cref="Frame"/> that is drawing into this target first.
    /// </summary>
    public void ReadPixels(int x, int y, int width, int height, Span<Color> destination) =>
        Texture.ReadPixels(x, y, width, height, destination);

    private protected override void Free(IGpuDevice device)
    {
        device.DestroyRenderTarget(_handle);
        Texture.Dispose();
    }

    private protected override string Describe() => $"RenderTarget {Width}x{Height}";
}
