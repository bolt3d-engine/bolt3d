using System.Globalization;
using System.Numerics;
using Bolt.Scene;

namespace Bolt.Tests.Scene;

/// <summary>
/// <see cref="Surface"/>, <see cref="Model"/>, <see cref="MeshOps"/>, <see cref="Brush"/> and
/// <see cref="WorldTexture"/> against real Blitz3D. Every printed value below is what a Blitz program printed,
/// confirmed on Blitz3D 1.98 (tools/BlitzOracle, 2026-11-26); each test repeats the program's steps with the engine
/// API, quoting the Blitz lines. Comparison as in EntityTests: 6 significant digits, a printed 0.0 demands exactly
/// zero, NaN must be NaN.
/// </summary>
public class ModelTests
{
    // ---------------------------------------------------------------- comparison helpers

    /// <remarks>A value written <c>~v</c> is a known x87 difference (see EntityTests): real Blitz3D printed v, our
    /// single-precision port differs in the last bits; checked to 4 significant digits until W6 settles it.</remarks>
    static string? Mismatch(string expected, float actual, string what)
    {
        var loose = expected.StartsWith('~');
        var e = float.Parse(loose ? expected[1..] : expected, NumberStyles.Float, CultureInfo.InvariantCulture);
        bool ok = loose ? MathF.Abs(actual - e) <= 1e-4f * MathF.Max(1, MathF.Abs(e))
            : e == 0 ? actual == 0 : Sig6(e) == Sig6(actual);
        return ok ? null : $"{what}: expected {expected}, got {actual:R}";
    }

    static string Sig6(float v) => v.ToString("E5", CultureInfo.InvariantCulture);

    static void AssertPrinted(string expected, string what, params float[] actual)
    {
        var parts = expected.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(parts.Length, actual.Length);
        var bad = parts.Select((p, n) => Mismatch(p, actual[n], $"{what}[{n}]")).OfType<string>().ToList();
        Assert.True(bad.Count == 0, string.Join("; ", bad));
    }

    /// <summary>One line of the Blitz <c>VShow</c>: "C x y z N nx ny nz K r g b a T u0 v0 w0 u1 v1 w1".</summary>
    static void AssertVertex(string printed, Surface s, int i)
    {
        var c = s.GetCoords(i);
        var n = s.GetNormal(i);
        var t0 = s.GetTexCoords(i, 0);
        var t1 = s.GetTexCoords(i, 1);
        var values = printed.Replace("C ", "").Replace("N ", "").Replace("K ", "").Replace("T ", "");
        AssertPrinted(values, $"vertex {i}", c.X, c.Y, c.Z, n.X, n.Y, n.Z,
            s.GetRed(i), s.GetGreen(i), s.GetBlue(i), s.GetAlpha(i),
            t0.X, t0.Y, s.GetW(i, 0), t1.X, t1.Y, s.GetW(i, 1));
    }

    /// <summary>Lines "i C x y z N nx ny nz" (the Blitz <c>AllV</c> over one surface).</summary>
    static void AssertCoordsAndNormals(string printed, Surface s)
    {
        var lines = printed.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(lines.Length, s.VertexCount);
        foreach (var line in lines)
        {
            var parts = line.Split(' ');
            var i = int.Parse(parts[0], CultureInfo.InvariantCulture);
            var c = s.GetCoords(i);
            var n = s.GetNormal(i);
            AssertPrinted(string.Join(' ', parts[2..5].Concat(parts[6..9])), $"vertex {i}", c.X, c.Y, c.Z, n.X, n.Y, n.Z);
        }
    }

    static void AssertDims(string printed, Model m) =>
        AssertPrinted(printed, "WHD", MeshOps.Width(m), MeshOps.Height(m), MeshOps.Depth(m));

    static string Triangles(Surface s) =>
        string.Join(' ', Enumerable.Range(0, s.TriangleCount)
            .Select(t => $"{s.TriangleVertex(t, 0)},{s.TriangleVertex(t, 1)},{s.TriangleVertex(t, 2)}"));

    // ---------------------------------------------------------------- shapes built as the Blitz programs build them

    static readonly int[] CubeCorners = [2, 3, 1, 0, 3, 7, 5, 1, 7, 6, 4, 5, 6, 2, 0, 4, 6, 7, 3, 2, 0, 1, 5, 4];

    static (float, float, float) Corner(int n) => ((n & 1) != 0 ? 1 : -1, (n & 2) != 0 ? 1 : -1, (n & 4) != 0 ? 1 : -1);

    /// <summary>Blitz <c>Cube8</c>: 8 shared corners, two triangles a,b,c / a,c,d per face.</summary>
    static Model Cube8(World w)
    {
        var m = w.CreateModel();
        var s = m.CreateSurface();
        for (var n = 0; n < 8; n++)
        {
            var (x, y, z) = Corner(n);
            s.AddVertex(x, y, z);
        }
        for (var f = 0; f < 6; f++)
        {
            int a = CubeCorners[f * 4], b = CubeCorners[f * 4 + 1], c = CubeCorners[f * 4 + 2], d = CubeCorners[f * 4 + 3];
            s.AddTriangle(a, b, c);
            s.AddTriangle(a, c, d);
        }
        return m;
    }

    /// <summary>Blitz <c>Cube24</c> and the coordinates and triangles of <c>CreateCube</c> (meshutil.cpp): four
    /// vertices per face.</summary>
    static Model Cube24(World w, Entity? parent = null)
    {
        var m = w.CreateModel(parent);
        var s = m.CreateSurface();
        for (var f = 0; f < 6; f++)
        {
            for (var j = 0; j < 4; j++)
            {
                var (x, y, z) = Corner(CubeCorners[f * 4 + j]);
                s.AddVertex(x, y, z);
            }
            s.AddTriangle(f * 4, f * 4 + 1, f * 4 + 2);
            s.AddTriangle(f * 4, f * 4 + 2, f * 4 + 3);
        }
        return m;
    }

    /// <summary>Blitz <c>Tri</c>: a surface with one triangle (0,0,0),(1,0,0),(0,1,0).</summary>
    static Surface Tri(Model m)
    {
        var s = m.CreateSurface();
        s.AddVertex(0, 0, 0);
        s.AddVertex(1, 0, 0);
        s.AddVertex(0, 1, 0);
        s.AddTriangle(0, 1, 2);
        return s;
    }

    // ---------------------------------------------------------------- vertices and triangles

    [Fact]
    public void Vertex_and_triangle_round_trips()
    {
        var m = new World().CreateModel();
        var s = m.CreateSurface();
        Assert.Equal("1 0 0", $"{m.Surfaces.Count} {s.VertexCount} {s.TriangleCount}");          // cs
        Assert.Equal(0, s.AddVertex(1, 2, 3));                                                      // av 0 1 2
        Assert.Equal(1, s.AddVertex(-1.5f, 0.25f, 7, 0.5f, 0.75f, 0.3f));
        Assert.Equal(2, s.AddVertex(0, 0, 0, 2, -3));
        Assert.Equal(0, s.AddTriangle(0, 1, 2));                                                    // at 0 1 2
        Assert.Equal(1, s.AddTriangle(2, 1, 0));
        Assert.Equal(2, s.AddTriangle(0, 0, 70000));
        // Blitz3D prints 4464 for the last (16-bit indices); its AddTriangle command wraps, the world layer keeps 32 bits.
        Assert.Equal("0 1 2 2 70000", $"{s.TriangleVertex(0, 0)} {s.TriangleVertex(0, 1)} {s.TriangleVertex(0, 2)} {s.TriangleVertex(1, 0)} {s.TriangleVertex(2, 2)}");
        AssertVertex("C 1.0 2.0 3.0 N 0.0 0.0 0.0 K 255.0 255.0 255.0 1.0 T 0.0 0.0 1.0 0.0 0.0 1.0", s, 0);
        AssertVertex("C -1.5 0.25 7.0 N 0.0 0.0 0.0 K 255.0 255.0 255.0 1.0 T 0.5 0.75 1.0 0.5 0.75 1.0", s, 1);
        AssertVertex("C 0.0 0.0 0.0 N 0.0 0.0 0.0 K 255.0 255.0 255.0 1.0 T 2.0 -3.0 1.0 2.0 -3.0 1.0", s, 2);

        // VertexCoords s,0,4,5,6 : VertexNormal s,0,0.5,-2,3 : VertexTexCoords s,0,0.1,0.2,0.3,1 : VertexTexCoords s,1,9,8,7
        s.SetCoords(0, 4, 5, 6);
        s.SetNormal(0, 0.5f, -2, 3);
        s.SetTexCoords(0, 0.1f, 0.2f, 0.3f, 1);
        s.SetTexCoords(1, 9, 8, 7);
        AssertVertex("C 4.0 5.0 6.0 N 0.5 -2.0 3.0 K 255.0 255.0 255.0 1.0 T 0.0 0.0 1.0 0.1 0.2 1.0", s, 0);
        AssertVertex("C -1.5 0.25 7.0 N 0.0 0.0 0.0 K 255.0 255.0 255.0 1.0 T 9.0 8.0 1.0 0.5 0.75 1.0", s, 1);

        Assert.Equal("3 3", $"{s.VertexCount} {s.TriangleCount}");
        s.Clear(vertices: false, triangles: true);
        Assert.Equal("3 0", $"{s.VertexCount} {s.TriangleCount}");
        s.Clear();
        Assert.Equal("0 0", $"{s.VertexCount} {s.TriangleCount}");
    }

