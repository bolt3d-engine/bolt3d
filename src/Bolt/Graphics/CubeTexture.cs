using System.Numerics;
using System.Runtime.InteropServices;
using Bolt.Graphics.Gpu;

namespace Bolt;

/// <summary>
/// The six faces of a <see cref="CubeTexture"/>, named by the world direction each looks along in the engine's
/// left-handed world (X right, Y up, Z forward, into the screen), numbered as Blitz3D's <c>SetCubeFace</c> numbers them.
/// </summary>
/// <remarks>
/// Each face is a square picture as a camera at the cube's centre sees it with a 90-degree view: its centre looks along
/// the face's direction; "up" and "right" in the picture are the world directions below (the camera of Blitz3D's
/// <c>SetCubeFace</c> example: <c>RotateEntity camera, pitch, yaw, 0</c>; <see cref="CubeTexture.GetFaceView"/> is its view).
/// <list type="table">
/// <listheader><term>Face (number): Blitz3D camera</term><description>centre / picture up / picture right</description></listheader>
/// <item><term>Left (0): yaw 90</term><description>-X / +Y / +Z</description></item>
/// <item><term>Forward (1): 0, 0</term><description>+Z / +Y / +X</description></item>
/// <item><term>Right (2): yaw -90</term><description>+X / +Y / -Z</description></item>
/// <item><term>Backward (3): yaw 180</term><description>-Z / +Y / -X</description></item>
/// <item><term>Up (4): pitch -90</term><description>+Y / -Z / +X</description></item>
/// <item><term>Down (5): pitch 90</term><description>-Y / +Z / +X</description></item>
/// </list>
/// In every face, right x up = centre (the left-handed rule).
/// </remarks>
public enum CubeFace
{
    Left = 0,
    Forward = 1,
    Right = 2,
    Backward = 3,
    Up = 4,
    Down = 5,
}

/// <summary>
/// A cube map: six square faces of 8-bit RGBA, sampled in a shader by a direction (<c>samplerCube</c>). Faces are
/// filled with <see cref="SetPixels(CubeFace, ReadOnlySpan{Color})"/> (pictures top row first, as for <see cref="Texture"/>)
/// or drawn into through <see cref="RenderTarget.CreateCubeFace"/>, and read back with <see cref="ReadPixels(CubeFace)"/>.
/// Sampling is always linear, across face edges without seams, and trilinear once the cube has mipmaps.
/// </summary>
/// <remarks>
/// <para>Orientation: see <see cref="CubeFace"/>. A picture that a camera with the view <see cref="GetFaceView"/> of a
/// face (and a 90-degree, square projection, for example <see cref="Camera"/> with Zoom 1) renders into that face, or the
/// same picture given to <see cref="SetPixels(CubeFace, ReadOnlySpan{Color})"/> top row first, is found again in a shader
/// by looking up the world-space direction the camera saw it in.</para>
/// <para>Shaders: bind cubes with the <c>cubeTextures</c> list of <see cref="Frame.Draw"/>; element i is read by
/// <c>uniform samplerCube uCube{i}</c> (i from 0 to 6). Look a direction up with the functions of
/// <see cref="GlslLookup"/>, not with <c>texture()</c> directly: the faces are stored as render targets store their
/// pictures (bottom row first), and the lookup flips the direction's Y to match, so the direction passed is the plain
/// world-space one.</para>
/// </remarks>
public sealed class CubeTexture : GraphicsResource
{
    /// <summary>
    /// GLSL functions to paste into a fragment (or vertex) shader: <c>vec4 sampleCube(samplerCube cube, vec3 direction)</c>
    /// and <c>vec4 sampleCubeLod(samplerCube cube, vec3 direction, float lod)</c> look up a world-space direction (any
    /// length but zero) in a <see cref="CubeTexture"/>, with automatic or explicit mip level.
    /// </summary>
    public const string GlslLookup = """
        vec4 sampleCube(samplerCube cube, vec3 direction) { return texture(cube, vec3(direction.x, -direction.y, direction.z)); }
        vec4 sampleCubeLod(samplerCube cube, vec3 direction, float lod) { return textureLod(cube, vec3(direction.x, -direction.y, direction.z), lod); }
        """;

