using System.Numerics;
using Xunit.Abstractions;

namespace Bolt.SmokeTests;

/// <summary>
/// Multisampled render targets and <see cref="Frame.Blit"/> on the real GPU, read back through plain targets and the
/// window. Opens a window on screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class MultisampleSmokeTests(GpuFixture fixture, ITestOutputHelper output)
{
    private Window w => fixture.Window;

    private static void Gpu(Action test) => GpuThread.Run(test);

    private static void Near(Color expected, Color actual, string where = "")
    {
        bool near = Math.Abs(expected.R - actual.R) <= 2 && Math.Abs(expected.G - actual.G) <= 2
            && Math.Abs(expected.B - actual.B) <= 2 && Math.Abs(expected.A - actual.A) <= 2;
        Assert.True(near, $"Expected {expected} but read {actual}{where}.");
    }

    /// <summary>White triangle with a long diagonal edge on black, drawn into a target with the samples, resolved.</summary>
    private int PixelsBetweenBlackAndWhite(int samples)
    {
        using var ms = RenderTarget.Create(64, 64, false, samples);
        using var plain = RenderTarget.Create(64, 64);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(ms);
        f.Clear(Color.Black);
        f.DrawTriangle(new Vector2(0, 0), new Vector2(64, 0), new Vector2(0, 61), Color.White);
        f.SetTarget(plain);
        f.Blit(ms, new Rect(0, 0, 64, 64), plain, new Rect(0, 0, 64, 64));
        output.WriteLine($"Asked for {samples} samples, got {ms.Samples}.");
        return plain.ReadPixels().Count(p => p.R is > 8 and < 247);
    }

    [Fact] public void A_diagonal_edge_resolved_from_4_samples_has_in_between_pixels_and_from_1_has_none() => Gpu(() => {
        int four = PixelsBetweenBlackAndWhite(4);
        int one = PixelsBetweenBlackAndWhite(1);
        output.WriteLine($"In-between pixels: {four} with 4 samples, {one} with 1.");
        Assert.True(four > 0, "A 4-sample edge should leave pixels between black and white.");
        Assert.Equal(0, one);
    });

    /// <summary>16x16 at (0,0): top 8 rows red, bottom 8 rows green, so a flip would show.</summary>
    private static void DrawRedOverGreen(Frame f)
    {
        f.Clear(Color.Black);
        f.DrawRectangle(new Rect(0, 0, 16, 8), Color.Red);
        f.DrawRectangle(new Rect(0, 8, 16, 8), Color.Green);
    }

    private static Color RedOverGreenAt(int x, int y, int left, int top, Color outside) =>
        x >= left && x < left + 16 && y >= top && y < top + 16 ? (y - top < 8 ? Color.Red : Color.Green) : outside;

    [Fact] public void A_sub_rectangle_lands_at_the_destination_rectangle_upright_and_leaves_the_rest() => Gpu(() => {
        using var source = RenderTarget.Create(32, 32);
        using var dest = RenderTarget.Create(64, 48);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(source); DrawRedOverGreen(f);
        f.SetTarget(dest); f.Clear(Color.Blue);
        f.Blit(source, new Rect(0, 0, 16, 16), dest, new Rect(8, 24, 16, 16));
        var px = dest.ReadPixels();
        for (int y = 0; y < 48; y++)
            for (int x = 0; x < 64; x++)
                Near(RedOverGreenAt(x, y, 8, 24, Color.Blue), px[y * 64 + x], $" at {x},{y}");
    });

    [Fact] public void Seeding_a_multisampled_target_and_resolving_it_back_keeps_the_picture_and_its_position() => Gpu(() => {
        using var source = RenderTarget.Create(48, 48);
        using var ms = RenderTarget.Create(32, 32, true, 4);
        using var dest = RenderTarget.Create(48, 48);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(source); f.Clear(Color.Blue);
        f.DrawRectangle(new Rect(20, 20, 16, 8), Color.Red);
        f.DrawRectangle(new Rect(20, 28, 16, 8), Color.Green);
        f.SetTarget(dest); f.Clear(Color.White);
        // As a camera with antialiasing does: seed from (12,12) 32x32, draw on top, resolve back to the same place.
        f.Blit(source, new Rect(12, 12, 32, 32), ms, new Rect(0, 0, 32, 32));
        f.SetTarget(ms);
        f.DrawRectangle(new Rect(0, 0, 4, 4), Color.Yellow);
        f.SetTarget(dest);
        f.Blit(ms, new Rect(0, 0, 32, 32), dest, new Rect(12, 12, 32, 32));
        var px = dest.ReadPixels();
        for (int y = 0; y < 48; y++)
            for (int x = 0; x < 48; x++)
            {
                Color expected = x < 12 || y < 12 || x >= 44 || y >= 44 ? Color.White
                    : x < 16 && y < 16 ? Color.Yellow
                    : RedOverGreenAt(x, y, 20, 20, Color.Blue);
                Near(expected, px[y * 48 + x], $" at {x},{y}");
            }
    });

    [Fact] public void The_window_seeds_and_receives_a_multisampled_target() => Gpu(() => {
        using var ms = RenderTarget.Create(16, 16, false, 4);
        using var f = w.BeginFrame(Color.Blue);
        DrawRedOverGreen(f);
        f.Blit(null, new Rect(0, 0, 16, 16), ms, new Rect(0, 0, 16, 16));
        f.Clear(Color.Blue);
        f.Blit(ms, new Rect(0, 0, 16, 16), null, new Rect(20, 30, 16, 16));
        var px = new Color[48 * 48];
        f.ReadPixels(0, 0, 48, 48, px);
        for (int y = 0; y < 48; y++)
            for (int x = 0; x < 48; x++)
                Near(RedOverGreenAt(x, y, 20, 30, Color.Blue), px[y * 48 + x], $" at {x},{y}");
    });

    // The window and a plain target in both directions, each with red over green: a flip on the way would show, and the
    // multisampled round trip above could not tell (two flips cancel).
    [Fact] public void A_plain_target_blitted_to_the_window_arrives_the_same_way_up() => Gpu(() => {
        using var source = RenderTarget.Create(16, 16);
        using var f = w.BeginFrame(Color.Blue);
        f.SetTarget(source); DrawRedOverGreen(f);
        f.SetTarget(null);
        f.Blit(source, new Rect(0, 0, 16, 16), null, new Rect(20, 30, 16, 16));
        var px = new Color[48 * 48];
        f.ReadPixels(0, 0, 48, 48, px);
        for (int y = 0; y < 48; y++)
            for (int x = 0; x < 48; x++)
                Near(RedOverGreenAt(x, y, 20, 30, Color.Blue), px[y * 48 + x], $" at {x},{y}");
    });

    [Fact] public void The_window_blitted_to_a_plain_target_arrives_the_same_way_up() => Gpu(() => {
        using var dest = RenderTarget.Create(32, 32);
        using var f = w.BeginFrame(Color.Blue);
        DrawRedOverGreen(f);   // at the window's top-left
        f.SetTarget(dest); f.Clear(Color.White);
        f.Blit(null, new Rect(0, 0, 16, 16), dest, new Rect(8, 12, 16, 16));
        var px = dest.ReadPixels();
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
                Near(RedOverGreenAt(x, y, 8, 12, Color.White), px[y * 32 + x], $" at {x},{y}");
    });

    [Fact] public void Plain_targets_of_different_sizes_stretch_by_nearest_pixel() => Gpu(() => {
        using var source = RenderTarget.Create(2, 2);
        using var dest = RenderTarget.Create(8, 8);
        source.Texture.SetPixels(0, 0, 2, 2, [Color.Red, Color.Green, Color.Blue, Color.White]);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(dest); f.Clear(Color.Black);
        f.Blit(source, new Rect(0, 0, 2, 2), dest, new Rect(0, 0, 4, 4));
        var px = dest.ReadPixels();
        Color[] quadrant = [Color.Red, Color.Green, Color.Blue, Color.White];
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                Near(x < 4 && y < 4 ? quadrant[y / 2 * 2 + x / 2] : Color.Black, px[y * 8 + x], $" at {x},{y}");
    });

    [Fact] public void Drawing_goes_on_into_the_same_target_and_viewport_after_a_blit() => Gpu(() => {
        using var other = RenderTarget.Create(16, 16);
        using var rt = RenderTarget.Create(32, 32);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt); f.Clear(Color.Black);
        f.Viewport = new Rect(16, 16, 16, 16);
        f.Blit(rt, new Rect(0, 0, 16, 16), other, new Rect(0, 0, 16, 16));
        f.DrawRectangle(new Rect(0, 0, 32, 32), Color.Red);   // the whole target, mapped into the viewport
        var px = rt.ReadPixels();
        Near(Color.Red, px[20 * 32 + 20]);
        Near(Color.Black, px[4 * 32 + 4]);
    });

    [Fact] public void Sampling_a_multisampled_target_throws_naming_Blit() => Gpu(() => {
        using var ms = RenderTarget.Create(16, 16, false, 4);
        using var f = w.BeginFrame(Color.Black);
        var e = Assert.Throws<InvalidOperationException>(() => f.DrawTexture(ms.Texture, Vector2.Zero));
        Assert.Contains("Blit", e.Message);
        Assert.Throws<InvalidOperationException>(() => ms.ReadPixels());
    });

    [Fact] public void A_render_target_says_whether_it_has_depth() => Gpu(() => {
        using var plain = RenderTarget.Create(8, 8);
        using var depth = RenderTarget.Create(8, 8, true);
        using var ms = RenderTarget.Create(8, 8, true, 4);
        using var msPlain = RenderTarget.Create(8, 8, false, 4);
        Assert.False(plain.HasDepth);
        Assert.True(depth.HasDepth);
        Assert.True(ms.HasDepth);
        Assert.False(msPlain.HasDepth);
    });
}