    [Fact]
    public void A_surface_above_65535_vertices_keeps_32_bit_triangle_indices()
    {
        var w = new World();
        var m = w.CreateModel();
        var s = m.CreateSurface();
        for (var i = 0; i < 70000; i++) s.AddVertex(i, 0, 0);
        s.AddTriangle(69997, 69998, 69999);
        Assert.Equal("69997 69998 69999", $"{s.TriangleVertex(0, 0)} {s.TriangleVertex(0, 1)} {s.TriangleVertex(0, 2)}");
        Assert.True(s.IsValidTriangle(s.Triangles[0]));
        s.AddTriangle(-1, 0, 1);                             // a negative index names no vertex: kept, never drawn
        Assert.Equal(-1, s.TriangleVertex(1, 0));
        Assert.False(s.IsValidTriangle(s.Triangles[1]));

        var copy = w.CreateModel();                          // AddMesh offsets past 65535 without wrapping
        copy.CreateSurface().AddVertex(0, 0, 0);
        MeshOps.AddMesh(m, copy);
        var added = copy.Surfaces[0];
        Assert.Equal("69998 69999 70000", $"{added.TriangleVertex(0, 0)} {added.TriangleVertex(0, 1)} {added.TriangleVertex(0, 2)}");
    }

    [Theory]
    [InlineData(300f, -5f, 127.9f, 0.5f, "255.0 0.0 127.0 0.498039")]
    [InlineData(10f, 20f, 30f, 1f, "10.0 20.0 30.0 1.0")]
    [InlineData(0.5f, 254.99f, 1f, 1.5f, "0.0 254.0 1.0 1.0")]
    [InlineData(1f, 2f, 3f, -1f, "1.0 2.0 3.0 0.0")]
    [InlineData(1f, 2f, 3f, 0.999f, "1.0 2.0 3.0 0.996078")]
    [InlineData(1f, 2f, 3f, 0.3f, "1.0 2.0 3.0 0.298039")]
    public void VertexColor_is_clamped_and_stored_in_8_bits(float r, float g, float b, float a, string printed)
    {
        var s = new World().CreateModel().CreateSurface();
        s.AddVertex(0, 0, 0);
        s.SetColor(0, r, g, b, a);
        AssertPrinted(printed, "rgba", s.GetRed(0), s.GetGreen(0), s.GetBlue(0), s.GetAlpha(0));
    }

