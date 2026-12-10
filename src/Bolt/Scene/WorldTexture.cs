using System.Numerics;
using StbImageSharp;

namespace Bolt.Scene;

/// <summary>
/// A handle to a texture as Blitz3D's scene uses it (blitz3d/texture.cpp, cachedtexture.cpp, gxruntime/ddutil.cpp):
/// one or more frames of the same size plus per-texture settings (flags, blend, coordinate set, scale, position,
/// rotation).
/// </summary>
/// <remarks>
/// <para>Each frame is an engine <see cref="Texture"/>, uploaded only when a graphics device exists; without one
/// (headless) <see cref="GetFrame"/> returns null and everything else still works. Sizes, flags and pixel rules are
/// computed without a device.</para>
/// <para>As in Blitz3D, the texture itself is shared and reference counted: each handle (the one a
/// <c>Create</c>/<c>Load</c> returns, and each made by <see cref="Share"/>) holds one reference until its
/// <see cref="Free"/>, and every brush layer holding the texture (including the brushes of surfaces and models)
/// holds another. The frames are disposed when the last reference goes, so freeing a handle of a texture still
/// applied to a brush or entity leaves it drawn with that texture, which is what real Blitz3D 1.98 does. Settings
/// (blend, scale...) belong to the shared texture: every handle sees the same ones. A freed handle stays readable
/// while the texture lives; once the frames are disposed, <see cref="GetFrame"/> and <see cref="Share"/> throw
/// <see cref="ObjectDisposedException"/>.</para>
/// <para>Textures loaded from the same file through a <see cref="TextureLoader"/> are separate textures (own settings,
/// own references) over shared frames, as Blitz3D's texture cache: the frames go when the last of them does.</para>
/// </remarks>
public sealed partial class WorldTexture
{
    internal WorldTexture(TextureData data) => Data = data;

    WorldTexture(int width, int height, TextureFlags flags, int frameCount, string name, Texture?[] frames)
        : this(new TextureData(width, height, flags, frameCount, name, frames))
    {
    }

    /// <summary>The shared texture (texture.cpp <c>Texture::Rep</c>).</summary>
    internal TextureData Data { get; }

    /// <summary>The width of every frame in pixels (Blitz3D's <c>TextureWidth</c>).</summary>
    public int Width => Data.Width;

    /// <summary>The height of every frame in pixels (Blitz3D's <c>TextureHeight</c>).</summary>
    public int Height => Data.Height;

    /// <summary>The flags in effect: those asked for plus what Blitz3D adds (<see cref="TextureFlags.Color"/> and
    /// <see cref="TextureFlags.Alpha"/> with <see cref="TextureFlags.Masked"/>; <see cref="TextureFlags.Color"/> and <see cref="TextureFlags.Mipmap"/>
    /// for files).</summary>
    public TextureFlags Flags => Data.Flags;

    /// <summary>The number of frames.</summary>
    public int FrameCount => Data.FrameCount;

    /// <summary>The full path of the file it was loaded from, or "" for a created texture. (Blitz3D's
    /// <c>TextureName</c> returns this in lower case.)</summary>
    public string Name => Data.Name;

    /// <summary>Whether drawing blends with the alpha channel: <see cref="TextureFlags.Alpha"/> without
    /// <see cref="TextureFlags.Masked"/> (texture.cpp <c>transparent</c>).</summary>
    public bool IsTransparent => Data.IsTransparent;

    /// <summary>How this texture combines with the layers below (Blitz3D's <c>TextureBlend</c>, same numbers);
    /// <see cref="LayerBlend.Multiply"/> by default.</summary>
    public LayerBlend Blend
    {
        get => Data.Blend;
        set => Data.Blend = value;
    }

