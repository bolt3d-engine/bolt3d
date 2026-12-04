namespace Bolt.Tests.Graphics;

/// <summary>Texture formats, depth textures, targets over existing textures and depth copies against the recording fake device.</summary>
[Collection("GraphicsDevice")]
public class TextureFormatTests : IDisposable
{
    private readonly DeviceScope _scope;
    private readonly FakeGpuDevice _fake;
    private readonly TestFrame _tf;

    public TextureFormatTests()
    {
        _scope = new DeviceScope(out _fake);
        _tf = new TestFrame(_fake);
    }

    private Frame f => _tf.Frame;

    public void Dispose()
    {
        _tf.Dispose();
        _scope.Dispose();
    }

    [Theory]
    [InlineData(TextureFormat.Depth24, "CreateTexture 4x2 Nearest Clamp Depth24")]
    [InlineData(TextureFormat.R8, "CreateTexture 4x2 Nearest Clamp R8")]
    [InlineData(TextureFormat.Rg8, "CreateTexture 4x2 Nearest Clamp Rg8")]
    [InlineData(TextureFormat.Rgba8, "CreateTexture 4x2 Nearest Clamp")]
    public void A_texture_of_a_format_is_created_with_that_format(TextureFormat format, string call)
    {
        _fake.Calls.Clear();
        using var t = Texture.Create(4, 2, format);
        Assert.Equal([call], _fake.Calls);
        Assert.Equal(format, t.Format);
        Assert.Equal((4, 2), (t.Width, t.Height));
    }

    [Fact]
    public void A_texture_made_from_pixels_is_rgba8()
    {
        using var t = Texture.Create(1, 1, [Color.Red]);
        Assert.Equal(TextureFormat.Rgba8, t.Format);
    }

    [Theory]
    [InlineData(TextureFormat.Depth24)]
    [InlineData(TextureFormat.R8)]
    [InlineData(TextureFormat.Rg8)]
    public void SetPixels_and_ReadPixels_on_a_texture_that_is_not_rgba8_throw(TextureFormat format)
    {
        using var t = Texture.Create(2, 2, format);
        var e = Assert.Throws<InvalidOperationException>(() => t.SetPixels(0, 0, 1, 1, [Color.Red]));
        Assert.Contains(format.ToString(), e.Message);
        Assert.Throws<InvalidOperationException>(() => t.ReadPixels());
        Assert.Throws<InvalidOperationException>(() => t.ReadPixels(0, 0, 1, 1, new Color[1]));
    }

    [Fact]
    public void A_depth_texture_cannot_have_mipmaps()
    {
        using var t = Texture.Create(2, 2, TextureFormat.Depth24);
        Assert.Throws<InvalidOperationException>(() => t.GenerateMipmaps());
    }

    [Fact]
    public void Compare_is_off_by_default_and_reaches_the_device()
    {
        using var t = Texture.Create(2, 2, TextureFormat.Depth24);
        Assert.False(t.Compare);
        _fake.Calls.Clear();
        t.Compare = true;
        Assert.True(t.Compare);
        t.Compare = false;
        Assert.Equal([$"SetTextureCompare {t.Handle.Id} True", $"SetTextureCompare {t.Handle.Id} False"], _fake.Calls);
    }

    [Fact]
    public void Compare_on_a_texture_that_is_not_depth_throws()
    {
        using var t = Texture.Create(2, 2);
        Assert.False(t.Compare);
        Assert.Throws<InvalidOperationException>(() => t.Compare = true);
    }

    [Fact]
    public void A_target_with_a_depth_texture_makes_a_colour_and_a_depth_texture()
    {
        _fake.Calls.Clear();
        using var rt = RenderTarget.Create(8, 4, RenderTargetDepth.Texture);
        int color = rt.Texture.Handle.Id, depth = rt.DepthTexture.Handle.Id;
        Assert.Equal(
        [
            "CreateTexture 8x4 Nearest Clamp",
            "CreateTexture 8x4 Nearest Clamp Depth24",
            $"CreateDepthTextureRenderTarget color={color} depth={depth}",
        ], _fake.Calls);
        Assert.True(rt.HasDepth);
        Assert.Equal(TextureFormat.Depth24, rt.DepthTexture.Format);
        Assert.Equal((8, 4), (rt.DepthTexture.Width, rt.DepthTexture.Height));
        Assert.True(rt.DepthTexture.IsBottomUp);
        Assert.True(rt.Texture.IsBottomUp);
    }