    [Fact]
    public void Indices_out_of_range_throw()
    {
        var s = new World().CreateModel().CreateSurface();
        s.AddVertex(0, 0, 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => s.GetCoords(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => s.SetColor(-1, 0, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => s.GetTexCoords(0, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => s.TriangleVertex(0, 0));
        s.AddTriangle(0, 0, 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => s.TriangleVertex(0, 3));
    }

    [Fact]
    public void Version_changes_on_every_edit_kind()
    {
        var m = new World().CreateModel();
        var s = m.CreateSurface();
        var edits = new (string, Action)[]
        {
            ("AddVertex", () => s.AddVertex(0, 0, 0)),
            ("AddVertex", () => s.AddVertex(1, 0, 0)),
            ("AddVertex", () => s.AddVertex(0, 1, 0)),
            ("AddTriangle", () => s.AddTriangle(0, 1, 2)),
            ("SetCoords", () => s.SetCoords(0, 0, 0, 1)),
            ("SetNormal", () => s.SetNormal(0, 0, 1, 0)),
            ("SetColor", () => s.SetColor(0, 1, 2, 3)),
            ("SetTexCoords", () => s.SetTexCoords(0, 1, 1)),
            ("Paint", () => s.Paint(new Brush(new Color(1, 2, 3)))),
            ("UpdateNormals", () => MeshOps.UpdateNormals(m)),
            ("Scale", () => MeshOps.Scale(m, 2, 2, 2)),
            ("Flip", () => MeshOps.Flip(m)),
            ("LightMesh", () => MeshOps.LightMesh(m, 10, 10, 10)),
            ("Paint", () => MeshOps.Paint(m, new Brush())),
            ("AddMesh", () => MeshOps.AddMesh(Make(), m)),
            ("Clear triangles", () => s.Clear(false, true)),
            ("Clear", () => s.Clear()),
        };
        foreach (var (name, edit) in edits)
        {
            var before = s.Version;
            edit();
            Assert.True(s.Version != before, name);
        }

        Model Make()
        {
            var o = m.World.CreateModel();
            Tri(o);
            return o;
        }
    }

    // ---------------------------------------------------------------- LightMesh

    [Fact]
    public void LightMesh_with_black_keeps_every_8_bit_colour_and_makes_alpha_opaque()
    {
        // For i=0 To 255 : AddVertex s2,0,0,0 : VertexColor s2,i,i,255-i,i : Next : LightMesh m2,0,0,0
        var m = new World().CreateModel();
        var s = m.CreateSurface();
        for (var i = 0; i < 256; i++)
        {
            s.AddVertex(0, 0, 0);
            s.SetColor(i, i, 255 - i, i);
        }
        s.SetColor(0, 0, 255, 0, 0.25f);   // LightMesh makes alpha opaque (probe: lm3 below)
        MeshOps.LightMesh(m, 0, 0, 0);
        for (var i = 0; i < 256; i++)
            Assert.Equal((i, 255 - i, i), ((int)s.GetRed(i), (int)s.GetGreen(i), (int)s.GetBlue(i)));   // lm0: nothing changed
        Assert.Equal(1, s.GetAlpha(0));   // lmA 1.0
    }

    [Fact]
    public void LightMesh_point_and_ambient_clamp_at_255()
    {
        var m = new World().CreateModel();
        var s = m.CreateSurface();
        s.AddVertex(0, 0, 0); s.SetNormal(0, 0, 1, 0);
        s.AddVertex(1, 0, 0); s.SetNormal(1, 0, 2, 0);
        s.AddVertex(0, 0, 0); s.SetNormal(2, 0, -1, 0);
        s.AddVertex(3, 1, 0); s.SetNormal(3, 1, 1, 0);
        for (var i = 0; i < 4; i++) s.SetColor(i, 0, 0, 0);
        s.SetColor(3, 200, 100, 50, 0.25f);

        MeshOps.LightMesh(m, 100, 50, 25, 10, 0, 5, 0);
        AssertPrinted("200.0 100.0 50.0 1.0", "lm0", s.GetRed(0), s.GetGreen(0), s.GetBlue(0), s.GetAlpha(0));
        AssertPrinted("192.0 96.0 48.0 1.0", "lm1", s.GetRed(1), s.GetGreen(1), s.GetBlue(1), s.GetAlpha(1));
        AssertPrinted("0.0 0.0 0.0 1.0", "lm2", s.GetRed(2), s.GetGreen(2), s.GetBlue(2), s.GetAlpha(2));
        AssertPrinted("228.0 114.0 57.0 1.0", "lm3", s.GetRed(3), s.GetGreen(3), s.GetBlue(3), s.GetAlpha(3));

        MeshOps.LightMesh(m, 255, 255, 255);
        for (var i = 0; i < 4; i++)
            AssertPrinted("255.0 255.0 255.0 1.0", $"ln{i}", s.GetRed(i), s.GetGreen(i), s.GetBlue(i), s.GetAlpha(i));

        MeshOps.LightMesh(m, -30, -1000, 20.7f);
        for (var i = 0; i < 4; i++)
            AssertPrinted("225.0 0.0 255.0 1.0", $"lo{i}", s.GetRed(i), s.GetGreen(i), s.GetBlue(i), s.GetAlpha(i));
        AssertPrinted("3.0 1.0 0.0 1.0 1.0 0.0", "lo3 coords/normal", s.GetCoords(3).X, s.GetCoords(3).Y, s.GetCoords(3).Z,
            s.GetNormal(3).X, s.GetNormal(3).Y, s.GetNormal(3).Z);
    }

    // ---------------------------------------------------------------- UpdateNormals

    const string SharedCubeNormals = """
        0 C -1.0 -1.0 -1.0 N -0.666667 -0.666667 -0.333333
        1 C 1.0 -1.0 -1.0 N 0.408248 -0.408248 -0.816497
        2 C -1.0 1.0 -1.0 N -0.408248 0.408248 -0.816497
        3 C 1.0 1.0 -1.0 N 0.666667 0.666667 -0.333333
        4 C -1.0 -1.0 1.0 N -0.408248 -0.408248 0.816497
        5 C 1.0 -1.0 1.0 N 0.666667 -0.666667 0.333333
        6 C -1.0 1.0 1.0 N -0.666667 0.666667 0.333333
        7 C 1.0 1.0 1.0 N 0.408248 0.408248 0.816497
        """;

    [Fact]
    public void UpdateNormals_on_a_cube_with_shared_corners()
    {
        var m = Cube8(new World());
        MeshOps.UpdateNormals(m);
        AssertCoordsAndNormals(SharedCubeNormals, m.Surfaces[0]);
    }

    [Fact]
    public void UpdateNormals_on_a_cube_built_by_hand_smooths_across_equal_positions()
    {
        var m = Cube24(new World());
        MeshOps.UpdateNormals(m);
        AssertCoordsAndNormals("""
            0 C -1.0 1.0 -1.0 N -0.408248 0.408248 -0.816497
            1 C 1.0 1.0 -1.0 N 0.666667 0.666667 -0.333333
            2 C 1.0 -1.0 -1.0 N 0.408248 -0.408248 -0.816497
            3 C -1.0 -1.0 -1.0 N -0.666667 -0.666667 -0.333333
            4 C 1.0 1.0 -1.0 N 0.666667 0.666667 -0.333333
            5 C 1.0 1.0 1.0 N 0.408248 0.408248 0.816497
            6 C 1.0 -1.0 1.0 N 0.666667 -0.666667 0.333333
            7 C 1.0 -1.0 -1.0 N 0.408248 -0.408248 -0.816497
            8 C 1.0 1.0 1.0 N 0.408248 0.408248 0.816497
            9 C -1.0 1.0 1.0 N -0.666667 0.666667 0.333333
            10 C -1.0 -1.0 1.0 N -0.408248 -0.408248 0.816497
            11 C 1.0 -1.0 1.0 N 0.666667 -0.666667 0.333333
            12 C -1.0 1.0 1.0 N -0.666667 0.666667 0.333333
            13 C -1.0 1.0 -1.0 N -0.408248 0.408248 -0.816497
            14 C -1.0 -1.0 -1.0 N -0.666667 -0.666667 -0.333333
            15 C -1.0 -1.0 1.0 N -0.408248 -0.408248 0.816497
            16 C -1.0 1.0 1.0 N -0.666667 0.666667 0.333333
            17 C 1.0 1.0 1.0 N 0.408248 0.408248 0.816497
            18 C 1.0 1.0 -1.0 N 0.666667 0.666667 -0.333333
            19 C -1.0 1.0 -1.0 N -0.408248 0.408248 -0.816497
            20 C -1.0 -1.0 -1.0 N -0.666667 -0.666667 -0.333333
            21 C 1.0 -1.0 -1.0 N 0.408248 -0.408248 -0.816497
            22 C 1.0 -1.0 1.0 N 0.666667 -0.666667 0.333333
            23 C -1.0 -1.0 1.0 N -0.408248 -0.408248 0.816497
            """, m.Surfaces[0]);
    }

    [Fact]
    public void UpdateNormals_untouched_vertex_is_NaN_degenerate_ignored_epsilon_positions_merged()
    {
        var m = new World().CreateModel();
        var s = m.CreateSurface();
        s.AddVertex(0, 0, 0); s.AddVertex(1, 0, 0); s.AddVertex(0, 1, 0); s.AddVertex(5, 5, 5); s.AddVertex(1, 0, 0); s.AddVertex(2, 0, 0);
        s.AddVertex(0, 0, 0.0000001f); s.AddVertex(1, 0.0000005f, 0); s.AddVertex(0, 0, 1);
        s.AddTriangle(0, 1, 2); s.AddTriangle(1, 4, 5); s.AddTriangle(6, 7, 8);
        MeshOps.UpdateNormals(m);
        AssertCoordsAndNormals("""
            0 C 0.0 0.0 0.0 N 3.53553e-007 -0.707107 0.707107
            1 C 1.0 0.0 0.0 N 3.53553e-007 -0.707107 0.707107
            2 C 0.0 1.0 0.0 N 0.0 0.0 1.0
            3 C 5.0 5.0 5.0 N NaN NaN NaN
            4 C 1.0 0.0 0.0 N 3.53553e-007 -0.707107 0.707107
            5 C 2.0 0.0 0.0 N NaN NaN NaN
            6 C 0.0 0.0 1.e-007 N 3.53553e-007 -0.707107 0.707107
            7 C 1.0 5.e-007 0.0 N 3.53553e-007 -0.707107 0.707107
            8 C 0.0 0.0 1.0 N 5.e-007 -1.0 0.0
            """, s);
    }

    /// <summary>Blitz3D recomputes normals only when a vertex position or triangle of the mesh changed since the
    /// last UpdateNormals (meshmodel.cpp <c>norms_valid</c>); a normal set by hand survives otherwise.</summary>
    [Fact]
    public void UpdateNormals_skips_when_no_geometry_changed()
    {
        var w = new World();
        var m = w.CreateModel();
        var s = Tri(m);
        var log = new List<string>();
        void N(string tag) => log.Add($"{tag} {s.GetNormal(0).X} {s.GetNormal(0).Y} {s.GetNormal(0).Z}");
        void Nine() => s.SetNormal(0, 9, 9, 9);

        MeshOps.UpdateNormals(m); N("u1");
        Nine(); MeshOps.UpdateNormals(m); N("u2");
        s.SetColor(0, 1, 2, 3); s.SetTexCoords(0, 1, 1); MeshOps.UpdateNormals(m); N("u3");
        var s2 = m.CreateSurface(); MeshOps.UpdateNormals(m); N("u4");
        Nine(); s.SetCoords(1, 1, 0, 0); MeshOps.UpdateNormals(m); N("u5");
        Nine(); MeshOps.Flip(m); N("u6a"); MeshOps.UpdateNormals(m); N("u6");
        Nine(); var cp = m.Copy(); MeshOps.UpdateNormals(cp); N("u7");
        Nine(); MeshOps.Paint(m, new Brush()); MeshOps.UpdateNormals(m); N("u8");
        Nine(); MeshOps.LightMesh(m, 10, 10, 10); MeshOps.UpdateNormals(m); N("u9");
        Nine(); MeshOps.Scale(m, 1, 1, 1); MeshOps.UpdateNormals(m); N("u10");
        Nine(); s2.Clear(); MeshOps.UpdateNormals(m); N("u11");
        Nine(); s2.AddVertex(0, 0, 0); MeshOps.UpdateNormals(m); N("u12");
        Nine(); var cm = MeshOps.CopyMesh(m); MeshOps.UpdateNormals(m); N("u13");
        Nine(); MeshOps.AddMesh(cm, m); MeshOps.UpdateNormals(m); N("u14");
        var m2 = w.CreateModel(); m2.CreateSurface(); Nine(); MeshOps.UpdateNormals(m2); MeshOps.UpdateNormals(m); N("u15");

        Assert.Equal("""
            u1 0 0 1
            u2 9 9 9
            u3 9 9 9
            u4 9 9 9
            u5 0 0 1
            u6a -9 -9 -9
            u6 0 0 -1
            u7 9 9 9
            u8 9 9 9
            u9 9 9 9
            u10 0 0 -1
            u11 0 0 -1
            u12 0 0 -1
            u13 9 9 9
            u14 0 0 -1
            u15 9 9 9
            """.ReplaceLineEndings("\n"), string.Join('\n', log));

        // m3=CreateMesh() : UpdateNormals m3 : (surface, three vertices, a triangle) : UpdateNormals m3
        var m3 = w.CreateModel();
        MeshOps.UpdateNormals(m3);
        var s4 = m3.CreateSurface();
        s4.AddVertex(0, 0, 0); s4.AddVertex(0, 1, 0); s4.AddVertex(1, 0, 0); s4.AddTriangle(0, 1, 2);
        MeshOps.UpdateNormals(m3);
        Assert.Equal(new Vector3(0, 0, -1), s4.GetNormal(0));   // u16
    }

    // ---------------------------------------------------------------- Fit, Scale, Rotate, Position, Flip

    [Fact]
    public void FitMesh_not_uniform()
    {
        // f=Cube8() : PositionMesh f,2,0,0 : FitMesh f,1,2,3,4,5,6
        var f = Cube8(new World());
        MeshOps.Position(f, 2, 0, 0);
        MeshOps.Fit(f, 1, 2, 3, 4, 5, 6);
        AssertCoordsAndNormals("""
            0 C 1.0 2.0 3.0 N 0.0 0.0 0.0
            1 C 5.0 2.0 3.0 N 0.0 0.0 0.0
            2 C 1.0 7.0 3.0 N 0.0 0.0 0.0
            3 C 5.0 7.0 3.0 N 0.0 0.0 0.0
            4 C 1.0 2.0 9.0 N 0.0 0.0 0.0
            5 C 5.0 2.0 9.0 N 0.0 0.0 0.0
            6 C 1.0 7.0 9.0 N 0.0 0.0 0.0
            7 C 5.0 7.0 9.0 N 0.0 0.0 0.0
            """, f.Surfaces[0]);
        AssertDims("4.0 5.0 6.0", f);
    }

    [Fact]
    public void FitMesh_uniform_takes_the_smallest_scale_and_centres()
    {
        var w = new World();
        var f = Cube8(w);
        MeshOps.UpdateNormals(f);
        MeshOps.Fit(f, -1, -1, -1, 2, 4, 8, uniform: true);
        AssertCoordsAndNormals("""
            0 C -1.0 0.0 2.0 N -0.666667 -0.666667 -0.333333
            1 C 1.0 0.0 2.0 N 0.408248 -0.408248 -0.816497
            2 C -1.0 2.0 2.0 N -0.408248 0.408248 -0.816497
            3 C 1.0 2.0 2.0 N 0.666667 0.666667 -0.333333
            4 C -1.0 0.0 4.0 N -0.408248 -0.408248 0.816497
            5 C 1.0 0.0 4.0 N 0.666667 -0.666667 0.333333
            6 C -1.0 2.0 4.0 N -0.666667 0.666667 0.333333
            7 C 1.0 2.0 4.0 N 0.408248 0.408248 0.816497
            """, f.Surfaces[0]);
        AssertDims("2.0 2.0 2.0", f);

        f = Cube8(w);
        MeshOps.UpdateNormals(f);
        MeshOps.Scale(f, 1, 2, 3);
        MeshOps.Fit(f, 0, 0, 0, 10, 4, 8, uniform: true);
        AssertDims("2.0 4.0 6.0", f);   // fitu2

        f = Cube8(w);
        MeshOps.Fit(f, 0, 0, 0, 6, 6, 6, uniform: true);
        AssertDims("6.0 6.0 6.0", f);   // fiteq
    }

    [Fact]
    public void FitMesh_with_a_negative_width()
    {
        var f = Cube8(new World());
        MeshOps.Fit(f, 0, 0, 0, -2, 4, 8);
        AssertDims("2.0 4.0 8.0", f);
        AssertCoordsAndNormals("""
            0 C -2.0 0.0 0.0 N 0.0 0.0 0.0
            1 C 0.0 0.0 0.0 N 0.0 0.0 0.0
            2 C -2.0 4.0 0.0 N 0.0 0.0 0.0
            3 C 0.0 4.0 0.0 N 0.0 0.0 0.0
            4 C -2.0 0.0 8.0 N 0.0 0.0 0.0
            5 C 0.0 0.0 8.0 N 0.0 0.0 0.0
            6 C -2.0 4.0 8.0 N 0.0 0.0 0.0
            7 C 0.0 4.0 8.0 N 0.0 0.0 0.0
            """, f.Surfaces[0]);
    }

    [Fact]
    public void ScaleMesh_RotateMesh_PositionMesh_then_dimensions()
    {
        var r = Cube8(new World());
        MeshOps.UpdateNormals(r);
        MeshOps.Scale(r, 2, 0.5f, -1);
        AssertCoordsAndNormals("""
            0 C -2.0 -0.5 1.0 N 0.333333 1.33333 -0.333333
            1 C 2.0 -0.5 1.0 N -0.204124 0.816497 -0.816497
            2 C -2.0 0.5 1.0 N 0.204124 -0.816497 -0.816497
            3 C 2.0 0.5 1.0 N -0.333333 -1.33333 -0.333333
            4 C -2.0 -0.5 -1.0 N 0.204124 0.816497 0.816497
            5 C 2.0 -0.5 -1.0 N -0.333333 1.33333 0.333333
            6 C -2.0 0.5 -1.0 N 0.333333 -1.33333 0.333333
            7 C 2.0 0.5 -1.0 N -0.204124 -0.816497 0.816497
            """, r.Surfaces[0]);
        AssertDims("4.0 1.0 2.0", r);

        MeshOps.Rotate(r, 30, 45, 60);
        AssertCoordsAndNormals("""
            0 C -0.312532 -2.21651 -0.489309 N -0.832286 0.994017 -0.565005
            1 C -0.123064 0.783494 2.14965 N -0.154006 0.608709 -0.990331
            2 C -1.10168 -1.78349 -0.924905 N 1.15401 0.207788 ~-0.00966874
            3 C -0.912213 1.21651 1.71405 N 1.24053 -0.660684 0.156757
            4 C 0.912213 -1.21651 -1.71405 N -1.13467 0.0983981 0.279006
            5 C 1.10168 1.78349 0.924905 N -1.27211 0.160684 -0.596583
            6 C 0.123064 -0.783494 -2.14965 N 0.863864 -0.494017 1.00483
            7 C 0.312532 2.21651 0.489309 N 0.134669 -0.914895 0.720994
            """, r.Surfaces[0]);
        AssertDims("2.20336 4.43301 4.2993", r);

        MeshOps.Position(r, 1, -2, 3);
        AssertCoordsAndNormals("""
            0 C 0.687468 -4.21651 2.51069 N -0.832286 0.994017 -0.565005
            1 C 0.876936 -1.21651 5.14965 N -0.154006 0.608709 -0.990331
            2 C -0.101681 -3.78349 2.0751 N 1.15401 0.207788 ~-0.00966874
            3 C ~0.0877872 -0.783494 4.71405 N 1.24053 -0.660684 0.156757
            4 C 1.91221 -3.21651 1.28595 N -1.13467 0.0983981 0.279006
            5 C 2.10168 -0.216506 3.9249 N -1.27211 0.160684 -0.596583
            6 C 1.12306 -2.78349 0.85035 N 0.863864 -0.494017 1.00483
            7 C 1.31253 0.216506 3.48931 N 0.134669 -0.914895 0.720994
            """, r.Surfaces[0]);
        AssertDims("2.20336 4.43301 4.2993", r);
    }

    [Fact]
    public void Dimensions_of_an_empty_mesh()
    {
        var e = new World().CreateModel();
        AssertDims("-20000000.0 -20000000.0 -20000000.0", e);
        e.CreateSurface();
        AssertDims("-20000000.0 -20000000.0 -20000000.0", e);
    }

    [Fact]
    public void FlipMesh_reverses_winding_and_negates_normals()
    {
        var fl = Cube8(new World());
        MeshOps.UpdateNormals(fl);
        MeshOps.Flip(fl);
        var s = fl.Surfaces[0];
        Assert.Equal("2,1,3 2,0,1 3,5,7 3,1,5 7,4,6 7,5,4 6,0,2 6,4,0 6,3,7 6,2,3 0,5,1 0,4,5", Triangles(s));
        AssertCoordsAndNormals("""
            0 C -1.0 -1.0 -1.0 N 0.666667 0.666667 0.333333
            """, OnlyVertex(s, 0));
        AssertPrinted("-0.408248 -0.408248 -0.816497", "flip 7", s.GetNormal(7).X, s.GetNormal(7).Y, s.GetNormal(7).Z);

        static Surface OnlyVertex(Surface s, int i)
        {
            var one = new World().CreateModel().CreateSurface();
            var c = s.GetCoords(i);
            var n = s.GetNormal(i);
            one.AddVertex(c.X, c.Y, c.Z);
            one.SetNormal(0, n.X, n.Y, n.Z);
            return one;
        }
    }

    // ---------------------------------------------------------------- AddMesh, FindSurface, brushes

    static string Info(Model m) =>
        $"n={m.Surfaces.Count}" + string.Concat(m.Surfaces.Select(s => $" [{s.VertexCount}v {s.TriangleCount}t {Triangles(s)}]"));

    [Fact]
    public void AddMesh_merges_surfaces_whose_brushes_draw_alike()
    {
        var w = new World();
        Brush red = new(new Color(255, 0, 0)), red2 = new(new Color(255, 0, 0)), green = new(new Color(0, 255, 0)), white = new(new Color(255, 255, 255)), white0 = new();
        var a = w.CreateModel();
        var s = a.CreateSurface(red); s.AddVertex(0, 0, 0); s.AddVertex(1, 0, 0); s.AddVertex(0, 1, 0); s.AddTriangle(0, 1, 2);
        s = a.CreateSurface(); s.AddVertex(0, 0, 0); s.AddTriangle(0, 0, 0);
        var b = w.CreateModel();
        s = b.CreateSurface(red2); s.AddVertex(5, 0, 0); s.AddVertex(6, 0, 0); s.AddVertex(5, 1, 0); s.AddVertex(9, 9, 9);
        s.AddTriangle(0, 1, 2); s.AddTriangle(3, 2, 1);
        s = b.CreateSurface(green); s.AddVertex(7, 0, 0); s.AddTriangle(0, 0, 0);
        s = b.CreateSurface(white); s.AddVertex(8, 0, 0); s.AddTriangle(0, 0, 0);

        MeshOps.AddMesh(b, a);
        Assert.Equal("n=3 [7v 3t 0,1,2 3,4,5 6,5,4] [2v 2t 0,0,0 1,1,1] [1v 1t 0,0,0]", Info(a));
        Assert.Equal("5 9", $"{a.Surfaces[0].GetCoords(3).X} {a.Surfaces[0].GetCoords(6).X}");
        Assert.Same(a.Surfaces[0], a.FindSurface(red));
        Assert.Same(a.Surfaces[1], a.FindSurface(white));
        Assert.Same(a.Surfaces[1], a.FindSurface(white0));
        Assert.Same(a.Surfaces[2], a.FindSurface(green));
        var c = w.CreateModel();
        c.CreateSurface();
        Assert.Null(c.FindSurface(red));
        Assert.Throws<ArgumentException>(() => MeshOps.AddMesh(a, a));
    }

    [Fact]
    public void FindSurface_compares_what_is_drawn()
    {
        var w = new World();
        var a = w.CreateModel();
        a.CreateSurface(new Brush(new Color(255, 0, 0)));
        Brush Red() => new(new Color(255, 0, 0));

        var x = Red(); x.Alpha = 0.5f; Assert.Null(a.FindSurface(x));          // find alpha 0
        x = Red(); x.Shininess = 0; Assert.NotNull(a.FindSurface(x));         // find shin0 1
        x = Red(); x.Blend = 0; Assert.NotNull(a.FindSurface(x));             // find blend0 1
        x = Red(); x.Blend = MaterialBlend.Alpha; Assert.NotNull(a.FindSurface(x));             // find blend1 1 (alpha blend of an opaque brush is replace)
        x = Red(); x.Effects = 0; Assert.NotNull(a.FindSurface(x));           // find fx0 1
        x = Red(); x.Rgb = new Vector3(255 * (1f / 255), 0, 0.001f * (1f / 255)); Assert.Null(a.FindSurface(x)); // find col 0

        var t = WorldTexture.Create(8, 8);
        Brush y1 = Red(), y2 = Red(), y3 = Red();
        y1.SetTexture(t); y2.SetTexture(t); y3.SetTexture(t, 0, 1);
        var d = w.CreateModel();
        d.CreateSurface(y1);
        Assert.NotNull(d.FindSurface(y2));   // find tex 1 0
        Assert.Null(d.FindSurface(Red()));
        Assert.Null(d.FindSurface(y3));      // find texslot 0
        t.Blend = LayerBlend.Add;
        Assert.NotNull(d.FindSurface(y2));   // find texblend 1
    }

    [Fact]
    public void Surfaces_and_models_keep_a_copy_of_the_brush()
    {
        var w = new World();
        var e = w.CreateModel();
        var z = new Brush(new Color(0, 0, 255));
        e.CreateSurface(z);
        z.Color = new Color(1, 2, 3);
        Assert.Null(e.FindSurface(z));                       // copybrush 0
        Assert.NotNull(e.FindSurface(new Brush(new Color(0, 0, 255)))); // copybrush2 1
        var red = new Brush(new Color(255, 0, 0));
        MeshOps.Paint(e, red);
        Assert.NotNull(e.FindSurface(red));                  // paintmesh 1
        var green = new Brush(new Color(0, 255, 0));
        e.Surfaces[0].Paint(green);
        Assert.NotNull(e.FindSurface(green));                // paintsurf 1

        var got = e.Surfaces[0].GetBrush();
        got.Color = new Color(9, 9, 9);
        Assert.NotNull(e.FindSurface(green));

        var m = w.CreateModel();
        var b = new Brush(new Color(10, 20, 30));
        m.Paint(b);
        b.Color = new Color(1, 1, 1);
        Assert.Equal(new Vector3(10, 20, 30) * (1f / 255), m.Rgb);
        m.Color = new Color(255, 0, 0);
        Assert.Equal(new Vector3(1, 0, 0), m.GetBrush().Rgb);
    }

    // ---------------------------------------------------------------- copies

    [Fact]
    public void Copy_shares_the_mesh_for_good()
    {
        var w = new World();
        var m = w.CreateModel();
        Tri(m);
        var cp = m.Copy();
        cp.Surfaces[0].SetCoords(0, 7, 8, 9);
        Assert.Equal(7, m.Surfaces[0].GetCoords(0).X);    // copy shares 7.0
        Assert.Same(m.Surfaces[0], cp.Surfaces[0]);       // same surf 1
        cp.Surfaces[0].AddVertex(1, 1, 1);
        Assert.Equal(4, m.Surfaces[0].VertexCount);       // copy count 4
        Tri(cp);
        Assert.Equal(2, m.Surfaces.Count);                // copy surfs 2
        m.Free();
        Assert.Equal(2, cp.Surfaces.Count);               // after free 2 7.0
        Assert.Equal(7, cp.Surfaces[0].GetCoords(0).X);
        Assert.False(cp.Surfaces[0].IsFreed);

        var cm = MeshOps.CopyMesh(cp);
        cm.Surfaces[0].SetCoords(0, 1, 1, 1);
        Assert.Equal(7, cp.Surfaces[0].GetCoords(0).X);   // copymesh indep 7.0 1
        Assert.Single(cm.Surfaces);

        var surface = cp.Surfaces[0];
        cp.Free();
        Assert.True(surface.IsFreed);
        Assert.Throws<ObjectDisposedException>(() => surface.VertexCount);
        Assert.Throws<ObjectDisposedException>(() => cp.Surfaces);
    }

    [Fact]
    public void CopyMesh_merges_surfaces_and_AddMesh_into_a_copy_changes_the_original()
    {
        var w = new World();
        var q = w.CreateModel();
        Tri(q);
        Tri(q);
        Assert.Equal("n=2 [3v 1t 0,1,2] [3v 1t 0,1,2]", Info(q));
        Assert.Equal("n=1 [6v 2t 0,1,2 3,4,5]", Info(MeshOps.CopyMesh(q)));

        var m = w.CreateModel();
        Tri(m);
        var cp = m.Copy();
        MeshOps.AddMesh(q, cp);
        Assert.Equal("1 9", $"{m.Surfaces.Count} {m.Surfaces[0].VertexCount}");   // addmesh copy 1 9
    }

    [Fact]
    public void AddMesh_between_models_sharing_a_mesh_doubles_it()
    {
        var m = new World().CreateModel();
        Tri(m);
        MeshOps.AddMesh(m.Copy(), m);
        Assert.Equal("n=1 [6v 2t 0,1,2 3,4,5]", Info(m));
    }

    [Fact]
    public void Copy_keeps_entity_properties_independent()
    {
        var w = new World();
        var m = w.CreateModel();
        m.Color = new Color(255, 0, 0);
        m.Alpha = 0.5f;
        m.AutoFade(10, 20);
        var cp = m.Copy();
        cp.Color = new Color(0, 255, 0);
        Assert.Equal(new Vector3(1, 0, 0), m.Rgb);
        Assert.Equal(0.5f, cp.Alpha);
        Assert.True(cp.HasAutoFade);
        Assert.Equal((10f, 20f), (cp.AutoFadeNear, cp.AutoFadeFar));
    }

    // ---------------------------------------------------------------- MeshesIntersect

    [Fact]
    public void MeshesIntersect_cubes()
    {
        var w = new World();
        var a = Cube24(w);
        var b = Cube24(w);
        var results = new List<int>();
        void Test(Model x, Model y) => results.Add(MeshOps.MeshesIntersect(x, y) ? 1 : 0);

        b.SetPosition(0, 0, 0); Test(a, b);
        b.SetPosition(1.5f, 0, 0); Test(a, b);
        b.SetPosition(2, 0, 0); Test(a, b);
        b.SetPosition(2.0001f, 0, 0); Test(a, b);
        b.SetPosition(0.2f, 0.1f, 0); b.SetScale(0.5f, 0.5f, 0.5f); Test(a, b);
        b.SetScale(1, 1, 1); b.SetRotation(0, 45, 0); b.SetPosition(2.3f, 0, 0); Test(a, b);
        b.SetPosition(2.5f, 0, 0); Test(a, b);
        b.SetRotation(30, 45, 10); b.SetPosition(1.9f, 1.9f, 0.5f); Test(a, b); Test(b, a);
        Assert.Equal("1 1 1 0 0 1 0 1 1", string.Join(' ', results));

        var e = w.CreateModel();
        e.CreateSurface();
        Assert.False(MeshOps.MeshesIntersect(e, b));   // empty 0 0
        Assert.False(MeshOps.MeshesIntersect(b, e));
    }

    [Theory]
    [InlineData(1.0f, true)]
    [InlineData(0.5f, true)]
    [InlineData(1.4f, true)]
    [InlineData(-1.0f, true)]
    [InlineData(0.4f, false)]   // c holds a wholly: no triangles cross
    [InlineData(1.6f, false)]
    public void MeshesIntersect_through_a_parent(float z, bool expected)
    {
        // a=CreateCube() : p=CreatePivot() : PositionEntity p,10,0,0 : RotateEntity p,0,90,0 : ScaleEntity p,2,2,2
        // c=CreateCube(p) : PositionEntity a,10,0,0 : PositionEntity c,0,0,z
        var w = new World();
        var a = Cube24(w);
        var p = w.CreatePivot();
        p.SetPosition(10, 0, 0);
        p.SetRotation(0, 90, 0);
        p.SetScale(2, 2, 2);
        var c = Cube24(w, p);
        a.SetPosition(10, 0, 0);
        c.SetPosition(0, 0, z);
        Assert.Equal(expected, MeshOps.MeshesIntersect(a, c));
        Assert.Equal(expected, MeshOps.MeshesIntersect(c, a));
    }

    /// <summary>Two flat quads whose only contact is a shared plane do not intersect (an edge in the other's
    /// plane is skipped: see MeshCollider.TriTest); crossing at a right angle they do.</summary>
    [Fact]
    public void MeshesIntersect_coplanar_quads()
    {
        var w = new World();
        Model Quad()
        {
            var m = w.CreateModel();
            var s = m.CreateSurface();
            s.AddVertex(-1, 0, -1); s.AddVertex(-1, 0, 1); s.AddVertex(1, 0, 1); s.AddVertex(1, 0, -1);
            s.AddTriangle(0, 1, 2); s.AddTriangle(0, 2, 3);
            return m;
        }
        var a = Quad();
        var b = Quad();
        var results = new List<int>();
        b.SetRotation(0, 30, 0); results.Add(MeshOps.MeshesIntersect(a, b) ? 1 : 0);
        b.SetPosition(0.5f, 0, 0.3f); results.Add(MeshOps.MeshesIntersect(a, b) ? 1 : 0);
        b.SetRotation(0, 0, 0); results.Add(MeshOps.MeshesIntersect(a, b) ? 1 : 0);
        b.SetRotation(0, 0, 90); results.Add(MeshOps.MeshesIntersect(a, b) ? 1 : 0);
        Assert.Equal("0 0 0 1", string.Join(' ', results));
    }

    /// <summary>A 10x10 grid of 200 triangles (several tree leaves) against a cube.</summary>
    [Fact]
    public void MeshesIntersect_grid_and_cube()
    {
        var w = new World();
        var g = w.CreateModel();
        var s = g.CreateSurface();
        for (var z = 0; z <= 10; z++)
            for (var x = 0; x <= 10; x++)
                s.AddVertex(x - 5, 0, z - 5);
        for (var z = 0; z < 10; z++)
            for (var x = 0; x < 10; x++)
            {
                var v = z * 11 + x;
                s.AddTriangle(v, v + 11, v + 12);
                s.AddTriangle(v, v + 12, v + 1);
            }
        var a = Cube24(w);
        var results = new List<string>();
        foreach (var y in new[] { 0.5f, 1.0f, 1.01f, -1.0f, -0.99f, 3f, 0f })
        {
            a.SetPosition(1.3f, y, -2.7f);
            results.Add($"{(MeshOps.MeshesIntersect(g, a) ? 1 : 0)}{(MeshOps.MeshesIntersect(a, g) ? 1 : 0)}");
        }
        Assert.Equal("11 11 00 11 11 00 11", string.Join(' ', results));

        a.SetScale(0.2f, 0.2f, 0.2f);
        results.Clear();
        foreach (var (x, y) in new[] { (4.5f, 0.1f), (4.5f, 0.3f), (5.1f, 0.1f), (5.25f, 0.1f) })
        {
            a.SetPosition(x, y, 4.5f);
            results.Add(MeshOps.MeshesIntersect(g, a) ? "1" : "0");
        }
        Assert.Equal("1 0 1 0", string.Join(' ', results));
    }

    // ---------------------------------------------------------------- NaN cases (x87 comparisons)

    /// <summary>Quad (-1,0,-1),(-1,0,1),(1,0,1),(1,0,-1), triangles 0,1,2 / 0,2,3, no normals set.</summary>
    static Model FlatQuad(World w)
    {
        var m = w.CreateModel();
        var s = m.CreateSurface();
        s.AddVertex(-1, 0, -1); s.AddVertex(-1, 0, 1); s.AddVertex(1, 0, 1); s.AddVertex(1, 0, -1);
        s.AddTriangle(0, 1, 2); s.AddTriangle(0, 2, 3);
        return m;
    }

    static string Colours(Surface s) =>
        string.Join(' ', Enumerable.Range(0, s.VertexCount).Select(i => $"{s.GetRed(i)},{s.GetGreen(i)},{s.GetBlue(i)},{s.GetAlpha(i).ToString("0.000000", CultureInfo.InvariantCulture)}"));

    /// <summary>LightMesh with a range skips a vertex whose normal is (0,0,0): normalising gives NaN and the
    /// binary's x87 <c>dp&lt;=0</c> is true for NaN. Without a range every vertex is lit.</summary>
    [Fact]
    public void LightMesh_skips_vertices_without_a_normal()
    {
        var w = new World();
        var q = FlatQuad(w);
        var s = q.Surfaces[0];
        for (var i = 0; i < 4; i++) s.SetColor(i, 10, 20, 30, 0.5f);
        MeshOps.LightMesh(q, 100, 50, 25, 10, 0, 5, 0);
        Assert.Equal("10,20,30,0.498039 10,20,30,0.498039 10,20,30,0.498039 10,20,30,0.498039", Colours(s));   // range
        MeshOps.LightMesh(q, 100, 50, 25);
        Assert.Equal("110,70,55,1.000000 110,70,55,1.000000 110,70,55,1.000000 110,70,55,1.000000", Colours(s)); // norange

        q = FlatQuad(w);
        s = q.Surfaces[0];
        for (var i = 0; i < 4; i++) s.SetColor(i, 10, 20, 30, 0.5f);
        s.SetNormal(0, 0, 1, 0);
        MeshOps.LightMesh(q, 100, 50, 25, 10, 0, 5, 0);
        Assert.Equal("195,112,76,1.000000 10,20,30,0.498039 10,20,30,0.498039 10,20,30,0.498039", Colours(s));  // one
    }

    static string CoordsAndDims(Model m)
    {
        var s = m.Surfaces[0];
        string F(float v) => float.IsNaN(v) ? "NaN" : v.ToString("0.0###", CultureInfo.InvariantCulture);
        return string.Join(' ', Enumerable.Range(0, s.VertexCount).Select(i =>
        {
            var c = s.GetCoords(i);
            return $"{F(c.X)},{F(c.Y)},{F(c.Z)}";
        })) + $" WHD {F(MeshOps.Width(m))} {F(MeshOps.Height(m))} {F(MeshOps.Depth(m))}";
    }

    /// <summary>FitMesh on a flat mesh: a 0/0 scale is NaN; with uniform the binary's x87 comparisons pick the
    /// NaN as the smallest scale; the mesh box takes NaN coordinates (printed as NaN).</summary>
    [Fact]
    public void FitMesh_on_a_flat_mesh()
    {
        var w = new World();
        var q = FlatQuad(w);
        MeshOps.Fit(q, 0, 0, 0, 4, 4, 4, uniform: true);
        Assert.Equal("0.0,2.0,0.0 0.0,2.0,4.0 4.0,2.0,4.0 4.0,2.0,0.0 WHD 4.0 0.0 4.0", CoordsAndDims(q));              // fitu
        q = FlatQuad(w);
        MeshOps.Fit(q, 0, 0, 0, 4, 4, 4);
        Assert.Equal("0.0,NaN,0.0 0.0,NaN,4.0 4.0,NaN,4.0 4.0,NaN,0.0 WHD 4.0 NaN 4.0", CoordsAndDims(q));              // fit
        q = FlatQuad(w);
        MeshOps.Fit(q, 1, 2, 3, 4, 0, 4, uniform: true);
        Assert.Equal("NaN,NaN,NaN NaN,NaN,NaN NaN,NaN,NaN NaN,NaN,NaN WHD NaN NaN NaN", CoordsAndDims(q));              // fitu0
        q = FlatQuad(w);
        MeshOps.Fit(q, 1, 2, 3, 4, 0, 4);
        Assert.Equal("1.0,NaN,3.0 1.0,NaN,7.0 5.0,NaN,7.0 5.0,NaN,3.0 WHD 4.0 NaN 4.0", CoordsAndDims(q));              // fit0
        q = FlatQuad(w);
        MeshOps.Scale(q, 1, 0, 1);
        MeshOps.Rotate(q, 0, 0, 0);
        MeshOps.Fit(q, 0, 0, 0, 2, 2, 2, uniform: true);
        Assert.Equal("0.0,1.0,0.0 0.0,1.0,2.0 2.0,1.0,2.0 2.0,1.0,0.0 WHD 2.0 0.0 2.0", CoordsAndDims(q));              // fitu2
    }

    // ---------------------------------------------------------------- lifetime and caching

    [Fact]
    public void The_mesh_box_is_kept_until_the_geometry_changes()
    {
        var w = new World();
        var m = Cube24(w);
        var width = MeshOps.Width(m);
        Assert.Equal(width, MeshOps.Width(m));
        Assert.Equal(1, m.Mesh.BoxesBuilt);
        m.Surfaces[0].SetColor(0, 1, 2, 3);                 // not a geometry edit
        _ = m.Mesh.Box;
        Assert.Equal(1, m.Mesh.BoxesBuilt);
        m.Surfaces[0].SetCoords(0, 50, 0, 0);               // a vertex moved: the box follows
        Assert.True(MeshOps.Width(m) > width);
        Assert.Equal(2, m.Mesh.BoxesBuilt);
        m.Surfaces[0].Clear();
        m.Surfaces[0].AddVertex(0, 0, 0);
        Assert.Equal(0, MeshOps.Width(m));
    }

    [Fact]
    public void MeshesIntersect_reuses_the_collider_until_the_geometry_changes()
    {
        var w = new World();
        var a = Cube24(w);
        var b = Cube24(w);
        b.SetPosition(1.5f, 0, 0);
        Assert.True(MeshOps.MeshesIntersect(a, b));
        Assert.Equal((1, 1), (a.Mesh.CollidersBuilt, b.Mesh.CollidersBuilt));
        b.SetPosition(3, 0, 0);                    // moving the entity is not a mesh edit
        Assert.False(MeshOps.MeshesIntersect(a, b));
        Assert.Equal((1, 1), (a.Mesh.CollidersBuilt, b.Mesh.CollidersBuilt));
        a.Surfaces[0].SetColor(0, 1, 2, 3);        // nor is a colour
        MeshOps.MeshesIntersect(a, b);
        Assert.Equal(1, a.Mesh.CollidersBuilt);
        MeshOps.Scale(a, 2, 1, 1);                 // a geometry edit rebuilds
        Assert.True(MeshOps.MeshesIntersect(a, b));
        Assert.Equal((2, 1), (a.Mesh.CollidersBuilt, b.Mesh.CollidersBuilt));
    }

    [Fact]
    public void A_freed_model_drops_its_mesh_and_brush()
    {
        var m = new World().CreateModel();
        Tri(m);
        m.Free();
        Assert.True(m.IsFreed);
        const System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        Assert.Null(typeof(Model).GetField("_mesh", Private)!.GetValue(m));
        Assert.Null(typeof(Model).GetField("_brush", Private)!.GetValue(m));
        Assert.Throws<ObjectDisposedException>(() => m.Surfaces);
        Assert.Throws<ObjectDisposedException>(() => m.GetBrush());
        Assert.Throws<ObjectDisposedException>(() => m.Color);
    }
    // ---------------------------------------------------------------- textures (no device)

    [Theory]
    [InlineData(100, 60, "128x64")]
    [InlineData(1, 1, "1x1")]
    [InlineData(256, 3, "256x4")]
    [InlineData(5, 600, "8x1024")]
    [InlineData(512, 4, "512x4")]
    [InlineData(1024, 1, "1024x1")]
    [InlineData(3, 3, "4x4")]
    [InlineData(64, 64, "64x64")]
    [InlineData(65, 33, "128x64")]
    [InlineData(2048, 2048, "2048x2048")]
    [InlineData(3000, 10, "4096x16")]
    public void CreateTexture_sizes(int width, int height, string printed)
    {
        var t = WorldTexture.Create(width, height, 0, 1, powerOfTwo: true);
        Assert.Equal(printed, $"{t.Width}x{t.Height}");
        var real = WorldTexture.Create(width, height);
        Assert.Equal($"{width}x{height}", $"{real.Width}x{real.Height}");
        Assert.Null(real.GetFrame());   // headless: nothing uploaded
    }

    [Fact]
    public void CreateTexture_rejects_empty_sizes_and_frames()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldTexture.Create(0, 0));   // a runtime error in Blitz3D
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldTexture.Create(4, 4, TextureFlags.None, 0));
    }

