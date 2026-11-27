namespace Bolt.Scene;

// Cube maps (texture flag 128): blitz3d/cachedtexture.cpp, gxruntime/gxcanvas.cpp setCubeFace/setCubeMode,
// bbruntime/bbblitz3d.cpp bbSetCubeFace/bbSetCubeMode.
public sealed partial class WorldTexture
{
    /// <summary>
    /// Whether this is a cube map: made or loaded with <see cref="TextureFlags.CubeMap"/>. Each frame is then six
    /// square faces of <see cref="Width"/> pixels (Blitz3D's <c>TextureWidth</c> and <c>TextureHeight</c> are the face
    /// size), drawn as a cube layer looked up by <see cref="CubeMode"/>; <see cref="GetFrame"/> gives null and
    /// <see cref="GetCubeFrame"/> gives the engine cube.
    /// </summary>
    /// <remarks>
    /// <para>The faces are kept as a copy in the texture, so <see cref="GetPixels"/>, <see cref="SetPixels"/>,
    /// <see cref="GetFacePixels"/> and <see cref="SetFacePixels"/> work without a graphics device and without waiting
    /// for the GPU; changed faces are uploaded (and the mipmaps remade) before the cube is next drawn, and faces drawn on
    /// the GPU (<see cref="World.RenderCubeMap(Frame, WorldTexture, System.Numerics.Vector3, Entity?)"/>) are read
    /// back once, at the next pixel access.</para>
    /// <para>A texture with both <see cref="TextureFlags.SphereMap"/> and <see cref="TextureFlags.CubeMap"/> is drawn
    /// as a cube map. Blitz3D's gxscene.cpp gives such a layer its plain texture coordinates instead, which samples the
    /// cube along (u, v, 0); no valid program relies on that picture.</para>
    /// </remarks>
    public bool IsCube => Data.Frames.Cube is not null;

    /// <summary>
    /// The face that <see cref="GetPixels"/> and <see cref="SetPixels"/> address in frame 0 (Blitz3D's
    /// <c>SetCubeFace</c>, same numbers): <see cref="Bolt.CubeFace.Forward"/> at first. As in Blitz3D the selection
    /// belongs to the pixels, so textures sharing frames (loaded from one file through a <see cref="TextureLoader"/>)
    /// share it, and the other frames of an animated cube map always address <see cref="Bolt.CubeFace.Forward"/>. Any
    /// value is kept; pixel access through a face outside 0..5 throws <see cref="InvalidOperationException"/> (real
    /// Blitz3D 1.98 crashes there). On a texture that is not a cube map it is kept and has no effect.
    /// </summary>
    public CubeFace CubeFace
    {
        get => Data.Frames.SelectedFace;
        set => Data.Frames.SelectedFace = value;
    }

    /// <summary>
    /// How a cube map is looked up when drawn (Blitz3D's <c>SetCubeMode</c>, kept as given):
    /// <see cref="Bolt.CubeMode.Reflection"/> at first. Drawing uses <c>mode &amp; 3</c> as gxscene.cpp does: 2 is
    /// <see cref="Bolt.CubeMode.Normal"/>, 3 <see cref="Bolt.CubeMode.Refraction"/>, anything else reflection; Blitz3D's
    /// camera-space bit (4) is not modelled. Like <see cref="CubeFace"/> it belongs to the pixels and applies to frame 0;
    /// other frames are drawn with reflection.
    /// </summary>
    public CubeMode CubeMode
    {
        get => Data.Frames.CubeMode;
        set => Data.Frames.CubeMode = value;
    }

    /// <summary>Frame <paramref name="frame"/> of a cube map as an engine cube, with every changed face uploaded; null
    /// for a texture that is not a cube map, a frame it does not have, or without a graphics device.</summary>
    /// <exception cref="ObjectDisposedException">The texture is gone (<see cref="IsReleased"/>).</exception>
    public CubeTexture? GetCubeFrame(int frame = 0)
    {
        ObjectDisposedException.ThrowIf(Data.IsReleased, this);
        return Data.Frames.Cube is { } cube && frame >= 0 && frame < cube.Count ? cube.Engine(frame) : null;
    }

    /// <summary>The pixels of face <paramref name="face"/> of frame <paramref name="frame"/> of a cube map,
    /// <see cref="Width"/> x <see cref="Width"/>, top row first (pixel (0, 0) is the face picture's top left, as
    /// <see cref="CubeTexture"/> lays faces out).</summary>
    /// <exception cref="InvalidOperationException">The texture is not a cube map.</exception>
    /// <exception cref="ArgumentOutOfRangeException">There is no such frame or face.</exception>
    /// <exception cref="ObjectDisposedException">The frames are gone.</exception>
    public Color[] GetFacePixels(int frame, CubeFace face) => Cube(frame, face).Face(frame, (int)face).ToArray();

