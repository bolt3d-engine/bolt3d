namespace Bolt.Tests.Graphics;

[Collection("GraphicsDevice")]
public class TextureTests
{
    internal static string Asset(string name) => Path.Combine(AppContext.BaseDirectory, "Assets", name);

    [Fact]
    public void Load_decodes_png_to_rgba_top_row_first()
    {
        using var scope = new DeviceScope(out var fake);
        using var t = Texture.Load(Asset("2x2.png"));
        Assert.Equal((2, 2), (t.Width, t.Height));
        Assert.Contains("CreateTexture 2x2 Nearest Clamp", fake.Calls);
        Assert.Equal(new byte[] { 255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 255, 255, 255, 255 }, fake.LastTexturePixels);
    }

    [Fact]
    public void Load_missing_file_names_the_path()
    {
        using var scope = new DeviceScope(out _);
        var ex = Assert.Throws<FileNotFoundException>(() => Texture.Load("nope/missing.png"));
        Assert.Contains(Path.GetFullPath("nope/missing.png"), ex.Message);
    }

    [Fact]
    public void Load_missing_file_needs_no_device()
    {
        GraphicsDevice.Set(null);
        var ex = Assert.Throws<FileNotFoundException>(() => Texture.Load("nope/missing.png"));
        Assert.Contains(Path.GetFullPath("nope/missing.png"), ex.Message);
    }

