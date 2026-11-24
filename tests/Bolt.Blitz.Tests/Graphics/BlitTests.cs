namespace Bolt.Blitz.Tests.Graphics;

/// <summary>Where image drawing lands: gxCanvas::blit's two clips (the destination viewport, then the source's size) and
/// the tile positions of bbgraphics.cpp tile(). Worked out by hand from that source; the same cases are compared pixel for
/// pixel with Blitz3D 1.98 in Bolt.Blitz.SmokeTests ImageTests.</summary>
public class BlitTests
{
    static readonly DrawArea Screen = new(0, 0, new ClipRect(0, 0, 100, 80));

    static BlitRects? Blit(int x, int y, int sx, int sy, int w, int h, DrawArea area, int hx = 0, int hy = 0,
        int srcW = 10, int srcH = 8) =>
        Raster.Blit(x, y, sx, sy, w, h, area, hx, hy, srcW, srcH, out var r) ? r : null;

    static BlitRects R(int dx, int dy, int sx, int sy, int w, int h) => new(new(dx, dy, w, h), new(sx, sy, w, h));

    [Fact] public void A_whole_frame_inside_the_viewport_is_copied_as_is() =>
        Assert.Equal(R(5, 6, 0, 0, 10, 8), Blit(5, 6, 0, 0, 10, 8, Screen));

    [Fact] public void Origin_is_added_and_the_handle_subtracted() =>
        Assert.Equal(R(5 + 20 - 3, 6 + 30 - 4, 0, 0, 10, 8), Blit(5, 6, 0, 0, 10, 8, new DrawArea(20, 30, Screen.Viewport), 3, 4));

    [Fact] public void The_viewport_cuts_the_destination_and_moves_the_source_with_it() =>
        Assert.Equal(R(10, 20, 3, 2, 7, 5), Blit(7, 18, 0, 0, 10, 8, new DrawArea(0, 0, new ClipRect(10, 20, 50, 25))));

    [Fact] public void Cut_on_the_right_and_bottom_keeps_the_source_origin() =>
        Assert.Equal(R(95, 76, 0, 0, 5, 4), Blit(95, 76, 0, 0, 10, 8, Screen));

    [Fact] public void A_source_rectangle_partly_outside_the_frame_is_cut_and_the_destination_moves_with_it() =>
        Assert.Equal(R(12, 21, 0, 0, 3, 5), Blit(10, 20, -2, -1, 5, 6, Screen));

    [Fact] public void A_source_rectangle_past_the_frames_right_and_bottom_is_cut() =>
        Assert.Equal(R(10, 20, 8, 6, 2, 2), Blit(10, 20, 8, 6, 5, 5, Screen));

    [Theory]
    [InlineData(100, 0)]
    [InlineData(-10, 0)]
    [InlineData(0, 80)]
    [InlineData(0, -8)]
    public void Wholly_outside_the_viewport_draws_nothing(int x, int y) => Assert.Null(Blit(x, y, 0, 0, 10, 8, Screen));

    [Theory]
    [InlineData(10, 0, 5, 5)]
    [InlineData(0, 8, 5, 5)]
    [InlineData(-5, 0, 5, 5)]
    [InlineData(0, 0, 0, 5)]
    [InlineData(0, 0, 5, -1)]
    public void A_source_rectangle_outside_the_frame_or_empty_draws_nothing(int sx, int sy, int w, int h) =>
        Assert.Null(Blit(10, 10, sx, sy, w, h, Screen));

    [Fact] public void An_empty_viewport_draws_nothing() =>
        Assert.Null(Blit(0, 0, 0, 0, 10, 8, new DrawArea(0, 0, default)));

    [Theory]
    [InlineData(int.MaxValue, 0)]
    [InlineData(int.MinValue, int.MinValue)]
    [InlineData(int.MaxValue - 3, int.MaxValue - 3)]
    public void Huge_positions_wrap_like_the_source_and_draw_nothing_when_the_rectangle_wraps(int x, int y) =>
        // x + 5 - 7 wraps or x + 10 wraps: the C++ rectangle has right <= left, and clip() rejects it.
        Assert.Null(Blit(x, y, 0, 0, 10, 8, new DrawArea(5, 5, Screen.Viewport), 7, 7));

