namespace Bolt.Blitz.Tests.Graphics;

/// <summary>gxCanvas::collide and rect_collide ported word for word: masks from pictures ('#' solid, '.' the mask colour),
/// hand-made cases, and every offset of wide random masks against a pixel-by-pixel reference. The same cases run on
/// Blitz3D 1.98 in Bolt.Blitz.SmokeTests PixelTests (collide).</summary>
public class CollisionTests
{
    static readonly Color Solid = new(200, 10, 10, 255);
    static readonly Color Clear = new(0, 0, 0, 255);

    static CollisionMask Mask(params string[] rows)
    {
        int w = rows[0].Length, h = rows.Length;
        var pixels = new Color[w * h];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                pixels[y * w + x] = rows[y][x] == '#' ? Solid : Clear;
        return CollisionMask.Build(pixels, w, h, 0);
    }

    // Two 3x3 L-shapes: "#.." "#.." "###" and its point mirror "###" "..#" "..#".
    static readonly CollisionMask L = Mask("#..", "#..", "###");
    static readonly CollisionMask J = Mask("###", "..#", "..#");

    static bool Collide(CollisionMask a, int x1, int y1, CollisionMask b, int x2, int y2, int hx1 = 0, int hy1 = 0,
        int hx2 = 0, int hy2 = 0) => Collision.Images(a, x1, y1, hx1, hy1, b, x2, y2, hx2, hy2);

    [Fact] public void L_shapes_whose_boxes_overlap_but_pixels_do_not_do_not_collide() =>
        // J at (1,-1): its pixels (1..3,-1), (3,0), (3,1); L's are (0,0..2), (1..2,2). Boxes overlap in (1..2, 0..1).
        Assert.False(Collide(L, 0, 0, J, 1, -1));

    [Fact] public void L_shapes_sharing_one_pixel_collide() =>
        // J at (0,0): pixel (0,0) is in both.
        Assert.True(Collide(L, 0, 0, J, 0, 0));

    [Fact] public void Boxes_that_only_touch_do_not_collide()
    {
        var full = Mask("##", "##");
        Assert.False(Collide(full, 0, 0, full, 2, 0));
        Assert.False(Collide(full, 0, 0, full, 0, -2));
        Assert.True(Collide(full, 0, 0, full, 1, 1));
    }

    [Fact] public void Fully_transparent_frames_never_collide()
    {
        var none = Mask("...", "...");
        var full = Mask("###", "###");
        Assert.False(Collide(none, 0, 0, full, 1, 0));
        Assert.False(Collide(full, 0, 0, none, 0, 0));
    }

    [Fact] public void Handles_are_subtracted_from_both_positions()
    {
        // L drawn at (5,5) with handle (5,5) is at (0,0): same as the sharing case.
        Assert.True(Collide(L, 5, 5, J, 0, 0, hx1: 5, hy1: 5));
        Assert.False(Collide(L, 5, 5, J, 1, -1, hx1: 5, hy1: 5));
        Assert.False(Collide(L, 0, 0, J, 3, 1, hx2: 2, hy2: 2));
    }

    [Fact] public void The_mask_colour_decides_what_is_solid_by_rgb_only()
    {
        var pixels = new[] { new Color(1, 2, 3, 0), new Color(1, 2, 3, 255), new Color(1, 2, 4, 255) };
        var m = CollisionMask.Build(pixels, 3, 1, unchecked((int)0xFF010203));   // alpha bits of the mask colour do not count
        Assert.Equal(0x20000000u, m.Bits[0]);
        Assert.Equal(2, m.Pitch);
    }

    static CollisionMask Random(Random rnd, int w, int h, double density, out bool[,] solid)
    {
        solid = new bool[w, h];
        var pixels = new Color[w * h];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                solid[x, y] = rnd.NextDouble() < density;
                pixels[y * w + x] = solid[x, y] ? Solid : Clear;
            }
        return CollisionMask.Build(pixels, w, h, 0);
    }

    [Fact] public void Wide_masks_at_every_offset_agree_with_a_pixel_by_pixel_test()
    {
        var rnd = new Random(7);
        var a = Random(rnd, 70, 9, 0.04, out var sa);
        var b = Random(rnd, 37, 6, 0.05, out var sb);
        int hits = 0, misses = 0;
        for (var dy = -7; dy <= 10; dy++)
            for (var dx = -40; dx <= 72; dx++)
            {
                var expected = false;
                for (var y = 0; y < 6 && !expected; y++)
                    for (var x = 0; x < 37 && !expected; x++)
                    {
                        int ax = dx + x, ay = dy + y;
                        expected = sb[x, y] && ax >= 0 && ax < 70 && ay >= 0 && ay < 9 && sa[ax, ay];
                    }
                Assert.True(expected == Collide(a, 0, 0, b, dx, dy), $"offset {dx},{dy}");
                Assert.True(expected == Collide(b, dx, dy, a, 0, 0), $"swapped {dx},{dy}");
                if (expected) hits++; else misses++;
            }
        Assert.True(hits > 100 && misses > 100);
    }

    [Fact] public void Rectangles_at_every_offset_agree_with_a_pixel_by_pixel_test()
    {
        var rnd = new Random(11);
        var a = Random(rnd, 70, 5, 0.03, out var sa);
        int hits = 0, misses = 0;
        for (var rx = -3; rx <= 72; rx++)
            foreach (var rw in new[] { 1, 2, 5, 31, 32, 33, 64, 100 })
                foreach (var (ry, rh) in new[] { (0, 5), (1, 1), (-2, 4), (4, 3) })
                {
                    var expected = false;
                    for (var y = Math.Max(0, ry); y < Math.Min(5, ry + rh); y++)
                        for (var x = Math.Max(0, rx); x < Math.Min(70, rx + rw); x++)
                            expected |= sa[x, y];
                    Assert.True(expected == Collision.Rect(a, 0, 0, 0, 0, rx, ry, rw, rh), $"rect {rx},{ry},{rw},{rh}");
                    if (expected) hits++; else misses++;
                }
        Assert.True(hits > 100 && misses > 100);
    }

    [Fact] public void A_rect_test_subtracts_the_handle_and_is_half_open()
    {
        Assert.True(Collision.Rect(L, 10, 10, 10, 10, 0, 2, 1, 1));    // L's (0,2)
        Assert.False(Collision.Rect(L, 0, 0, 0, 0, 1, 0, 2, 2));       // the empty corner
        Assert.False(Collision.Rect(L, 0, 0, 0, 0, 3, 0, 5, 5));       // touching on the right
        Assert.False(Collision.Rect(L, 0, 0, 0, 0, 0, 0, 0, 3));       // zero width at the left edge: the box test
    }

    [Theory]
    [InlineData(int.MaxValue, int.MaxValue, int.MinValue, int.MinValue)]
    [InlineData(int.MinValue, 0, int.MaxValue, 0)]
    [InlineData(int.MaxValue - 1, int.MaxValue - 1, -1, -1)]
    public void Wrapped_positions_answer_without_reading_outside_the_masks(int x1, int y1, int x2, int y2)
    {
        var full = Mask("###", "###");
        _ = Collide(full, x1, y1, full, x2, y2);
        _ = Collision.Rect(full, x1, y1, 0, 0, x2, y2, int.MaxValue, int.MaxValue);
        _ = Collision.Rect(full, 0, 0, 0, 0, -5, -5, int.MaxValue, int.MaxValue);
        Assert.True(Collision.Rect(full, 0, 0, 0, 0, -5, -5, 100, 100));
    }
}
