using Bolt.Scene.Geom;
using Bolt.Scene.Loading;

namespace Bolt.Tests.Scene.Loading;

/// <summary>The polygon geometry of the <c>.obj</c> loader: Newell's normal and ear clipping (<see cref="ObjPolygon"/>).</summary>
public sealed class ObjPolygonTests
{
    static BVector P(float x, float y, float z = 0) => new(x, y, z);

    static List<(int A, int B, int C)> Cut(BVector[] corners)
    {
        var into = new List<(int A, int B, int C)>();
        ObjPolygon.Triangulate(corners, into);
        return into;
    }

    static float Area(BVector[] corners, (int A, int B, int C) t) =>
        (corners[t.B] - corners[t.A]).Cross(corners[t.C] - corners[t.A]).Length() / 2;

    static float TotalArea(BVector[] corners, List<(int A, int B, int C)> triangles) => triangles.Sum(t => Area(corners, t));

    /// <summary>An L-shaped hexagon of area 3 (counter-clockwise seen from +Z), as 3D points through a mapping. It
    /// starts at the corner of the arm's end, so that a fan from the first corner would cover the notch.</summary>
    static BVector[] L(Func<float, float, BVector> place) =>
        [place(2, 1), place(1, 1), place(1, 2), place(0, 2), place(0, 0), place(2, 0)];

    static bool InsideL(float x, float y) => x is > 0 and < 2 && y is > 0 and < 2 && !(x >= 1 && y >= 1);

    [Fact]
    public void A_triangle_is_itself()
    {
        Assert.Equal([(0, 1, 2)], Cut([P(0, 0), P(1, 0), P(0, 1)]));
    }

    [Fact]
    public void A_convex_quad_gives_two_triangles_covering_its_area()
    {
        var quad = new[] { P(0, 0), P(3, 0), P(3, 2), P(0, 2) };
        var triangles = Cut(quad);
        Assert.Equal(2, triangles.Count);
        Assert.Equal(6f, TotalArea(quad, triangles), 5);
    }

    [Fact]
    public void A_concave_L_hexagon_is_cut_inside_its_outline()
    {
        var l = L((x, y) => P(x, y));
        var triangles = Cut(l);
        Assert.Equal(4, triangles.Count);
        Assert.Equal(3f, TotalArea(l, triangles), 5);
        foreach (var (a, b, c) in triangles)
        {
            var centroid = (l[a] + l[b] + l[c]) / 3;
            Assert.True(InsideL(centroid.X, centroid.Y), $"a triangle lies outside the L: {centroid}");
        }
    }

    [Fact]
    public void A_polygon_in_any_plane_is_cut_the_same()
    {
        var xz = L((x, y) => P(x, 0, y));
        var yz = L((x, y) => P(0, y, x));
        var tilted = L((x, y) => P(x, y * 0.6f, y * 0.8f));
        foreach (var l in new[] { xz, yz, tilted })
        {
            var triangles = Cut(l);
            Assert.Equal(4, triangles.Count);
            Assert.Equal(3f, TotalArea(l, triangles), 4);
        }
    }

    [Fact]
    public void Corners_on_a_line_give_no_triangle()
    {
        Assert.Empty(Cut([P(0, 0), P(1, 1), P(2, 2), P(3, 3)]));
        Assert.Empty(Cut([P(0, 0), P(1, 1), P(2, 2)]));
    }

    [Fact]
    public void A_polygon_over_the_cap_is_cut_as_a_fan()
    {
        var n = ObjPolygon.MaxEarClipCorners + 1;
        var circle = Enumerable.Range(0, n).Select(k => P(MathF.Cos(2 * MathF.PI * k / n), MathF.Sin(2 * MathF.PI * k / n))).ToArray();
        var triangles = Cut(circle);
        Assert.Equal(n - 2, triangles.Count);
        Assert.All(triangles, t => Assert.Equal(0, t.A));
    }

    [Fact]
    public void A_self_crossing_outline_falls_back_to_a_fan_quickly()
    {
        var bowTie = new[] { P(0, 0), P(1, 1), P(1, 0), P(0, 1) };
        // a pentagram drawn as one outline, and a 1,000-corner star of two interleaved rings (ear clipping cannot finish)
        var star = Enumerable.Range(0, 5).Select(k => 2 * k % 5).Select(k => P(MathF.Cos(2 * MathF.PI * k / 5), MathF.Sin(2 * MathF.PI * k / 5))).ToArray();
        var many = Enumerable.Range(0, 1000).Select(k => k % 2 == 0 ? P(k, 0) : P(k - 1, 1)).ToArray();
        var timer = System.Diagnostics.Stopwatch.StartNew();
        foreach (var outline in new[] { bowTie, star, many })
        {
            var triangles = Cut(outline);
            Assert.Equal(outline.Length - 2, triangles.Count);
            // the bow-tie's outline cancels itself and the zig-zag has no ear, so both are the fan from corner 0; ear
            // clipping does cut the pentagram, whatever the triangles it makes
            if (outline != star) Assert.All(triangles, t => Assert.Equal(0, t.A));
        }
        Assert.True(timer.Elapsed < NoHang, $"took {timer.ElapsedMilliseconds} ms");
    }

    /// <summary>The time a cut may take: the limit catches a hang or quadratic work, not speed, so a slow test node does
    /// not trip it.</summary>
    static readonly TimeSpan NoHang = TimeSpan.FromSeconds(10);

    [Fact]
    public void A_small_model_keeps_its_triangles()
    {
        var quad = new[] { P(0, 0), P(0.001f, 0), P(0.001f, 0.001f), P(0, 0.001f) };
        var triangles = Cut(quad);
        Assert.Equal(2, triangles.Count);
        Assert.Equal(1e-6f, TotalArea(quad, triangles), 9);
        var l = L((x, y) => P(x * 0.001f, y * 0.001f));
        triangles = Cut(l);
        Assert.Equal(4, triangles.Count);
        Assert.Equal(3e-6f, TotalArea(l, triangles), 9);
    }

    [Fact]
    public void A_triangle_without_area_is_dropped_at_any_size()
    {
        Assert.Empty(Cut([P(0, 0), P(1000, 1000), P(2000, 2000)]));
        Assert.Empty(Cut([P(0, 0), P(0.001f, 0.001f), P(0.002f, 0.002f)]));
        Assert.Empty(Cut([P(5, 5), P(5, 5), P(5, 5)]));
    }

    [Fact]
    public void Triangles_keep_the_polygon_winding()
    {
        foreach (var l in new[] { L((x, y) => P(x, y)), L((x, y) => P(y, x)), L((x, y) => P(x, 0, y)), L((x, y) => P(x, y * 0.6f, y * 0.8f)) })
        {
            var normal = ObjPolygon.Normal(l);
            foreach (var (a, b, c) in Cut(l))
                Assert.True((l[b] - l[a]).Cross(l[c] - l[a]).Dot(normal) > 0);
        }
    }

    [Fact]
    public void The_normal_of_a_triangle_is_its_cross_product()
    {
        BVector[] t = [P(0, 0, 1), P(2, 0, 1), P(0, 3, 2)];
        var expected = (t[1] - t[0]).Cross(t[2] - t[0]);
        Assert.True(ObjPolygon.Normal(t).EpsilonEquals(expected), ObjPolygon.Normal(t).ToString());
    }
}