    /// <summary>The vertex texture coordinate set as given to Blitz3D's <c>TextureCoords</c>, kept as given: drawing uses
    /// set 1 when the lowest bit is set (gxscene.cpp tests TEX_COORDS2), else set 0, whatever the number (so 2 and 3 are
    /// not <see cref="TextureCoordSource.Screen"/> and <see cref="TextureCoordSource.WorldTop"/> here: set those with
    /// <see cref="CoordSource"/>). Setting it sets <see cref="CoordSource"/> to the set drawn.</summary>
    public int CoordSet
    {
        get => Data.CoordSet;
        set => Data.CoordSet = value;
    }

    /// <summary>
    /// Where the surfaces showing the texture take its coordinate (<see cref="TextureCoordSource"/>): a vertex
    /// coordinate set, the pixel's place on the target drawn into (<see cref="TextureCoordSource.Screen"/>: a texture
    /// rendered by a camera with the same view lines up with the picture), or the world position seen from above
    /// (<see cref="TextureCoordSource.WorldTop"/>: U world X, V minus world Z, so a picture seen from above with +Z away
    /// from the viewer reads upright, as on terrain). The texture's <see cref="Scale"/>, <see cref="Position"/> and
    /// <see cref="RotationDegrees"/> apply to every source. Shared by every handle, like <see cref="Blend"/>. Setting it
    /// sets <see cref="CoordSet"/> to its number. Ignored by sphere-mapped and cube-map textures. Not Blitz3D's:
    /// Milestone 5's coordinate sources.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A value that is not one of <see cref="TextureCoordSource"/>'s.</exception>
    public TextureCoordSource CoordSource
    {
        get => Data.CoordSource;
        set => Data.CoordSource = value;
    }

    /// <summary>
    /// What the texture does on the surfaces that show it (<see cref="TextureRole"/>): adds colour (the default, as
    /// every Blitz3D texture), or is a normal map, a specular map or a distortion layer, which add no colour. Shared by
    /// every handle, like <see cref="Blend"/>. A texture with a role other than colour does not count for a brush's
    /// blend or alpha test: its alpha is never blended and its mask cuts nothing. Cube maps are always colour layers.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A value that is not one of <see cref="TextureRole"/>'s.</exception>
    public TextureRole Role
    {
        get => Data.Role;
        set => Data.Role = value;
    }

    /// <summary>
    /// How far the texture moves the screen-placed textures of the surfaces it is on when its <see cref="Role"/> is
    /// <see cref="TextureRole.Distortion"/>: a decoded texel of 1 moves them by this much of the target's width or
    /// height (see <see cref="TextureLayer.Distortion"/>); 0.02 by default. Shared by every handle, like
    /// <see cref="Blend"/>. Not Blitz3D's: Milestone 5's distortion.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">NaN or an infinity.</exception>
    public float Distortion
    {
        get => Data.Distortion;
        set => Data.Distortion = value;
    }

    /// <summary>
    /// Makes the texture's strength on a surface follow the viewing angle: <c>Facing</c> seen face-on, rising to full
    /// strength towards grazing angles by <c>Power</c> (see <see cref="TextureLayer.Fresnel"/>); null, off, by default
    /// (full strength, as every Blitz3D texture). For reflections, cube maps included. Shared by every handle, like
    /// <see cref="Blend"/>. Not Blitz3D's: Milestone 5's fresnel.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><c>Power</c> NaN, negative or infinite, or <c>Facing</c> NaN
    /// (<c>Facing</c> outside 0..1 is clamped).</exception>
    public (float Facing, float Power)? Fresnel
    {
        get => Data.Fresnel;
        set => Data.Fresnel = value;
    }

    /// <summary>The scale as given to Blitz3D's <c>ScaleTexture</c> (the texture matrix uses its reciprocal);
    /// (1, 1) by default.</summary>
    public Vector2 Scale
    {
        get => Data.Scale;
        set => Data.Scale = value;
    }

    /// <summary>The position as given to Blitz3D's <c>PositionTexture</c> (the texture matrix uses its
    /// negation); (0, 0) by default.</summary>
    public Vector2 Position
    {
        get => Data.Position;
        set => Data.Position = value;
    }

