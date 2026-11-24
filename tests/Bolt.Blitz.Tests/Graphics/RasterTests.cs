namespace Bolt.Blitz.Tests.Graphics;

/// <summary>The pixel rules of Plot, Line, Rect, Oval and Viewport as run lists (no window). Source: gxruntime/gxcanvas.cpp
/// (plot, line, rect, oval, setViewport, the static clip). Expected runs are worked out by hand from that source; the same
/// shapes are compared pixel for pixel with Blitz3D 1.98 in Bolt.Blitz.SmokeTests DrawTests.</summary>
public class RasterTests
{
    static readonly DrawArea Big = new(0, 0, new ClipRect(0, 0, 100, 100));

    static List<RasterRect> Runs(Action<List<RasterRect>> draw)
    {
        var runs = new List<RasterRect>();
        draw(runs);
        return runs;
    }

    static RasterRect R(int x, int y, int w = 1, int h = 1) => new(x, y, w, h);

    // ----- Plot -----

    [Fact] public void Plot_adds_the_origin() =>
        Assert.Equal([R(13, 24)], Runs(o => Raster.Plot(3, 4, new DrawArea(10, 20, Big.Viewport), o)));

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(100, 0)]
    [InlineData(0, 100)]
    [InlineData(int.MinValue, int.MaxValue)]
    public void Plot_outside_the_viewport_draws_nothing(int x, int y) =>
        Assert.Empty(Runs(o => Raster.Plot(x, y, Big, o)));

    // ----- Line -----

    [Fact] public void Line_shallow_draws_both_ends_in_horizontal_runs() =>
        Assert.Equal([R(0, 0, 2), R(2, 1, 2)], Runs(o => Raster.Line(0, 0, 3, 1, Big, o)));

    [Fact] public void Line_vertical_is_one_run() =>
        Assert.Equal([R(5, 2, 1, 5)], Runs(o => Raster.Line(5, 2, 5, 6, Big, o)));

    [Fact] public void Line_vertical_upwards_is_the_same_run() =>
        Assert.Equal([R(5, 2, 1, 5)], Runs(o => Raster.Line(5, 6, 5, 2, Big, o)));

    [Fact] public void Line_horizontal_is_one_run() =>
        Assert.Equal([R(1, 3, 4)], Runs(o => Raster.Line(1, 3, 4, 3, Big, o)));

    [Fact] public void Line_reversed_covers_the_same_pixels_when_there_is_no_tie() =>
        Assert.Equal([R(2, 1, 2), R(0, 0, 2)], Runs(o => Raster.Line(3, 1, 0, 0, Big, o)));

    // ddf starts at -ax and the minor axis steps when ddf >= 0: on an exact tie it steps early, from whichever end the
    // line starts, so a reversed line is not the same set of pixels.
    [Fact] public void Line_with_a_tie_steps_early_from_its_start() =>
        Assert.Equal([R(0, 0), R(1, 1, 2)], Runs(o => Raster.Line(0, 0, 2, 1, Big, o)));

    [Fact] public void Line_with_a_tie_reversed_steps_early_from_the_other_end() =>
        Assert.Equal([R(2, 1), R(0, 0, 2)], Runs(o => Raster.Line(2, 1, 0, 0, Big, o)));

    [Fact] public void Line_steep_is_one_pixel_per_row() =>
        Assert.Equal([R(0, 0, 1, 2), R(1, 2, 1, 2)], Runs(o => Raster.Line(0, 0, 1, 3, Big, o)));

    [Fact] public void Line_diagonal_is_one_pixel_per_step() =>
        Assert.Equal([R(3, 0), R(2, 1), R(1, 2)], Runs(o => Raster.Line(3, 0, 1, 2, Big, o)));

    [Fact] public void Line_single_point_is_one_pixel() =>
        Assert.Equal([R(2, 2)], Runs(o => Raster.Line(2, 2, 2, 2, Big, o)));

    [Fact] public void Line_adds_the_origin() =>
        Assert.Equal([R(10, 20, 2), R(12, 21, 2)], Runs(o => Raster.Line(0, 0, 3, 1, new DrawArea(10, 20, Big.Viewport), o)));

    // A zero-length line goes through gxCanvas::setPixel, which adds the origin a second time.
    [Fact] public void Line_of_zero_length_adds_the_origin_twice() =>
        Assert.Equal([R(26, 28)], Runs(o => Raster.Line(20, 20, 20, 20, new DrawArea(3, 4, Big.Viewport), o)));

    // Clipping moves the start to the viewport edge with integer division before stepping: unclipped, (-2,0)-(2,1)
    // would light (0,1); clipped it starts again at (0,0).
    [Fact] public void Line_is_clipped_before_stepping() =>
        Assert.Equal([R(0, 0), R(1, 1, 2)], Runs(o => Raster.Line(-2, 0, 2, 1, Big, o)));

    [Fact] public void Line_crossing_the_viewport_is_clipped_at_both_ends() =>
        Assert.Equal([R(10, 5, 5)], Runs(o => Raster.Line(-50, 5, 50, 5, new DrawArea(0, 0, new ClipRect(10, 0, 15, 10)), o)));

    [Theory]
    [InlineData(-5, -5, -1, -1)]
    [InlineData(100, 0, 200, 50)]
    [InlineData(0, 100, 99, 150)]
    [InlineData(-10, 50, -1, 0)]
    public void Line_wholly_outside_draws_nothing(int x0, int y0, int x1, int y1) =>
        Assert.Empty(Runs(o => Raster.Line(x0, y0, x1, y1, Big, o)));

    [Fact] public void Line_in_an_empty_viewport_draws_nothing() =>
        Assert.Empty(Runs(o => Raster.Line(-5, -5, 5, 5, new DrawArea(0, 0, default), o)));

    [Theory]
    [InlineData(int.MinValue, int.MinValue, int.MaxValue, int.MaxValue)]
    [InlineData(int.MaxValue, 0, int.MinValue, 1)]
    [InlineData(int.MinValue, -1, 0, int.MaxValue)]
    [InlineData(0, int.MinValue, 1, int.MaxValue)]
    [InlineData(int.MaxValue, int.MaxValue, int.MaxValue, int.MinValue)]
    public void Line_with_huge_coordinates_does_not_throw_and_stays_inside(int x0, int y0, int x1, int y1)
    {
        var runs = Runs(o => Raster.Line(x0, y0, x1, y1, Big, o));
        Assert.All(runs, r => Assert.True(r.X >= 0 && r.Y >= 0 && r.X + r.Width <= 100 && r.Y + r.Height <= 100));
    }

    // ----- Rect -----

    [Fact] public void Rect_solid_is_one_fill() =>
        Assert.Equal([R(2, 3, 4, 5)], Runs(o => Raster.Rect(2, 3, 4, 5, true, Big, o)));

    [Fact] public void Rect_solid_is_clipped() =>
        Assert.Equal([R(0, 0, 2, 3)], Runs(o => Raster.Rect(-2, -1, 4, 4, true, Big, o)));

    [Fact] public void Rect_outline_1x1_is_four_fills_of_the_same_pixel() =>
        Assert.Equal([R(0, 0), R(0, 0), R(0, 0), R(0, 0)], Runs(o => Raster.Rect(0, 0, 1, 1, false, Big, o)));

    [Fact] public void Rect_outline_2x2() =>
        Assert.Equal([R(0, 0, 2, 1), R(0, 0, 1, 2), R(1, 0, 1, 2), R(0, 1, 2, 1)], Runs(o => Raster.Rect(0, 0, 2, 2, false, Big, o)));

    [Fact] public void Rect_outline_3x5_is_inside_the_rectangle() =>
        Assert.Equal([R(0, 0, 3, 1), R(0, 0, 1, 5), R(2, 0, 1, 5), R(0, 4, 3, 1)], Runs(o => Raster.Rect(0, 0, 3, 5, false, Big, o)));

    [Fact] public void Rect_outline_is_clipped_side_by_side() =>
        Assert.Equal([R(0, 0, 2, 1), R(1, 0, 1, 3), R(0, 2, 2, 1)], Runs(o => Raster.Rect(-1, 0, 3, 3, false, Big, o)));

    [Theory]
    [InlineData(0, 5)]
    [InlineData(5, 0)]
    [InlineData(-3, 5)]
    [InlineData(5, -3)]
    public void Rect_with_no_area_draws_nothing(int w, int h)
    {
        Assert.Empty(Runs(o => Raster.Rect(10, 10, w, h, true, Big, o)));
        Assert.Empty(Runs(o => Raster.Rect(10, 10, w, h, false, Big, o)));
    }

    // gxCanvas works in 32-bit ints: x+w wraps, the rectangle becomes empty and nothing is drawn.
    [Fact] public void Rect_whose_right_edge_overflows_draws_nothing() =>
        Assert.Empty(Runs(o => Raster.Rect(10, 10, int.MaxValue, 5, true, Big, o)));

    [Fact] public void Rect_adds_the_origin() =>
        Assert.Equal([R(12, 23, 2, 2)], Runs(o => Raster.Rect(2, 3, 2, 2, true, new DrawArea(10, 20, Big.Viewport), o)));

    // ----- Oval -----

    [Fact] public void Oval_1x1_solid_is_one_pixel() =>
        Assert.Equal([R(0, 0)], Runs(o => Raster.Oval(0, 0, 1, 1, true, Big, o)));

    // cx = 1.5, cy = 0.5, rsq 1: rows y = -0.5, 0.5 have half width 0.866, so floor(0.634) .. floor(2.366) = [0,2).
    [Fact] public void Oval_2x2_solid_is_the_whole_square() =>
        Assert.Equal([R(0, 0, 2), R(0, 1, 2)], Runs(o => Raster.Oval(0, 0, 2, 2, true, Big, o)));

    // 5x3: xr 2.5, yr 1.5, ar 5/3, cx 3.0, cy 1.0, rsq 2.25. Rows y = -1, 0, 1: half widths 1.863, 2.5, 1.863.
    [Fact] public void Oval_5x3_solid() =>
        Assert.Equal([R(1, 0, 3), R(0, 1, 5), R(1, 2, 3)], Runs(o => Raster.Oval(0, 0, 5, 3, true, Big, o)));

    // 8x8: cx 4.5, cy 3.5, rsq 16. Rows y = -3.5 .. 3.5: half widths 1.936, 3.122, 3.708, 3.969 (and mirrored).
    [Fact] public void Oval_8x8_solid() =>
        Assert.Equal([R(2, 0, 4), R(1, 1, 6), R(0, 2, 8), R(0, 3, 8), R(0, 4, 8), R(0, 5, 8), R(1, 6, 6), R(2, 7, 4)],
            Runs(o => Raster.Oval(0, 0, 8, 8, true, Big, o)));

    // Outline: from the middle row outwards, each row joins the previous row's ends to its own (at least one pixel).
    [Fact] public void Oval_1x1_outline_is_one_pixel_drawn_twice() =>
        Assert.Equal([R(0, 0), R(0, 0)], Runs(o => Raster.Oval(0, 0, 1, 1, false, Big, o)));

    [Fact] public void Oval_8x8_outline()
    {
        // Top half, rows 0..3 (hh = floor(3.5) = 3), starting from p_xa = p_xb = (int)4.5 = 4; then the bottom half,
        // rows 7..4, starting again from 4.
        Assert.Equal(
        [
            R(2, 0, 2), R(4, 0, 2),     // xa 2, xb 6
            R(1, 1, 1), R(6, 1, 1),     // xa 1, xb 7
            R(0, 2, 1), R(7, 2, 1),     // xa 0, xb 8
            R(0, 3, 1), R(7, 3, 1),     // xa 0, xb 8: empty joins widened to one pixel
            R(2, 7, 2), R(4, 7, 2),
            R(1, 6, 1), R(6, 6, 1),
            R(0, 5, 1), R(7, 5, 1),
            R(0, 4, 1), R(7, 4, 1),
        ], Runs(o => Raster.Oval(0, 0, 8, 8, false, Big, o)));
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(5, 0)]
    [InlineData(-4, 4)]
    [InlineData(4, -4)]
    public void Oval_with_no_area_draws_nothing(int w, int h)
    {
        Assert.Empty(Runs(o => Raster.Oval(10, 10, w, h, true, Big, o)));
        Assert.Empty(Runs(o => Raster.Oval(10, 10, w, h, false, Big, o)));
    }

    [Fact] public void Oval_solid_is_clipped_to_the_viewport() =>
        Assert.All(Runs(o => Raster.Oval(-20, -20, 60, 60, true, new DrawArea(0, 0, new ClipRect(5, 5, 30, 30)), o)),
            r => Assert.True(r.X >= 5 && r.Y >= 5 && r.X + r.Width <= 30 && r.Y + r.Height <= 30 && r.Width > 0));

    [Fact] public void Oval_outline_is_clipped_to_the_viewport() =>
        Assert.All(Runs(o => Raster.Oval(-20, -20, 60, 60, false, new DrawArea(0, 0, new ClipRect(5, 5, 30, 30)), o)),
            r => Assert.True(r.X >= 5 && r.Y >= 5 && r.X + r.Width <= 30 && r.Y + r.Height <= 30 && r.Width > 0));

    [Theory]
    [InlineData(int.MinValue, int.MinValue, int.MaxValue, int.MaxValue)]
    [InlineData(-1000000000, -1000000000, 2000000000, 2000000000)]
    [InlineData(50, 50, 2000000000, 3)]
    public void Huge_ovals_do_not_throw_and_stay_inside(int x, int y, int w, int h)
    {
        foreach (var solid in new[] { true, false })
            Assert.All(Runs(o => Raster.Oval(x, y, w, h, solid, Big, o)),
                r => Assert.True(r.X >= 0 && r.Y >= 0 && r.X + r.Width <= 100 && r.Y + r.Height <= 100));
    }

    // ----- Viewport -----

    [Fact] public void Viewport_inside_the_canvas_is_kept() =>
        Assert.Equal(new ClipRect(10, 20, 40, 60), Raster.Viewport(10, 20, 30, 40, 320, 240));

    [Fact] public void Viewport_partly_outside_is_clipped_to_the_canvas() =>
        Assert.Equal(new ClipRect(0, 200, 30, 240), Raster.Viewport(-10, 200, 40, 100, 320, 240));

    [Theory]
    [InlineData(400, 0, 10, 10)]
    [InlineData(-20, 0, 20, 10)]
    [InlineData(0, 0, 0, 10)]
    [InlineData(0, 0, -5, 10)]
    [InlineData(10, 10, int.MaxValue, 10)]
    public void Viewport_wholly_outside_or_empty_is_empty(int x, int y, int w, int h) =>
        Assert.Equal(new ClipRect(0, 0, 0, 0), Raster.Viewport(x, y, w, h, 320, 240));
}
