namespace Bolt.Tests;

[Collection("GraphicsDevice")]
public class ReadPixelsTests : IDisposable
{
    private static readonly Color[] Eight =
    [
        new(1, 0, 0), new(2, 0, 0), new(3, 0, 0), new(4, 0, 0),
        new(5, 0, 0), new(6, 0, 0), new(7, 0, 0), new(8, 0, 0),
    ];

    private readonly DeviceScope _scope;
    private readonly FakeGpuDevice _fake;

    public ReadPixelsTests() => _scope = new DeviceScope(out _fake);

    public void Dispose() => _scope.Dispose();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Texture_read_returns_the_pixels_top_row_first_whatever_the_gpu_row_order(bool bottomUp)
    {
        _fake.ForceBottomUp = bottomUp;
        using var t = Texture.Create(4, 2, Eight);
        Assert.Equal(bottomUp, t.IsBottomUp);
        Assert.Equal(Eight, t.ReadPixels());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Sub_rectangle_read_is_row_major_from_the_top_left_of_the_rectangle(bool bottomUp)
    {
        _fake.ForceBottomUp = bottomUp;
        using var t = Texture.Create(4, 2, Eight);
        var dest = new Color[4];
        t.ReadPixels(1, 0, 2, 2, dest);
        Assert.Equal([Eight[1], Eight[2], Eight[5], Eight[6]], dest);
    }

    [Fact]
    public void Sub_rectangle_read_may_use_a_longer_destination_and_leaves_the_rest_alone()
    {
        using var t = Texture.Create(4, 2, Eight);
        var dest = new Color[5];
        dest[4] = Color.Magenta;
        t.ReadPixels(0, 1, 2, 1, dest);
        Assert.Equal([Eight[4], Eight[5], default, default, Color.Magenta], dest);
    }

    [Fact]
    public void Render_target_read_returns_the_pixels_top_row_first()
    {
        using var rt = RenderTarget.Create(4, 2);
        Assert.True(rt.Texture.IsBottomUp);
        rt.Texture.SetPixels(0, 0, 4, 2, Eight);
        Assert.Equal(Eight, rt.ReadPixels());
        var dest = new Color[2];
        rt.ReadPixels(3, 0, 1, 2, dest);
        Assert.Equal([Eight[3], Eight[7]], dest);
    }

    [Fact]
    public void Short_destination_throws_and_reads_nothing()
    {
        using var t = Texture.Create(4, 2, Eight);
        var ex = Assert.Throws<ArgumentException>(() => t.ReadPixels(0, 0, 4, 2, new Color[7]));
        Assert.Equal("destination", ex.ParamName);
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("ReadTexturePixels"));
    }

