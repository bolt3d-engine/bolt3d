namespace Bolt.Scene;

/// <summary>
/// The frames of a cube-map world texture (<see cref="TextureFlags.CubeMap"/>): per frame six square faces, kept as a
/// CPU copy (what pixel access reads and writes; it works headless) and, when a graphics device exists, as an engine
/// <see cref="CubeTexture"/> with mipmaps. Changed faces are uploaded when the engine cube is next asked for
/// (<see cref="Engine"/>, before a draw); after drawing into the faces on the GPU (<see cref="MarkDrawn"/>) the copy is
/// read back before it is next used. Belongs to a <see cref="TextureFrames"/>, which disposes it.
/// </summary>
internal sealed class CubeFrames : IDisposable
{
    const int Faces = 6;

    readonly Color[][] _pixels;        // per frame: face f at f * Size * Size, top row first
    readonly CubeTexture?[] _engine;   // null headless
    readonly int[] _changed;           // per frame: faces whose pixels the GPU does not have yet (bit per face)
    readonly bool[] _drawn;            // per frame: the GPU's faces are newer than the copy
    RenderTarget?[]? _faceTargets;     // frame 0's faces, made by the first RenderCubeMap
    bool _disposed;

    CubeFrames(int size, Color[][] pixels, CubeTexture?[] engine)
    {
        Size = size;
        _pixels = pixels;
        _engine = engine;
        _changed = new int[pixels.Length];
        _drawn = new bool[pixels.Length];
    }

    /// <summary>The side of every face in pixels.</summary>
    public int Size { get; }

    /// <summary>The number of frames.</summary>
    public int Count => _pixels.Length;

    /// <summary>Cube frames whose faces are <paramref name="faces"/> (one array of <c>6 * size * size</c> pixels per
    /// frame, faces in <see cref="CubeFace"/> order), uploaded to engine cubes when a device exists. Takes the arrays.</summary>
    public static CubeFrames Create(int size, Color[][] faces)
    {
        var engine = new CubeTexture?[faces.Length];
        try
        {
            if (GraphicsDevice.Current is not null)   // internal: headless has no public test (see WorldTexture.Create)
                for (var k = 0; k < faces.Length; k++)
                {
                    var cube = engine[k] = CubeTexture.Create(size, mipmaps: true);
                    for (var f = 0; f < Faces; f++)
                        cube.SetPixels((CubeFace)f, faces[k].AsSpan(f * size * size, size * size));
                }
        }
        catch
        {
            Cleanup.ForEach(engine, c => c?.Dispose());
            throw;
        }
        return new CubeFrames(size, faces, engine);
    }

    /// <summary>The pixels of one face (read back from the GPU first if it was drawn into). Do not keep the span.</summary>
    public ReadOnlySpan<Color> Face(int frame, int face)
    {
        Refresh(frame);
        return _pixels[frame].AsSpan(face * Size * Size, Size * Size);
    }

    /// <summary>Replaces the pixels of one face; uploaded before the next draw.</summary>
    public void SetFace(int frame, int face, ReadOnlySpan<Color> pixels)
    {
        Refresh(frame);
        pixels.CopyTo(_pixels[frame].AsSpan(face * Size * Size, Size * Size));
        _changed[frame] |= 1 << face;
    }

    /// <summary>The engine cube of <paramref name="frame"/> with every changed face uploaded; null headless.</summary>
    public CubeTexture? Engine(int frame)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var cube = _engine[frame];
        if (cube is null || _changed[frame] == 0) return cube;
        for (var f = 0; f < Faces; f++)
            if ((_changed[frame] & (1 << f)) != 0)
                cube.SetPixels((CubeFace)f, _pixels[frame].AsSpan(f * Size * Size, Size * Size));
        _changed[frame] = 0;
        return cube;
    }

    /// <summary>The render target of face <paramref name="face"/> of frame 0, with depth, made on first use and kept
    /// (disposed with the frames).</summary>
    public RenderTarget FaceTarget(int face)
    {
        var cube = Engine(0) ?? throw new InvalidOperationException("The cube texture has no engine cube: it was made without a graphics device.");
        _faceTargets ??= new RenderTarget?[Faces];
        if (_faceTargets[face] is { IsDisposed: false } t) return t;
        return _faceTargets[face] = RenderTarget.CreateCubeFace(cube, (CubeFace)face, depth: true);
    }

    /// <summary>Frame <paramref name="frame"/>'s faces were drawn into on the GPU: the copy is read back before its
    /// next use.</summary>
    public void MarkDrawn(int frame) => _drawn[frame] = true;

    void Refresh(int frame)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_drawn[frame]) return;
        if (_engine[frame] is { } cube)
            for (var f = 0; f < Faces; f++)
                if ((_changed[frame] & (1 << f)) == 0)   // a face changed since is newer than the GPU's
                    cube.ReadPixels((CubeFace)f, 0, 0, Size, Size, _pixels[frame].AsSpan(f * Size * Size, Size * Size));
        _drawn[frame] = false;   // only once read: a read that throws is tried again at the next access
    }

    /// <summary>Disposes the face targets, then the engine cubes.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Cleanup.All(
            () => Cleanup.ForEach(_faceTargets ?? [], t => t?.Dispose()),
            () => Cleanup.ForEach(_engine, c => c?.Dispose()));
    }
}