    [Fact]
    public void Texture_flags_and_defaults()
    {
        Assert.Equal((TextureFlags)(1 | 8), WorldTexture.FileFlags(0));
        Assert.Equal((TextureFlags)(1 | 2 | 4 | 8), WorldTexture.FileFlags((TextureFlags)4));
        Assert.Equal((TextureFlags)7, WorldTexture.CreatedFlags((TextureFlags)4));
        Assert.Equal((TextureFlags)2, WorldTexture.CreatedFlags((TextureFlags)2));
        var t = WorldTexture.Create(4, 4, (TextureFlags)4, 3);
        Assert.Equal((TextureFlags)7, t.Flags);
        Assert.Equal(3, t.FrameCount);
        Assert.False(t.IsTransparent);
        Assert.True(WorldTexture.Create(4, 4, (TextureFlags)2).IsTransparent);
        Assert.Equal(LayerBlend.Multiply, t.Blend);
        Assert.Equal(0, t.CoordSet);
        Assert.Equal(Vector2.One, t.Scale);
        Assert.Equal("", t.Name);
    }

    /// <summary>The 100x60 test image of the probes: (x*2, y*4, x+y) per pixel, black in the 10x10 top-left
    /// corner.</summary>
    internal static Color[] ProbeImage()
    {
        var p = new Color[100 * 60];
        for (var y = 0; y < 60; y++)
            for (var x = 0; x < 100; x++)
                p[y * 100 + x] = x < 10 && y < 10 ? new Color(0, 0, 0) : new Color((byte)(x * 2), (byte)(y * 4), (byte)(x + y));
        return p;
    }

