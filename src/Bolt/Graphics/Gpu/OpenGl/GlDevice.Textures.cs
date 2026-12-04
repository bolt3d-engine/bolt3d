using System.Buffers;
using Silk.NET.OpenGL;

namespace Bolt.Graphics.Gpu.OpenGl;

internal sealed partial class GlDevice
{
    private sealed class TextureRecord
    {
        public uint Name;
        public int Width, Height;
        public TextureFilter Filter;
        public TextureWrap WrapU, WrapV;
        public float Anisotropy = 1;
        public bool HasMipmaps;
        public bool BottomUp;   // a render target's colour or depth texture: OpenGL row 0 is the image's bottom row
        public bool IsCube;     // a cube map (GlDevice.Cubes.cs); its faces are always stored bottom row first
        public TextureFormat Format;
        public bool Compare;    // Depth24 only: comparison sampling (sampler2DShadow)

        public TextureTarget Target => IsCube ? TextureTarget.TextureCubeMap : TextureTarget.Texture2D;
    }

    private readonly Dictionary<int, TextureRecord> _textures = new();

    private TextureRecord GetTexture(GpuHandle handle) =>
        _textures.TryGetValue(handle.Id, out var t)
            ? t
            : throw new InvalidOperationException($"Texture handle {handle.Id} does not exist on this device.");