    /// <summary>The rotation in degrees as given to Blitz3D's <c>RotateTexture</c> (the texture matrix uses its
    /// negation).</summary>
    public float RotationDegrees
    {
        get => Data.RotationDegrees;
        set => Data.RotationDegrees = value;
    }

    /// <summary>Whether this handle has been freed.</summary>
    public bool IsFreed { get; private set; }

    /// <summary>Whether the texture is gone: every handle freed and no brush holding it, frames disposed.</summary>
    public bool IsReleased => Data.IsReleased;

    /// <summary>Frame <paramref name="frame"/> as an engine texture, or null when there is no such frame or no
    /// graphics device was present when the texture was made.</summary>
    /// <exception cref="ObjectDisposedException">The texture is gone (<see cref="IsReleased"/>).</exception>
    public Texture? GetFrame(int frame = 0) => Data.GetFrame(frame);

    /// <summary>A new handle on the same texture, holding its own reference (Blitz3D's <c>GetBrushTexture</c>
    /// makes one); free it separately. Works on a freed handle while the texture lives.</summary>
    /// <exception cref="ObjectDisposedException">The texture is gone (<see cref="IsReleased"/>).</exception>
    public WorldTexture Share()
    {
        Data.AddReference();
        return new WorldTexture(Data);
    }

    /// <summary>Frees this handle (Blitz3D's <c>FreeTexture</c>): drops its reference; the frames go when nothing
    /// else holds the texture. A second call does nothing, and so does freeing a world's own
    /// <see cref="World.SceneTexture"/>, which belongs to the world.</summary>
    public void Free()
    {
        if (IsFreed || _ownedByWorld) return;
        IsFreed = true;
        Data.Release();
    }

    // ------------------------------------------------------------------ pixels

    /// <summary>Whether the pixels keep the alpha written to them: <see cref="TextureFlags.Alpha"/> (which
    /// <see cref="TextureFlags.Masked"/> adds). Without it a texture has no alpha channel and every pixel is opaque, as Blitz3D's
    /// texture formats.</summary>
    public bool HasAlphaChannel => (Flags & TextureFlags.Alpha) != 0;

    /// <summary>The pixels of frame <paramref name="frame"/>, top row first, read back from the GPU (Blitz3D's
    /// <c>TextureBuffer</c> reads and writes them). They belong to the frames, which textures loaded from the same file
    /// share (see <see cref="TextureLoader"/>), so this works on a freed handle while the frames live.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such frame.</exception>
    /// <exception cref="ObjectDisposedException">The frames are gone.</exception>
    /// <exception cref="InvalidOperationException">There was no graphics device when the texture was made, or this is
    /// a scene texture (<see cref="IsSceneTexture"/>).</exception>
    /// <remarks>For a cube map (<see cref="IsCube"/>) the pixels of the selected face, <see cref="CubeFace"/> (frame 0;
    /// other frames always address <see cref="Bolt.CubeFace.Forward"/>), from the texture's own copy: this works
    /// headless too. A selected face outside 0..5 throws <see cref="InvalidOperationException"/>.</remarks>
    public Color[] GetPixels(int frame = 0)
    {
        ThrowIfSceneTexture();
        return IsCube ? GetFacePixels(frame, SelectedFace(frame)) : EngineFrame(frame).ReadPixels();
    }

