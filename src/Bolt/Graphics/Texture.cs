using System.Runtime.InteropServices;
using Bolt.Graphics.Gpu;
using StbImageSharp;

namespace Bolt;

/// <summary>
/// A 2D image on the GPU. Row 0 is the top row. Most textures are 8-bit RGBA (<see cref="TextureFormat.Rgba8"/>); a
/// texture of another <see cref="Format"/> (a depth texture, one or two channels) is made empty and filled by drawing.
/// </summary>
public sealed class Texture : GraphicsResource
{
    private readonly GpuHandle _handle;
    private TextureFilter _filter;
    private TextureWrap _wrapU, _wrapV;
    private float _anisotropy = 1;
    private bool _hasMipmaps, _mipmapsStale, _compare;

    private Texture(GpuHandle handle, int width, int height, TextureFilter filter, TextureWrap wrap, TextureFormat format)
    {
        _handle = handle;
        Width = width;
        Height = height;
        _filter = filter;
        _wrapU = _wrapV = wrap;
        Format = format;
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>What each texel holds; <see cref="TextureFormat.Rgba8"/> for every texture made from pixels or loaded from a file.</summary>
    public TextureFormat Format { get; }

    /// <summary>
    /// Comparison sampling for a <see cref="TextureFormat.Depth24"/> texture; off by default. While on, a shader reads the
    /// texture through <c>sampler2DShadow</c>: <c>texture(s, vec3(uv, reference))</c> gives 1 where the reference is at
    /// or in front of the stored depth (less or equal) and 0 behind it, blended over the four nearest texels (linear
    /// filtering, whatever <see cref="Filter"/> says). While off it is read through <c>sampler2D</c>, the depth in <c>.r</c>.
    /// Setting it on a texture of another format throws <see cref="InvalidOperationException"/>.
    /// </summary>
    public bool Compare
    {
        get { ThrowIfDisposed(); return _compare; }
        set
        {
            ThrowIfDisposed();
            GraphicsDevice.CheckThread();
            if (Format != TextureFormat.Depth24)
                throw new InvalidOperationException(
                    $"Compare is for depth textures, but this one is {Format}. Create it with TextureFormat.Depth24, or use RenderTarget.DepthTexture.");
            GraphicsDevice.Require().SetTextureCompare(_handle, value);
            _compare = value;
        }
    }

    /// <summary>How the texture is sampled when scaled. Defaults to <see cref="TextureFilter.Nearest"/>.</summary>
    public TextureFilter Filter
    {
        get { ThrowIfDisposed(); return _filter; }
        set
        {
            ThrowIfDisposed();
            GraphicsDevice.CheckThread();
            _filter = value;
            ApplySampling();
        }
    }

    /// <summary>
    /// How the texture is sampled outside 0..1 on both axes: setting it sets <see cref="WrapU"/> and <see cref="WrapV"/>;
    /// reading it gives <see cref="WrapU"/>. Defaults to <see cref="TextureWrap.Clamp"/>.
    /// </summary>
    public TextureWrap Wrap
    {
        get { ThrowIfDisposed(); return _wrapU; }
        set
        {
            ThrowIfDisposed();
            GraphicsDevice.CheckThread();
            _wrapU = _wrapV = value;
            ApplySampling();
        }
    }

    /// <summary>How the texture is sampled outside 0..1 across (texture coordinate U). Defaults to <see cref="TextureWrap.Clamp"/>.</summary>
    public TextureWrap WrapU
    {
        get { ThrowIfDisposed(); return _wrapU; }
        set
        {
            ThrowIfDisposed();
            GraphicsDevice.CheckThread();
            _wrapU = value;
            ApplySampling();
        }
    }

    /// <summary>How the texture is sampled outside 0..1 down (texture coordinate V). Defaults to <see cref="TextureWrap.Clamp"/>.</summary>
    public TextureWrap WrapV
    {
        get { ThrowIfDisposed(); return _wrapV; }
        set
        {
            ThrowIfDisposed();
            GraphicsDevice.CheckThread();
            _wrapV = value;
            ApplySampling();
        }
    }

    /// <summary>
    /// Anisotropic filtering: how many samples a texture seen at a slant may take along its slant. 1 (the default) is off.
    /// Values above the GPU's maximum are clamped to it, and where the GPU has no anisotropic filtering it stays 1;
    /// reading it gives the value in use. It applies with <see cref="TextureFilter.Linear"/> only. Below 1 (or NaN) throws
    /// <see cref="ArgumentOutOfRangeException"/>.
    /// </summary>
    public float Anisotropy
    {
        get { ThrowIfDisposed(); return _anisotropy; }
        set
        {
            ThrowIfDisposed();
            GraphicsDevice.CheckThread();
            if (!(value >= 1))
                throw new ArgumentOutOfRangeException(nameof(value), value, "Anisotropy must be 1 (off) or more.");
            _anisotropy = Math.Min(value, Math.Max(1, GraphicsDevice.Require().MaxAnisotropy));
            ApplySampling();
        }
    }

    private void ApplySampling() =>
        GraphicsDevice.Require().SetTextureSampling(_handle, _filter, _wrapU, _wrapV, _anisotropy);

    /// <summary>
    /// The frame currently drawing into this texture's render target, whose pending draws a read or an upload must flush
    /// first. One frame per target is assumed: a second frame binding the same target replaces the first here, so only
    /// the last one is flushed.
    /// </summary>
    internal Frame? DrawingFrame { get; set; }

    internal GpuHandle Handle
    {
        get { ThrowIfDisposed(); return _handle; }
    }

    /// <summary>
    /// True when the GPU stores this texture with the image's bottom row first. That is the case for the colour texture
    /// of a <see cref="RenderTarget"/> (the OpenGL convention); textures created or loaded from pixels are top-down and
    /// report false. <see cref="Frame"/> drawing handles this for you. A custom shader sampling a bottom-up texture sees
    /// texture coordinate V = 0 at the image's bottom row: sample it at <c>vec2(u, 1.0 - v)</c> to read it upright.
    /// </summary>
    public bool IsBottomUp
    {
        get
        {
            ThrowIfDisposed();
            GraphicsDevice.CheckThread();
            return GraphicsDevice.Require().IsTextureBottomUp(_handle);
        }
    }

    /// <summary>The largest width or height a texture (or render target) can have on this GPU. Needs a graphics device, so
    /// a <see cref="Window"/> must have been created first (else <see cref="InvalidOperationException"/>), and the graphics thread.</summary>
    public static int MaxSize
    {
        get
        {
            GraphicsDevice.CheckThread();
            return GraphicsDevice.Require().MaxTextureSize;
        }
    }

    /// <summary>
    /// Loads a BMP, PNG or JPG file as RGBA. The size in the file's header is checked before anything is decoded.
    /// Throws <see cref="FileNotFoundException"/> for a missing file, <see cref="InvalidDataException"/> for one that
    /// cannot be decoded, and <see cref="InvalidDataException"/> too when a side is larger than
    /// <see cref="MaxSize"/> (checked from the header, before decoding).
    /// </summary>
    public static Texture Load(string path)
    {
        ExistingFile(path);
        var max = MaxSize;
        var pixels = LoadPixels(path, max, (long)max * max, out var width, out var height);
        return Create(width, height, pixels);
    }

    /// <summary>
    /// The width and height a BMP, PNG or JPG file declares in its header, read without decoding the pixels (so it is
    /// cheap whatever size the header claims). Throws <see cref="FileNotFoundException"/> for a missing file and
    /// <see cref="InvalidDataException"/> when the header is not one of those formats. A file that may not be read
    /// throws <see cref="UnauthorizedAccessException"/> (and other I/O trouble <see cref="IOException"/>), not <see cref="InvalidDataException"/>.
    /// </summary>
    public static (int Width, int Height) ReadSize(string path)
    {
        var fullPath = ExistingFile(path);
        ImageInfo? info;
        try
        {
            using var stream = File.OpenRead(fullPath);
            info = ImageInfo.FromStream(stream);
        }
        catch (Exception e) when (e is not (IOException or UnauthorizedAccessException or OutOfMemoryException))
        {
            throw new InvalidDataException(NotDecodable(path), e);
        }
        if (info is not { Width: >= 1, Height: >= 1 } i)
            throw new InvalidDataException(NotDecodable(path));
        return (i.Width, i.Height);
    }

    /// <summary>
    /// Decodes a BMP, PNG or JPG file into pixels, top row first, without making a texture (no window needed): for
    /// programs that work on the pixels first. Throws <see cref="FileNotFoundException"/> for a missing file and
    /// <see cref="InvalidDataException"/> for one that cannot be decoded, as <see cref="Load"/> does, and <see cref="UnauthorizedAccessException"/> for one that may not be read. No size limit beyond
    /// what an array can hold: use <see cref="LoadPixels(string, int, long, out int, out int)"/> for files you do not trust.
    /// </summary>
    public static Color[] LoadPixels(string path, out int width, out int height) =>
        LoadPixels(path, int.MaxValue, int.MaxValue / 4, out width, out height);

    /// <summary>
    /// <see cref="LoadPixels(string, out int, out int)"/> with limits checked against the file's header BEFORE decoding:
    /// throws <see cref="InvalidDataException"/> when the width or height is
    /// larger than <paramref name="maxSide"/> or width x height is more than <paramref name="maxPixels"/>, so a small file
    /// claiming a huge size costs nothing.
    /// </summary>
    public static Color[] LoadPixels(string path, int maxSide, long maxPixels, out int width, out int height)
    {
        var (w, h) = ReadSize(path);
        if (w > maxSide || h > maxSide || (long)w * h > maxPixels)
            throw new InvalidDataException($"'{path}' is {w}x{h} pixels, larger than allowed ({maxSide} a side, {maxPixels} in all).");
        var fullPath = Path.GetFullPath(path);

        ImageResult? image;
        try
        {
            using var stream = File.OpenRead(fullPath);
            image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        }
        catch (Exception e) when (e is not (IOException or UnauthorizedAccessException or OutOfMemoryException))
        {
            throw new InvalidDataException(NotDecodable(path), e);
        }
        return Colors(image, NotDecodable(path), out width, out height);
    }

    /// <summary>
    /// <see cref="LoadPixels(string, int, long, out int, out int)"/> on an image held in memory (an image inside a model
    /// file), in any format StbImageSharp decodes (PNG, JPEG, BMP, TGA, GIF, PSD): the size in the header is checked against <paramref name="maxSide"/> and
    /// <paramref name="maxPixels"/> before anything is decoded. <paramref name="hasAlpha"/> says whether the image
    /// stores an alpha channel (RGBA, or grey with alpha). Throws <see cref="InvalidDataException"/> for bytes that
    /// cannot be decoded and for an image larger than the limits.
    /// </summary>
    public static Color[] DecodePixels(ReadOnlyMemory<byte> data, int maxSide, long maxPixels, out int width, out int height,
        out bool hasAlpha)
    {
        ImageInfo info;
        ImageResult? image;
        try
        {
            using (var stream = Open(data))
                info = ImageInfo.FromStream(stream) is { Width: >= 1, Height: >= 1 } i ? i
                    : throw new InvalidDataException(NotDecodableData);
            if (info.Width > maxSide || info.Height > maxSide || (long)info.Width * info.Height > maxPixels)
                throw new InvalidDataException($"The image is {info.Width}x{info.Height} pixels, larger than allowed ({maxSide} a side, {maxPixels} in all).");
            using (var stream = Open(data))
                image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        }
        catch (Exception e) when (e is not (InvalidDataException or OutOfMemoryException))
        {
            throw new InvalidDataException(NotDecodableData, e);
        }
        hasAlpha = info.ColorComponents is ColorComponents.RedGreenBlueAlpha or ColorComponents.GreyAlpha;
        return Colors(image, NotDecodableData, out width, out height);
    }

    /// <summary>A read-only stream over <paramref name="data"/>, without copying it when an array lies beneath.</summary>
    static MemoryStream Open(ReadOnlyMemory<byte> data) =>
        MemoryMarshal.TryGetArray(data, out var segment)
            ? new MemoryStream(segment.Array!, segment.Offset, segment.Count, writable: false)
            : new MemoryStream(data.ToArray(), writable: false);

    const string NotDecodableData = "The image data is not a BMP, PNG or JPG image that could be decoded.";

    /// <summary>A decoded RGBA image as colours, top row first; <see cref="InvalidDataException"/> with
    /// <paramref name="notDecodable"/> when stb gave nothing usable.</summary>
    static Color[] Colors(ImageResult? image, string notDecodable, out int width, out int height)
    {
        if (image == null || image.Width < 1 || image.Height < 1 || image.Data == null
            || (long)image.Data.Length < 4L * image.Width * image.Height)
            throw new InvalidDataException(notDecodable);

        width = image.Width;
        height = image.Height;
        var pixels = new Color[width * height];
        image.Data.AsSpan(0, pixels.Length * 4).CopyTo(MemoryMarshal.AsBytes(pixels.AsSpan()));
        return pixels;
    }

    private static string ExistingFile(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"Texture file '{fullPath}' was not found. Check the path.", fullPath);
        return fullPath;
    }

