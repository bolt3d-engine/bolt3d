using System.Numerics;

namespace Bolt.Scene;

/// <summary>texture.cpp <c>Texture::Rep</c>: the settings shared by every <see cref="WorldTexture"/> handle and brush
/// layer on one texture, with their reference count, over its <see cref="TextureFrames"/> (which several textures
/// loaded from the same file share, as Blitz3D's texture cache does).</summary>
internal sealed class TextureData(int width, int height, TextureFlags flags, string name, TextureFrames frames)
{
    int _references = 1;

    public TextureData(int width, int height, TextureFlags flags, int frameCount, string name, Texture?[] frames)
        : this(width, height, flags, name, new TextureFrames(width, height, frames))
    {
        if (frames.Length != frameCount) throw new ArgumentException("One engine texture (or null) per frame.", nameof(frames));
    }

    public int Width { get; private set; } = width;
    public int Height { get; private set; } = height;
    public TextureFlags Flags { get; } = flags;
    public int FrameCount => Frames.Count;

    /// <summary>Whether this is a world's scene texture (<see cref="World.SceneTexture"/>): its one frame is borrowed
    /// from the renderer while the surfaces showing it are drawn (<see cref="ShowScene"/>) and null otherwise.</summary>
    public bool IsScene { get; init; }

    /// <summary>How many handles and brush layers hold the texture.</summary>
    public int ReferenceCount => _references;

    /// <summary>For the scene texture: frame 0 becomes <paramref name="picture"/> (not owned; null takes it away
    /// again), and with a picture the texture's size becomes the picture's.</summary>
    public void ShowScene(Texture? picture)
    {
        if (!IsScene) throw new InvalidOperationException("Only the scene texture borrows its frame.");
        Frames.Borrow(picture);
        if (picture is not null) (Width, Height) = (picture.Width, picture.Height);
    }
    public string Name { get; } = name;

    /// <summary>The frames' pixels, possibly shared with other textures (cachedtexture.cpp <c>CachedTexture</c>).</summary>
    public TextureFrames Frames { get; } = frames;
    public LayerBlend Blend { get; set; } = LayerBlend.Multiply;
    int _coordSet;
    TextureCoordSource _coordSource;

    /// <summary>The coordinate set as given to Blitz3D's <c>TextureCoords</c>, kept as given (render state holds the
    /// number, see <see cref="Brush.DrawsLike"/>). Setting it sets <see cref="CoordSource"/> as Blitz3D draws the number:
    /// the second vertex set when its lowest bit is set (gxscene.cpp tests TEX_COORDS2), else the first.</summary>
    public int CoordSet
    {
        get => _coordSet;
        set
        {
            _coordSet = value;
            _coordSource = (value & 1) != 0 ? TextureCoordSource.Uv1 : TextureCoordSource.Uv0;
        }
    }

    /// <summary>Where the layers showing the texture take their coordinate (see <see cref="TextureCoordSource"/>): the
    /// one the texture is drawn with. Setting it sets <see cref="CoordSet"/> to its number; only this property reaches
    /// <see cref="TextureCoordSource.Screen"/> and <see cref="TextureCoordSource.WorldTop"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A value that is not one of <see cref="TextureCoordSource"/>'s.</exception>
    public TextureCoordSource CoordSource
    {
        get => _coordSource;
        set
        {
            if ((uint)value > (uint)TextureCoordSource.WorldTop) throw new ArgumentOutOfRangeException(nameof(value), value, "Not a texture coordinate source.");
            _coordSource = value;
            _coordSet = (int)value;
        }
    }

    /// <summary>What the texture does in the layers that show it (see <see cref="TextureRole"/>); colour by default.
    /// Not Blitz3D's: Milestone 5's texture roles.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A value that is not one of <see cref="TextureRole"/>'s.</exception>
    public TextureRole Role
    {
        get;
        set
        {
            if ((uint)value > (uint)TextureRole.Distortion) throw new ArgumentOutOfRangeException(nameof(value), value, "Not a texture role.");
            field = value;
        }
    }

    /// <summary>The strength of a distortion texture (see <see cref="TextureLayer.Distortion"/>); 0.02 by default. Not
    /// Blitz3D's: Milestone 5's distortion.</summary>
    /// <exception cref="ArgumentOutOfRangeException">NaN or an infinity.</exception>
    public float Distortion
    {
        get;
        set => field = TextureLayer.CheckDistortion(value);
    } = TextureLayer.DefaultDistortion;