    /// <summary>Cube textures a draw can bind: uCube0..uCube6. Seven, so that with the eight 2D textures and the
    /// shadow atlas a draw stays within the 16 texture units every OpenGL 3.3 and ES 3.0 device has.</summary>
    public const int MaxPerDraw = 7;

    /// <summary>The texture unit of the first cube texture of a draw; cube i is on unit <c>FirstUnit + i</c>. A
    /// sampler named <c>uCube7</c> starts on the last of them (with <c>uCube6</c>) and may be set to any of them. (The
    /// mesh shader's programs with pieces have no <c>uCube7</c>: they choose among <c>uCube0..6</c> by an int, so that
    /// with the shadow atlas they still declare at most 16 samplers.)</summary>
    internal const int FirstUnit = 8;

    private readonly GpuHandle _handle;
    private bool _hasMipmaps, _mipmapsStale;

    private CubeTexture(GpuHandle handle, int size, bool mipmaps)
    {
        _handle = handle;
        Size = size;
        _hasMipmaps = _mipmapsStale = mipmaps;
    }

    /// <summary>The width and height of every face, in pixels.</summary>
    public int Size { get; }

    /// <summary>True when the cube has mipmaps: created with them, or after <see cref="GenerateMipmaps"/>.</summary>
    public bool HasMipmaps
    {
        get { ThrowIfDisposed(); return _hasMipmaps; }
    }

    /// <summary>The largest <see cref="Size"/> a cube can have on this GPU. Needs a graphics device, so a
    /// <see cref="Window"/> must have been created first (else <see cref="InvalidOperationException"/>), and the graphics thread.</summary>
    public static int MaxSize
    {
        get
        {
            GraphicsDevice.CheckThread();
            return GraphicsDevice.Require().MaxCubeTextureSize;
        }
    }

    internal GpuHandle Handle
    {
        get { ThrowIfDisposed(); return _handle; }
    }

    /// <summary>The frame drawing into one of this cube's face targets, whose pending draws a read or an upload must flush first.</summary>
    internal Frame? DrawingFrame { get; set; }