    [Fact]
    public void Zero_width_or_height_reads_nothing()
    {
        using var t = Texture.Create(4, 2, Eight);
        t.ReadPixels(0, 0, 0, 2, Span<Color>.Empty);
        t.ReadPixels(0, 0, 4, 0, Span<Color>.Empty);
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("ReadTexturePixels"));
    }

    [Theory]
    [InlineData(-1, 0, 1, 1)]
    [InlineData(0, -1, 1, 1)]
    [InlineData(3, 0, 2, 1)]
    [InlineData(0, 1, 1, 2)]
    [InlineData(0, 0, -1, 1)]
    [InlineData(0, 0, 1, -1)]
    public void Rectangle_outside_the_texture_throws(int x, int y, int w, int h)
    {
        using var t = Texture.Create(4, 2, Eight);
        Assert.Throws<ArgumentOutOfRangeException>(() => t.ReadPixels(x, y, w, h, new Color[16]));
    }

    public static IEnumerable<object[]> BadRectangles() =>
    [
        [3, 0, 2, 1],     // partly outside on the right
        [0, 1, 1, 2],     // partly outside at the bottom
        [10, 10, 1, 1],   // wholly outside
        [-1, 0, 1, 1],    // negative origin
        [0, -1, 1, 1],
        [0, 0, -1, 1],    // negative size
        [0, 0, 1, -1],
    ];

    private static void AssertNamesRectangleAndSize(ArgumentOutOfRangeException ex, int x, int y, int w, int h)
    {
        Assert.Contains($"{x},{y} {w}x{h}", ex.Message);
        Assert.Contains("4x2", ex.Message);
    }

    [Theory]
    [MemberData(nameof(BadRectangles))]
    public void Texture_read_outside_throws_naming_rectangle_and_size(int x, int y, int w, int h)
    {
        using var t = Texture.Create(4, 2, Eight);
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => t.ReadPixels(x, y, w, h, new Color[64]));
        AssertNamesRectangleAndSize(ex, x, y, w, h);
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("ReadTexturePixels"));
    }

    [Theory]
    [MemberData(nameof(BadRectangles))]
    public void Render_target_read_outside_throws_naming_rectangle_and_size(int x, int y, int w, int h)
    {
        using var rt = RenderTarget.Create(4, 2);
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => rt.ReadPixels(x, y, w, h, new Color[64]));
        AssertNamesRectangleAndSize(ex, x, y, w, h);
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("ReadTexturePixels"));
    }

    [Theory]
    [MemberData(nameof(BadRectangles))]
    public void Frame_read_outside_throws_naming_rectangle_and_size(int x, int y, int w, int h)
    {
        using var tf = new TestFrame(_fake, 4, 2);
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => tf.Frame.ReadPixels(x, y, w, h, new Color[64]));
        AssertNamesRectangleAndSize(ex, x, y, w, h);
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("ReadPixels"));
    }

    [Fact]
    public void Frame_read_uses_the_current_targets_size_for_bounds()
    {
        using var rt = RenderTarget.Create(4, 2);
        using var tf = new TestFrame(_fake, 100, 100);
        tf.Frame.SetTarget(rt);
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => tf.Frame.ReadPixels(0, 0, 5, 1, new Color[5]));
        Assert.Contains("4x2", ex.Message);
    }

    [Fact]
    public void Zero_size_window_frame_reads_nothing_for_an_empty_rectangle_and_throws_for_a_non_empty_one()
    {
        using var tf = new TestFrame(_fake, 0, 0);
        tf.Frame.ReadPixels(0, 0, 0, 0, Span<Color>.Empty);
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => tf.Frame.ReadPixels(0, 0, 1, 1, new Color[1]));
        Assert.Contains("0x0", ex.Message);
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("ReadPixels"));
    }

    [Fact]
    public void Disposed_texture_throws()
    {
        var t = Texture.Create(1, 1);
        t.Dispose();
        Assert.Throws<ObjectDisposedException>(() => t.ReadPixels());
    }

    [Fact]
    public void Frame_read_flushes_pending_drawing_then_reads_the_current_target()
    {
        using var tf = new TestFrame(_fake);
        tf.Frame.DrawRectangle(new Rect(0, 0, 2, 2), Color.Red);
        var dest = new Color[6];
        tf.Frame.ReadPixels(3, 4, 3, 2, dest);
        int draw = _fake.Calls.FindIndex(c => c.StartsWith("Draw"));
        int read = _fake.Calls.FindIndex(c => c.StartsWith("ReadPixels"));
        Assert.True(draw >= 0 && draw < read);
        Assert.Contains("ReadPixels 3,4 3x2", _fake.Calls);
    }

    [Fact]
    public void Frame_read_checks_destination_and_bounds()
    {
        using var tf = new TestFrame(_fake, 10, 10);
        Assert.Throws<ArgumentException>(() => tf.Frame.ReadPixels(0, 0, 3, 3, new Color[8]));
        Assert.Throws<ArgumentOutOfRangeException>(() => tf.Frame.ReadPixels(8, 0, 3, 1, new Color[3]));
        tf.Frame.ReadPixels(0, 0, 0, 3, Span<Color>.Empty);
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("ReadPixels"));
    }

    [Fact]
    public void Frame_read_after_the_frame_ended_throws()
    {
        var tf = new TestFrame(_fake);
        tf.Dispose();
        Assert.Throws<InvalidOperationException>(() => tf.Frame.ReadPixels(0, 0, 1, 1, new Color[1]));
    }

    [Fact]
    public void Reading_a_target_the_frame_is_drawing_to_sees_the_pending_draws()
    {
        using var rt = RenderTarget.Create(8, 8);
        using var tf = new TestFrame(_fake);
        tf.Frame.SetTarget(rt);
        tf.Frame.DrawRectangle(new Rect(0, 0, 2, 2), Color.Red);
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("Draw"));   // still batched
        rt.ReadPixels();
        int draw = _fake.Calls.FindIndex(c => c.StartsWith("Draw"));
        int read = _fake.Calls.FindIndex(c => c.StartsWith("ReadTexturePixels"));
        Assert.True(draw >= 0 && draw < read, "the pending draw must reach the target before it is read");
    }

    [Fact]
    public void Reading_the_texture_of_a_target_the_frame_is_drawing_to_also_flushes()
    {
        using var rt = RenderTarget.Create(8, 8);
        using var tf = new TestFrame(_fake);
        tf.Frame.SetTarget(rt);
        tf.Frame.DrawRectangle(new Rect(0, 0, 2, 2), Color.Red);
        rt.Texture.ReadPixels();
        Assert.Contains(_fake.Calls, c => c.StartsWith("Draw"));
    }

    [Fact]
    public void Reading_a_target_the_frame_has_moved_away_from_does_not_flush_the_frame()
    {
        using var rt = RenderTarget.Create(8, 8);
        using var tf = new TestFrame(_fake);
        tf.Frame.SetTarget(rt);
        tf.Frame.SetTarget(null);
        tf.Frame.DrawRectangle(new Rect(0, 0, 2, 2), Color.Red);   // pending for the window
        rt.ReadPixels();
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("Draw"));
    }

    [Fact]
    public void Reading_a_target_after_its_frame_ended_does_not_touch_the_old_frame()
    {
        using var rt = RenderTarget.Create(8, 8);
        var tf = new TestFrame(_fake);
        tf.Frame.SetTarget(rt);
        tf.Dispose();
        rt.ReadPixels();   // must not throw ObjectDisposed / flush a dead frame
        Assert.Contains(_fake.Calls, c => c.StartsWith("ReadTexturePixels"));
    }

    [Fact]
    public void Set_pixels_flushes_the_frame_drawing_into_the_texture_before_the_upload()
    {
        using var rt = RenderTarget.Create(8, 8);
        using var tf = new TestFrame(_fake);
        tf.Frame.SetTarget(rt);
        tf.Frame.DrawRectangle(new Rect(0, 0, 2, 2), Color.Red);
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("Draw"));   // still batched
        rt.Texture.SetPixels(0, 0, 1, 1, [Color.Blue]);
        int draw = _fake.Calls.FindIndex(c => c.StartsWith("Draw"));
        int update = _fake.Calls.FindIndex(c => c.StartsWith("UpdateTexture"));
        Assert.True(draw >= 0 && draw < update, "the pending draw must reach the target before the upload, or it paints over it");
    }

    [Fact]
    public void Out_of_range_rectangle_throws_out_of_range_even_with_a_short_destination()
    {
        using var t = Texture.Create(4, 2, Eight);
        Assert.Throws<ArgumentOutOfRangeException>(() => t.ReadPixels(3, 0, 5, 2, new Color[1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => t.ReadPixels(-1, 0, 2, 2, new Color[1]));
        using var tf = new TestFrame(_fake, 4, 2);
        Assert.Throws<ArgumentOutOfRangeException>(() => tf.Frame.ReadPixels(3, 0, 5, 2, new Color[1]));
    }
}
