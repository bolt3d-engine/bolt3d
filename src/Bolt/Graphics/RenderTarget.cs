using Bolt.Graphics.Gpu;

namespace Bolt;

/// <summary>
/// An off-screen surface to draw into. A plain target owns the <see cref="Texture"/> that receives the colour output; a
/// multisampled one (<see cref="Samples"/> above 1) has no texture and is copied out with <see cref="Frame.Blit"/>; a
/// face target (<see cref="CreateCubeFace"/>) draws into one face of a <see cref="CubeTexture"/> it does not own.
/// </summary>
/// <remarks>
/// Drawing the texture with <see cref="Frame.DrawTexture(Texture, System.Numerics.Vector2)"/> shows it upright. A custom
/// shader that samples it sees the OpenGL convention: texture coordinate V = 0 is its bottom row
/// (<see cref="Texture.IsBottomUp"/> is true).
/// </remarks>
public sealed class RenderTarget : GraphicsResource
{
    private readonly GpuHandle _handle;
    private readonly Texture? _texture;
    private readonly CubeTexture? _cube;
    private Frame? _drawingFrame;   // multisampled targets only; a plain one keeps it on its texture, a face target on its cube

    private RenderTarget(GpuHandle handle, Texture? texture, int width, int height, int samples, bool depth,
        CubeTexture? cube = null, CubeFace face = default)
    {
        _handle = handle;
        _texture = texture;
        _cube = cube;
        if (cube != null) Face = face;
        Width = width;
        Height = height;
        Samples = samples;
        HasDepth = depth;
    }

    /// <summary>
    /// The colour output; disposed together with the render target. A multisampled target has none and throws
    /// <see cref="InvalidOperationException"/>: copy it into a plain target with <see cref="Frame.Blit"/> and use that one's texture.
    /// </summary>
    public Texture Texture => _texture ?? throw new InvalidOperationException(_cube != null
        ? $"This render target draws into the {Face} face of a cube texture, so it has no 2D texture. Sample the CubeTexture " +
          "(RenderTarget.Cube) or read the face with CubeTexture.ReadPixels."
        : $"This {Width}x{Height} render target is multisampled ({Samples} samples), so it has no texture to draw, sample or " +
          "read. Copy it into a plain render target with Frame.Blit and use that one instead.");

    /// <summary>The cube texture a face target draws into (it is not disposed with the target); null for other targets.</summary>
    public CubeTexture? Cube => _cube;

    /// <summary>The face of <see cref="Cube"/> a face target draws into; null for other targets.</summary>
    public CubeFace? Face { get; }

    public int Width { get; }

    public int Height { get; }

    /// <summary>Samples per pixel: 1 for a plain target, else 2, 4 or 8 (what was asked for, clamped to the device maximum).</summary>
    public int Samples { get; }

    /// <summary>Whether the target has a depth buffer (the <c>depth</c> it was created with).</summary>
    public bool HasDepth { get; }

    /// <summary>The target's handle; throws <see cref="ObjectDisposedException"/> when it, or the cube a face target draws into, was disposed.</summary>
    internal GpuHandle Handle
    {
        get
        {
            ThrowIfDisposed();
            if (_cube is { IsDisposed: true })
                throw new ObjectDisposedException(nameof(CubeTexture),
                    $"The cube texture this render target draws into (its {Face} face) was disposed. Dispose the face target too, or keep the cube.");
            return _handle;
        }
    }

    /// <summary>The frame drawing into this target, whose pending drawing a read or a copy must flush first.</summary>
    internal Frame? DrawingFrame
    {
        get => _texture != null ? _texture.DrawingFrame : _cube != null ? _cube.DrawingFrame : _drawingFrame;
        set
        {
            if (_texture != null) _texture.DrawingFrame = value;
            else if (_cube != null) _cube.DrawingFrame = value;
            else _drawingFrame = value;
        }
    }

    /// <summary>Its pixels changed (drawn into or copied into), so mipmaps of its texture or cube are remade before the next sampling.</summary>
    internal void MarkPixelsChanged()
    {
        _texture?.MarkPixelsChanged();
        _cube?.MarkPixelsChanged();
    }

