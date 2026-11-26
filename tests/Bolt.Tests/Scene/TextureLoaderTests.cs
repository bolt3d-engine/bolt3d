using Bolt.Scene;

namespace Bolt.Tests.Scene;

/// <summary>
/// <see cref="TextureLoader"/> (Blitz3D's texture filters and texture cache, texture.cpp <c>filterFile</c>,
/// cachedtexture.cpp) and the pixel access of <see cref="WorldTexture"/> that Blitz's <c>TextureBuffer</c> uses. The
/// behaviour was confirmed on Blitz3D 1.98 (tools/BlitzOracle, 2026-11-26): two LoadTexture of one file are two
/// textures (own handles, own settings) over the same pixels (drawing into one's buffer shows in the other), the file
/// name is compared lower-cased and in full; filters are matched, case-insensitively, against the name as the program
/// wrote it, every matching filter's flags are added, the default filter "" adds colour and mipmap, and
/// ClearTextureFilters removes it too.
/// </summary>
[Collection("GraphicsDevice")]
public sealed class TextureLoaderTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("bolt-b4-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    /// <summary>A 7x5 24-bit BMP: red, with black at (1,1).</summary>
    string Bmp(string name = "pattern.bmp")
    {
        const int width = 7, height = 5;
        var stride = (width * 3 + 3) & ~3;
        var data = new byte[54 + stride * height];
        void U32(int at, int v) => BitConverter.TryWriteBytes(data.AsSpan(at, 4), v);
        data[0] = (byte)'B'; data[1] = (byte)'M';
        U32(2, data.Length); U32(10, 54); U32(14, 40); U32(18, width); U32(22, height);
        data[26] = 1; data[28] = 24; U32(34, stride * height);
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                if (x != 1 || y != 1)
                    data[54 + (height - 1 - y) * stride + x * 3 + 2] = 255;
        var path = Path.Combine(_dir, name);
        File.WriteAllBytes(path, data);
        return path;
    }

    // ---------------------------------------------------------------- filters (no device needed)

    [Fact]
    public void The_default_filter_adds_colour_and_mipmap_to_every_file()
    {
        var loader = new TextureLoader();
        Assert.Equal(TextureFlags.Color | TextureFlags.Mipmap, loader.Filter("any.bmp", TextureFlags.None));
        Assert.Equal(TextureFlags.Color | TextureFlags.Mipmap | TextureFlags.Alpha, loader.Filter("any.bmp", (TextureFlags)2));
    }

    /// <summary>TextureFilter "PATTERN",4 masks "Pattern.BMP"; TextureFilter "oracle",2 matches CurrentDir()+"strip.bmp"
    /// but not "strip.bmp" (the name as written); filters add up; ClearTextureFilters removes the default too.</summary>
    [Fact]
    public void Filters_match_the_name_as_written_without_regard_to_case_and_add_up()
    {
        var loader = new TextureLoader();
        loader.AddFilter("PATTERN", TextureFlags.Masked);
        Assert.Equal((TextureFlags)(1 | 8 | 4), loader.Filter("Pattern.BMP", TextureFlags.None));
        loader.AddFilter("oracle", TextureFlags.Alpha);
        Assert.Equal((TextureFlags)(1 | 8), loader.Filter("strip.bmp", TextureFlags.None));
        Assert.Equal((TextureFlags)(1 | 8 | 2), loader.Filter(@"c:\temp\bolt-ORACLE-x\strip.bmp", TextureFlags.None));
        loader.ClearFilters();
        Assert.Equal(TextureFlags.None, loader.Filter("pattern.bmp", TextureFlags.None));
        Assert.Equal((TextureFlags)2, loader.Filter("pattern.bmp", (TextureFlags)2));
        loader.AddFilter("", (TextureFlags)6);
        loader.AddFilter("pat", (TextureFlags)1);
        Assert.Equal((TextureFlags)7, loader.Filter("pattern.bmp", TextureFlags.None));
        Assert.Equal((TextureFlags)6, loader.Filter("strip.bmp", TextureFlags.None));
    }

    [Fact]
    public void Each_world_has_its_own_loader_with_the_default_filter()
    {
        var a = new World();
        a.Textures.ClearFilters();
        Assert.Equal(TextureFlags.None, a.Textures.Filter("x.bmp", TextureFlags.None));
        Assert.Equal((TextureFlags)(1 | 8), new World().Textures.Filter("x.bmp", TextureFlags.None));
    }

    // ---------------------------------------------------------------- the cache

    [Fact]
    public void Loading_a_file_twice_gives_two_textures_over_the_same_pixels()
    {
        using var scope = new DeviceScope(out _);
        var loader = new TextureLoader();
        var path = Bmp();
        var a = loader.Load(path, (TextureFlags)(1 | 8), powerOfTwo: true);
        var b = loader.Load(path.ToUpperInvariant(), (TextureFlags)(1 | 8), powerOfTwo: true);
        Assert.NotSame(a, b);
        Assert.Same(a.GetFrame(), b.GetFrame());
        Assert.Equal(1, loader.CachedCount);
        Assert.Equal("8x8 9", $"{b.Width}x{b.Height} {(int)b.Flags}");
        Assert.Equal(Path.GetFullPath(path), a.Name);

        a.Blend = LayerBlend.Add;                   // settings belong to each texture
        Assert.Equal(LayerBlend.Multiply, b.Blend);

        var other = loader.Load(path, (TextureFlags)(1 | 8 | 4), powerOfTwo: true);   // other flags: other pixels
        Assert.NotSame(a.GetFrame(), other.GetFrame());
        Assert.Equal(2, loader.CachedCount);

        var frame = a.GetFrame()!;
        a.Free();
        Assert.False(frame.IsDisposed);             // b still uses the pixels
        Assert.Same(frame, loader.Load(path, (TextureFlags)(1 | 8), powerOfTwo: true).GetFrame());
    }

    [Fact]
    public void Freed_pixels_leave_the_cache_and_a_new_load_reads_the_file_again()
    {
        using var scope = new DeviceScope(out _);
        var loader = new TextureLoader();
        var path = Bmp();
        var a = loader.Load(path, (TextureFlags)1);
        var frame = a.GetFrame()!;
        var brush = new Brush();
        brush.SetTexture(a);
        a.Free();
        Assert.Equal(1, loader.CachedCount);        // the brush keeps the texture
        brush.Free();
        Assert.True(frame.IsDisposed);
        Assert.Equal(0, loader.CachedCount);
        var b = loader.Load(path, (TextureFlags)1);
        Assert.NotSame(frame, b.GetFrame());
        Assert.False(b.GetFrame()!.IsDisposed);
    }

    /// <summary>LoadAnimTexture shares with an equal LoadAnimTexture; one of 0,0,0,1 is LoadTexture's own key
    /// (cachedtexture.cpp compares file, flags, w, h, first and frame count).</summary>
    [Fact]
    public void Animated_loads_share_by_frame_layout()
    {
        using var scope = new DeviceScope(out _);
        var loader = new TextureLoader();
        var path = Bmp();
        var a = loader.LoadAnimated(path, (TextureFlags)1, 2, 2, 0, 3)!;
        var b = loader.LoadAnimated(path, (TextureFlags)1, 2, 2, 0, 3)!;
        Assert.Same(a.GetFrame(2), b.GetFrame(2));
        Assert.NotSame(a.GetFrame(0), loader.LoadAnimated(path, (TextureFlags)1, 2, 2, 1, 2)!.GetFrame(0));
        Assert.Same(loader.Load(path, (TextureFlags)1).GetFrame(), loader.LoadAnimated(path, (TextureFlags)1, 0, 0, 0, 1)!.GetFrame());
        Assert.Null(loader.LoadAnimated(path, (TextureFlags)1, 2, 2, 0, 7));   // 3x2 frames fit
    }

    /// <summary>Blitz3D's <c>ActiveTextures</c> counts live frame sets (cachedtexture.cpp <c>active_texs</c>), confirmed
    /// on Blitz3D 1.98 (tools/BlitzOracle, 2026-11-26): each CreateTexture is one (of any frame count); two loads of one
    /// file with the same flags are one; other flags, an animated layout or a whole-file LoadAnimTexture are one more
    /// each; a failed load is none; a set goes when its last texture does, so one held by a brush or another handle
    /// still counts after FreeTexture.</summary>
    [Fact]
    public void Live_frame_sets_are_counted_as_Blitz3D_ActiveTextures_counts_them()
    {
        var loader = new TextureLoader();
        var path = Bmp();
        Assert.Equal(0, loader.ActiveCount);
        var t1 = loader.Create(16, 16);
        Assert.Equal(1, loader.ActiveCount);
        var t2 = loader.Create(16, 16, TextureFlags.None, 3);
        Assert.Equal(2, loader.ActiveCount);
        var a = loader.Load(path, (TextureFlags)9);
        var b = loader.Load(path, (TextureFlags)9);
        Assert.Equal(3, loader.ActiveCount);
        _ = loader.Load(path, (TextureFlags)(9 | 2));
        Assert.Equal(4, loader.ActiveCount);
        _ = loader.LoadAnimated(path, (TextureFlags)9, 2, 2, 0, 4);
        Assert.Equal(5, loader.ActiveCount);
        _ = loader.LoadAnimated(path, (TextureFlags)9, 0, 0, 0, 0);
        Assert.Equal(6, loader.ActiveCount);
        Assert.Throws<FileNotFoundException>(() => loader.Load(Path.Combine(_dir, "nothere.bmp"), (TextureFlags)9));
        Assert.Null(loader.LoadAnimated(path, (TextureFlags)9, 2, 2, 0, 7));
        Assert.Equal(6, loader.ActiveCount);

        a.Free();
        Assert.Equal(6, loader.ActiveCount);   // b still uses the frames
        b.Free();
        Assert.Equal(5, loader.ActiveCount);

        var brush = new Brush();
        brush.SetTexture(t1);
        t1.Free();
        Assert.Equal(5, loader.ActiveCount);   // the brush holds it
        brush.Free();
        Assert.Equal(4, loader.ActiveCount);

        var shared = t2.Share();
        t2.Free();
        Assert.Equal(4, loader.ActiveCount);
        shared.Free();
        Assert.Equal(3, loader.ActiveCount);
    }

    [Fact]
    public void LoadBrush_puts_the_loaded_texture_in_layer_0_of_a_white_brush()
    {
        using var scope = new DeviceScope(out _);
        var loader = new TextureLoader();
        var path = Bmp();
        var brush = loader.LoadBrush(path, TextureFlags.Color | TextureFlags.Mipmap, new System.Numerics.Vector2(2, 3))!;
        var t = brush.GetTexture(0)!;
        Assert.Equal(System.Numerics.Vector3.One, brush.Rgb);
        Assert.Equal(new System.Numerics.Vector2(2, 3), t.Scale);
        Assert.True(t.IsFreed);                                       // the brush holds the only reference
        Assert.Same(t.GetFrame(), loader.Load(path, TextureFlags.Color | TextureFlags.Mipmap).GetFrame());   // shared
        Assert.Equal(System.Numerics.Vector2.One, loader.LoadBrush(path, TextureFlags.Color, System.Numerics.Vector2.One)!
            .GetTexture(0)!.Scale);
        Assert.Throws<FileNotFoundException>(() => loader.LoadBrush(Path.Combine(_dir, "nothere.bmp"), TextureFlags.Color,
            System.Numerics.Vector2.One));
        brush.Free();
    }

    [Fact]
    public void Flags_outside_the_named_bits_are_kept()
    {
        // CreateTexture/LoadTexture keep the whole int; the Blitz commands cast it to TextureFlags.
        Assert.Equal(0x10001, (int)WorldTexture.Create(2, 2, (TextureFlags)0x10001).Flags);
        Assert.Equal(-1, (int)WorldTexture.CreatedFlags((TextureFlags)(-1)));
        var loader = new TextureLoader();
        loader.AddFilter("x", (TextureFlags)0x4000);
        Assert.Equal(0x4000 | 1 | 8, (int)loader.Filter("x.bmp", TextureFlags.None));
    }

    [Fact]
    public void Create_makes_the_texture_WorldTexture_Create_makes()
    {
        var t = new TextureLoader().Create(5, 3, TextureFlags.Masked, 2, powerOfTwo: true);
        Assert.Equal("8x4 7 2 []", $"{t.Width}x{t.Height} {(int)t.Flags} {t.FrameCount} [{t.Name}]");
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextureLoader().Create(0, 4));
    }

    [Fact]
    public void A_file_that_cannot_be_loaded_throws_and_leaves_nothing_cached()
    {
        using var scope = new DeviceScope(out _);
        var loader = new TextureLoader();
        Assert.Throws<FileNotFoundException>(() => loader.Load(Path.Combine(_dir, "nothere.bmp"), (TextureFlags)1));
        File.WriteAllText(Path.Combine(_dir, "bad.bmp"), "not a picture");
        Assert.Throws<InvalidDataException>(() => loader.Load(Path.Combine(_dir, "bad.bmp"), (TextureFlags)1));
        Assert.Equal(0, loader.CachedCount);
    }

    /// <summary>Brushes holding two loads of one file draw alike (Blitz3D compares the frames, so FindSurface finds
    /// the surface).</summary>
    [Fact]
    public void Brushes_with_two_loads_of_one_file_draw_alike()
    {
        using var scope = new DeviceScope(out _);
        var loader = new TextureLoader();
        var path = Bmp();
        var b1 = new Brush();
        b1.SetTexture(loader.Load(path, (TextureFlags)1));
        var b2 = new Brush();
        b2.SetTexture(loader.Load(path, (TextureFlags)1));
        var m = new World().CreateModel();
        var s = m.CreateSurface(b1);
        Assert.Same(s, m.FindSurface(b2));
        var b3 = new Brush();
        b3.SetTexture(loader.Load(path, (TextureFlags)(1 | 4)));
        Assert.Null(m.FindSurface(b3));
    }

    // ---------------------------------------------------------------- pixels

    /// <summary>Real Blitz3D: a texture without the alpha flag reads alpha $FF whatever was written; with it (or the
    /// mask flag, which adds it) the alpha written is kept and drawn (WritePixel ...,$00000000 on a masked texture is
    /// transparent, a black Rect stays opaque black).</summary>
    [Fact]
    public void Pixels_keep_alpha_only_with_an_alpha_channel()
    {
        using var scope = new DeviceScope(out _);
        Color[] four = [new(1, 2, 3, 0), new(4, 5, 6, 0x40), new(0, 0, 0, 0), new(7, 8, 9, 255)];
        var plain = WorldTexture.Create(2, 2, TextureFlags.Color);
        Assert.False(plain.HasAlphaChannel);
        plain.SetPixels(0, four);
        Assert.Equal([new(1, 2, 3, 255), new(4, 5, 6, 255), new(0, 0, 0, 255), new(7, 8, 9, 255)], plain.GetPixels(0));
        foreach (var flags in new[] { TextureFlags.Alpha, TextureFlags.Color | TextureFlags.Alpha, TextureFlags.Masked })
        {
            var t = WorldTexture.Create(2, 2, flags);
            Assert.True(t.HasAlphaChannel);
            t.SetPixels(0, four);
            Assert.Equal(four, t.GetPixels(0));
            Assert.Equal(four, t.GetFrame()!.ReadPixels());
        }
    }

    [Fact]
    public void Pixels_are_per_frame_and_checked()
    {
        using var scope = new DeviceScope(out _);
        var t = WorldTexture.Create(2, 1, (TextureFlags)1, frames: 2);
        t.SetPixels(1, [new Color(9, 9, 9), new Color(8, 8, 8)]);
        Assert.Equal([new Color(0, 0, 0), new Color(0, 0, 0)], t.GetPixels(0));
        Assert.Equal([new Color(9, 9, 9), new Color(8, 8, 8)], t.GetPixels(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => t.GetPixels(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => t.SetPixels(-1, new Color[2]));
        Assert.Throws<ArgumentException>(() => t.SetPixels(0, new Color[3]));
    }

    /// <summary>The pixels belong to the frames: they stay readable and writable through a freed handle while another
    /// texture loaded from the same file uses them.</summary>
    [Fact]
    public void Pixels_written_through_one_load_show_in_the_other()
    {
        using var scope = new DeviceScope(out _);
        var loader = new TextureLoader();
        var path = Bmp();
        var a = loader.Load(path, (TextureFlags)1);
        var b = loader.Load(path, (TextureFlags)1);
        var pixels = a.GetPixels(0);
        Assert.Equal(new Color(255, 0, 0), pixels[0]);
        pixels[0] = new Color(1, 2, 3);
        a.Free();
        a.SetPixels(0, pixels);
        Assert.Equal(new Color(1, 2, 3), b.GetPixels(0)[0]);
        b.Free();
        Assert.Throws<ObjectDisposedException>(() => a.GetPixels(0));
    }

    [Fact]
    public void Pixels_need_a_device()
    {
        var t = WorldTexture.Create(2, 2);
        Assert.Throws<InvalidOperationException>(() => t.GetPixels(0));
        Assert.Throws<InvalidOperationException>(() => t.SetPixels(0, new Color[4]));
    }

    [Fact]
    public void Create_refuses_sides_larger_than_allowed_before_allocating() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldTexture.Create(100000, 100000));

    // ---------------------------------------------------------------- the empty texture

    /// <summary>GetBrushTexture of an empty layer: a texture handle named "" with no frames (real Blitz3D gives a
    /// non-zero handle whose TextureName is ""). Putting it in a layer leaves that layer without a picture.</summary>
    [Fact]
    public void The_empty_texture_has_no_frames_and_no_picture()
    {
        var e = WorldTexture.CreateEmpty();
        Assert.Equal("0x0 0 [] 0", $"{e.Width}x{e.Height} {e.FrameCount} [{e.Name}] {(int)e.Flags}");
        Assert.Null(e.GetFrame());
        var b = new Brush();
        b.SetTexture(e, 0, 1);
        Assert.Equal(0, b.LayerCount);
        Assert.Same(e, b.GetTexture(1));
        var shared = e.Share();
        e.Free();
        shared.Free();
        b.Free();
        Assert.True(e.IsReleased);
    }
}
