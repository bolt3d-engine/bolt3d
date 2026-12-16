using Silk.NET.OpenGL;

namespace Bolt.Graphics.Gpu.OpenGl;

/// <remarks>
/// Cube maps. Every face is stored bottom row first, as a render target's colour texture is, so drawing into a face
/// (with the same projection as every other target) and uploading a top-row-first picture agree. OpenGL's lookup
/// expects face images with their top row first, in a left-handed frame; a vertical flip of every face is undone by
/// flipping the direction's Y (<see cref="CubeTexture.GlslLookup"/>), which also swaps the two Y faces. So, for the
/// lookup vector <c>(x, -y, z)</c> of a world direction:
/// <list type="bullet">
/// <item>Left (-X world) is GL_TEXTURE_CUBE_MAP_NEGATIVE_X, Right is POSITIVE_X, Forward (+Z) POSITIVE_Z, Backward NEGATIVE_Z;</item>
/// <item>Up (+Y world) is NEGATIVE_Y and Down is POSITIVE_Y.</item>
/// </list>
/// With those, OpenGL's s coordinate runs along the face's picture-right and t along its picture-up (see
/// <see cref="CubeFace"/>), which is how a bottom-up stored picture has it. Check, with d the world direction and
/// L = (d.x, -d.y, d.z): for Forward, L's major axis is +Z, where OpenGL takes sc = L.x = d.x (right +X) and
/// tc = -L.y = d.y (up +Y); for Up, L's major axis is -Y, where sc = L.x = d.x (right +X) and tc = -L.z = -d.z (up -Z).
/// The other four follow the same way; the smoke tests pin all six, corner by corner.
/// </remarks>
internal sealed partial class GlDevice
{
    private static TextureTarget GlCubeFace(CubeFace face) => face switch
    {
        CubeFace.Left => TextureTarget.TextureCubeMapNegativeX,
        CubeFace.Forward => TextureTarget.TextureCubeMapPositiveZ,
        CubeFace.Right => TextureTarget.TextureCubeMapPositiveX,
        CubeFace.Backward => TextureTarget.TextureCubeMapNegativeZ,
        CubeFace.Up => TextureTarget.TextureCubeMapNegativeY,
        CubeFace.Down => TextureTarget.TextureCubeMapPositiveY,
        _ => throw new ArgumentOutOfRangeException(nameof(face), face, "A cube face is 0 to 5."),
    };

    // GL_TEXTURE_CUBE_MAP_SEAMLESS: desktop OpenGL 3.2 and later. OpenGL ES 3.0 always filters cube maps seamlessly and
    // has no such enum, so it is enabled only on desktop OpenGL.
    private const EnableCap TextureCubeMapSeamless = (EnableCap)0x884F;

    /// <summary>Turns on seamless cube-map filtering for a new context where the API has the switch.</summary>
    private void EnableSeamlessCubeMaps()
    {
        string? version = _gl.GetStringS(StringName.Version);
        if (version != null && version.StartsWith("OpenGL ES", StringComparison.Ordinal)) return;
        _gl.Enable(TextureCubeMapSeamless);
    }

    private bool? _isEs;

    /// <summary>SPIKE (Android): whether the context is OpenGL ES.</summary>
    internal bool IsEs => _isEs ??= _gl.GetStringS(StringName.Version)?.StartsWith("OpenGL ES", StringComparison.Ordinal) == true;

    private int _maxCubeTextureSize;

    /// <summary>GL_MAX_CUBE_MAP_TEXTURE_SIZE of the context, asked once.</summary>
    public int MaxCubeTextureSize => _maxCubeTextureSize != 0 ? _maxCubeTextureSize
        : _maxCubeTextureSize = Math.Max(1, _gl.GetInteger(GetPName.MaxCubeMapTextureSize));