    /// <summary>Hex ARGB of pixel (x, y) of a texture-sized pixel array, as ReadPixelFast printed it.</summary>
    internal static string Argb(Color[] p, int width, int x, int y)
    {
        var c = p[y * width + x];
        var v = (uint)(c.A << 24 | c.R << 16 | c.G << 8 | c.B);
        return v.ToString("X8", CultureInfo.InvariantCulture);
    }

    internal const string ProbePoints = "0,0 5,5 127,63 64,32 13,40";

    internal static string Sample(Color[] p, int width) =>
        string.Join(' ', ProbePoints.Split(' ').Select(xy =>
        {
            var parts = xy.Split(',');
            int x = int.Parse(parts[0], CultureInfo.InvariantCulture), y = int.Parse(parts[1], CultureInfo.InvariantCulture);
            return $"{xy}={Argb(p, width, x, y)}";
        }));

    [Theory]
    [InlineData(0, "0,0=FF000000 5,5=FF000000 127,63=FFC6EC9E 64,32=FF647850 13,40=FF14942F")]
    [InlineData(1, "0,0=FF000000 5,5=FF000000 127,63=FFC6EC9E 64,32=FF647850 13,40=FF14942F")]
    [InlineData(2, "0,0=00000000 5,5=00000000 127,63=C5C6EC9E 64,32=64647850 13,40=4714942F")]
    [InlineData(3, "0,0=00000000 5,5=00000000 127,63=C5C6EC9E 64,32=64647850 13,40=4714942F")]
    [InlineData(4, "0,0=00000000 5,5=00000000 127,63=FFC6EC9E 64,32=FF647850 13,40=FF14942F")]
    [InlineData(7, "0,0=00000000 5,5=00000000 127,63=FFC6EC9E 64,32=FF647850 13,40=FF14942F")]
    public void Loaded_pixels_without_file_alpha(int flags, string printed)
    {
        // t=LoadTexture("tex100x60.bmp",flags) : ReadPixelFast at the points
        var p = ProbeImage();
        WorldTexture.ApplyAlphaRules(p, WorldTexture.FileFlags((TextureFlags)flags), fileHasAlpha: false);
        Assert.Equal(printed, Sample(WorldTexture.Stretch(p, 100, 0, 0, 100, 60, 128, 64), 128));
    }