    [Fact] public void A_position_that_wraps_back_onto_the_screen_is_drawn_there() =>
        // int.MaxValue + int.MaxValue = -2 in 32 bits: the frame lands 2 pixels left of the edge, as in the C++.
        Assert.Equal(R(0, 0, 2, 0, 8, 8), Blit(int.MaxValue, 0, 0, 0, 10, 8, new DrawArea(int.MaxValue, 0, Screen.Viewport)));

    /// <summary>DrawImageRect with extreme positions, source rectangles and sizes against a viewport whose left is not 0:
    /// whatever the wrapped arithmetic does, a blit that is drawn lies inside the viewport and the frame, with equal sizes.</summary>
    [Fact] public void Extreme_rect_blits_never_leave_the_viewport_or_the_frame()
    {
        int[] v = [int.MinValue, int.MinValue + 5, -100000, -1, 0, 1, 3, 25, 35, 100000, int.MaxValue - 5, int.MaxValue];
        var area = new DrawArea(0, 0, new ClipRect(30, 10, 100, 80));
        int drawn = 0, refused = 0;
        foreach (var x in v)
        foreach (var sx in v)
        foreach (var w in v)
        foreach (var h in new[] { 4, int.MaxValue })
        {
            var r = Blit(x, 20, sx, 0, w, h, area, srcW: 10, srcH: 8);
            if (r is not { } b)
            {
                refused++;
                continue;
            }
            drawn++;
            Assert.True(b.Dest.X >= 30 && b.Dest.Y >= 10 && (long)b.Dest.X + b.Dest.Width <= 100 && (long)b.Dest.Y + b.Dest.Height <= 80, $"dest {b}");
            Assert.True(b.Source.X >= 0 && b.Source.Y >= 0 && (long)b.Source.X + b.Source.Width <= 10 && (long)b.Source.Y + b.Source.Height <= 8, $"source {b}");
            Assert.True(b.Dest.Width == b.Source.Width && b.Dest.Height == b.Source.Height && b.Dest.Width > 0 && b.Dest.Height > 0);
        }
        Assert.True(drawn > 0 && refused > 0, $"{drawn} drawn, {refused} refused");
    }

    // ----- tile -----

    static List<(int X, int Y)> Tiles(int x, int y, DrawArea area, int hx, int hy, int w, int h)
    {
        var list = new List<(int, int)>();
        Raster.Tile(x, y, area, hx, hy, w, h, list);
        return list;
    }

    [Fact] public void Tile_with_no_offset_starts_one_tile_before_the_viewport()
    {
        // dx = 0 + 0 (x = 0, so x % w = 0); positions x+dx for x = -w, 0, w, ... < vp width.
        var tiles = Tiles(0, 0, new DrawArea(0, 0, new ClipRect(0, 0, 25, 10)), 0, 0, 10, 8);
        Assert.Equal([(-10, -8), (0, -8), (10, -8), (20, -8), (-10, 0), (0, 0), (10, 0), (20, 0), (-10, 8), (0, 8), (10, 8), (20, 8)], tiles);
    }

    [Fact] public void Tile_offsets_take_a_positive_modulo()
    {
        // x = 5: dx = 0 + 5 % 10 = 5; x = -3: dx = 10 - 3 % 10 = 7; y = 12: dy = 12 % 8 = 4.
        Assert.Equal((-5, -4), Tiles(5, 12, new DrawArea(0, 0, new ClipRect(0, 0, 10, 8)), 0, 0, 10, 8)[0]);
        Assert.Equal((-3, -8 + 8), Tiles(-3, -8, new DrawArea(0, 0, new ClipRect(0, 0, 10, 8)), 0, 0, 10, 8)[0]);
    }

    [Fact] public void Tile_follows_the_viewport_origin_and_handle()
    {
        // dx = vp_x - ox + hx = 20 - 4 + 2 = 18, then x -= dx: x = -18 -> dx += 10 - 18 % 10 = 2 -> 20.
        var first = Tiles(0, 0, new DrawArea(4, 0, new ClipRect(20, 0, 60, 8)), 2, 0, 10, 8)[0];
        Assert.Equal(-10 + 20, first.X);
    }
}