    /// <summary>The fresnel setting of the layers showing the texture (see <see cref="TextureLayer.Fresnel"/>); null,
    /// off, by default. Not Blitz3D's: Milestone 5's fresnel.</summary>
    /// <exception cref="ArgumentOutOfRangeException">As <see cref="TextureLayer.Fresnel"/>.</exception>
    public (float Facing, float Power)? Fresnel
    {
        get;
        set => field = TextureLayer.CheckFresnel(value);
    }

    /// <summary>Whether the texture's alpha and mask count for a brush's blend and alpha test: it is a colour texture
    /// (a cube map always is).</summary>
    public bool CountsForAlpha => Role == TextureRole.Color || Frames.Cube != null;

    public Vector2 Scale
    {
        get;
        set { field = value; MatrixUsed = true; }
    } = Vector2.One;

    public Vector2 Position
    {
        get;
        set { field = value; MatrixUsed = true; }
    }

    public float RotationDegrees
    {
        get;
        set { field = value; MatrixUsed = true; }
    }

    /// <summary>texture.cpp <c>mat_used</c>: whether the texture was ever scaled, moved or rotated (even back to the
    /// plain values). From then on its render state holds this texture's own matrix, so surfaces with it no longer
    /// merge with surfaces of another texture (see <see cref="Brush.DrawsLike"/>).</summary>
    public bool MatrixUsed { get; private set; }

    public bool IsTransparent => (Flags & TextureFlags.Alpha) != 0 && (Flags & TextureFlags.Masked) == 0;

    public bool IsReleased => _references == 0;

    public Texture? GetFrame(int frame)
    {
        ObjectDisposedException.ThrowIf(IsReleased, this);
        return Frames.Get(frame);
    }

    /// <summary>One more holder (a handle or a brush layer).</summary>
    /// <exception cref="ObjectDisposedException">The texture is gone.</exception>
    public void AddReference()
    {
        ObjectDisposedException.ThrowIf(IsReleased, this);
        _references++;
    }

    /// <summary>One holder fewer; the last releases the frames (disposed when no other texture shares them). Each
    /// holder calls this exactly once, so it never throws; a call on a texture already gone does nothing.</summary>
    public void Release()
    {
        if (_references == 0 || --_references > 0) return;
        Frames.Release();
    }
}

/// <summary>cachedtexture.cpp <c>CachedTexture::Rep</c>: the frames of one or more textures, as engine textures (null
/// headless), with the count of <see cref="TextureData"/> using them. A <see cref="TextureLoader"/> lists the frames it
/// loaded from files while they live, so loading the same file again with the same flags shares them.</summary>
internal sealed class TextureFrames(int width, int height, Texture?[] frames)
{
    int _references = 1;
    (RenderTarget Target, Texture Depth, SharedDepthTextures Depths)?[]? _targets;   // per frame, made by Target

    /// <summary>The frames of a cube-map texture (faces <paramref name="cube"/>.Size square); they have no 2D
    /// frames (<see cref="Get"/> gives null).</summary>
    public TextureFrames(CubeFrames cube) : this(cube.Size, cube.Size, new Texture?[cube.Count]) => Cube = cube;

    public int Width { get; private set; } = width;
    public int Height { get; private set; } = height;

    /// <summary>Whether the one frame is borrowed (the scene texture's, <see cref="Borrow"/>): it is not disposed with
    /// the frames.</summary>
    public bool Borrows { get; init; }

    /// <summary>Frame 0 of borrowing frames becomes <paramref name="texture"/> (null: none), and the size its size.</summary>
    public void Borrow(Texture? texture)
    {
        if (!Borrows) throw new InvalidOperationException("These frames own their textures.");
        frames[0] = texture;
        if (texture is not null) (Width, Height) = (texture.Width, texture.Height);
    }

    /// <summary>The cube frames of a cube-map texture; null for a 2D one.</summary>
    public CubeFrames? Cube { get; }