    [Theory]
    [InlineData(RenderTargetDepth.None, false)]
    [InlineData(RenderTargetDepth.Buffer, true)]
    public void A_target_without_a_depth_texture_is_made_as_the_bool_overload_makes_it(RenderTargetDepth depth, bool withDepth)
    {
        _fake.Calls.Clear();
        using var rt = RenderTarget.Create(8, 4, depth);
        Assert.Equal(["CreateTexture 8x4 Nearest Clamp", $"CreateRenderTarget color={rt.Texture.Handle.Id} depth={withDepth}"], _fake.Calls);
        Assert.Equal(withDepth, rt.HasDepth);
        Assert.Throws<InvalidOperationException>(() => rt.DepthTexture);
    }

    [Fact]
    public void An_undefined_depth_kind_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RenderTarget.Create(8, 4, (RenderTargetDepth)7));
    }

    [Fact]
    public void The_bool_overloads_have_no_depth_texture()
    {
        using var a = RenderTarget.Create(4, 4, depth: true);
        using var b = RenderTarget.Create(4, 4, true, 4);
        Assert.Throws<InvalidOperationException>(() => a.DepthTexture);
        Assert.Throws<InvalidOperationException>(() => b.DepthTexture);
    }

    [Fact]
    public void Disposing_a_depth_texture_target_disposes_both_textures()
    {
        var rt = RenderTarget.Create(8, 4, RenderTargetDepth.Texture);
        var color = rt.Texture;
        var depth = rt.DepthTexture;
        rt.Dispose();
        Assert.True(color.IsDisposed);
        Assert.True(depth.IsDisposed);
    }

    [Fact]
    public void A_depth_only_target_has_a_depth_texture_and_no_colour()
    {
        _fake.Calls.Clear();
        var rt = RenderTarget.CreateDepthOnly(16, 8);
        var depth = rt.DepthTexture;
        Assert.Equal(["CreateTexture 16x8 Nearest Clamp Depth24", $"CreateDepthTextureRenderTarget color=0 depth={depth.Handle.Id}"],
            _fake.Calls);
        Assert.Equal((16, 8, 1), (rt.Width, rt.Height, rt.Samples));
        Assert.True(rt.HasDepth);
        Assert.Throws<InvalidOperationException>(() => rt.Texture);
        Assert.Throws<InvalidOperationException>(() => rt.ReadPixels());
        rt.Dispose();
        Assert.True(depth.IsDisposed);
    }

    [Fact]
    public void A_depth_only_target_can_be_drawn_into()
    {
        using var rt = RenderTarget.CreateDepthOnly(16, 8);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        f.SetTarget(null);
        Assert.Contains($"SetTarget {rt.Handle.Id} 16x8", _fake.Calls);
    }

    [Fact]
    public void CreateOver_draws_into_the_texture_keeps_its_picture_and_does_not_own_it()
    {
        Color[] pixels = [Color.Red, Color.Green, Color.Blue, Color.White, Color.Black, Color.Yellow];   // 2x3, top row first
        using var t = Texture.Create(2, 3, pixels);
        Assert.False(t.IsBottomUp);
        _fake.Calls.Clear();
        var rt = RenderTarget.CreateOver(t, RenderTargetDepth.None);
        Assert.Equal([$"MakeTextureBottomUp {t.Handle.Id}", $"CreateRenderTarget color={t.Handle.Id} depth=False"], _fake.Calls);
        Assert.Same(t, rt.Texture);
        Assert.Equal((2, 3, false), (rt.Width, rt.Height, rt.HasDepth));
        Assert.True(t.IsBottomUp);
        Assert.Equal(pixels, t.ReadPixels());                 // still top row first
        t.SetPixels(0, 0, 1, 1, [Color.Magenta]);             // top-left stays top-left
        Assert.Equal(Color.Magenta, rt.ReadPixels()[0]);
        rt.Dispose();
        Assert.False(t.IsDisposed);
        Assert.Equal(Color.Magenta, t.ReadPixels()[0]);
    }

    [Fact]
    public void CreateOver_with_a_depth_buffer_or_texture()
    {
        using var t = Texture.Create(4, 4);
        _fake.Calls.Clear();
        using (var buffer = RenderTarget.CreateOver(t, RenderTargetDepth.Buffer))
        {
            Assert.True(buffer.HasDepth);
            Assert.Contains($"CreateRenderTarget color={t.Handle.Id} depth=True", _fake.Calls);
        }
        _fake.Calls.Clear();
        var withTexture = RenderTarget.CreateOver(t, RenderTargetDepth.Texture);
        var depth = withTexture.DepthTexture;
        Assert.Equal(
        [
            "CreateTexture 4x4 Nearest Clamp Depth24",
            $"CreateDepthTextureRenderTarget color={t.Handle.Id} depth={depth.Handle.Id}",
        ], _fake.Calls);   // already bottom-up from the first target: not flipped again
        withTexture.Dispose();
        Assert.True(depth.IsDisposed);
        Assert.False(t.IsDisposed);
    }

    [Fact]
    public void CreateOver_a_shared_depth_texture_owns_neither()
    {
        using var a = Texture.Create(4, 4);
        using var b = Texture.Create(4, 4);
        var depth = Texture.Create(4, 4, TextureFormat.Depth24);
        _fake.Calls.Clear();
        var ra = RenderTarget.CreateOver(a, depth);
        var rb = RenderTarget.CreateOver(b, depth);
        Assert.Contains($"CreateDepthTextureRenderTarget color={a.Handle.Id} depth={depth.Handle.Id}", _fake.Calls);
        Assert.Contains($"CreateDepthTextureRenderTarget color={b.Handle.Id} depth={depth.Handle.Id}", _fake.Calls);
        Assert.Same(depth, ra.DepthTexture);
        Assert.True(ra.HasDepth);
        Assert.True(a.IsBottomUp);
        ra.Dispose();
        Assert.False(depth.IsDisposed);
        Assert.False(a.IsDisposed);
        depth.Dispose();
        var e = Assert.Throws<ObjectDisposedException>(() => _ = rb.Handle);
        Assert.Contains("made over", e.Message);
        rb.Dispose();
        Assert.False(b.IsDisposed);

        using var other = Texture.Create(4, 2, TextureFormat.Depth24);
        Assert.Throws<ArgumentException>(() => RenderTarget.CreateOver(a, other));   // another size
        Assert.Throws<ArgumentException>(() => RenderTarget.CreateOver(a, b));       // not a depth texture
        Assert.Throws<ArgumentException>(() => RenderTarget.CreateOver(other, other));   // not a colour texture
        Assert.Throws<ArgumentNullException>(() => RenderTarget.CreateOver(a, (Texture)null!));
        Assert.Throws<ObjectDisposedException>(() => RenderTarget.CreateOver(a, depth));
    }

    [Fact]
    public void CreateOver_sends_drawing_of_the_texture_batched_before_it_flips_the_texture()
    {
        using var t = Texture.Create(2, 2, [Color.Red, Color.Green, Color.Blue, Color.White]);
        f.DrawTexture(t, System.Numerics.Vector2.Zero);   // V set for a top-down texture, still batched
        _fake.Calls.Clear();
        using var rt = RenderTarget.CreateOver(t, RenderTargetDepth.None);
        int draw = _fake.Calls.FindIndex(c => c.StartsWith("Draw "));
        int flip = _fake.Calls.FindIndex(c => c.StartsWith("MakeTextureBottomUp"));
        Assert.InRange(draw, 0, flip - 1);
    }

    [Fact]
    public void CreateOver_flushes_every_open_frame()
    {
        using var other = new TestFrame(_fake, begin: false);
        using var t = Texture.Create(2, 2);
        other.Frame.Begin(50, 50, null);
        other.Frame.DrawTexture(t, System.Numerics.Vector2.Zero);
        f.DrawTexture(t, System.Numerics.Vector2.Zero);
        _fake.Calls.Clear();
        using var rt = RenderTarget.CreateOver(t, RenderTargetDepth.None);
        int flip = _fake.Calls.FindIndex(c => c.StartsWith("MakeTextureBottomUp"));
        Assert.Equal(2, _fake.Calls.Take(flip).Count(c => c.StartsWith("Draw ")));
    }

    [Fact]
    public void An_ended_frame_is_not_flushed_again()
    {
        var other = new TestFrame(_fake);
        other.Dispose();
        using var t = Texture.Create(2, 2);
        _fake.Calls.Clear();
        using var rt = RenderTarget.CreateOver(t, RenderTargetDepth.None);   // must not touch the ended frame
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("Draw "));
    }

    [Fact]
    public void A_frame_never_begun_is_not_flushed()
    {
        // As a window made and disposed without a frame: its frame was never begun and its batcher is gone.
        var batcher = new Batcher(_fake);
        _ = new Frame(_fake, batcher, () => { });
        batcher.Dispose();
        using var t = Texture.Create(2, 2);
        using var rt = RenderTarget.CreateOver(t, RenderTargetDepth.None);
    }

    [Fact]
    public void CreateOver_a_render_targets_texture_does_not_flip_it_again()
    {
        using var first = RenderTarget.Create(4, 4);
        _fake.Calls.Clear();
        using var second = RenderTarget.CreateOver(first.Texture, RenderTargetDepth.None);
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("MakeTextureBottomUp"));
    }

    [Theory]
    [InlineData(TextureFormat.Depth24)]
    [InlineData(TextureFormat.R8)]
    [InlineData(TextureFormat.Rg8)]
    public void CreateOver_a_texture_that_is_not_rgba8_throws(TextureFormat format)
    {
        using var t = Texture.Create(4, 4, format);
        Assert.Throws<ArgumentException>(() => RenderTarget.CreateOver(t, RenderTargetDepth.None));
    }

    [Fact]
    public void CreateOver_a_disposed_or_null_texture_throws()
    {
        var t = Texture.Create(4, 4);
        t.Dispose();
        Assert.Throws<ObjectDisposedException>(() => RenderTarget.CreateOver(t, RenderTargetDepth.None));
        Assert.Throws<ArgumentNullException>(() => RenderTarget.CreateOver(null!, RenderTargetDepth.None));
    }

    [Fact]
    public void A_target_whose_texture_was_disposed_throws_when_used()
    {
        var t = Texture.Create(4, 4);
        using var rt = RenderTarget.CreateOver(t, RenderTargetDepth.None);
        t.Dispose();
        Assert.Throws<ObjectDisposedException>(() => f.SetTarget(rt));
    }

    [Fact]
    public void BlitDepth_copies_between_targets_of_the_same_size()
    {
        using var ms = RenderTarget.Create(8, 4, true, 4);
        using var dt = RenderTarget.Create(8, 4, RenderTargetDepth.Texture);
        _fake.Calls.Clear();
        f.BlitDepth(ms, dt);
        Assert.Equal([$"BlitDepth {ms.Handle.Id} -> {dt.Handle.Id} 8x4"], _fake.Calls);
    }

    [Fact]
    public void BlitDepth_from_and_to_the_window()
    {
        using var dt = RenderTarget.Create(100, 100, RenderTargetDepth.Buffer);
        _fake.Calls.Clear();
        f.BlitDepth(null, dt);
        f.BlitDepth(dt, null);
        Assert.Equal([$"BlitDepth 0 -> {dt.Handle.Id} 100x100", $"BlitDepth {dt.Handle.Id} -> 0 100x100"], _fake.Calls);
    }

    [Fact]
    public void BlitDepth_checks_its_targets()
    {
        using var a = RenderTarget.Create(8, 4, RenderTargetDepth.Texture);
        using var b = RenderTarget.Create(8, 5, RenderTargetDepth.Texture);
        using var none = RenderTarget.Create(8, 4);
        using var ms2 = RenderTarget.Create(8, 4, true, 2);
        using var ms4 = RenderTarget.Create(8, 4, true, 4);
        _fake.Calls.Clear();
        Assert.Throws<ArgumentException>(() => f.BlitDepth(a, b));       // sizes differ
        Assert.Throws<ArgumentException>(() => f.BlitDepth(a, none));    // no depth
        Assert.Throws<ArgumentException>(() => f.BlitDepth(none, a));
        Assert.Throws<ArgumentException>(() => f.BlitDepth(a, a));       // onto itself
        Assert.Throws<ArgumentException>(() => f.BlitDepth(null, null));
        Assert.Throws<ArgumentException>(() => f.BlitDepth(ms2, ms4));   // different samples
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("BlitDepth"));
    }

    [Fact]
    public void BlitDepth_flushes_pending_drawing_first()
    {
        using var a = RenderTarget.Create(8, 4, RenderTargetDepth.Texture);
        using var b = RenderTarget.Create(8, 4, RenderTargetDepth.Buffer);
        using var tex = Texture.Create(1, 1, [Color.Red]);
        f.SetTarget(a);
        f.DrawTexture(tex, System.Numerics.Vector2.Zero);
        _fake.Calls.Clear();
        f.BlitDepth(a, b);
        int draw = _fake.Calls.FindIndex(c => c.StartsWith("Draw "));
        int blit = _fake.Calls.FindIndex(c => c.StartsWith("BlitDepth"));
        Assert.InRange(draw, 0, blit - 1);
    }

    [Fact]
    public void Blit_still_copies_colour_only()
    {
        using var a = RenderTarget.Create(8, 4, RenderTargetDepth.Texture);
        using var b = RenderTarget.Create(8, 4, RenderTargetDepth.Texture);
        _fake.Calls.Clear();
        f.Blit(a, new Rect(0, 0, 8, 4), b, new Rect(0, 0, 8, 4));
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("BlitDepth"));
    }

    [Theory]
    [InlineData(TextureFormat.Depth24)]
    [InlineData(TextureFormat.R8)]
    [InlineData(TextureFormat.Rgba8)]
    public void Sizes_one_by_one_work_and_above_MaxSize_throw(TextureFormat format)
    {
        _fake.MaxTextureSize = 64;
        using (Texture.Create(1, 1, format)) { }
        Assert.Throws<ArgumentOutOfRangeException>(() => Texture.Create(65, 1, format));
        Assert.Throws<ArgumentOutOfRangeException>(() => Texture.Create(1, 65, format));
        Assert.Throws<ArgumentOutOfRangeException>(() => Texture.Create(0, 1, format));
    }

    [Fact]
    public void Target_sizes_one_by_one_work_and_above_MaxSize_throw()
    {
        _fake.MaxTextureSize = 64;
        using (RenderTarget.Create(1, 1, RenderTargetDepth.Texture)) { }
        using (RenderTarget.CreateDepthOnly(1, 1)) { }
        using (RenderTarget.Create(64, 64, RenderTargetDepth.Texture)) { }
        Assert.Throws<ArgumentOutOfRangeException>(() => RenderTarget.Create(65, 1, RenderTargetDepth.Texture));
        Assert.Throws<ArgumentOutOfRangeException>(() => RenderTarget.CreateDepthOnly(1, 65));
        Assert.Throws<ArgumentOutOfRangeException>(() => RenderTarget.CreateDepthOnly(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => RenderTarget.Create(-1, 1, RenderTargetDepth.Buffer));
    }

    [Fact]
    public void A_failed_depth_texture_target_frees_what_it_made()
    {
        _fake.FailRenderTargets = true;
        _fake.Calls.Clear();
        Assert.Throws<InvalidOperationException>(() => RenderTarget.Create(4, 4, RenderTargetDepth.Texture));
        Assert.Equal(2, _fake.Calls.Count(c => c.StartsWith("DestroyTexture")));
        _fake.Calls.Clear();
        Assert.Throws<InvalidOperationException>(() => RenderTarget.CreateDepthOnly(4, 4));
        Assert.Single(_fake.Calls, c => c.StartsWith("DestroyTexture"));
    }
}