    public unsafe GpuHandle CreateCubeTexture(int size)
    {
        if (size < 1) throw new ArgumentOutOfRangeException(nameof(size), $"A cube texture must be at least 1x1, not {size}x{size}.");
        var handle = NextHandle();
        var record = new TextureRecord
        {
            Name = _gl.GenTexture(), Width = size, Height = size, Filter = TextureFilter.Linear,
            WrapU = TextureWrap.Clamp, WrapV = TextureWrap.Clamp, IsCube = true, BottomUp = true,
        };
        _textures.Add(handle.Id, record);
        BindForEdit(handle.Id, record);
        foreach (var face in Enum.GetValues<CubeFace>())
            _gl.TexImage2D(GlCubeFace(face), 0, InternalFormat.Rgba8, (uint)size, (uint)size, 0, PixelFormat.Rgba, PixelType.UnsignedByte, null);
        _gl.TexParameter(TextureTarget.TextureCubeMap, TextureParameterName.TextureMaxLevel, 0);
        ApplySampling(record);
        try
        {
            CheckGl($"creating a cube texture of {size}x{size} a face");
        }
        catch
        {
            DestroyTexture(handle);
            throw;
        }
        return handle;
    }

    private TextureRecord GetCube(GpuHandle handle)
    {
        var record = GetTexture(handle);
        return record.IsCube ? record : throw new InvalidOperationException($"Texture handle {handle.Id} is not a cube texture.");
    }

    public void UpdateCubeFace(GpuHandle cube, CubeFace face, int x, int y, int width, int height, ReadOnlySpan<byte> rgba)
    {
        var record = GetCube(cube);
        if (width < 1 || height < 1) return;
        if (rgba.Length != width * height * 4)
            throw new ArgumentException($"A {width}x{height} region needs {width * height * 4} bytes.", nameof(rgba));
        BindForEdit(cube.Id, record);
        UploadBottomUp(GlCubeFace(face), record.Height, x, y, width, height, rgba);
        CheckGl("updating cube face pixels");
    }

    /// <summary>Reads through a temporary framebuffer bound for reading only, so the target being drawn to is not disturbed.</summary>
    public unsafe void ReadCubeFacePixels(GpuHandle cube, CubeFace face, int x, int y, int width, int height, Span<byte> rgba)
    {
        var record = GetCube(cube);
        if (width < 1 || height < 1) return;
        int rowBytes = width * 4;
        if (rgba.Length < rowBytes * height)
            throw new ArgumentException($"Reading {width}x{height} pixels needs {rowBytes * height} bytes.", nameof(rgba));
        var s = Cur;
        uint fbo = _gl.GenFramebuffer();
        try
        {
            _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, fbo);
            _gl.FramebufferTexture2D(FramebufferTarget.ReadFramebuffer, FramebufferAttachment.ColorAttachment0, GlCubeFace(face), record.Name, 0);
            var status = _gl.CheckFramebufferStatus(FramebufferTarget.ReadFramebuffer);
            if (status != GLEnum.FramebufferComplete)
                throw new InvalidOperationException($"The graphics driver cannot read this cube face back ({status}).");
            fixed (byte* p = rgba)
                _gl.ReadPixels(x, record.Height - y - height, (uint)width, (uint)height, PixelFormat.Rgba, PixelType.UnsignedByte, p);
            CheckGl("reading cube face pixels");
        }
        finally
        {
            uint current = s.TargetId > 0 && s.Fbos.TryGetValue(s.TargetId, out uint f) ? f : 0;
            _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, current);
            _gl.DeleteFramebuffer(fbo);
        }
        FlipRows(rgba[..(rowBytes * height)], rowBytes);   // stored bottom row first
    }

    public GpuHandle CreateCubeFaceRenderTarget(GpuHandle cube, CubeFace face, bool withDepth)
    {
        var color = GetCube(cube);
        GlCubeFace(face);   // checks the face
        var record = new TargetRecord { ColorTextureId = cube.Id, Face = face };
        if (withDepth)
        {
            // One depth buffer per face target: freed with the target, nothing shared to count.
            record.DepthRenderbuffer = _gl.GenRenderbuffer();
            _gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, record.DepthRenderbuffer);
            _gl.RenderbufferStorage(RenderbufferTarget.Renderbuffer, InternalFormat.Depth24Stencil8, (uint)color.Width, (uint)color.Height);
            _gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, 0);
        }
        var handle = NextHandle();
        _targets.Add(handle.Id, record);
        BuildFramebufferNow(handle, record);
        return handle;
    }
}
