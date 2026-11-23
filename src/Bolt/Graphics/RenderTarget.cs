using Bolt.Graphics.Gpu;

namespace Bolt;

/// <summary>An off-screen surface to draw into. Owns the <see cref="Texture"/> that receives the colour output.</summary>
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

    private protected override void Free(IGpuDevice device)
    {
        device.DestroyRenderTarget(_handle);
        Texture.Dispose();
    }

    private protected override string Describe() => $"RenderTarget {Width}x{Height}";
}