    [Theory]
    [InlineData(0, "0,0=FF000000 5,5=FF061007 127,63=FFC6EC9E 64,32=FF647850 13,40=FF14942F")]
    [InlineData(2, "0,0=00000000 5,5=06061007 127,63=C6C6EC9E 64,32=64647850 13,40=1414942F")]
    [InlineData(3, "0,0=00000000 5,5=06061007 127,63=C6C6EC9E 64,32=64647850 13,40=1414942F")]
    [InlineData(4, "0,0=00000000 5,5=FF061007 127,63=FFC6EC9E 64,32=FF647850 13,40=FF14942F")]
    public void Loaded_pixels_with_file_alpha(int flags, string printed)
    {
        // alpha100x60.png: (x*2, y*4, x+y) with alpha x*2, no black corner
        var p = new Color[100 * 60];
        for (var y = 0; y < 60; y++)
            for (var x = 0; x < 100; x++)
                p[y * 100 + x] = new Color((byte)(x * 2), (byte)(y * 4), (byte)(x + y), (byte)(x * 2));
        WorldTexture.ApplyAlphaRules(p, WorldTexture.FileFlags((TextureFlags)flags), fileHasAlpha: true);
        Assert.Equal(printed, Sample(WorldTexture.Stretch(p, 100, 0, 0, 100, 60, 128, 64), 128));
    }