    /// <summary>
    /// Creates a cube whose faces are <paramref name="size"/> pixels square, their contents undefined until set or drawn.
    /// With <paramref name="mipmaps"/> it has mipmaps from the start, made before it is first sampled and remade before
    /// each sampling after its pixels changed (as after <see cref="GenerateMipmaps"/>). Throws
    /// <see cref="ArgumentOutOfRangeException"/> for a size below 1 or above <see cref="MaxSize"/>.
    /// </summary>
    public static CubeTexture Create(int size, bool mipmaps = false)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);
        GraphicsDevice.CheckThread();
        var device = GraphicsDevice.Require();
        int max = device.MaxCubeTextureSize;
        if (size > max)
            throw new ArgumentOutOfRangeException(nameof(size),
                $"A cube texture of {size}x{size} a face is larger than this GPU allows ({max} pixels a side). Use a smaller one.");
        return new CubeTexture(device.CreateCubeTexture(size), size, mipmaps);
    }

    /// <summary>Replaces a whole face: <c>Size * Size</c> pixels, top row first (see <see cref="CubeFace"/> for which way is up).</summary>
    public void SetPixels(CubeFace face, ReadOnlySpan<Color> pixels) => SetPixels(face, 0, 0, Size, Size, pixels);

    /// <summary>Replaces a rectangle of a face (pixels, top-left origin), given row by row, top row first.</summary>
    public void SetPixels(CubeFace face, int x, int y, int width, int height, ReadOnlySpan<Color> pixels)
    {
        ThrowIfDisposed();
        GraphicsDevice.CheckThread();
        CheckFace(face);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        if (x < 0 || y < 0 || (long)x + width > Size || (long)y + height > Size)
            throw new ArgumentOutOfRangeException(nameof(x),
                $"The region {x},{y} {width}x{height} does not fit inside the {Size}x{Size} cube face.");
        if ((long)pixels.Length != (long)width * height)
            throw new ArgumentException($"A {width}x{height} region needs {(long)width * height} pixels but {pixels.Length} were given.", nameof(pixels));
        DrawingFrame?.FlushPending();
        GraphicsDevice.Require().UpdateCubeFace(_handle, face, x, y, width, height, MemoryMarshal.AsBytes(pixels));
        MarkPixelsChanged();
    }

    /// <summary>Reads a whole face back: <c>Size * Size</c> pixels, top row first. Waits for the GPU; a frame drawing into
    /// one of this cube's faces is flushed first.</summary>
    public Color[] ReadPixels(CubeFace face)
    {
        var pixels = new Color[checked(Size * Size)];
        ReadPixels(face, 0, 0, Size, Size, pixels);
        return pixels;
    }

    /// <summary>
    /// Reads a rectangle of a face (pixels, top-left origin) into <paramref name="destination"/>, row by row, top row
    /// first. The destination needs at least <c>width * height</c> elements; a zero width or height reads nothing.
    /// </summary>
    public void ReadPixels(CubeFace face, int x, int y, int width, int height, Span<Color> destination)
    {
        ThrowIfDisposed();
        GraphicsDevice.CheckThread();
        CheckFace(face);
        Texture.CheckReadRegion(x, y, width, height, destination.Length, Size, Size, "cube face");
        if (width == 0 || height == 0) return;
        DrawingFrame?.FlushPending();
        GraphicsDevice.Require().ReadCubeFacePixels(_handle, face, x, y, width, height, MemoryMarshal.AsBytes(destination));
    }

    /// <summary>
    /// Makes the cube's mipmaps now (all six faces). From then on they are remade automatically before the cube is next
    /// sampled whenever its pixels change (<see cref="SetPixels(CubeFace, ReadOnlySpan{Color})"/>, or drawing into a face).
    /// A frame drawing into one of its faces is flushed first.
    /// </summary>
    public void GenerateMipmaps()
    {
        ThrowIfDisposed();
        GraphicsDevice.CheckThread();
        DrawingFrame?.FlushPending();
        GraphicsDevice.Require().GenerateMipmaps(_handle);
        _hasMipmaps = true;
        _mipmapsStale = false;
    }

    /// <summary>Records that pixels changed (an upload, or drawing into a face), so mipmaps are remade before the next sampling.</summary>
    internal void MarkPixelsChanged() => _mipmapsStale = _hasMipmaps;

    /// <summary>Called before a draw samples the cube: remakes its mipmaps when its pixels changed since they were made.</summary>
    internal void PrepareForSampling()
    {
        if (_mipmapsStale) GenerateMipmaps();
    }

    /// <summary>
    /// The view (world to view space, row vectors as everywhere: <c>Vector3.Transform(p, view)</c>) of the camera whose
    /// picture belongs in <paramref name="face"/>: a pure rotation turning the face's centre direction onto +Z, its
    /// picture-up onto +Y and its picture-right onto +X (see <see cref="CubeFace"/>). For a cube around a point
    /// <c>p</c>, use <c>Matrix4x4.CreateTranslation(-p) * GetFaceView(face)</c> as <see cref="Camera.View"/>, with a
    /// 90-degree square projection (Zoom 1 into a face target).
    /// </summary>
    public static Matrix4x4 GetFaceView(CubeFace face)
    {
        CheckFace(face);
        var (centre, up, right) = face switch
        {
            CubeFace.Left => (-Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ),
            CubeFace.Forward => (Vector3.UnitZ, Vector3.UnitY, Vector3.UnitX),
            CubeFace.Right => (Vector3.UnitX, Vector3.UnitY, -Vector3.UnitZ),
            CubeFace.Backward => (-Vector3.UnitZ, Vector3.UnitY, -Vector3.UnitX),
            CubeFace.Up => (Vector3.UnitY, -Vector3.UnitZ, Vector3.UnitX),
            _ => (-Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX),
        };
        // Column j holds the world axis that view axis j comes from, so p * view = (p.right, p.up, p.centre).
        return new Matrix4x4(
            right.X, up.X, centre.X, 0,
            right.Y, up.Y, centre.Y, 0,
            right.Z, up.Z, centre.Z, 0,
            0, 0, 0, 1);
    }

    internal static void CheckFace(CubeFace face)
    {
        if ((uint)face > (uint)CubeFace.Down)
            throw new ArgumentOutOfRangeException(nameof(face), face, "A cube face is 0 to 5: Left, Forward, Right, Backward, Up or Down.");
    }

    private protected override void Free(IGpuDevice device) => device.DestroyTexture(_handle);

    private protected override string Describe() => $"CubeTexture {Size}";
}
