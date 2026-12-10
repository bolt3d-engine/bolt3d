using System.Numerics;
using Bolt.Scene.Loading;

namespace Bolt.Tests.Scene.Loading;

/// <summary>Refining a curved patch's control grid as q3bsprep.cpp's <c>subdivide()</c> and <c>patchFace()</c> do, and
/// the triangles of a refined grid.</summary>
public sealed class BspPatchTests
{
    const float Tolerance = 1e-6f;

    static BspVertex At(float x, float y, float z) =>
        new(new Vector3(x, y, z), Vector3.UnitZ, 255, 255, 255, Vector2.Zero, Vector2.Zero);

    /// <summary>A 3x3 arch: the middle row is raised by 2 and the middle column by 1 (z), x and y are the grid.</summary>
    static BspVertex[] Arch()
    {
        var control = new BspVertex[9];
        for (var j = 0; j < 3; j++)
            for (var i = 0; i < 3; i++)
                control[j * 3 + i] = At(i, j, (i == 1 ? 1 : 0) + (j == 1 ? 2 : 0));
        return control;
    }

    static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t) =>
        (1 - t) * (1 - t) * a + 2 * (1 - t) * t * b + t * t * c;

    /// <summary>The biquadratic bezier surface of a 3x3 control grid at (u along a row, v across rows).</summary>
    static Vector3 Surface(BspVertex[] control, float u, float v)
    {
        var rows = new Vector3[3];
        for (var j = 0; j < 3; j++)
            rows[j] = Bezier(control[j * 3].Position, control[j * 3 + 1].Position, control[j * 3 + 2].Position, u);
        return Bezier(rows[0], rows[1], rows[2], v);
    }

    static void Near(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(expected.X, actual.X, Tolerance);
        Assert.Equal(expected.Y, actual.Y, Tolerance);
        Assert.Equal(expected.Z, actual.Z, Tolerance);
    }

    [Fact]
    public void Refine_level_1_of_a_3x3()
    {
        var control = Arch();

        var grid = BspPatch.Refine(control, 3, 3, 1, out var width, out var height);

        Assert.Equal((5, 5), (width, height));
        Assert.Equal(25, grid.Length);
        Assert.Equal(control[0], grid[0]);
        Assert.Equal(control[2], grid[4]);
        Assert.Equal(control[6], grid[20]);
        Assert.Equal(control[8], grid[24]);
        for (var x = 0; x < 5; x++)
            Near(Bezier(control[0].Position, control[1].Position, control[2].Position, x / 4f), grid[x].Position);
        Near(Surface(control, 0.5f, 0.5f), grid[2 * 5 + 2].Position);
    }

    [Fact]
    public void Colour_rounding_follows_repeated_averaging()
    {
        // Row 0, 255, 0 at level 1 (step 2, five points). Row pass, subdivide(level 1, step 2): point 1 = (0+255+1)/2
        // = 128, point 3 = (255+0+1)/2 = 128, point 2 = (128+128+1)/2 = 128. Then subdivide(level 0, step 1) at 0:
        // t1 = (0+128+1)/2 = 64, t2 = (128+128+1)/2 = 128, point 1 = (64+128+1)/2 = 96; at 2: point 3 = 96 likewise.
        // All rows are the same, so the column pass leaves them.
        byte[] row = [0, 255, 0];
        var control = new BspVertex[9];
        for (var k = 0; k < 9; k++)
        {
            var c = row[k % 3];
            control[k] = At(k % 3, k / 3, 0) with { R = c, G = c, B = c };
        }

        var grid = BspPatch.Refine(control, 3, 3, 1, out _, out _);

        Assert.Equal([0, 96, 128, 96, 0], grid[..5].Select(v => (int)v.R));
        Assert.Equal([0, 96, 128, 96, 0], grid[..5].Select(v => (int)v.G));
        Assert.Equal([0, 96, 128, 96, 0], grid[20..].Select(v => (int)v.B));
    }

    [Fact]
    public void Colour_varying_along_both_axes_takes_rows_then_columns()
    {
        // Control rows 0 and 1 are 0, row 2 is 0, 255, 1; a(p, q) = (p + q + 1) / 2.
        // Row pass (control rows only): grid rows 0 and 2 stay 0. Grid row 4 from (0, 255, 1): level 1 gives point 1
        // = a(0, 255) = 128, point 3 = a(255, 1) = 128, point 2 = a(128, 128) = 128; level 0 at 0 gives point 1 =
        // a(a(0, 128), a(128, 128)) = a(64, 128) = 96, at 2 point 3 = a(a(128, 128), a(128, 1)) = a(128, 65) = 97:
        // 0, 96, 128, 97, 1.
        // Column pass (every column), each (0, 0, v) with v from row 4: p3 = a(0, v), p2 = a(0, p3),
        // p1 = a(0, a(0, p2)), p3 = a(a(p2, p3), a(p3, v)). v = 96: 48, 24, 6, a(36, 72) = 54. v = 128: 64, 32, 8,
        // a(48, 96) = 72. v = 97: 49, 25, a(0, 13) = 7, a(37, 73) = 55. v = 1: 1, 1, 1, a(1, 1) = 1.
        // Columns first would differ: grid row 1 would be refined from (0, 16, 1), giving 9 at its middle, not 8.
        byte[] control = [0, 0, 0, 0, 0, 0, 0, 255, 1];
        var points = new BspVertex[9];
        for (var k = 0; k < 9; k++)
            points[k] = At(k % 3, k / 3, 0) with { R = control[k] };

        var grid = BspPatch.Refine(points, 3, 3, 1, out _, out _);

        int[] expected =
        [
            0, 0, 0, 0, 0,
            0, 6, 8, 7, 1,
            0, 24, 32, 25, 1,
            0, 54, 72, 55, 1,
            0, 96, 128, 97, 1,
        ];
        Assert.Equal(expected, grid.Select(v => (int)v.R));
    }

    [Fact]
    public void Normals_are_averaged_not_normalised()
    {
        Vector3[] row = [Vector3.UnitX, Vector3.UnitY, Vector3.UnitX];
        var control = new BspVertex[9];
        for (var k = 0; k < 9; k++)
            control[k] = At(k % 3, k / 3, 0) with { Normal = row[k % 3] };

        var grid = BspPatch.Refine(control, 3, 3, 1, out _, out _);

        Near(new Vector3(0.5f, 0.5f, 0), grid[2].Normal);
        Assert.True(grid[2].Normal.Length() < 1);
    }

    [Fact]
    public void Uvs_interpolate_both_sets()
    {
        var control = new BspVertex[9];
        for (var k = 0; k < 9; k++)
            control[k] = At(k % 3, k / 3, 0) with
            {
                LightmapUv = new Vector2(k % 3, 0), TextureUv = new Vector2(0, 4 * (k / 3)),
            };

        var grid = BspPatch.Refine(control, 3, 3, 1, out _, out _);

        for (var y = 0; y < 5; y++)
            for (var x = 0; x < 5; x++)
            {
                var v = grid[y * 5 + x];
                Assert.Equal(new Vector2(x / 2f, 0), v.LightmapUv);
                Assert.Equal(new Vector2(0, 2 * y), v.TextureUv);
            }
    }

    [Fact]
    public void Level_0_keeps_the_grid_size_and_moves_middle_points_to_the_curve()
    {
        var control = Arch();

        var grid = BspPatch.Refine(control, 3, 3, 0, out var width, out var height);

        Assert.Equal((3, 3), (width, height));
        Assert.Equal(control[0], grid[0]);
        Assert.Equal(control[8], grid[8]);
        Near(Bezier(control[0].Position, control[1].Position, control[2].Position, 0.5f), grid[1].Position);
        Near(Surface(control, 0.5f, 0.5f), grid[4].Position);
        Assert.NotEqual(control[4].Position, grid[4].Position);
    }

    [Fact]
    public void Triangles_per_cell()
    {
        var triangles = new List<int>();

        BspPatch.AddTriangles(triangles, 10, 3, 2);

        Assert.Equal([10, 13, 11, 14, 11, 13, 11, 14, 12, 15, 12, 14], triangles);
    }

    [Fact]
    public void Five_by_three_control_grid_refines_each_span_pair()
    {
        // row j: x = 0..4, z rises at the odd columns so each span pair is its own curve
        var control = new BspVertex[15];
        for (var j = 0; j < 3; j++)
            for (var i = 0; i < 5; i++)
                control[j * 5 + i] = At(i, j, i % 2 == 1 ? 2 : 0);

        var grid = BspPatch.Refine(control, 5, 3, 1, out var width, out var height);

        Assert.Equal((9, 5), (width, height));
        Assert.Equal(45, grid.Length);
        Near(Bezier(control[0].Position, control[1].Position, control[2].Position, 0.5f), grid[2].Position);
        Assert.Equal(control[2].Position, grid[4].Position);
        Near(Bezier(control[2].Position, control[3].Position, control[4].Position, 0.5f), grid[6].Position);
        Assert.Equal(control[14].Position, grid[44].Position);
    }
}