    [Fact]
    public void Alpha_without_colour_flag_whitens()
    {
        Span<Color> p = [new Color(30, 60, 91)];
        WorldTexture.ApplyAlphaRules(p, TextureFlags.Alpha, fileHasAlpha: false);
        Assert.Equal(new Color(255, 255, 255, 60), p[0]);
    }

    [Fact]
    public void Animation_frame_origins()
    {
        // strip.bmp is 72x40: 3x2 tiles of 24x20
        Assert.Equal([(0, 0), (24, 0), (48, 0), (0, 20), (24, 20)], WorldTexture.FrameOrigins(72, 40, 24, 20, 0, 5)!);
        Assert.Equal([(48, 0), (0, 20), (24, 20)], WorldTexture.FrameOrigins(72, 40, 24, 20, 2, 3)!);
        Assert.Null(WorldTexture.FrameOrigins(72, 40, 24, 20, 2, 5));   // animbad 0
        Assert.NotNull(WorldTexture.FrameOrigins(72, 40, 30, 20, 0, 4)); // anim30: 2x2 tiles
        // anim30b frame 2: after (0,0) and (30,0) the next frame would cross the right edge, so it wraps
        Assert.Equal([(0, 0), (30, 0), (0, 20)], WorldTexture.FrameOrigins(72, 40, 30, 20, 0, 3)!);
    }
}

