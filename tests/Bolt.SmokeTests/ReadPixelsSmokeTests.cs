namespace Bolt.SmokeTests;

/// <summary>Reads pixels back through a real window and GPU. Opens windows on screen.</summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class ReadPixelsSmokeTests(GpuFixture fixture)
{
    private Window w => fixture.Window;

    private static void Gpu(Action test) => GpuThread.Run(test);

    private static void Near(Color expected, Color actual, string where)
    {
        bool near = Math.Abs(expected.R - actual.R) <= 2 && Math.Abs(expected.G - actual.G) <= 2
            && Math.Abs(expected.B - actual.B) <= 2 && Math.Abs(expected.A - actual.A) <= 2;
        Assert.True(near, $"At {where}: expected {expected} but read {actual}.");
    }

    private static Color At(Color[] pixels, int width, int x, int y) => pixels[y * width + x];

    /// <summary>Red 64x64 with a blue 10x10 rectangle at (5,7): blue covers x 5..14, y 7..16.</summary>
    private static void CheckRedWithBlueRectangle(Color[] pixels)
    {
        Assert.Equal(64 * 64, pixels.Length);
        Near(Color.Blue, At(pixels, 64, 5, 7), "(5,7)");
        Near(Color.Blue, At(pixels, 64, 14, 16), "(14,16)");
        Near(Color.Red, At(pixels, 64, 4, 7), "(4,7)");
        Near(Color.Red, At(pixels, 64, 15, 17), "(15,17)");
        Near(Color.Red, At(pixels, 64, 5, 6), "(5,6)");
        Near(Color.Red, At(pixels, 64, 63, 63), "(63,63)");
        Assert.Equal(100, pixels.Count(p => p.B > 200 && p.R < 50));
    }

    [Fact]
    public void The_gpu_reports_its_texture_size_limit_and_larger_textures_are_refused() => Gpu(() =>
    {
        _ = w;
        var max = Texture.MaxSize;
        Assert.InRange(max, 2048, 1 << 20);
        Assert.Throws<ArgumentOutOfRangeException>(() => Texture.Create(max + 1, 1));
    });

    [Fact]
    public void Render_target_read_is_upright() => Gpu(() =>
    {
        using var rt = RenderTarget.Create(64, 64);
        using (var f = w.BeginFrame(Color.Black))
        {
            f.SetTarget(rt);
            f.Clear(Color.Red);
            f.DrawRectangle(new Rect(5, 7, 10, 10), Color.Blue);
        }
        CheckRedWithBlueRectangle(rt.ReadPixels());
        CheckRedWithBlueRectangle(rt.Texture.ReadPixels());
    });

    [Fact]
    public void Sub_rectangle_of_a_render_target_is_top_row_first() => Gpu(() =>
    {
        using var rt = RenderTarget.Create(64, 64);
        using (var f = w.BeginFrame(Color.Black))
        {
            f.SetTarget(rt);
            f.Clear(Color.Red);
            f.DrawRectangle(new Rect(5, 7, 10, 10), Color.Blue);
        }
        var dest = new Color[4 * 3];
        rt.ReadPixels(3, 6, 4, 3, dest);   // columns 3..6, rows 6..8: blue from x = 5 and from y = 7
        for (int y = 0; y < 3; y++)
            for (int x = 0; x < 4; x++)
                Near(x >= 2 && y >= 1 ? Color.Blue : Color.Red, dest[y * 4 + x], $"({3 + x},{6 + y})");
    });

    [Fact]
    public void Plain_texture_read_returns_what_it_was_created_with() => Gpu(() =>
    {
        Color[] pixels = [Color.Red, Color.Green, Color.Blue, Color.White, Color.Yellow, Color.Magenta];
        using var t = Texture.Create(3, 2, pixels);
        Assert.False(t.IsBottomUp);
        Assert.Equal(pixels, t.ReadPixels());
        var dest = new Color[2];
        t.ReadPixels(1, 1, 2, 1, dest);
        Assert.Equal([Color.Yellow, Color.Magenta], dest);
    });

    [Fact]
    public void Frame_read_sees_batched_drawing_without_ending_the_frame() => Gpu(() =>
    {
        using var rt = RenderTarget.Create(64, 64);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Red);
        f.DrawRectangle(new Rect(5, 7, 10, 10), Color.Blue);   // still batched
        var pixels = new Color[64 * 64];
        f.ReadPixels(0, 0, 64, 64, pixels);
        CheckRedWithBlueRectangle(pixels);
        f.DrawRectangle(new Rect(40, 40, 4, 4), Color.Green);  // the frame still works afterwards
        f.ReadPixels(40, 40, 1, 1, pixels);
        Near(Color.Green, pixels[0], "(40,40)");
    });

    [Fact]
    public void Render_target_read_flushes_the_frame_drawing_into_it() => Gpu(() =>
    {
        using var rt = RenderTarget.Create(64, 64);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Red);
        f.DrawRectangle(new Rect(5, 7, 10, 10), Color.Blue);   // still batched
        CheckRedWithBlueRectangle(rt.ReadPixels());
    });

    [Fact]
    public void Reading_then_drawing_elsewhere_then_reading_again_keeps_both_rectangles() => Gpu(() =>
    {
        using var rt = RenderTarget.Create(64, 64);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Red);
        f.DrawRectangle(new Rect(5, 7, 10, 10), Color.Blue);
        CheckRedWithBlueRectangle(rt.ReadPixels());
        f.DrawRectangle(new Rect(30, 40, 8, 8), Color.Green);
        var pixels = rt.ReadPixels();
        Near(Color.Blue, At(pixels, 64, 5, 7), "(5,7)");
        Near(Color.Blue, At(pixels, 64, 14, 16), "(14,16)");
        Near(Color.Green, At(pixels, 64, 30, 40), "(30,40)");
        Near(Color.Green, At(pixels, 64, 37, 47), "(37,47)");
        Near(Color.Red, At(pixels, 64, 29, 40), "(29,40)");
        Near(Color.Red, At(pixels, 64, 38, 48), "(38,48)");
    });

    [Fact]
    public void Reading_a_texture_does_not_disturb_the_target_being_drawn_to() => Gpu(() =>
    {
        using var other = RenderTarget.Create(16, 16);
        using var rt = RenderTarget.Create(64, 64);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(other);
        f.Clear(Color.Cyan);
        f.SetTarget(rt);
        f.Clear(Color.Red);
        other.ReadPixels();                                      // reads another target while rt is bound
        f.DrawRectangle(new Rect(5, 7, 10, 10), Color.Blue);     // must still land in rt
        CheckRedWithBlueRectangle(rt.ReadPixels());
        f.SetTarget(null);
        f.Clear(Color.Magenta);
        rt.ReadPixels();                                         // and the window is still the target afterwards
        var window = new Color[1];
        f.ReadPixels(0, 0, 1, 1, window);
        Near(Color.Magenta, window[0], "window (0,0)");
    });

    [Fact]
    public void Window_back_buffer_can_be_read_after_a_clear() => Gpu(() =>
    {
        using var f = w.BeginFrame(new Color(10, 20, 30));
        var pixels = new Color[3 * 2];
        f.ReadPixels(0, 0, 3, 2, pixels);
        foreach (var p in pixels) Near(new Color(10, 20, 30), p, "window");
        f.DrawRectangle(new Rect(0, 0, 1, 1), Color.Red);
        f.ReadPixels(0, 0, 2, 2, pixels);
        Near(Color.Red, pixels[0], "(0,0)");
        Near(new Color(10, 20, 30), pixels[1], "(1,0)");
        Near(new Color(10, 20, 30), pixels[2], "(0,1)");
    });
}