    /// <summary>Replaces the pixels of face <paramref name="face"/> of frame <paramref name="frame"/> of a cube map
    /// (<see cref="Width"/> x <see cref="Width"/>, top row first). Without an alpha channel
    /// (<see cref="HasAlphaChannel"/>) each pixel is made opaque. Uploaded, mipmaps remade, before the cube is next
    /// drawn.</summary>
    /// <exception cref="InvalidOperationException">The texture is not a cube map.</exception>
    /// <exception cref="ArgumentOutOfRangeException">There is no such frame or face.</exception>
    /// <exception cref="ArgumentException"><paramref name="pixels"/> is not Width x Width long.</exception>
    /// <exception cref="ObjectDisposedException">The frames are gone.</exception>
    public void SetFacePixels(int frame, CubeFace face, ReadOnlySpan<Color> pixels)
    {
        var cube = Cube(frame, face);
        if (pixels.Length != Width * Width)
            throw new ArgumentException($"A {Width}x{Width} face needs {Width * Width} pixels, not {pixels.Length}.", nameof(pixels));
        if (HasAlphaChannel)
        {
            cube.SetFace(frame, (int)face, pixels);
            return;
        }
        var opaque = pixels.ToArray();
        foreach (ref var p in opaque.AsSpan()) p = p with { A = 255 };
        cube.SetFace(frame, (int)face, opaque);
    }

    CubeFrames Cube(int frame, CubeFace face)
    {
        var cube = Data.Frames.Cube ?? throw new InvalidOperationException("The texture is not a cube map (TextureFlags.CubeMap).");
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frame, FrameCount);
        if (face is < CubeFace.Left or > CubeFace.Down)
            throw new ArgumentOutOfRangeException(nameof(face), face, "A cube face is 0..5 (left, forward, right, backward, up, down).");
        ObjectDisposedException.ThrowIf(Data.Frames.IsReleased, this);
        return cube;
    }

    /// <summary>The face pixel access addresses in <paramref name="frame"/> of a cube map: <see cref="CubeFace"/> for
    /// frame 0, Forward for the others.</summary>
    CubeFace SelectedFace(int frame)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frame, FrameCount);
        if (frame != 0) return CubeFace.Forward;
        var face = CubeFace;
        return face is >= CubeFace.Left and <= CubeFace.Down
            ? face
            : throw new InvalidOperationException($"Cube face {(int)face} is selected; a cube face is 0..5. Select one with CubeFace first.");
    }

    /// <summary>The cube mode frame <paramref name="frame"/> is drawn with (gxscene.cpp <c>cubeMode() &amp; 3</c>;
    /// bbSetCubeMode sets frame 0's canvas only).</summary>
    internal CubeMode DrawnCubeMode(int frame) =>
        frame != 0 ? CubeMode.Reflection : ((int)CubeMode & 3) switch
        {
            2 => CubeMode.Normal,
            3 => CubeMode.Refraction,
            _ => CubeMode.Reflection,
        };

    /// <summary>Frame 0's cube frames, for <see cref="World.RenderCubeMap(Frame, WorldTexture, System.Numerics.Vector3, Entity?)"/>.</summary>
    internal CubeFrames CubeFrames
    {
        get
        {
            ObjectDisposedException.ThrowIf(Data.IsReleased, this);
            return Data.Frames.Cube ?? throw new InvalidOperationException("The texture is not a cube map (TextureFlags.CubeMap).");
        }
    }

    /// <summary><see cref="Create"/> of a cube map whose faces are <paramref name="width"/> x
    /// <paramref name="height"/> after sizing: opaque black faces.</summary>
    static WorldTexture CreateCube(int width, int height, TextureFlags flags, int frames)
    {
        if (width != height)
            throw new ArgumentOutOfRangeException(nameof(height),
                $"A cube map's faces are square, not {width}x{height} (Blitz3D 1.98 makes no texture).");
        var max = GraphicsDevice.Current?.MaxCubeTextureSize ?? 16384;   // internal: see Create
        if (width > max)
            throw new ArgumentOutOfRangeException(nameof(width), $"A {width}x{width} cube map is larger than allowed ({max} pixels a side).");
        var faces = new Color[frames][];
        for (var k = 0; k < frames; k++)
        {
            faces[k] = new Color[6 * width * width];
            Array.Fill(faces[k], new Color(0, 0, 0, 255));
        }
        flags = CreatedFlags(flags);
        return new WorldTexture(new TextureData(width, width, flags, "", new TextureFrames(CubeFrames.Create(width, faces))));
    }

    /// <summary>cachedtexture.cpp with <c>CANVAS_TEX_CUBE</c>: the image holds six square faces side by side, face k
    /// at x = k * height, in <see cref="Bolt.CubeFace"/> order, each copied as it is (stretched to a power of two with
    /// <paramref name="powerOfTwo"/>); the frame layout of an animated load is ignored. Null, as Blitz3D's 0, when the
    /// width is not six times the height.</summary>
    static TextureFrames? LoadCubeFrames(string path, TextureFlags flags, bool powerOfTwo)
    {
        var pixels = LoadFile(path, flags, out var width, out var height);
        var face = width / 6;
        if (face * 6 != width || face != height) return null;   // a face that is not square: CreateSurface fails
        var (size, _) = TextureSize(face, face, powerOfTwo);
        if (size > (GraphicsDevice.Current?.MaxCubeTextureSize ?? 16384)) return null;   // internal: see Create
        var all = new Color[6 * size * size];
        for (var f = 0; f < 6; f++)
            Stretch(pixels, width, f * face, 0, face, face, size, size).CopyTo(all, f * size * size);
        return new TextureFrames(CubeFrames.Create(size, [all]));
    }

    static InvalidDataException NotSixFaces(string path) =>
        new($"'{path}' does not hold six square faces side by side, as a cube map needs.");
}