    public static RenderTarget Create(int width, int height, bool depth = false)
    {
        var texture = Texture.Create(width, height);
        try
        {
            var handle = GraphicsDevice.Require().CreateRenderTarget(texture.Handle, depth);
            return new RenderTarget(handle, texture, width, height, 1, depth);
        }
        catch
        {
            texture.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Creates a target that draws into <paramref name="face"/> of <paramref name="cube"/> (level 0), <see cref="CubeTexture.Size"/>
    /// pixels square. Drawing into it works as into any target (<see cref="Frame.SetTarget"/>; 2D drawing has its top-left
    /// at the face picture's top-left, see <see cref="CubeFace"/>); a mesh drawn through a camera with
    /// <see cref="CubeTexture.GetFaceView"/> of the face and a 90-degree view lands where a lookup in the direction it was
    /// seen in finds it. Drawing into it remakes the cube's mipmaps, if it has them, before the cube is next sampled.
    /// The cube is not owned: disposing the target leaves it, and a target whose cube was disposed throws
    /// <see cref="ObjectDisposedException"/> when used. With <paramref name="depth"/> the target has a depth buffer of
    /// its own (not shared with the cube's other face targets, so six depth targets hold six). <see cref="Texture"/>
    /// throws <see cref="InvalidOperationException"/>; <see cref="ReadPixels()"/> reads the face. Do not sample the cube
    /// in a draw into one of its own faces.
    /// </summary>
    public static RenderTarget CreateCubeFace(CubeTexture cube, CubeFace face, bool depth = false)
    {
        ArgumentNullException.ThrowIfNull(cube);
        CubeTexture.CheckFace(face);
        GraphicsDevice.CheckThread();
        var handle = GraphicsDevice.Require().CreateCubeFaceRenderTarget(cube.Handle, face, depth);
        return new RenderTarget(handle, null, cube.Size, cube.Size, 1, depth, cube, face);
    }

    /// <summary>
    /// Creates a target with <paramref name="samples"/> samples per pixel (1, 2, 4 or 8, else
    /// <see cref="ArgumentOutOfRangeException"/>), for antialiased edges. The count is lowered to the largest of those the
    /// device supports (see <see cref="Samples"/>); where that is 1 the result is a plain target, as with samples = 1.
    /// A multisampled target is drawn into like any other (<see cref="Frame.SetTarget"/>) but cannot be sampled or read
    /// directly: <see cref="Texture"/> and <see cref="ReadPixels()"/> throw <see cref="InvalidOperationException"/>, and so
    /// does <see cref="Frame.ReadPixels"/> while it is the current target. Copy it into a plain target or the window with
    /// <see cref="Frame.Blit"/>, which averages the samples. With <paramref name="depth"/> its depth buffer is multisampled too.
    /// </summary>
    /// <remarks>
    /// <see cref="Samples"/> is the requested count after clamping to the device limit; the driver may allocate more.
    /// On OpenGL ES 3.0 a multisampled target cannot be the destination of <see cref="Frame.Blit"/>, and a resolve needs
    /// the source and destination rectangles at the same position and size: seed it by drawing the other target's texture
    /// into it as a quad, and resolve into a plain target at the same rectangle. On desktop OpenGL both sides of a blit
    /// need the same pixel format when either is multisampled (the window and engine targets are both RGBA8).
    /// </remarks>
    public static RenderTarget Create(int width, int height, bool depth, int samples)
    {
        if (samples is not (1 or 2 or 4 or 8))
            throw new ArgumentOutOfRangeException(nameof(samples), $"Samples must be 1, 2, 4 or 8, not {samples}.");
        GraphicsDevice.CheckThread();
        var device = GraphicsDevice.Require();
        while (samples > 1 && samples > device.MaxSamples) samples /= 2;
        if (samples == 1) return Create(width, height, depth);

        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        var max = device.MaxTextureSize;
        if (width > max || height > max)
            throw new ArgumentOutOfRangeException(width > max ? nameof(width) : nameof(height),
                $"A {width}x{height} render target is larger than this GPU allows ({max} pixels a side). Use a smaller one.");
        var handle = device.CreateMultisampleRenderTarget(width, height, samples, depth);
        return new RenderTarget(handle, null, width, height, samples, depth);
    }

    /// <summary>
    /// Reads the whole target back: <c>Width * Height</c> pixels, top row first. This waits for the GPU, so avoid calling
    /// it every frame. If a <see cref="Frame"/> is drawing into this target, its pending drawing is flushed first, so the
    /// result includes everything drawn so far. A multisampled target throws <see cref="InvalidOperationException"/>
    /// (copy it with <see cref="Frame.Blit"/> first).
    /// </summary>
    public Color[] ReadPixels() => _cube != null && Face is { } face ? _cube.ReadPixels(face) : Texture.ReadPixels();

    /// <summary>
    /// Reads a rectangle (pixels, top-left origin) into <paramref name="destination"/>, row by row, top row first.
    /// The destination needs at least <c>width * height</c> elements (<see cref="ArgumentException"/> otherwise); a zero
    /// width or height reads nothing. Flushes a <see cref="Frame"/> that is drawing into this target first. A multisampled
    /// target throws <see cref="InvalidOperationException"/> (copy it with <see cref="Frame.Blit"/> first).
    /// </summary>
    public void ReadPixels(int x, int y, int width, int height, Span<Color> destination)
    {
        if (_cube != null && Face is { } face) _cube.ReadPixels(face, x, y, width, height, destination);
        else Texture.ReadPixels(x, y, width, height, destination);
    }

    private protected override void Free(IGpuDevice device)
    {
        // Drawing still batched for this target must reach it before it goes (as SetTarget flushes first). The frame
        // drawing into a face target is recorded on its cube, so this may flush for another face of it: harmless.
        DrawingFrame?.FlushPending();
        device.DestroyRenderTarget(_handle);
        _texture?.Dispose();
    }

    private protected override string Describe() =>
        _cube != null ? $"RenderTarget cube face {Face} {Width}x{Height}"
        : Samples > 1 ? $"RenderTarget {Width}x{Height} {Samples} samples" : $"RenderTarget {Width}x{Height}";
}