    /// <summary>Replaces the pixels of frame <paramref name="frame"/> (Width x Height, top row first); every
    /// texture sharing the frames shows them. Without an alpha channel (<see cref="HasAlphaChannel"/>) each pixel is
    /// made opaque. Mipmaps are remade before the frame is next drawn.</summary>
    /// <exception cref="ArgumentOutOfRangeException">There is no such frame.</exception>
    /// <exception cref="ArgumentException"><paramref name="pixels"/> is not Width x Height long.</exception>
    /// <exception cref="ObjectDisposedException">The frames are gone.</exception>
    /// <exception cref="InvalidOperationException">There was no graphics device when the texture was made, or this is
    /// a scene texture (<see cref="IsSceneTexture"/>).</exception>
    /// <remarks>For a cube map the selected face, as <see cref="GetPixels"/>.</remarks>
    public void SetPixels(int frame, ReadOnlySpan<Color> pixels)
    {
        ThrowIfSceneTexture();
        if (IsCube)
        {
            SetFacePixels(frame, SelectedFace(frame), pixels);
            return;
        }
        var texture = EngineFrame(frame);
        if (pixels.Length != Width * Height)
            throw new ArgumentException($"A {Width}x{Height} frame needs {Width * Height} pixels, not {pixels.Length}.", nameof(pixels));
        if (HasAlphaChannel)
        {
            texture.SetPixels(0, 0, Width, Height, pixels);
            return;
        }
        var opaque = pixels.ToArray();
        foreach (ref var p in opaque.AsSpan()) p = p with { A = 255 };
        texture.SetPixels(0, 0, Width, Height, opaque);
    }

    /// <summary>The render target that draws into 2D frame <paramref name="frame"/> (<see cref="CameraEntity.RenderTo"/>):
    /// one per frame drawn into, over the frame's engine texture with the depth texture <paramref name="depths"/> shares
    /// among frames of this size, kept with the frames (which textures loaded from one file share) and freed with
    /// them.</summary>
    internal RenderTarget FrameTarget(int frame, SharedDepthTextures depths) => Data.Frames.Target(frame, depths);

