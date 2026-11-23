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
        public TextureWrap Wrap;
        public bool HasMipmaps;
        public bool BottomUp;   // a render target's colour texture: OpenGL row 0 is the image's bottom row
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

        var handle = NextHandle();
        var record = new TextureRecord
        {
            Name = _gl.GenTexture(), Width = desc.Width, Height = desc.Height, Filter = desc.Filter, Wrap = desc.Wrap,
        };
        _textures.Add(handle.Id, record);
        BindForEdit(handle.Id, record.Name);
        // Row 0 of the data is the top row; OpenGL puts it at t = 0, which is where texture coordinate v = 0 samples.
        fixed (byte* p = rgba)
            _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8, (uint)desc.Width, (uint)desc.Height, 0,
                PixelFormat.Rgba, PixelType.UnsignedByte, rgba.Length == 0 ? null : p);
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
        if (width < 1 || height < 1) return;
        if (rgba.Length != width * height * 4)
            throw new ArgumentException($"A {width}x{height} region needs {width * height * 4} bytes.", nameof(rgba));
        BindForEdit(texture.Id, record.Name);
        if (!record.BottomUp)
        {
            fixed (byte* p = rgba)
                _gl.TexSubImage2D(TextureTarget.Texture2D, 0, x, y, (uint)width, (uint)height, PixelFormat.Rgba, PixelType.UnsignedByte, p);
            CheckGl("updating texture pixels");
            return;
        }

        // Render-target textures are stored bottom-up: write the rows in reverse at the mirrored position.
        int rowBytes = width * 4;
        var flipped = ArrayPool<byte>.Shared.Rent(rgba.Length);
        try
        {
            for (int row = 0; row < height; row++)
                rgba.Slice(row * rowBytes, rowBytes).CopyTo(flipped.AsSpan((height - 1 - row) * rowBytes, rowBytes));
            fixed (byte* p = flipped)
                _gl.TexSubImage2D(TextureTarget.Texture2D, 0, x, record.Height - y - height, (uint)width, (uint)height,
                    PixelFormat.Rgba, PixelType.UnsignedByte, p);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(flipped);
        }
        CheckGl("updating render-target texture pixels");
    }

    public bool IsTextureBottomUp(GpuHandle texture) => GetTexture(texture).BottomUp;

    public void SetTextureSampling(GpuHandle texture, TextureFilter filter, TextureWrap wrap)
    {
        var record = GetTexture(texture);
        record.Filter = filter;
        record.Wrap = wrap;
        BindForEdit(texture.Id, record.Name);
        ApplySampling(record);
        CheckGl("setting texture sampling");
    }

    public void GenerateMipmaps(GpuHandle texture)
    {
        var record = GetTexture(texture);
        BindForEdit(texture.Id, record.Name);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMaxLevel, 1000);
        _gl.GenerateMipmap(TextureTarget.Texture2D);
        record.HasMipmaps = true;
        ApplySampling(record);
        CheckGl("generating mipmaps");
    }

    public void DestroyTexture(GpuHandle texture)
    {
        if (!_textures.Remove(texture.Id, out var record)) return;
        _gl.DeleteTexture(record.Name);
    }

    /// <summary>Sets filter and wrap on the texture bound for editing. Linear minification uses mipmaps once they exist.</summary>
    private void ApplySampling(TextureRecord record)
    {
        int mag = record.Filter == TextureFilter.Linear ? (int)GLEnum.Linear : (int)GLEnum.Nearest;
        int min = record.Filter == TextureFilter.Linear
            ? (int)(record.HasMipmaps ? GLEnum.LinearMipmapLinear : GLEnum.Linear)
            : (int)GLEnum.Nearest;
        int wrap = record.Wrap == TextureWrap.Repeat ? (int)GLEnum.Repeat : (int)GLEnum.ClampToEdge;
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, mag);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, min);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, wrap);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, wrap);
    }

    /// <summary>Binds the texture on the active unit (unit 0 if none is known yet) so it can be edited.</summary>
    private void BindForEdit(int id, uint name)
    {
        var s = Cur;
        if (s.ActiveUnit < 0) SetActiveUnit(s, 0);
        BindTexture(s, s.ActiveUnit, id, name);
    }

    private void SetActiveUnit(ContextState s, int unit)
    {
        if (s.ActiveUnit == unit) return;
        _gl.ActiveTexture(TextureUnit.Texture0 + unit);
        s.ActiveUnit = unit;
    }

    private void BindTexture(ContextState s, int unit, int id, uint name)
    {
        if (s.TextureIds[unit] == id) return;
        SetActiveUnit(s, unit);
        _gl.BindTexture(TextureTarget.Texture2D, name);
        s.TextureIds[unit] = id;
    }
}
