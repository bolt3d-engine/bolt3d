using Bolt.Scene;
using Bolt.Scene.Geom;
using Bolt.Scene.Loading;
using Bolt.Tests.Graphics;

namespace Bolt.Tests.Scene;

/// <summary>
/// Textures from memory, for model formats that hold their images inside the file (glTF's GLB chunks and data URIs):
/// <see cref="Texture.DecodePixels"/> decodes bytes as <see cref="Texture.LoadPixels(string, int, long, out int, out int)"/>
/// decodes a file, the size checked from the header first, and <see cref="ModelReadContext.TextureFromPixels"/> makes a
/// model texture from pixels the format decoded (and changed) itself. Headless unless a test sets a fake device.
/// </summary>
[Collection("GraphicsDevice")]
public sealed class TextureFromMemoryTests : IDisposable
{
    readonly World _world = new();

    public void Dispose() => _world.Dispose();

    static string Asset(string name) => TextureTests.Asset(name);

    /// <summary>The bytes of a file whose header claims <paramref name="width"/> x <paramref name="height"/> and holds no pixels.</summary>
    static byte[] HeaderOnly(string kind, int width, int height)
    {
        var path = TextureTests.HeaderOnlyFile(kind, width, height);
        try
        {
            return File.ReadAllBytes(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>A 3x1 24-bit BMP (no alpha channel): red, green, blue.</summary>
    static byte[] RgbBmp()
    {
        const int width = 3, height = 1, stride = 12;
        var data = new byte[54 + stride * height];
        void U32(int at, int v) => BitConverter.TryWriteBytes(data.AsSpan(at, 4), v);
        data[0] = (byte)'B'; data[1] = (byte)'M';
        U32(2, data.Length); U32(10, 54); U32(14, 40); U32(18, width); U32(22, height);
        data[26] = 1; data[28] = 24; U32(34, stride * height);
        data[54 + 2] = 255;       // BGR: red
        data[54 + 3 + 1] = 255;   // green
        data[54 + 6] = 255;       // blue
        return data;
    }

    // ---------------------------------------------------------------- decoding bytes

    [Fact]
    public void Bytes_decode_as_the_same_file_does()
    {
        GraphicsDevice.Set(null);
        var path = Asset("2x2.png");
        var expected = Texture.LoadPixels(path, 16, 256, out var fileWidth, out var fileHeight);
        var pixels = Texture.DecodePixels(File.ReadAllBytes(path), 16, 256, out var width, out var height, out var hasAlpha);
        Assert.Equal((fileWidth, fileHeight), (width, height));
        Assert.Equal(expected, pixels);
        Assert.True(hasAlpha);   // 2x2.png is RGBA (colour type 6)
    }

    [Fact]
    public void An_image_without_an_alpha_channel_says_so()
    {
        GraphicsDevice.Set(null);
        var pixels = Texture.DecodePixels(RgbBmp(), 16, 256, out var width, out var height, out var hasAlpha);
        Assert.Equal((3, 1), (width, height));
        Assert.False(hasAlpha);
        Assert.Equal(new[] { new Color(255, 0, 0), new Color(0, 255, 0), new Color(0, 0, 255) }, pixels);
    }

    [Fact]
    public void Bytes_from_the_middle_of_a_larger_buffer_decode()
    {
        // a GLB holds its images inside one binary chunk: a slice of a larger array
        GraphicsDevice.Set(null);
        var file = File.ReadAllBytes(Asset("2x2.png"));
        var buffer = new byte[file.Length + 10];
        file.CopyTo(buffer, 7);
        var pixels = Texture.DecodePixels(buffer.AsMemory(7, file.Length), 16, 256, out _, out _, out _);
        Assert.Equal(Texture.LoadPixels(Asset("2x2.png"), out _, out _), pixels);
    }

    [Fact]
    public void Bytes_that_are_no_image_are_refused()
    {
        GraphicsDevice.Set(null);
        Assert.Throws<InvalidDataException>(() => Texture.DecodePixels(new byte[] { 17, 200, 3, 99, 42 }, 16384, 1L << 28, out _, out _, out _));
        Assert.Throws<InvalidDataException>(() => Texture.DecodePixels(Array.Empty<byte>(), 16384, 1L << 28, out _, out _, out _));
    }

    [Fact]
    public void A_header_claiming_a_huge_size_is_refused_without_allocating()
    {
        GraphicsDevice.Set(null);
        var png = HeaderOnly("png", 100000, 100000);
        Texture.DecodePixels(File.ReadAllBytes(Asset("2x2.png")), 4, 16, out _, out _, out _);   // warm up the code paths
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Throws<InvalidDataException>(() => Texture.DecodePixels(png, 16384, 1L << 28, out _, out _, out _));
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 4L << 20);
    }

    [Fact]
    public void The_limits_are_checked_against_the_header()
    {
        // stb refuses a PNG header over 2^30 bytes itself; a BMP header of 16000x16000 is refused by the limits
        GraphicsDevice.Set(null);
        var bmp = HeaderOnly("bmp", 16000, 16000);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var ex = Assert.Throws<InvalidDataException>(() => Texture.DecodePixels(bmp, 16384, 1L << 26, out _, out _, out _));
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 4L << 20);
        Assert.Contains("16000x16000", ex.Message);
        var png = File.ReadAllBytes(Asset("2x2.png"));
        Assert.Throws<InvalidDataException>(() => Texture.DecodePixels(png, 1, 256, out _, out _, out _));
        Assert.Throws<InvalidDataException>(() => Texture.DecodePixels(png, 16, 3, out _, out _, out _));
    }

    // ---------------------------------------------------------------- a model texture from pixels

    ModelReadContext Context(bool powerOfTwo = false) =>
        new(_world, "m.gltf", [], new BTransform(), LoadHints.None, null, powerOfTwo);

    static Color[] Pixels(int width, int height) =>
        Enumerable.Range(0, width * height).Select(k => new Color((byte)k, 0, 0, (byte)(k * 10))).ToArray();

    [Fact]
    public void A_texture_from_pixels_has_the_size_flags_and_name_given_and_is_counted_until_freed()
    {
        GraphicsDevice.Set(null);
        var before = _world.Textures.ActiveCount;
        var texture = Context().TextureFromPixels(Pixels(3, 5), 3, 5, TextureFlags.Color | TextureFlags.Alpha, "m.gltf#0");
        Assert.Equal((3, 5), (texture.Width, texture.Height));
        Assert.Equal(TextureFlags.Color | TextureFlags.Alpha, texture.Flags);
        Assert.Equal("m.gltf#0", texture.Name);
        Assert.Equal(1, texture.FrameCount);
        Assert.Null(texture.GetFrame());   // headless: no GPU texture
        Assert.Equal(before + 1, _world.Textures.ActiveCount);
        texture.Free();
        Assert.Equal(before, _world.Textures.ActiveCount);
    }

    [Fact]
    public void Masked_adds_colour_and_alpha_as_for_every_texture()
    {
        GraphicsDevice.Set(null);
        var texture = Context().TextureFromPixels(Pixels(2, 2), 2, 2, TextureFlags.Masked, "x");
        Assert.Equal(TextureFlags.Masked | TextureFlags.Color | TextureFlags.Alpha, texture.Flags);
        texture.Free();
    }

    [Fact]
    public void With_power_of_two_sides_the_picture_is_stretched()
    {
        GraphicsDevice.Set(null);
        var texture = Context(powerOfTwo: true).TextureFromPixels(Pixels(3, 5), 3, 5, TextureFlags.Color, "x");
        Assert.Equal((4, 8), (texture.Width, texture.Height));
        texture.Free();
    }

    [Fact]
    public void A_texture_from_pixels_is_not_cached()
    {
        GraphicsDevice.Set(null);
        var before = _world.Textures.ActiveCount;
        var context = Context();
        var a = context.TextureFromPixels(Pixels(2, 2), 2, 2, TextureFlags.Color, "same");
        var b = context.TextureFromPixels(Pixels(2, 2), 2, 2, TextureFlags.Color, "same");
        Assert.NotSame(a.Data.Frames, b.Data.Frames);
        Assert.Equal(before + 2, _world.Textures.ActiveCount);
        a.Free();
        b.Free();
        Assert.Equal(before, _world.Textures.ActiveCount);
    }

    [Fact]
    public void The_pixels_are_uploaded_as_given()
    {
        // no Blitz alpha rules: a texture without the alpha flag keeps the alpha the format put in its pixels
        using var scope = new DeviceScope(out var fake);
        var pixels = Pixels(2, 1);
        var texture = Context().TextureFromPixels(pixels, 2, 1, TextureFlags.Color, "x");
        Assert.NotNull(texture.GetFrame());
        Assert.Equal(new byte[] { 0, 0, 0, 0, 1, 0, 0, 10 }, fake.LastTexturePixels);
        texture.Free();
    }

    [Fact]
    public void Pixels_of_the_wrong_length_are_refused()
    {
        GraphicsDevice.Set(null);
        Assert.Throws<ArgumentException>(() => Context().TextureFromPixels(Pixels(2, 2), 3, 2, TextureFlags.Color, "x"));
    }
}