    /// <summary>gxcanvas.cpp <c>setCubeFace</c>: the face frame 0's buffer addresses (Blitz3D keeps it on the canvas,
    /// so textures sharing these frames share it), as given; <see cref="CubeFace.Forward"/> at first.</summary>
    public CubeFace SelectedFace { get; set; } = CubeFace.Forward;

    /// <summary>gxcanvas.cpp <c>setCubeMode</c>: frame 0's cube mode as given; <see cref="Bolt.CubeMode.Reflection"/>
    /// at first.</summary>
    public CubeMode CubeMode { get; set; } = CubeMode.Reflection;

    /// <summary>Called once when the last user goes, before the frames are disposed (the loader forgets them).</summary>
    public Action<TextureFrames>? OnReleased { get; set; }

    public int Count => frames.Length;

    public bool IsReleased => _references == 0;

    public Texture? Get(int frame) => frame >= 0 && frame < frames.Length ? frames[frame] : null;

    /// <summary>One more texture uses these frames.</summary>
    /// <exception cref="ObjectDisposedException">The frames are gone.</exception>
    public void AddReference()
    {
        ObjectDisposedException.ThrowIf(IsReleased, this);
        _references++;
    }

    /// <summary>One user fewer; the last disposes the render targets over the frames, then the frames. Never throws for
    /// a call on frames already gone.</summary>
    public void Release()
    {
        if (_references == 0 || --_references > 0) return;
        Cleanup.All(() => OnReleased?.Invoke(this), DropTargets,
            () => Cleanup.ForEach(Borrows ? [] : frames, t => t?.Dispose()), () => Cube?.Dispose());
    }

    /// <summary>The render target drawing into 2D frame <paramref name="frame"/>, made on first use over its engine texture
    /// (<see cref="RenderTarget.CreateOver(Texture, Texture)"/>) with the depth texture <paramref name="depths"/> has for
    /// the frames' size, and kept until the frames go; remade when its depth texture was disposed or belongs to other
    /// <paramref name="depths"/>.</summary>
    /// <exception cref="ObjectDisposedException">The frames are gone.</exception>
    /// <exception cref="InvalidOperationException">The frame has no engine texture (made without a graphics device).</exception>
    public RenderTarget Target(int frame, SharedDepthTextures depths)
    {
        ObjectDisposedException.ThrowIf(IsReleased, this);
        var texture = Get(frame)
                      ?? throw new InvalidOperationException("The texture has no pixels on the GPU: it was made without a graphics device.");
        _targets ??= new (RenderTarget, Texture, SharedDepthTextures)?[Count];
        if (_targets[frame] is { } kept && ReferenceEquals(kept.Depths, depths) && !kept.Target.IsDisposed && !kept.Depth.IsDisposed)
            return kept.Target;
        DropTarget(frame);
        var depth = depths.Take(Width, Height);
        try
        {
            var target = RenderTarget.CreateOver(texture, depth);
            _targets[frame] = (target, depth, depths);
            return target;
        }
        catch
        {
            depths.Give(depth);
            throw;
        }
    }

    void DropTargets()
    {
        if (_targets is null) return;
        Cleanup.ForEach(Enumerable.Range(0, _targets.Length), DropTarget);
    }

    void DropTarget(int frame)
    {
        if (_targets?[frame] is not { } kept) return;
        _targets[frame] = null;
        Cleanup.All(kept.Target.Dispose, () => kept.Depths.Give(kept.Depth));
    }
}

/// <summary>Freeing several things so that one failure does not leave the others unreleased.</summary>
internal static class Cleanup
{
    /// <summary>Runs <paramref name="action"/> on every item even when some throw; then rethrows the first
    /// exception (or an <see cref="AggregateException"/> of several).</summary>
    public static void ForEach<T>(IEnumerable<T> items, Action<T> action)
    {
        List<Exception>? errors = null;
        foreach (var item in items)
        {
            try { action(item); }
            catch (Exception e) { (errors ??= []).Add(e); }
        }
        Throw(errors);
    }

    /// <summary>Runs every action even when some throw; then rethrows as <see cref="ForEach{T}"/>.</summary>
    public static void All(params Action[] actions) => ForEach(actions, a => a());

    static void Throw(List<Exception>? errors)
    {
        if (errors is null) return;
        if (errors.Count == 1) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(errors[0]);
        throw new AggregateException(errors);
    }
}