    Texture EngineFrame(int frame)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frame, FrameCount);
        ObjectDisposedException.ThrowIf(Data.Frames.IsReleased, this);
        return Data.Frames.Get(frame)
               ?? throw new InvalidOperationException("The texture has no pixels on the GPU: it was made without a graphics device.");
    }

    // ------------------------------------------------------------------ making textures

    /// <summary>Creates a texture of <paramref name="frames"/> opaque black frames (Blitz3D's
    /// <c>CreateTexture</c>). With <paramref name="powerOfTwo"/> each side is rounded up to a power of two as
    /// Blitz3D does (compatibility mode); otherwise the size is as asked.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A side or <paramref name="frames"/> is less than 1, or a side is
    /// larger than the graphics device allows (16384 without one).</exception>
    public static WorldTexture Create(int width, int height, TextureFlags flags = 0, int frames = 1, bool powerOfTwo = false)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(frames, 1);
        var (w, h) = TextureSize(width, height, powerOfTwo);
        if ((flags & TextureFlags.CubeMap) != 0) return CreateCube(w, h, flags, frames);
        // GraphicsDevice is internal to the engine: the world layer works headless (no window), and the public API has
        // no "is there a device" query (Texture.MaxSize throws without one), so the device is read directly here and in
        // LoadFile and Upload.
        var max = GraphicsDevice.Current?.MaxTextureSize ?? MaxSideWithoutDevice;   // checked before the pixels are allocated
        if (w > max || h > max)
            throw new ArgumentOutOfRangeException(w > max ? nameof(width) : nameof(height),
                $"A {w}x{h} texture is larger than allowed ({max} pixels a side).");
        var pixels = new Color[w * h];
        Array.Fill(pixels, new Color(0, 0, 0, 255));
        var textures = new Texture?[frames];
        flags = CreatedFlags(flags);
        for (var k = 0; k < frames; k++) textures[k] = Upload(w, h, pixels, flags);
        return new WorldTexture(w, h, flags, frames, "", textures);
    }

    /// <summary>Loads a BMP, PNG or JPG file as a one-frame texture (Blitz3D's <c>LoadTexture</c> with its default
    /// texture filter): <paramref name="flags"/> plus <see cref="TextureFlags.Color"/> and
    /// <see cref="TextureFlags.Mipmap"/> (<see cref="FileFlags"/>), alpha and mask rules as Blitz3D
    /// (<see cref="ApplyAlphaRules"/>), and with <paramref name="powerOfTwo"/> stretched up to power-of-two sides.
    /// Every call reads the file. <see cref="TextureLoader.Load"/> differs on purpose: it takes the flags exactly as given
    /// (run them through <see cref="TextureLoader.Filter"/> for the filters, whose default adds the same two) and shares
    /// the frames of textures loaded from the same file.</summary>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">The file cannot be decoded.</exception>
    /// <exception cref="InvalidDataException">Also: with <see cref="TextureFlags.CubeMap"/>, the image is not six
    /// square faces side by side (<see cref="LoadAnimated"/> gives null).</exception>
    public static WorldTexture Load(string path, TextureFlags flags = TextureFlags.Color, bool powerOfTwo = false) =>
        LoadAnimated(path, flags, 0, 0, 0, 0, powerOfTwo) ?? throw NotSixFaces(path);

    /// <summary>A texture with no frames, 0 x 0, named "" (what Blitz3D's <c>GetBrushTexture</c> gives for a layer
    /// holding no texture). Put in a brush layer, it leaves the layer without a picture.</summary>
    public static WorldTexture CreateEmpty() => new(0, 0, TextureFlags.None, 0, "", []);

    /// <summary>Loads <paramref name="count"/> frames of <paramref name="frameWidth"/> x
    /// <paramref name="frameHeight"/> pixels from one image (flags and file reading as <see cref="Load"/>), left to right and top to bottom starting at frame
    /// <paramref name="first"/> (Blitz3D's <c>LoadAnimTexture</c>). A size, first frame or count out of range
    /// (not positive, first negative) loads the whole file as one frame, as Blitz3D does. Returns null when the
    /// frames do not fit in the image.</summary>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">The file cannot be decoded.</exception>
    public static WorldTexture? LoadAnimated(string path, TextureFlags flags, int frameWidth, int frameHeight, int first, int count,
        bool powerOfTwo = false)
    {
        flags = FileFlags(flags);
        return LoadFrames(path, flags, frameWidth, frameHeight, first, count, powerOfTwo) is { } f
            ? new WorldTexture(new TextureData(f.Width, f.Height, flags, Path.GetFullPath(path), f))
            : null;
    }

    /// <summary>The frames of <see cref="LoadAnimated"/> with <paramref name="flags"/> taken as they are (already
    /// through <see cref="CreatedFlags"/>), or null when they do not fit in the image.</summary>
    internal static TextureFrames? LoadFrames(string path, TextureFlags flags, int frameWidth,
        int frameHeight, int first, int count, bool powerOfTwo)
    {
        if ((flags & TextureFlags.CubeMap) != 0) return LoadCubeFrames(path, flags, powerOfTwo);
        var pixels = LoadFile(path, flags, out var width, out var height);
        (int X, int Y)[] origins;
        if (frameWidth <= 0 || frameHeight <= 0 || first < 0 || count <= 0)
            (frameWidth, frameHeight, origins) = (width, height, [(0, 0)]);
        else if (FrameOrigins(width, height, frameWidth, frameHeight, first, count) is { } fit)
            origins = fit;
        else
            return null;
        var (w, h) = TextureSize(frameWidth, frameHeight, powerOfTwo);
        var textures = new Texture?[origins.Length];
        try
        {
            for (var k = 0; k < origins.Length; k++)
                textures[k] = Upload(w, h, Stretch(pixels, width, origins[k].X, origins[k].Y, frameWidth, frameHeight, w, h), flags);
        }
        catch
        {
            Cleanup.ForEach(textures, t => t?.Dispose());
            throw;
        }
        return new TextureFrames(w, h, textures);
    }

    /// <summary>A one-frame texture named <paramref name="name"/> from pixels a model format decoded itself (an image
    /// inside the model file): <paramref name="flags"/> through <see cref="CreatedFlags"/>, the pixels as given (no alpha
    /// rules, no texture filters), stretched up to power-of-two sides with <paramref name="powerOfTwo"/> and uploaded as
    /// <see cref="LoadFrames"/> does.</summary>
    /// <exception cref="ArgumentException"><paramref name="pixels"/> is not <paramref name="width"/> x
    /// <paramref name="height"/> long.</exception>
    internal static WorldTexture FromPixels(Color[] pixels, int width, int height, TextureFlags flags, string name, bool powerOfTwo)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        if (pixels.Length != (long)width * height)
            throw new ArgumentException($"A {width}x{height} picture needs {(long)width * height} pixels, not {pixels.Length}.", nameof(pixels));
        flags = CreatedFlags(flags);
        var (w, h) = TextureSize(width, height, powerOfTwo);
        var frame = Upload(w, h, (w, h) == (width, height) ? pixels : Stretch(pixels, width, 0, 0, width, height, w, h), flags);
        return new WorldTexture(w, h, flags, 1, name, [frame]);
    }

    static Color[] LoadFile(string path, TextureFlags flags, out int width, out int height)
    {
        var max = GraphicsDevice.Current?.MaxTextureSize ?? MaxSideWithoutDevice;   // internal: see Create
        var pixels = Texture.LoadPixels(path, max, (long)max * max, out width, out height);
        ApplyAlphaRules(pixels, flags, FileHasAlpha(path));
        return pixels;
    }

    /// <summary>Whether the file stores an alpha channel (ddutil.cpp <c>loadSurface</c>'s <c>trans</c>).</summary>
    static bool FileHasAlpha(string path)
    {
        using var stream = File.OpenRead(Path.GetFullPath(path));
        return ImageInfo.FromStream(stream) is { ColorComponents: ColorComponents.RedGreenBlueAlpha or ColorComponents.GreyAlpha };
    }

    /// <summary>The anisotropic filtering asked for; the engine clamps it to what the GPU has.</summary>
    const float Anisotropy = 8;

    /// <summary>Pixels a side of the largest texture made or loaded when there is no graphics device to ask (whose
    /// <c>MaxTextureSize</c> is the limit otherwise).</summary>
    internal const int MaxSideWithoutDevice = 16384;

    /// <summary>One frame as an engine texture, or null headless. Sampled the way the renderer wants every world
    /// texture (the owner's decisions): linear with mipmaps always (Blitz's mipmap flag is not needed; the mipmaps
    /// are remade whenever the pixels change), anisotropic filtering 8 where the GPU has it, and repeating except
    /// along an axis clamped by <see cref="TextureFlags.ClampU"/> or <see cref="TextureFlags.ClampV"/>.</summary>
    static Texture? Upload(int width, int height, Color[] pixels, TextureFlags flags)
    {
        if (GraphicsDevice.Current is null) return null;   // internal: headless has no public test (see Create)
        var t = Texture.Create(width, height, pixels);
        try
        {
            t.Filter = TextureFilter.Linear;
            t.WrapU = (flags & TextureFlags.ClampU) != 0 ? TextureWrap.Clamp : TextureWrap.Repeat;
            t.WrapV = (flags & TextureFlags.ClampV) != 0 ? TextureWrap.Clamp : TextureWrap.Repeat;
            t.Anisotropy = Anisotropy;
            t.GenerateMipmaps();
            return t;
        }
        catch
        {
            t.Dispose();
            throw;
        }
    }

    // ------------------------------------------------------------------ pure rules (no device)

    /// <summary>The size of a texture asked for as <paramref name="width"/> x <paramref name="height"/>: with
    /// <paramref name="powerOfTwo"/> each side rounded up to a power of two (ddutil.cpp <c>adjustTexSize</c>; real
    /// Blitz3D 1.98 applies no square or aspect limit on current hardware), else unchanged.</summary>
    internal static (int Width, int Height) TextureSize(int width, int height, bool powerOfTwo)
    {
        if (!powerOfTwo) return (width, height);
        int w = 1, h = 1;
        while (w < width) w <<= 1;
        while (h < height) h <<= 1;
        return (w, h);
    }

    /// <summary>texture.cpp: <see cref="TextureFlags.Masked"/> adds <see cref="TextureFlags.Color"/> and <see cref="TextureFlags.Alpha"/>.</summary>
    internal static TextureFlags CreatedFlags(TextureFlags flags) =>
        (flags & TextureFlags.Masked) != 0 ? flags | TextureFlags.Color | TextureFlags.Alpha : flags;

    /// <summary>The flags of a texture loaded from a file: Blitz3D's default texture filter adds
    /// <see cref="TextureFlags.Color"/> and <see cref="TextureFlags.Mipmap"/> (bbblitz3d.cpp <c>blitz3d_open</c>), then
    /// <see cref="CreatedFlags"/>.</summary>
    internal static TextureFlags FileFlags(TextureFlags flags) => CreatedFlags(flags | TextureFlags.Color | TextureFlags.Mipmap);

    /// <summary>ddutil.cpp <c>loadSurface</c> on a decoded file: without <see cref="TextureFlags.Alpha"/> every pixel becomes
    /// opaque; with <see cref="TextureFlags.Masked"/> black pixels become transparent (alpha 0) and all others opaque; with
    /// <see cref="TextureFlags.Alpha"/> alone a file without alpha gets alpha = the mean of red, green and blue (rounded
    /// down), and white colour too when <see cref="TextureFlags.Color"/> is absent; a file with alpha keeps it.</summary>
    internal static void ApplyAlphaRules(Span<Color> pixels, TextureFlags flags, bool fileHasAlpha)
    {
        if ((flags & TextureFlags.Alpha) == 0)
        {
            foreach (ref var p in pixels) p = p with { A = 255 };
        }
        else if ((flags & TextureFlags.Masked) != 0)
        {
            foreach (ref var p in pixels) p = p with { A = (byte)(p.R != 0 || p.G != 0 || p.B != 0 ? 255 : 0) };
        }
        else if (!fileHasAlpha)
        {
            var whiten = (flags & TextureFlags.Color) == 0;
            foreach (ref var p in pixels)
            {
                var a = (byte)((p.R + p.G + p.B) / 3);
                p = whiten ? new Color(255, 255, 255, a) : p with { A = a };
            }
        }
    }

    /// <summary>ddutil.cpp <c>copy</c>: the <paramref name="width"/> x <paramref name="height"/> rectangle at
    /// (<paramref name="x"/>, <paramref name="y"/>) of an image <paramref name="stride"/> pixels wide, stretched to
    /// <paramref name="toWidth"/> x <paramref name="toHeight"/> by nearest pixel (destination pixel (i, j) takes
    /// source column <c>i * width / toWidth</c>, row <c>j * height / toHeight</c>, integer division).</summary>
    internal static Color[] Stretch(ReadOnlySpan<Color> source, int stride, int x, int y, int width, int height,
        int toWidth, int toHeight)
    {
        var result = new Color[toWidth * toHeight];
        for (var j = 0; j < toHeight; j++)
        {
            var row = (y + (int)((long)j * height / toHeight)) * stride + x;
            for (var i = 0; i < toWidth; i++)
                result[j * toWidth + i] = source[row + (int)((long)i * width / toWidth)];
        }
        return result;
    }

    /// <summary>cachedtexture.cpp: the top-left corners of <paramref name="count"/> frames from frame
    /// <paramref name="first"/>, numbered left to right then top to bottom over the whole frames that fit; null when
    /// <c>first + count</c> is more than fit. (After the first frame Blitz3D moves right and wraps when the next
    /// frame would cross the right edge.)</summary>
    internal static (int X, int Y)[]? FrameOrigins(int imageWidth, int imageHeight, int frameWidth, int frameHeight,
        int first, int count)
    {
        var across = imageWidth / frameWidth;
        var down = imageHeight / frameHeight;
        if ((long)first + count > (long)across * down) return null;
        var origins = new (int, int)[count];
        int x = first % across * frameWidth, y = first / across * frameHeight;
        for (var k = 0; k < count; k++)
        {
            origins[k] = (x, y);
            x += frameWidth;
            if (x + frameWidth > imageWidth) { x = 0; y += frameHeight; }
        }
        return origins;
    }
}