    private static string NotDecodable(string path) => $"'{path}' is not a BMP, PNG or JPG image that could be decoded.";

    /// <summary>Creates a texture; with no pixels its contents are undefined, otherwise <c>width * height</c> pixels, top row first.</summary>
    public static Texture Create(int width, int height, ReadOnlySpan<Color> pixels = default)
    {
        CheckSize(width, height);
        if (pixels.Length != 0 && (long)pixels.Length != (long)width * height)
            throw new ArgumentException($"A {width}x{height} texture needs {(long)width * height} pixels but {pixels.Length} were given. Pass none or exactly width * height.", nameof(pixels));
        var device = GraphicsDevice.Require();
        var handle = device.CreateTexture(new TextureDesc(width, height, TextureFilter.Nearest, TextureWrap.Clamp),
            MemoryMarshal.AsBytes(pixels));
        return new Texture(handle, width, height, TextureFilter.Nearest, TextureWrap.Clamp, TextureFormat.Rgba8);
    }

    /// <summary>
    /// Creates an empty texture of <paramref name="format"/> (contents undefined), nearest-filtered and clamped like
    /// <see cref="Create(int, int, ReadOnlySpan{Color})"/>. A texture that is not <see cref="TextureFormat.Rgba8"/> is
    /// filled by drawing (a depth texture usually comes from <see cref="RenderTarget.DepthTexture"/>): its
    /// <see cref="SetPixels"/> and <see cref="ReadPixels()"/> throw <see cref="InvalidOperationException"/>. A side below 1
    /// or above <see cref="MaxSize"/> throws <see cref="ArgumentOutOfRangeException"/>.
    /// </summary>
    public static Texture Create(int width, int height, TextureFormat format)
    {
        if (!Enum.IsDefined(format))
            throw new ArgumentOutOfRangeException(nameof(format), format, "Not a texture format.");
        CheckSize(width, height);
        var handle = GraphicsDevice.Require().CreateTexture(
            new TextureDesc(width, height, TextureFilter.Nearest, TextureWrap.Clamp, format), default);
        return new Texture(handle, width, height, TextureFilter.Nearest, TextureWrap.Clamp, format);
    }

