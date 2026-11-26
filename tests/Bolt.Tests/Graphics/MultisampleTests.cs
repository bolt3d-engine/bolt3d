using System.Numerics;

namespace Bolt.Tests.Graphics;

/// <summary>Multisampled render targets and <see cref="Frame.Blit"/> against the recording fake device.</summary>
[Collection("GraphicsDevice")]
public class MultisampleTests : IDisposable
{
    private readonly DeviceScope _scope;
    private readonly FakeGpuDevice _fake;
    private readonly TestFrame _tf;

    public MultisampleTests()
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

    [Fact]
    public void The_old_overload_makes_a_plain_target_with_one_sample()
    {
        using var rt = RenderTarget.Create(16, 8, depth: true);
        Assert.Equal(1, rt.Samples);
        Assert.Equal(16, rt.Texture.Width);
        Assert.Contains(_fake.Calls, c => c.StartsWith("CreateRenderTarget"));
    }

    [Fact]
    public void A_multisampled_target_has_its_size_and_samples_but_no_texture()
    {
        _fake.Calls.Clear();
        using var rt = RenderTarget.Create(16, 8, true, 4);
        Assert.Equal((16, 8, 4), (rt.Width, rt.Height, rt.Samples));
        Assert.Contains("CreateMultisampleRenderTarget 16x8 samples=4 depth=True", _fake.Calls);
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("CreateTexture"));
    }

    [Theory]
    [InlineData(8, 4, 4)]
    [InlineData(8, 6, 4)]
    [InlineData(2, 8, 2)]
    [InlineData(8, 1, 1)]
    [InlineData(8, 0, 1)]
    public void Samples_are_clamped_to_the_device_maximum(int asked, int deviceMax, int expected)
    {
        _fake.MaxSamples = deviceMax;
        using var rt = RenderTarget.Create(4, 4, false, asked);
        Assert.Equal(expected, rt.Samples);
        if (expected == 1) _ = rt.Texture;   // a device without multisampling gives a plain target
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(16)]
    [InlineData(-4)]
    public void Sample_counts_other_than_1_2_4_8_throw(int samples) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => RenderTarget.Create(4, 4, false, samples));

    [Fact]
    public void Sizes_are_checked_for_multisampled_targets_too()
    {
        _fake.MaxTextureSize = 64;
        Assert.Throws<ArgumentOutOfRangeException>(() => RenderTarget.Create(0, 4, false, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => RenderTarget.Create(65, 4, false, 4));
    }

    [Fact]
    public void Every_path_to_the_colour_texture_of_a_multisampled_target_throws_naming_Blit()
    {
        using var rt = RenderTarget.Create(8, 8, false, 4);
        void Names_Blit(Action a) => Assert.Contains("Frame.Blit", Assert.Throws<InvalidOperationException>(a).Message);
        Names_Blit(() => _ = rt.Texture);
        Names_Blit(() => rt.ReadPixels());
        Names_Blit(() => rt.ReadPixels(0, 0, 1, 1, new Color[1]));
        f.SetTarget(rt);
        Names_Blit(() => f.ReadPixels(0, 0, 1, 1, new Color[1]));
    }

    [Fact]
    public void Drawing_into_a_multisampled_target_and_back_works()
    {
        using var rt = RenderTarget.Create(8, 8, true, 4);
        f.SetTarget(rt);
        f.Clear(Color.Red);
        f.DrawRectangle(new Rect(0, 0, 2, 2), Color.Blue);
        f.SetTarget(null);
        Assert.Contains($"SetTarget {rt.Handle.Id} 8x8", _fake.Calls);
        Assert.Contains(_fake.Calls, c => c.StartsWith("Draw"));
    }

    [Fact]
    public void Blit_sends_rounded_pixel_rectangles_and_both_heights()
    {
        using var a = RenderTarget.Create(32, 16);
        using var b = RenderTarget.Create(64, 48);
        f.Blit(a, new Rect(1.4f, 2.6f, 8, 4), b, new Rect(10, 20, 16, 8));
        Assert.Equal($"BlitColor {a.Handle.Id} h=16 1,3 8x4 -> {b.Handle.Id} h=48 10,20 16x8", _fake.Calls.Last());
    }

    [Fact]
    public void Null_is_the_window_on_either_side()
    {
        using var rt = RenderTarget.Create(32, 32, false, 4);
        f.Blit(null, new Rect(0, 0, 32, 32), rt, new Rect(0, 0, 32, 32));
        f.Blit(rt, new Rect(0, 0, 32, 32), null, new Rect(5, 6, 32, 32));
        Assert.Equal($"BlitColor 0 h=100 0,0 32x32 -> {rt.Handle.Id} h=32 0,0 32x32", _fake.Calls[^2]);
        Assert.Equal($"BlitColor {rt.Handle.Id} h=32 0,0 32x32 -> 0 h=100 5,6 32x32", _fake.Calls[^1]);
    }

    [Fact]
    public void Blit_uses_the_window_even_while_a_target_is_set()
    {
        using var rt = RenderTarget.Create(16, 16);
        f.SetTarget(rt);
        f.Blit(null, new Rect(0, 0, 4, 4), rt, new Rect(0, 0, 4, 4));
        Assert.Equal($"BlitColor 0 h=100 0,0 4x4 -> {rt.Handle.Id} h=16 0,0 4x4", _fake.Calls.Last());
    }

    [Fact]
    public void Pending_drawing_is_sent_first_and_the_frame_state_is_left_alone()
    {
        using var rt = RenderTarget.Create(16, 16);
        f.Viewport = new Rect(2, 2, 8, 8);
        f.Scissor = new Rect(1, 1, 4, 4);
        f.DrawRectangle(new Rect(0, 0, 4, 4), Color.Red);
        _fake.Calls.Clear();
        f.Blit(null, new Rect(0, 0, 4, 4), rt, new Rect(0, 0, 4, 4));
        Assert.StartsWith("Draw", _fake.Calls[^2]);
        Assert.StartsWith("BlitColor", _fake.Calls[^1]);
        Assert.Equal(new Rect(2, 2, 8, 8), f.Viewport);
        Assert.Equal(new Rect(1, 1, 4, 4), f.Scissor);
        Assert.Equal((100, 100), (f.Width, f.Height));
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("SetTarget") || c.StartsWith("SetViewport"));
    }

    [Fact]
    public void Plain_targets_of_different_sizes_stretch()
    {
        using var a = RenderTarget.Create(4, 4);
        using var b = RenderTarget.Create(16, 16);
        f.Blit(a, new Rect(0, 0, 4, 4), b, new Rect(0, 0, 16, 8));
        Assert.StartsWith("BlitColor", _fake.Calls.Last());
    }

    [Fact]
    public void A_multisampled_side_needs_equal_rectangle_sizes()
    {
        using var ms = RenderTarget.Create(16, 16, false, 4);
        using var plain = RenderTarget.Create(32, 32);
        var e = Assert.Throws<ArgumentException>(() => f.Blit(ms, new Rect(0, 0, 16, 16), plain, new Rect(0, 0, 32, 32)));
        Assert.Contains("same size", e.Message);
        Assert.Throws<ArgumentException>(() => f.Blit(plain, new Rect(0, 0, 8, 8), ms, new Rect(0, 0, 16, 16)));
        f.Blit(ms, new Rect(0, 0, 16, 16), plain, new Rect(16, 16, 16, 16));   // same size, other position: fine
    }

    [Fact]
    public void Two_multisampled_targets_need_the_same_sample_count()
    {
        using var four = RenderTarget.Create(8, 8, false, 4);
        using var two = RenderTarget.Create(8, 8, false, 2);
        using var otherFour = RenderTarget.Create(8, 8, false, 4);
        Assert.Throws<ArgumentException>(() => f.Blit(four, new Rect(0, 0, 8, 8), two, new Rect(0, 0, 8, 8)));
        f.Blit(four, new Rect(0, 0, 8, 8), otherFour, new Rect(0, 0, 8, 8));
    }

    [Fact]
    public void A_target_onto_itself_throws()
    {
        using var rt = RenderTarget.Create(16, 16);
        Assert.Throws<ArgumentException>(() => f.Blit(rt, new Rect(0, 0, 4, 4), rt, new Rect(8, 8, 4, 4)));
        Assert.Throws<ArgumentException>(() => f.Blit(null, new Rect(0, 0, 4, 4), null, new Rect(8, 8, 4, 4)));
    }

    [Theory]
    [InlineData(-1, 0, 4, 4)]
    [InlineData(0, 0, 17, 4)]
    [InlineData(13, 13, 4, 4)]
    [InlineData(0, 0, -2, 4)]
    public void Rectangles_must_lie_inside_their_target(float x, float y, float w, float h)
    {
        using var a = RenderTarget.Create(16, 16);
        using var b = RenderTarget.Create(16, 16);
        Assert.ThrowsAny<ArgumentException>(() => f.Blit(a, new Rect(x, y, w, h), b, new Rect(0, 0, 4, 4)));
        Assert.ThrowsAny<ArgumentException>(() => f.Blit(a, new Rect(0, 0, 4, 4), b, new Rect(x, y, w, h)));
    }

    [Fact]
    public void An_empty_rectangle_copies_nothing()
    {
        using var a = RenderTarget.Create(16, 16);
        using var b = RenderTarget.Create(16, 16);
        f.Blit(a, new Rect(0, 0, 0, 4), b, new Rect(0, 0, 4, 4));
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("BlitColor"));
    }

    [Fact]
    public void Disposed_targets_and_an_ended_frame_throw()
    {
        var a = RenderTarget.Create(16, 16);
        using var b = RenderTarget.Create(16, 16);
        a.Dispose();
        Assert.Throws<ObjectDisposedException>(() => f.Blit(a, new Rect(0, 0, 4, 4), b, new Rect(0, 0, 4, 4)));
        Assert.Throws<ObjectDisposedException>(() => f.Blit(b, new Rect(0, 0, 4, 4), a, new Rect(0, 0, 4, 4)));
        f.Dispose();
        Assert.Throws<InvalidOperationException>(() => f.Blit(b, new Rect(0, 0, 4, 4), null, new Rect(0, 0, 4, 4)));
    }

    [Fact]
    public void A_blit_into_a_mipmapped_target_remakes_its_mipmaps_before_it_is_drawn()
    {
        using var source = RenderTarget.Create(8, 8);
        using var rt = RenderTarget.Create(8, 8);
        rt.Texture.GenerateMipmaps();
        f.Blit(source, new Rect(0, 0, 8, 8), rt, new Rect(0, 0, 8, 8));
        _fake.Calls.Clear();
        f.DrawTexture(rt.Texture, Vector2.Zero);
        Assert.Contains($"GenerateMipmaps {rt.Texture.Handle.Id}", _fake.Calls);
    }

    [Fact]
    public void Freeing_a_multisampled_target_destroys_only_the_target()
    {
        var rt = RenderTarget.Create(8, 8, false, 4);
        int id = rt.Handle.Id;
        rt.Dispose();
        Assert.Contains($"DestroyRenderTarget {id}", _fake.Calls);
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("DestroyTexture"));
    }

    /// <summary>
    /// The fake device has no renderbuffers: it sees one target handle, and the device frees both of its renderbuffers
    /// (colour and depth) when that handle is destroyed (GlDevice.DestroyRenderTarget). So the engine must destroy the
    /// handle of a multisampled target with depth exactly once, however often it is disposed.
    /// </summary>
    [Fact]
    public void Freeing_a_multisampled_target_with_depth_destroys_its_handle_exactly_once()
    {
        var rt = RenderTarget.Create(8, 8, true, 4);
        int id = rt.Handle.Id;
        rt.Dispose();
        rt.Dispose();
        Assert.Single(_fake.Calls, $"DestroyRenderTarget {id}");
    }
}