    [Fact]
    public void Load_corrupt_file_says_so()
    {
        using var scope = new DeviceScope(out var fake);
        var ex = Assert.Throws<InvalidDataException>(() => Texture.Load(Asset("corrupt.png")));
        Assert.Contains("corrupt.png", ex.Message);
        Assert.Contains("could be decoded", ex.Message);
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("CreateTexture"));
    }

    [Fact]
    public void Create_rejects_wrong_pixel_count()
    {
        using var scope = new DeviceScope(out _);
        Assert.Throws<ArgumentException>(() => Texture.Create(2, 2, new Color[3]));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-4, 2)]
    public void Create_rejects_non_positive_size(int w, int h)
    {
        using var scope = new DeviceScope(out _);
        Assert.Throws<ArgumentOutOfRangeException>(() => Texture.Create(w, h));
    }

    [Fact]
    public void Create_with_pixels_uploads_rgba_bytes()
    {
        using var scope = new DeviceScope(out var fake);
        using var t = Texture.Create(2, 1, new[] { new Color(1, 2, 3, 4), new Color(5, 6, 7, 8) });
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }, fake.LastTexturePixels);
        Assert.Equal(TextureFilter.Nearest, t.Filter);
        Assert.Equal(TextureWrap.Clamp, t.Wrap);
    }

    [Fact]
    public void Changing_filter_reaches_the_device()
    {
        using var scope = new DeviceScope(out var fake);
        using var t = Texture.Create(1, 1);
        t.Filter = TextureFilter.Linear;
        Assert.Contains("SetTextureSampling 1 Linear Clamp Clamp 1", fake.Calls);
        t.Wrap = TextureWrap.Repeat;
        Assert.Contains("SetTextureSampling 1 Linear Repeat Repeat 1", fake.Calls);
    }

    [Fact]
    public void WrapU_and_WrapV_are_set_on_their_own_and_Wrap_sets_both()
    {
        using var scope = new DeviceScope(out var fake);
        using var t = Texture.Create(1, 1);
        Assert.Equal((TextureWrap.Clamp, TextureWrap.Clamp), (t.WrapU, t.WrapV));
        t.WrapU = TextureWrap.Repeat;
        Assert.Equal("SetTextureSampling 1 Nearest Repeat Clamp 1", fake.Calls.Last());
        t.WrapV = TextureWrap.Repeat;
        t.WrapU = TextureWrap.Clamp;
        Assert.Equal("SetTextureSampling 1 Nearest Clamp Repeat 1", fake.Calls.Last());
        Assert.Equal((TextureWrap.Clamp, TextureWrap.Repeat), (t.WrapU, t.WrapV));
        t.Wrap = TextureWrap.Repeat;
        Assert.Equal((TextureWrap.Repeat, TextureWrap.Repeat), (t.WrapU, t.WrapV));
        Assert.Equal("SetTextureSampling 1 Nearest Repeat Repeat 1", fake.Calls.Last());
    }

    [Theory]
    [InlineData(0.99f)]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    public void Anisotropy_below_one_is_refused(float value)
    {
        using var scope = new DeviceScope(out var fake);
        fake.MaxAnisotropy = 16;
        using var t = Texture.Create(1, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => t.Anisotropy = value);
        Assert.Equal(1f, t.Anisotropy);
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("SetTextureSampling"));
    }

    [Fact]
    public void Anisotropy_is_clamped_to_the_device_maximum_and_reaches_the_device()
    {
        using var scope = new DeviceScope(out var fake);
        fake.MaxAnisotropy = 8;
        using var t = Texture.Create(1, 1);
        Assert.Equal(1f, t.Anisotropy);
        t.Anisotropy = 4;
        Assert.Equal(4f, t.Anisotropy);
        Assert.Equal("SetTextureSampling 1 Nearest Clamp Clamp 4", fake.Calls.Last());
        t.Anisotropy = 16;
        Assert.Equal(8f, t.Anisotropy);
        Assert.Equal("SetTextureSampling 1 Nearest Clamp Clamp 8", fake.Calls.Last());
        t.Anisotropy = float.PositiveInfinity;
        Assert.Equal(8f, t.Anisotropy);
    }

    [Fact]
    public void Anisotropy_is_silently_one_where_the_device_has_none()
    {
        using var scope = new DeviceScope(out var fake);
        fake.MaxAnisotropy = 1;
        using var t = Texture.Create(1, 1);
        t.Anisotropy = 16;
        Assert.Equal(1f, t.Anisotropy);
    }

    [Fact]
    public void SetPixels_uploads_region_and_validates_bounds()
    {
        using var scope = new DeviceScope(out var fake);
        using var t = Texture.Create(4, 4);
        t.SetPixels(1, 2, 2, 1, new[] { Color.Red, Color.Blue });
        Assert.Contains("UpdateTexture 1 1,2 2x1", fake.Calls);
        Assert.Equal(new byte[] { 255, 0, 0, 255, 0, 0, 255, 255 }, fake.LastTexturePixels);
        Assert.Throws<ArgumentException>(() => t.SetPixels(0, 0, 2, 2, new Color[3]));
        Assert.Throws<ArgumentOutOfRangeException>(() => t.SetPixels(3, 0, 2, 1, new Color[2]));
    }

    [Fact]
    public void GenerateMipmaps_and_dispose_reach_the_device()
    {
        using var scope = new DeviceScope(out var fake);
        var t = Texture.Create(1, 1);
        t.GenerateMipmaps();
        t.Dispose();
        Assert.Contains("GenerateMipmaps 1", fake.Calls);
        Assert.Contains("DestroyTexture 1", fake.Calls);
        Assert.Throws<ObjectDisposedException>(() => t.GenerateMipmaps());
    }

    [Fact]
    public void Render_target_owns_a_texture_of_the_same_size()
    {
        using var scope = new DeviceScope(out var fake);
        using var rt = RenderTarget.Create(8, 4, depth: true);
        Assert.Equal((8, 4), (rt.Texture.Width, rt.Texture.Height));
        Assert.Equal((8, 4), (rt.Width, rt.Height));
        Assert.Contains(fake.Calls, c => c.StartsWith("CreateRenderTarget") && c.EndsWith("depth=True"));
    }

    [Fact]
    public void Render_target_dispose_also_disposes_its_texture()
    {
        using var scope = new DeviceScope(out var fake);
        var rt = RenderTarget.Create(2, 2);
        var tex = rt.Texture;
        rt.Dispose();
        Assert.True(tex.IsDisposed);
        Assert.Contains(fake.Calls, c => c.StartsWith("DestroyRenderTarget"));
        Assert.Contains(fake.Calls, c => c.StartsWith("DestroyTexture"));
    }

    [Fact]
    public void LoadPixels_decodes_without_a_device_top_row_first()
    {
        GraphicsDevice.Set(null);
        var pixels = Texture.LoadPixels(Asset("2x2.png"), out var width, out var height);
        Assert.Equal((2, 2), (width, height));
        Assert.Equal(new[] { new Color(255, 0, 0), new Color(0, 255, 0), new Color(0, 0, 255), new Color(255, 255, 255) }, pixels);
    }

    [Fact]
    public void LoadPixels_reports_missing_and_corrupt_files_as_Load_does()
    {
        GraphicsDevice.Set(null);
        Assert.Throws<FileNotFoundException>(() => Texture.LoadPixels("nope/missing.png", out _, out _));
        var ex = Assert.Throws<InvalidDataException>(() => Texture.LoadPixels(Asset("corrupt.png"), out _, out _));
        Assert.Contains("could be decoded", ex.Message);
    }

    [Fact]
    public void MaxSize_is_the_devices_and_larger_textures_are_refused()
    {
        using var scope = new DeviceScope(out var fake);
        fake.MaxTextureSize = 64;
        Assert.Equal(64, Texture.MaxSize);
        using (Texture.Create(64, 64)) { }
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => Texture.Create(65, 2));
        Assert.Contains("64", ex.Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => Texture.Create(2, 65));
        Assert.Throws<ArgumentOutOfRangeException>(() => RenderTarget.Create(65, 65));
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("CreateTexture 65") || c.StartsWith("CreateTexture 2x65"));
    }

    [Fact]
    public void Only_a_render_target_texture_is_bottom_up()
    {
        using var scope = new DeviceScope(out var fake);
        using var rt = RenderTarget.Create(4, 4);
        using var plain = Texture.Create(4, 4);
        Assert.True(rt.Texture.IsBottomUp);
        Assert.False(plain.IsBottomUp);
    }
    // ----- sizes from the header, checked before decoding -----

    /// <summary>A file of <paramref name="kind"/> whose header claims width x height and that holds no pixel data.</summary>
    internal static string HeaderOnlyFile(string kind, int width, int height)
    {
        var bytes = new List<byte>();
        void Le32(int v) => bytes.AddRange(BitConverter.GetBytes(v));
        void Be32(int v) { Be16(v >> 16); Be16(v); }
        void Be16(int v) { bytes.Add((byte)(v >> 8)); bytes.Add((byte)v); }
        switch (kind)
        {
            case "bmp":
                bytes.AddRange("BM"u8.ToArray()); Le32(54); Le32(0); Le32(54);
                Le32(40); Le32(width); Le32(height); bytes.AddRange(new byte[] { 1, 0, 24, 0 });
                for (var k = 0; k < 6; k++) Le32(0);
                break;
            case "png":
                bytes.AddRange(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10 });
                Be32(13); bytes.AddRange("IHDR"u8.ToArray()); Be32(width); Be32(height);
                bytes.AddRange(new byte[] { 8, 6, 0, 0, 0 }); Be32(0);
                Be32(0); bytes.AddRange("IDAT"u8.ToArray()); Be32(0);   // stb reads the header up to the first IDAT
                break;
            case "jpg":
                bytes.AddRange(new byte[] { 0xFF, 0xD8, 0xFF, 0xC0 }); Be16(17); bytes.Add(8); Be16(height); Be16(width);
                bytes.Add(3);
                for (var c = 1; c <= 3; c++) bytes.AddRange(new byte[] { (byte)c, 0x11, 0 });
                break;
        }
        var path = Path.Combine(Path.GetTempPath(), $"bolt-header-{kind}-{width}x{height}-{Guid.NewGuid():N}.{kind}");
        File.WriteAllBytes(path, bytes.ToArray());
        return path;
    }

    [Theory]
    [InlineData("bmp")]
    [InlineData("png")]
    [InlineData("jpg")]
    public void A_header_claiming_a_huge_size_is_refused_before_decoding(string kind)
    {
        GraphicsDevice.Set(null);
        var path = HeaderOnlyFile(kind, 16000, 16000);
        try
        {
            Assert.Equal((16000, 16000), Texture.ReadSize(path));   // stb refuses PNG headers over 2^30 bytes itself
            Texture.LoadPixels(Asset("2x2.png"), 4, 4, out _, out _);   // warm up the code paths
            var before = GC.GetAllocatedBytesForCurrentThread();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var ex = Assert.Throws<InvalidDataException>(() => Texture.LoadPixels(path, 32768, 1L << 26, out _, out _));
            watch.Stop();
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Contains("16000x16000", ex.Message);
            Assert.InRange(allocated, 0, 4L << 20);
            if (PerfTests.Enabled) Assert.InRange(watch.ElapsedMilliseconds, 0, 100);   // wall-clock: opt-in (BOLT_PERF_TESTS=1)
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void LoadPixels_limits_each_side_and_the_pixel_count()
    {
        GraphicsDevice.Set(null);
        Assert.Equal(4, Texture.LoadPixels(Asset("2x2.png"), 2, 4, out _, out _).Length);
        Assert.Throws<InvalidDataException>(() => Texture.LoadPixels(Asset("2x2.png"), 1, 4, out _, out _));
        Assert.Throws<InvalidDataException>(() => Texture.LoadPixels(Asset("2x2.png"), 2, 3, out _, out _));
        Assert.Throws<FileNotFoundException>(() => Texture.ReadSize("nope/missing.png"));
        Assert.Throws<InvalidDataException>(() => Texture.ReadSize(Asset("corrupt.png")));
    }

    [Fact]
    public void Load_refuses_a_file_wider_than_the_GPU_allows_before_decoding()
    {
        using var scope = new DeviceScope(out var fake);
        fake.MaxTextureSize = 64;
        var path = HeaderOnlyFile("bmp", 65, 2);
        try
        {
            var ex = Assert.Throws<InvalidDataException>(() => Texture.Load(path));
            Assert.Contains("65x2", ex.Message);
            Assert.DoesNotContain(fake.Calls, c => c.StartsWith("CreateTexture"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void A_file_that_may_not_be_read_reports_the_access_error_not_a_bad_image()
    {
        if (!OperatingSystem.IsWindows()) return;   // the test denies access through a Windows ACL
        var path = Path.Combine(Path.GetTempPath(), "bolt-denied-" + Guid.NewGuid().ToString("N") + ".png");
        File.Copy(Asset("2x2.png"), path);
        var user = System.Security.Principal.WindowsIdentity.GetCurrent().User!;
        var info = new FileInfo(path);
        var acl = info.GetAccessControl();
        acl.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(user,
            System.Security.AccessControl.FileSystemRights.ReadData, System.Security.AccessControl.AccessControlType.Deny));
        info.SetAccessControl(acl);
        try
        {
            Assert.Throws<UnauthorizedAccessException>(() => Texture.ReadSize(path));
            Assert.Throws<UnauthorizedAccessException>(() => Texture.LoadPixels(path, out _, out _));
        }
        finally
        {
            acl.RemoveAccessRule(new System.Security.AccessControl.FileSystemAccessRule(user,
                System.Security.AccessControl.FileSystemRights.ReadData, System.Security.AccessControl.AccessControlType.Deny));
            info.SetAccessControl(acl);
            File.Delete(path);
        }
    }
}