    /// <summary>Checks a texture size against 1 and the GPU's largest side; checks the thread and that a device exists.</summary>
    internal static void CheckSize(int width, int height, string what = "texture")
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        GraphicsDevice.CheckThread();
        var max = GraphicsDevice.Require().MaxTextureSize;
        if (width > max || height > max)
            throw new ArgumentOutOfRangeException(width > max ? nameof(width) : nameof(height),
                $"A {width}x{height} {what} is larger than this GPU allows ({max} pixels a side). Use a smaller one.");
    }

    /// <summary>Pixels go in and out as 8-bit RGBA: any other format throws.</summary>
    private void ThrowUnlessRgba8(string operation)
    {
        if (Format != TextureFormat.Rgba8)
            throw new InvalidOperationException(
                $"{operation} works on RGBA8 textures, but this one is {Format}. Fill it by drawing into a render target instead.");
    }

    /// <summary>Replaces a rectangle of pixels, given row by row, top row first.</summary>
    public void SetPixels(int x, int y, int width, int height, ReadOnlySpan<Color> pixels)
    {
        ThrowIfDisposed();
        GraphicsDevice.CheckThread();
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        if (x < 0 || y < 0 || (long)x + width > Width || (long)y + height > Height)
            throw new ArgumentOutOfRangeException(nameof(x),
                $"The region {x},{y} {width}x{height} does not fit inside the {Width}x{Height} texture.");
        if ((long)pixels.Length != (long)width * height)
            throw new ArgumentException($"A {width}x{height} region needs {(long)width * height} pixels but {pixels.Length} were given.", nameof(pixels));
        ThrowUnlessRgba8(nameof(SetPixels));
        DrawingFrame?.FlushPending();   // draws still batched for this target would otherwise land after, and over, the upload
        GraphicsDevice.Require().UpdateTexture(_handle, x, y, width, height, MemoryMarshal.AsBytes(pixels));
        MarkPixelsChanged();
    }

    /// <summary>
    /// Records that the pixels changed (an upload, or drawing into this texture's render target), so mipmaps, if the
    /// texture has them, are regenerated before it is next sampled.
    /// </summary>
    internal void MarkPixelsChanged() => _mipmapsStale = _hasMipmaps;

    /// <summary>
    /// Called before a draw samples this texture: regenerates its mipmaps when its pixels changed since they were made.
    /// A frame drawing into this texture's render target is flushed first, so the mipmaps include its drawing.
    /// </summary>
    internal void PrepareForSampling()
    {
        if (!_mipmapsStale) return;
        GenerateMipmaps();
    }

    /// <summary>
    /// Reads the whole texture back: <c>Width * Height</c> pixels, top row first, whatever <see cref="IsBottomUp"/> says.
    /// The GPU must finish drawing first, so this stalls; avoid calling it every frame. If a <see cref="Frame"/> is drawing
    /// into this texture's render target, its pending drawing is flushed first.
    /// </summary>
    public Color[] ReadPixels()
    {
        ThrowIfDisposed();
        ThrowUnlessRgba8(nameof(ReadPixels));
        var pixels = new Color[checked(Width * Height)];
        ReadPixels(0, 0, Width, Height, pixels);
        return pixels;
    }

    /// <summary>
    /// Reads a rectangle (pixels, top-left origin) into <paramref name="destination"/>, row by row, top row first.
    /// The destination needs at least <c>width * height</c> elements; a zero width or height reads nothing.
    /// A <see cref="Frame"/> drawing into this texture's render target is flushed first.
    /// </summary>
    public void ReadPixels(int x, int y, int width, int height, Span<Color> destination)
    {
        ThrowIfDisposed();
        GraphicsDevice.CheckThread();
        ThrowUnlessRgba8(nameof(ReadPixels));
        CheckReadRegion(x, y, width, height, destination.Length, Width, Height, "texture");
        if (width == 0 || height == 0) return;
        DrawingFrame?.FlushPending();
        GraphicsDevice.Require().ReadTexturePixels(_handle, x, y, width, height, MemoryMarshal.AsBytes(destination));
    }

    /// <summary>Validates a read rectangle against a surface and a destination length; shared by every ReadPixels.</summary>
    internal static void CheckReadRegion(int x, int y, int width, int height, int destinationLength,
        int surfaceWidth, int surfaceHeight, string surface)
    {
        if (width < 0 || height < 0)
            throw new ArgumentOutOfRangeException(width < 0 ? nameof(width) : nameof(height),
                $"The region {x},{y} {width}x{height} has a negative size; it must fit inside the {surfaceWidth}x{surfaceHeight} {surface}.");
        if (width != 0 && height != 0 && (x < 0 || y < 0 || (long)x + width > surfaceWidth || (long)y + height > surfaceHeight))
            throw new ArgumentOutOfRangeException(nameof(x),
                $"The region {x},{y} {width}x{height} does not fit inside the {surfaceWidth}x{surfaceHeight} {surface}. Read a rectangle within it.");
        if ((long)destinationLength < (long)width * height)
            throw new ArgumentException(
                $"Reading {width}x{height} pixels needs a destination of {(long)width * height} colours but it holds {destinationLength}. Pass a larger span.",
                "destination");
    }

    /// <summary>
    /// Makes the smaller copies of the image that <see cref="TextureFilter.Linear"/> uses when the texture is drawn
    /// smaller than its size. From then on they are remade automatically, before the texture is next drawn, whenever its
    /// pixels change (<see cref="SetPixels"/>, or drawing into its <see cref="RenderTarget"/>). A frame drawing into this
    /// texture's render target is flushed first. A depth texture cannot have mipmaps (<see cref="InvalidOperationException"/>).
    /// </summary>
    public void GenerateMipmaps()
    {
        ThrowIfDisposed();
        GraphicsDevice.CheckThread();
        if (Format == TextureFormat.Depth24)
            throw new InvalidOperationException("A depth texture cannot have mipmaps. Sample it at its own size.");
        DrawingFrame?.FlushPending();
        GraphicsDevice.Require().GenerateMipmaps(_handle);
        _hasMipmaps = true;
        _mipmapsStale = false;
    }

    private protected override void Free(IGpuDevice device) => device.DestroyTexture(_handle);

    private protected override string Describe() =>
        Format == TextureFormat.Rgba8 ? $"Texture {Width}x{Height}" : $"Texture {Width}x{Height} {Format}";
}