    public unsafe GpuHandle CreateTexture(in TextureDesc desc, ReadOnlySpan<byte> rgba)
    {
        if (desc.Width < 1 || desc.Height < 1)
            throw new ArgumentOutOfRangeException(nameof(desc), $"A texture must be at least 1x1, not {desc.Width}x{desc.Height}.");
        if (rgba.Length != 0 && rgba.Length != desc.Width * desc.Height * 4)
            throw new ArgumentException($"A {desc.Width}x{desc.Height} texture needs {desc.Width * desc.Height * 4} bytes.", nameof(rgba));
        if (rgba.Length != 0 && desc.Format != TextureFormat.Rgba8)
            throw new ArgumentException($"A {desc.Format} texture is created empty.", nameof(rgba));
        // Depth is stored as the render targets' depth renderbuffers are (24 bits with 8 of stencil), so depth can be
        // copied between them and these textures (a depth blit needs the same format on both sides).
        var (internalFormat, pixelFormat, pixelType) = desc.Format switch
        {
            TextureFormat.Rgba8 => (InternalFormat.Rgba8, PixelFormat.Rgba, PixelType.UnsignedByte),
            TextureFormat.Depth24 => (InternalFormat.Depth24Stencil8, PixelFormat.DepthStencil, PixelType.UnsignedInt248),
            TextureFormat.R8 => (InternalFormat.R8, PixelFormat.Red, PixelType.UnsignedByte),
            TextureFormat.Rg8 => (InternalFormat.RG8, PixelFormat.RG, PixelType.UnsignedByte),
            _ => throw new ArgumentOutOfRangeException(nameof(desc), desc.Format, "Not a texture format."),
        };

        var handle = NextHandle();
        var record = new TextureRecord
        {
            Name = _gl.GenTexture(), Width = desc.Width, Height = desc.Height, Filter = desc.Filter, WrapU = desc.Wrap, WrapV = desc.Wrap,
            Format = desc.Format,
        };
        _textures.Add(handle.Id, record);
        BindForEdit(handle.Id, record);
        // Row 0 of the data is the top row; OpenGL puts it at t = 0, which is where texture coordinate v = 0 samples.
        fixed (byte* p = rgba)
            _gl.TexImage2D(TextureTarget.Texture2D, 0, internalFormat, (uint)desc.Width, (uint)desc.Height, 0,
                pixelFormat, pixelType, rgba.Length == 0 ? null : p);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMaxLevel, 0);
        ApplySampling(record);
        try
        {
            CheckGl($"creating a texture of {desc.Width}x{desc.Height}");
        }
        catch
        {
            DestroyTexture(handle);
            throw;
        }
        return handle;
    }

    public unsafe void UpdateTexture(GpuHandle texture, int x, int y, int width, int height, ReadOnlySpan<byte> rgba)
    {
        var record = GetTexture(texture);
        ThrowUnlessRgba8(record);
        if (width < 1 || height < 1) return;
        if (rgba.Length != width * height * 4)
            throw new ArgumentException($"A {width}x{height} region needs {width * height * 4} bytes.", nameof(rgba));
        BindForEdit(texture.Id, record);
        if (!record.BottomUp)
        {
            fixed (byte* p = rgba)
                _gl.TexSubImage2D(TextureTarget.Texture2D, 0, x, y, (uint)width, (uint)height, PixelFormat.Rgba, PixelType.UnsignedByte, p);
            CheckGl("updating texture pixels");
            return;
        }

        // Render-target textures are stored bottom-up: write the rows in reverse at the mirrored position.
        UploadBottomUp(TextureTarget.Texture2D, record.Height, x, y, width, height, rgba);
        CheckGl("updating render-target texture pixels");
    }

    /// <summary>
    /// Uploads a top-row-first rectangle (top-left origin) into an image of the bound texture that is stored bottom row
    /// first, <paramref name="imageHeight"/> rows high: the rows reversed, at the mirrored position.
    /// </summary>
    private unsafe void UploadBottomUp(TextureTarget image, int imageHeight, int x, int y, int width, int height, ReadOnlySpan<byte> rgba)
    {
        int rowBytes = width * 4;
        var flipped = ArrayPool<byte>.Shared.Rent(rgba.Length);
        try
        {
            for (int row = 0; row < height; row++)
                rgba.Slice(row * rowBytes, rowBytes).CopyTo(flipped.AsSpan((height - 1 - row) * rowBytes, rowBytes));
            fixed (byte* p = flipped)
                _gl.TexSubImage2D(image, 0, x, imageHeight - y - height, (uint)width, (uint)height,
                    PixelFormat.Rgba, PixelType.UnsignedByte, p);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(flipped);
        }
    }

    private static void ThrowUnlessRgba8(TextureRecord record)
    {
        if (record.Format != TextureFormat.Rgba8)
            throw new InvalidOperationException($"Pixels of a {record.Format} texture cannot be written or read; only RGBA8 ones.");
    }

    public bool IsTextureBottomUp(GpuHandle texture) => GetTexture(texture).BottomUp;

    /// <summary>
    /// Turns a top-down RGBA8 texture bottom-up keeping its picture: copies it to a temporary texture, then back with the
    /// rows reversed (a framebuffer cannot be blitted onto itself). Leaves the current target, viewport and scissor as
    /// the frame expects them.
    /// </summary>
    public void MakeTextureBottomUp(GpuHandle texture)
    {
        var record = GetTexture(texture);
        if (record.BottomUp) return;
        if (record.IsCube) throw new InvalidOperationException("A cube texture cannot be turned bottom-up.");
        ThrowUnlessRgba8(record);
        var s = Cur;
        int previous = s.TargetId;
        int w = record.Width, h = record.Height;
        var copy = CreateTexture(new TextureDesc(w, h, TextureFilter.Nearest, TextureWrap.Clamp), default);
        uint read = 0, draw = 0;
        try
        {
            var copyRecord = GetTexture(copy);
            read = _gl.GenFramebuffer();
            draw = _gl.GenFramebuffer();
            SetScissor(s, null);   // the scissor test applies to blits
            SetColorMask(s, true);
            AttachColor(FramebufferTarget.ReadFramebuffer, read, record.Name);
            AttachColor(FramebufferTarget.DrawFramebuffer, draw, copyRecord.Name);
            _gl.BlitFramebuffer(0, 0, w, h, 0, 0, w, h, ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest);
            AttachColor(FramebufferTarget.ReadFramebuffer, read, copyRecord.Name);
            AttachColor(FramebufferTarget.DrawFramebuffer, draw, record.Name);
            _gl.BlitFramebuffer(0, 0, w, h, 0, h, w, 0, ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest);
            CheckGl("turning a texture bottom-up");
            record.BottomUp = true;
        }
        finally
        {
            RestoreTarget(s, previous);
            if (read != 0) _gl.DeleteFramebuffer(read);
            if (draw != 0) _gl.DeleteFramebuffer(draw);
            DestroyTexture(copy);
        }
    }

    private void AttachColor(FramebufferTarget target, uint framebuffer, uint textureName)
    {
        _gl.BindFramebuffer(target, framebuffer);
        _gl.FramebufferTexture2D(target, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, textureName, 0);
    }

    public void SetTextureCompare(GpuHandle texture, bool compare)
    {
        var record = GetTexture(texture);
        if (record.Format != TextureFormat.Depth24)
            throw new InvalidOperationException($"Comparison sampling is for depth textures, not {record.Format} ones.");
        record.Compare = compare;
        BindForEdit(texture.Id, record);
        ApplySampling(record);
        CheckGl("setting texture comparison");
    }

    public void SetTextureSampling(GpuHandle texture, TextureFilter filter, TextureWrap wrapU, TextureWrap wrapV, float anisotropy)
    {
        var record = GetTexture(texture);
        record.Filter = filter;
        record.WrapU = wrapU;
        record.WrapV = wrapV;
        record.Anisotropy = Math.Clamp(anisotropy, 1, MaxAnisotropy);
        BindForEdit(texture.Id, record);
        ApplySampling(record);
        CheckGl("setting texture sampling");
    }

    public void GenerateMipmaps(GpuHandle texture)
    {
        var record = GetTexture(texture);
        BindForEdit(texture.Id, record);
        _gl.TexParameter(record.Target, TextureParameterName.TextureMaxLevel, 1000);
        _gl.GenerateMipmap(record.Target);
        record.HasMipmaps = true;
        ApplySampling(record);
        CheckGl("generating mipmaps");
    }

    public void DestroyTexture(GpuHandle texture)
    {
        if (!_textures.Remove(texture.Id, out var record)) return;
        _gl.DeleteTexture(record.Name);
    }

    /// <summary>
    /// Sets filter, wrap and anisotropy on the texture bound for editing. Linear minification uses mipmaps once they
    /// exist. Anisotropy applies to linear filtering only, so a nearest-filtered texture stays exact. A depth texture
    /// is filtered nearest, or linear with comparison on (GL ES 3.0 cannot filter plain depth values), whatever its
    /// filter says, and gets its comparison mode.
    /// </summary>
    private void ApplySampling(TextureRecord record)
    {
        var filter = record.Format == TextureFormat.Depth24
            ? record.Compare ? TextureFilter.Linear : TextureFilter.Nearest
            : record.Filter;
        int mag = filter == TextureFilter.Linear ? (int)GLEnum.Linear : (int)GLEnum.Nearest;
        int min = filter == TextureFilter.Linear
            ? (int)(record.HasMipmaps ? GLEnum.LinearMipmapLinear : GLEnum.Linear)
            : (int)GLEnum.Nearest;
        if (record.Format == TextureFormat.Depth24)
        {
            _gl.TexParameter(record.Target, TextureParameterName.TextureCompareMode,
                record.Compare ? (int)GLEnum.CompareRefToTexture : (int)GLEnum.None);
            _gl.TexParameter(record.Target, TextureParameterName.TextureCompareFunc, (int)GLEnum.Lequal);
        }
        _gl.TexParameter(record.Target, TextureParameterName.TextureMagFilter, mag);
        _gl.TexParameter(record.Target, TextureParameterName.TextureMinFilter, min);
        _gl.TexParameter(record.Target, TextureParameterName.TextureWrapS, GlWrap(record.WrapU));
        _gl.TexParameter(record.Target, TextureParameterName.TextureWrapT, GlWrap(record.WrapV));
        if (record.IsCube) _gl.TexParameter(record.Target, TextureParameterName.TextureWrapR, (int)GLEnum.ClampToEdge);
        if (MaxAnisotropy > 1)
            _gl.TexParameter(record.Target, (TextureParameterName)TextureMaxAnisotropy,
                filter == TextureFilter.Linear ? record.Anisotropy : 1f);
    }

    private static int GlWrap(TextureWrap wrap) => wrap == TextureWrap.Repeat ? (int)GLEnum.Repeat : (int)GLEnum.ClampToEdge;

    // GL_EXT_texture_filter_anisotropic (also GL_ARB_texture_filter_anisotropic, same values): not core in GL 3.3 or GL ES 3.0.
    private const int TextureMaxAnisotropy = 0x84FE;
    private const int MaxTextureMaxAnisotropy = 0x84FF;

    private float _maxAnisotropy;

    /// <summary>GL_MAX_TEXTURE_MAX_ANISOTROPY of the context when the extension is present, else 1. Asked once.</summary>
    public float MaxAnisotropy
    {
        get
        {
            if (_maxAnisotropy != 0) return _maxAnisotropy;
            float max = 1;
            if (HasExtension("GL_EXT_texture_filter_anisotropic") || HasExtension("GL_ARB_texture_filter_anisotropic"))
                max = Math.Max(1, _gl.GetFloat((GetPName)MaxTextureMaxAnisotropy));
            return _maxAnisotropy = max;
        }
    }

    private bool HasExtension(string name)
    {
        int count = _gl.GetInteger(GetPName.NumExtensions);
        for (uint i = 0; i < count; i++)
            if (_gl.GetStringS(StringName.Extensions, i) == name) return true;
        return false;
    }

    /// <summary>
    /// Binds the texture so it can be edited: a 2D texture on the active unit when that is one of the 2D units (else
    /// unit 0), a cube map on the first cube unit. Each unit is used for one kind only, so the binding cache stays exact.
    /// </summary>
    private void BindForEdit(int id, TextureRecord record)
    {
        var s = Cur;
        int unit = record.IsCube ? CubeUnitBase : s.ActiveUnit is >= 0 and < CubeUnitBase ? s.ActiveUnit : 0;
        SetActiveUnit(s, unit);   // edits act on the active unit, even when the texture is bound there already
        BindTexture(s, unit, id, record);
    }

    private void SetActiveUnit(ContextState s, int unit)
    {
        if (s.ActiveUnit == unit) return;
        _gl.ActiveTexture(TextureUnit.Texture0 + unit);
        s.ActiveUnit = unit;
    }

    /// <summary>Units 0..7 hold 2D textures (uTexture0..7), units 8..14 cube maps (uCube0..6), unit 15 the shadow atlas
    /// (uShadowAtlas, a 2D texture); see the class remarks.</summary>
    private void BindTexture(ContextState s, int unit, int id, TextureRecord record)
    {
        if (s.TextureIds[unit] == id) return;
        SetActiveUnit(s, unit);
        _gl.BindTexture(record.Target, record.Name);
        s.TextureIds[unit] = id;
    }
}