/// <summary>Textures with a (fake) graphics device: loading from files end to end, frames, and the lifetime of a
/// texture still in use. Pixel values confirmed on Blitz3D 1.98 (ReadPixelFast on TextureBuffer; the probe images
/// are rebuilt here as 24-bit BMP files).</summary>
[Collection("GraphicsDevice")]
public class WorldTextureDeviceTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("bolt-w3-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    /// <summary>Writes a 24-bit BMP (bottom-up rows padded to 4 bytes).</summary>
    string WriteBmp(string name, int width, int height, Func<int, int, Color> pixel)
    {
        var stride = (width * 3 + 3) & ~3;
        var data = new byte[54 + stride * height];
        void U32(int at, int v) => BitConverter.TryWriteBytes(data.AsSpan(at, 4), v);
        data[0] = (byte)'B'; data[1] = (byte)'M';
        U32(2, data.Length); U32(10, 54); U32(14, 40); U32(18, width); U32(22, height);
        data[26] = 1; data[28] = 24; U32(34, stride * height);
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var c = pixel(x, y);
                var at = 54 + (height - 1 - y) * stride + x * 3;
                data[at] = c.B; data[at + 1] = c.G; data[at + 2] = c.R;
            }
        var path = Path.Combine(_dir, name);
        File.WriteAllBytes(path, data);
        return path;
    }

    string ProbeBmp() => WriteBmp("tex100x60.bmp", 100, 60, (x, y) => ModelTests.ProbeImage()[y * 100 + x]);

    string StripBmp() => WriteBmp("strip.bmp", 72, 40, (x, y) => new Color((byte)((x / 24 + 3 * (y / 20)) * 40), (byte)x, (byte)y));

    [Fact]
    public void LoadTexture_uploads_Blitz3D_pixels()
    {
        using var scope = new DeviceScope(out _);
        var path = ProbeBmp();
        var t = WorldTexture.Load(path, (TextureFlags)2, powerOfTwo: true);
        Assert.Equal("128x64 11", $"{t.Width}x{t.Height} {(int)t.Flags}");
        Assert.Equal(Path.GetFullPath(path), t.Name);
        Assert.Equal("0,0=00000000 5,5=00000000 127,63=C5C6EC9E 64,32=64647850 13,40=4714942F",
            ModelTests.Sample(t.GetFrame()!.ReadPixels(), 128));
        var real = WorldTexture.Load(path, (TextureFlags)1);
        Assert.Equal("100x60", $"{real.Width}x{real.Height}");
        Assert.Equal(new Color(198, 236, 158), real.GetFrame()!.ReadPixels()[59 * 100 + 99]);
        Assert.Throws<FileNotFoundException>(() => WorldTexture.Load(Path.Combine(_dir, "nothere.bmp")));
    }

    [Fact]
    public void LoadAnimTexture_frames()
    {
        using var scope = new DeviceScope(out _);
        var path = StripBmp();
        var a = WorldTexture.LoadAnimated(path, (TextureFlags)1, 24, 20, 0, 5, powerOfTwo: true)!;
        Assert.Equal("32x32 5", $"{a.Width}x{a.Height} {a.FrameCount}");
        string[] printed =
        [
            "0,0=FF000000 31,31=FF001713 16,16=FF000C0A 0,31=FF000013 31,0=FF001700",
            "0,0=FF281800 31,31=FF282F13 16,16=FF28240A 0,31=FF281813 31,0=FF282F00",
            "0,0=FF503000 31,31=FF504713 16,16=FF503C0A 0,31=FF503013 31,0=FF504700",
            "0,0=FF780014 31,31=FF781727 16,16=FF780C1E 0,31=FF780027 31,0=FF781714",
            "0,0=FFA01814 31,31=FFA02F27 16,16=FFA0241E 0,31=FFA01827 31,0=FFA02F14",
        ];
        for (var f = 0; f < 5; f++) Assert.Equal(printed[f], Sample(a, f));
        Assert.Null(a.GetFrame(5));

        a = WorldTexture.LoadAnimated(path, (TextureFlags)1, 24, 20, 2, 3, powerOfTwo: true)!;
        Assert.Equal(printed[2], Sample(a, 0));   // animF2
        Assert.Equal(printed[4], Sample(a, 2));   // animF2b
        Assert.Null(WorldTexture.LoadAnimated(path, (TextureFlags)1, 24, 20, 2, 5, powerOfTwo: true));   // animbad 0
        a = WorldTexture.LoadAnimated(path, (TextureFlags)1, 30, 20, 0, 3, powerOfTwo: true)!;
        Assert.Equal("0,0=FF780014 31,31=FFA01D27 16,16=FF780F1E 0,31=FF780027 31,0=FFA01D14", Sample(a, 2));   // anim30b2
        a = WorldTexture.LoadAnimated(path, (TextureFlags)1, 24, 20, 0, 0, powerOfTwo: true)!;
        Assert.Equal("128x64 1", $"{a.Width}x{a.Height} {a.FrameCount}");   // anim0: the whole file

        static string Sample(WorldTexture t, int frame)
        {
            var p = t.GetFrame(frame)!.ReadPixels();
            return string.Join(' ', new[] { (0, 0), (31, 31), (16, 16), (0, 31), (31, 0) }
                .Select(q => $"{q.Item1},{q.Item2}={ModelTests.Argb(p, 32, q.Item1, q.Item2)}"));
        }
    }

    [Fact]
    public void CreateTexture_frames_are_opaque_black()
    {
        using var scope = new DeviceScope(out _);
        var t = WorldTexture.Create(4, 4, (TextureFlags)2, 2);
        Assert.All(t.GetFrame(1)!.ReadPixels(), p => Assert.Equal(new Color(0, 0, 0, 255), p));   // cpxa FF000000
    }

    /// <summary>b=CreateBrush() : t=CreateTexture(64,32) : BrushTexture b,t : FreeTexture t :
    /// t2=GetBrushTexture(b,0) : TextureWidth/Height -> 64x32; an entity textured with a freed texture still
    /// renders.</summary>
    [Fact]
    public void A_released_texture_lives_while_brushes_hold_it()
    {
        using var scope = new DeviceScope(out var fake);
        var t = WorldTexture.Create(64, 32);
        var frame = t.GetFrame()!;
        var b = new Brush();
        b.SetTexture(t);
        t.Free();
        Assert.True(t.IsFreed);
        Assert.False(t.IsReleased);
        Assert.Same(t, b.GetTexture(0));
        Assert.Equal("64x32", $"{b.GetTexture(0)!.Width}x{b.GetTexture(0)!.Height}");
        Assert.False(frame.IsDisposed);

        var w = new World();
        var m = w.CreateModel();
        var s = m.CreateSurface(b);   // the surface keeps its own copy
        m.SetTexture(t);
        b.Free();
        Assert.False(frame.IsDisposed);
        var cp = m.Copy();
        m.Free();
        Assert.False(frame.IsDisposed);
        cp.Free();                    // the copy's entity brush and the last share of the mesh go
        Assert.True(frame.IsDisposed);
        Assert.True(t.IsReleased);
        Assert.True(s.IsFreed);
        Assert.Contains(fake.Calls, c => c.StartsWith("DestroyTexture"));
        Assert.Throws<ObjectDisposedException>(() => t.Share());
        Assert.Throws<ObjectDisposedException>(() => new Brush().SetTexture(t));
    }

    [Fact]
    public void Surface_brush_getter_is_a_copy_holding_its_own_reference()
    {
        using var scope = new DeviceScope(out _);
        var t = WorldTexture.Create(8, 8);
        var m = new World().CreateModel();
        var b = new Brush();
        b.SetTexture(t);
        var s = m.CreateSurface(b);
        b.Free();
        t.Free();
        var copy = s.GetBrush();      // GetSurfaceBrush
        m.Free();
        Assert.False(t.IsReleased);
        Assert.Same(t, copy.GetTexture());
        copy.Free();
        Assert.True(t.IsReleased);
    }

    /// <summary>FreeTexture is once per handle: a second Free of the same handle does nothing, so a brush, a
    /// surface brush and an entity holding the texture keep it until they go.</summary>
    [Fact]
    public void Freeing_a_handle_twice_does_not_take_the_holders_references()
    {
        using var scope = new DeviceScope(out _);
        var t = WorldTexture.Create(16, 16);
        var frame = t.GetFrame()!;
        var b = new Brush();
        b.SetTexture(t);
        var m = new World().CreateModel();
        m.CreateSurface(b);
        m.SetTexture(t);
        t.Free();
        t.Free();
        Assert.True(t.IsFreed);
        Assert.False(t.IsReleased);
        Assert.Equal(1, b.LayerCount);
        Assert.Same(frame, t.GetFrame());
        b.Free();
        Assert.False(frame.IsDisposed);     // surface brush and entity brush still hold it
        Assert.Equal(1, m.Surfaces[0].BrushState.LayerCount);
        m.Free();                           // entity brush and surface brush released, no exception
        Assert.True(frame.IsDisposed);
        Assert.True(t.IsReleased);
        t.Free();                           // still nothing
    }

    /// <summary>GetBrushTexture: a new handle on the texture, freed on its own.</summary>
    [Fact]
    public void A_shared_handle_holds_its_own_reference()
    {
        using var scope = new DeviceScope(out _);
        var t = WorldTexture.Create(16, 16);
        var b = new Brush();
        b.SetTexture(t);
        t.Free();
        var t2 = b.GetTexture()!.Share();   // works on the freed handle while the texture lives
        t2.Blend = LayerBlend.Add;
        Assert.Equal(LayerBlend.Add, t.Blend);           // settings are the texture's, shared by all handles
        b.Free();
        Assert.False(t2.IsReleased);
        t2.Free();
        t2.Free();
        Assert.True(t.IsReleased);
        Assert.Throws<ObjectDisposedException>(() => t2.GetFrame());
    }
}
