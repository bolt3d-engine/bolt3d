using System.Numerics;
using System.Text;
using Bolt.Scene;
using Bolt.Scene.Loading;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// <see cref="ModelLoader"/> with the <c>.obj</c> loader (<see cref="LoaderObj"/>): text reading, objects, triangle
/// geometry and the loader matrix. There is no real Blitz3D to compare with (it cannot load OBJ): the expected numbers
/// follow the loader's design. Headless.
/// </summary>
public sealed class LoaderObjTests : IDisposable
{
    readonly World _world = new();
    readonly string _temp = Path.Combine(Path.GetTempPath(), "bolt-obj-" + Guid.NewGuid().ToString("N"));

    public LoaderObjTests() => Directory.CreateDirectory(_temp);

    public void Dispose()
    {
        _world.Dispose();
        try { Directory.Delete(_temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    string Write(string name, string text) => WriteBytes(name, new UTF8Encoding(false).GetBytes(text));

    string WriteBytes(string name, byte[] data)
    {
        var path = Path.Combine(_temp, name);
        File.WriteAllBytes(path, data);
        return path;
    }

    /// <summary>The coordinates of the corners of triangle <paramref name="triangle"/> of the surface.</summary>
    static Vector3[] Corners(Surface s, int triangle) =>
        [.. Enumerable.Range(0, 3).Select(k => s.GetCoords(s.TriangleVertex(triangle, k)))];

    [Fact]
    public void A_triangle_loads_with_Z_mirrored_and_its_corners_reversed()
    {
        using var failures = new LoaderFailures();
        var model = ModelLoader.Load(_world, Write("tri.obj", "v 0 0 2\nv 1 0 2\nv 0 1 2\nf 1 2 3\n"))!;
        var s = Assert.Single(model.Surfaces);
        Assert.Equal(3, s.VertexCount);
        Assert.Equal(1, s.TriangleCount);
        // the file's corners 1, 3, 2 (reversed), with z negated
        Assert.Equal([new Vector3(0, 0, -2), new Vector3(0, 1, -2), new Vector3(1, 0, -2)], Corners(s, 0));
        failures.AssertNone();
    }

    [Theory]
    [InlineData("f 1 2 3")]
    [InlineData("f 1/1 2/2 3/3")]
    [InlineData("f 1//1 2//1 3//1")]
    [InlineData("f 1/1/1 2/2/1 3/3/1")]
    public void Every_corner_form_gives_the_same_triangle(string face)
    {
        using var failures = new LoaderFailures();
        var text = "v 0 0 1\nv 1 0 1\nv 0 1 1\nvt 0 0\nvt 1 0\nvt 0 1\nvn 0 0 1\n" + face + "\n";
        var model = ModelLoader.Load(_world, Write("forms.obj", text))!;
        var s = Assert.Single(model.Surfaces);
        Assert.Equal(1, s.TriangleCount);
        Assert.Equal([new Vector3(0, 0, -1), new Vector3(0, 1, -1), new Vector3(1, 0, -1)], Corners(s, 0));
        failures.AssertNone();
    }

    [Fact]
    public void Texture_v_is_flipped_in_both_sets()
    {
        using var failures = new LoaderFailures();
        var text = "v 0 0 0\nv 1 0 0\nv 0 1 0\nvt 0.25 0.75\nf 1/1 2/1 3/1\n";
        var s = Assert.Single(ModelLoader.Load(_world, Write("uv.obj", text))!.Surfaces);
        Assert.Equal(new Vector2(0.25f, 0.25f), s.GetTexCoords(0, 0));
        Assert.Equal(new Vector2(0.25f, 0.25f), s.GetTexCoords(0, 1));
        failures.AssertNone();
    }

    [Fact]
    public void Negative_indices_count_back_from_the_newest()
    {
        using var failures = new LoaderFailures();
        var relative = Assert.Single(ModelLoader.Load(_world, Write("rel.obj", "v 0 0 1\nv 1 0 1\nv 0 1 1\nf -3 -2 -1\n"))!.Surfaces);
        var absolute = Assert.Single(ModelLoader.Load(_world, Write("abs.obj", "v 0 0 1\nv 1 0 1\nv 0 1 1\nf 1 2 3\n"))!.Surfaces);
        Assert.Equal(Corners(absolute, 0), Corners(relative, 0));
        failures.AssertNone();
    }

    [Fact]
    public void A_given_normal_is_used_through_the_loader_matrix()
    {
        using var failures = new LoaderFailures();
        var text = "v 0 0 0\nv 1 0 0\nv 0 1 0\nvn 0 0 1\nf 1//1 2//1 3//1\n";
        var s = Assert.Single(ModelLoader.Load(_world, Write("n.obj", text))!.Surfaces);
        for (var k = 0; k < 3; k++)
            Assert.Equal(new Vector3(0, 0, -1), s.GetNormal(k));
        failures.AssertNone();
    }

    const string TwoObjects = "o A\nv 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\no B\nv 0 0 1\nv 1 0 1\nv 0 1 1\nf 4 5 6\n";

    [Fact]
    public void Objects_become_named_children_in_file_order()
    {
        using var failures = new LoaderFailures();
        var root = ModelLoader.LoadAnimated(_world, Write("two.obj", TwoObjects))!;
        Assert.Equal("", root.Name);
        Assert.Equal(["A", "B"], root.Children.Select(c => c.Name));
        Assert.False(root.HasAnimation);
        failures.AssertNone();
    }

    [Fact]
    public void G_starts_objects_only_in_a_file_without_o()
    {
        using var failures = new LoaderFailures();
        const string Body = "v 0 0 0\nv 1 0 0\nv 0 1 0\n";
        var onlyG = ModelLoader.LoadAnimated(_world, Write("g.obj", Body + "g a\nf 1 2 3\ng b\nf 1 2 3\n"))!;
        Assert.Equal(["a", "b"], onlyG.Children.Select(c => c.Name));
        var withO = ModelLoader.LoadAnimated(_world, Write("og.obj", Body + "o X\ng a\nf 1 2 3\ng b\nf 1 2 3\n"))!;
        Assert.Equal(["X"], withO.Children.Select(c => c.Name));
        failures.AssertNone();
    }

    [Fact]
    public void Faces_before_any_object_go_into_an_unnamed_child()
    {
        using var failures = new LoaderFailures();
        var root = ModelLoader.LoadAnimated(_world, Write("first.obj", "v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\no B\nf 1 3 2\n"))!;
        Assert.Equal(["", "B"], root.Children.Select(c => c.Name));
        failures.AssertNone();
    }

    [Fact]
    public void An_object_without_triangles_makes_no_child()
    {
        using var failures = new LoaderFailures();
        var root = ModelLoader.LoadAnimated(_world, Write("empty.obj", "o Empty\nv 0 0 0\no B\nv 1 0 0\nv 0 1 0\nf 1 2 3\no C\n"))!;
        Assert.Equal(["B"], root.Children.Select(c => c.Name));
        Assert.Null(ModelLoader.Load(_world, Write("nothing.obj", "v 0 0 0\nv 1 0 0\n")));
        failures.AssertNone();
    }

    [Fact]
    public void Each_object_gets_only_the_vertices_it_uses()
    {
        using var failures = new LoaderFailures();
        var root = ModelLoader.LoadAnimated(_world, Write("two.obj", TwoObjects))!;
        foreach (var child in root.Children)
            Assert.Equal(3, Assert.Single(((Model)child).Surfaces).VertexCount);
        failures.AssertNone();
    }

    [Fact]
    public void Corners_with_the_same_indices_share_one_vertex()
    {
        using var failures = new LoaderFailures();
        var s = Assert.Single(ModelLoader.Load(_world, Write("quad.obj", "v 0 0 0\nv 1 0 0\nv 1 1 0\nv 0 1 0\nf 1 2 3\nf 1 3 4\n"))!.Surfaces);
        Assert.Equal(4, s.VertexCount);
        Assert.Equal(2, s.TriangleCount);
        failures.AssertNone();
    }

    [Fact]
    public void LoadMesh_merges_the_objects_into_one_model()
    {
        using var failures = new LoaderFailures();
        var model = ModelLoader.Load(_world, Write("two.obj", TwoObjects))!;
        Assert.Empty(model.Children);
        Assert.Equal(6, model.Surfaces.Sum(s => s.VertexCount));
        failures.AssertNone();
    }

    [Fact]
    public void Comments_tabs_CRLF_CR_continuations_and_a_BOM_are_read()
    {
        using var failures = new LoaderFailures();
        var text = "\uFEFFv\t0 0 0 # c\r\nv 1 0 \\\r\n0\rv 0 1 0  \r\nf 1 2 3";
        var s = Assert.Single(ModelLoader.Load(_world, Write("odd.obj", text))!.Surfaces);
        Assert.Equal(1, s.TriangleCount);
        Assert.Equal([new Vector3(0, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 0, 0)], Corners(s, 0));
        failures.AssertNone();
    }

    [Fact]
    public void A_Latin1_object_name_is_read()
    {
        using var failures = new LoaderFailures();
        var head = Encoding.ASCII.GetBytes("o caf");
        var tail = Encoding.ASCII.GetBytes("\nv 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\n");
        var root = ModelLoader.LoadAnimated(_world, WriteBytes("latin.obj", [.. head, 0xE9, .. tail]))!;
        Assert.Equal("café", Assert.Single(root.Children).Name);
        failures.AssertNone();
    }

    [Fact]
    public void Unknown_keywords_are_ignored()
    {
        using var failures = new LoaderFailures();
        var text = "cstype bspline\nv 0 0 0\nv 1 0 0\nv 0 1 0\nvp 0.5\ncurv 0 1 1 2\np 1\nl 1 2\nf 1 2 3\n";
        Assert.Equal(1, Assert.Single(ModelLoader.Load(_world, Write("unk.obj", text))!.Surfaces).TriangleCount);
        failures.AssertNone();
    }

    [Fact]
    public void LoadAnimSeq_with_an_obj_adds_nothing()
    {
        using var failures = new LoaderFailures();
        var pivot = _world.CreatePivot();
        pivot.SetAnimKey(0);
        pivot.SetAnimKey(5);
        pivot.AddAnimSeq(5);
        var before = pivot.AnimSeqCount;
        pivot.LoadAnimSeq(Write("two.obj", TwoObjects));
        Assert.Equal(before, pivot.AnimSeqCount);
        failures.AssertNone();
    }

    const string Triangle3 = "v 0 0 0\nv 1 0 0\nv 0 1 0\n";
    const string Min = "-9223372036854775808";

    /// <summary>The corner coordinates of every triangle of the one surface of a loaded text.</summary>
    Vector3[][] Load(string text)
    {
        var model = ModelLoader.Load(_world, Write("damaged.obj", text))!;
        var s = Assert.Single(model.Surfaces);
        return [.. Enumerable.Range(0, s.TriangleCount).Select(t => Corners(s, t))];
    }

    static readonly Vector3[] Good = [new(0, 0, 0), new(0, 1, 0), new(1, 0, 0)];

    [Theory]
    [InlineData("v 1 x 0\nv 0 0 0\nv 1 0 0\nv 0 1 0\nf 2 3 4\n")]                    // a bad v is skipped, numbering still counts it
    [InlineData("v 0 0 0\nv 1 0 0\nv 0 1 0\nvt a b\nf 1/1 2 3\n")]                   // a bad vt: the face naming it is skipped...
    [InlineData("v 0 0 0\nv 1 0 0\nv 0 1 0\nvn 1 x 0\nf 1//1 2 3\nf 1 2 3\n")]       // ...as a bad vn; the next face loads
    public void Damaged_vertex_lines_are_skipped_and_the_rest_loads(string text)
    {
        using var failures = new LoaderFailures();
        var triangles = Load(text + (text.EndsWith("f 1 2 3\n") || text.Contains("f 2 3 4") ? "" : "f 1 2 3\n"));
        Assert.Equal(Good, Assert.Single(triangles));
        failures.AssertNone();
    }

    [Theory]
    [InlineData("f 0 1 2")]
    [InlineData("f 4 1 2")]
    [InlineData("f -4 1 2")]
    [InlineData("f 99999999999999999999 1 2")]
    [InlineData("f 9223372036854775807 1 2")]
    [InlineData("f " + Min + " 1 2")]
    [InlineData("f 1/x/1 2 3")]
    [InlineData("f 1 2")]
    [InlineData("f 1")]
    [InlineData("f")]
    [InlineData("f 1/2/3/4 2 3")]
    public void A_damaged_face_is_skipped_and_the_rest_loads(string face)
    {
        using var failures = new LoaderFailures();
        var triangles = Load(Triangle3 + face + "\nf 1 2 3\n");
        Assert.Equal(Good, Assert.Single(triangles));
        failures.AssertNone();
    }

    [Theory]
    [InlineData("f 1/0 2 3")]
    [InlineData("f 1/5 2 3")]
    [InlineData("f 1//5 2 3")]
    [InlineData("f 1//0 2 3")]
    [InlineData("f 1/" + Min + " 2 3")]
    [InlineData("f 1//" + Min + " 2 3")]
    [InlineData("f 1/9223372036854775807/9223372036854775807 2 3")]
    public void A_missing_vt_or_vn_index_is_left_out_of_the_corner(string face)
    {
        using var failures = new LoaderFailures();
        Assert.Equal(Good, Assert.Single(Load(Triangle3 + face + "\n")));
        failures.AssertNone();
    }

    [Fact]
    public void Lines_with_only_a_keyword_are_harmless()
    {
        using var failures = new LoaderFailures();
        var root = ModelLoader.LoadAnimated(_world, Write("bare.obj", "v\nvt\nvn\nf\no\ng\n" + Triangle3 + "f 2 3 4\no\n"))!;   // the bare v counts as a position
        Assert.Equal([""], root.Children.Select(c => c.Name));
        Assert.Equal(1, Assert.Single(((Model)root.Children[0]).Surfaces).TriangleCount);
        failures.AssertNone();
    }

    [Fact]
    public void The_default_obj_loader_matrix_mirrors_Z()
    {
        var m = _world.GetLoaderMatrix("obj");
        Assert.Equal(new Vector3(1, 0, 0), new Vector3(m.M11, m.M12, m.M13));
        Assert.Equal(new Vector3(0, 1, 0), new Vector3(m.M21, m.M22, m.M23));
        Assert.Equal(new Vector3(0, 0, -1), new Vector3(m.M31, m.M32, m.M33));
    }

    // ---------------------------------------------------------------- polygons and normals

    /// <summary>A cube of side 2 as Blender writes it: eight positions, six quads counter-clockwise seen from outside
    /// (right-handed), no normals; <paramref name="smoothing"/> is the line before the faces (or empty).</summary>
    static string Cube(string smoothing = "") =>
        "v -1 -1 -1\nv 1 -1 -1\nv 1 1 -1\nv -1 1 -1\nv -1 -1 1\nv 1 -1 1\nv 1 1 1\nv -1 1 1\n" + smoothing
        + "f 1 4 3 2\nf 5 6 7 8\nf 1 2 6 5\nf 2 3 7 6\nf 3 4 8 7\nf 4 1 5 8\n";

    static void AllFinite(Model m)
    {
        foreach (var s in m.Surfaces)
            for (var v = 0; v < s.VertexCount; v++)
            {
                var n = s.GetNormal(v);
                Assert.True(float.IsFinite(n.X) && float.IsFinite(n.Y) && float.IsFinite(n.Z), $"a normal is not finite: {n}");
            }
    }

    Model LoadCube(string smoothing)
    {
        var model = ModelLoader.Load(_world, Write("cube.obj", Cube(smoothing)))!;
        AllFinite(model);
        return model;
    }

    [Fact]
    public void A_hand_written_cube_faces_outward()
    {
        using var failures = new LoaderFailures();
        var model = LoadCube("");   // no s line: smooth, so the normals point at the corners, not along the faces
        Assert.Equal(12, model.Surfaces.Sum(s => s.TriangleCount));
        var (winding, normals, _) = LoaderChecks.Outwardness(model, Vector3.Zero);
        Assert.True(winding > 0.5f && normals > 0.5f, $"winding {winding}, normals {normals}");
        LoaderChecks.FacesOutward(LoadCube("s off\n"), Vector3.Zero);
        failures.AssertNone();
    }

    [Fact]
    public void With_an_identity_loader_matrix_the_cube_is_mirrored_but_still_faces_outward()
    {
        using var failures = new LoaderFailures();
        _world.SetLoaderMatrix("obj", Matrix4x4.Identity);
        var model = ModelLoader.Load(_world, Write("cube.obj", Cube("s off\n")))!;
        AllFinite(model);
        LoaderChecks.FacesOutward(model, Vector3.Zero);
        _world.SetLoaderMatrix("obj", new Matrix4x4(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, -1, 0, 0, 0, 0, 1));
        LoaderChecks.FacesOutward(ModelLoader.Load(_world, Write("cube2.obj", Cube("s off\n")))!, Vector3.Zero);
        failures.AssertNone();
    }

    [Fact]
    public void A_mirroring_matrix_other_than_Z_also_keeps_the_faces_outward()
    {
        using var failures = new LoaderFailures();
        _world.SetLoaderMatrix("obj", new Matrix4x4(-1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1));
        LoaderChecks.FacesOutward(ModelLoader.Load(_world, Write("cube.obj", Cube("s off\n")))!, Vector3.Zero);
        failures.AssertNone();
    }

    [Fact]
    public void S_off_gives_flat_normals()
    {
        using var failures = new LoaderFailures();
        foreach (var off in new[] { "s off\n", "s 0\n" })
        {
            var model = LoadCube(off);
            Assert.Equal(24, model.Surfaces.Sum(s => s.VertexCount));
            foreach (var s in model.Surfaces)
                for (var t = 0; t < s.TriangleCount; t++)
                {
                    var c = Corners(s, t);
                    var facing = Vector3.Normalize(Vector3.Cross(c[1] - c[0], c[2] - c[0]));
                    for (var k = 0; k < 3; k++)
                        Assert.True(Vector3.Distance(facing, s.GetNormal(s.TriangleVertex(t, k))) < 1e-5f);
                }
        }
        failures.AssertNone();
    }

    [Theory]
    [InlineData("s 1\n")]
    [InlineData("")]
    public void S_1_and_no_s_line_give_smooth_normals(string smoothing)
    {
        using var failures = new LoaderFailures();
        var model = LoadCube(smoothing);
        var s = Assert.Single(model.Surfaces);
        Assert.Equal(8, s.VertexCount);
        for (var v = 0; v < s.VertexCount; v++)
        {
            var p = s.GetCoords(v);
            Assert.True(Vector3.Distance(Vector3.Normalize(p), s.GetNormal(v)) < 1e-5f, $"{p}: {s.GetNormal(v)}");
        }
        failures.AssertNone();
    }

    [Fact]
    public void Two_groups_do_not_smooth_across()
    {
        using var failures = new LoaderFailures();
        // the top face (y = 1: "f 3 4 8 7") in group 2, the others in group 1
        var text = Cube("s 1\n").Replace("f 3 4 8 7", "s 2\nf 3 4 8 7\ns 1");
        var s = Assert.Single(ModelLoader.Load(_world, Write("groups.obj", text))!.Surfaces);
        AllFinite(ModelLoader.Load(_world, Write("groups.obj", text))!);
        Assert.Equal(12, s.VertexCount);   // the four top corners twice
        var atTopCorner = Enumerable.Range(0, s.VertexCount).Where(v => s.GetCoords(v) == new Vector3(1, 1, 1)).Select(v => s.GetNormal(v)).ToList();
        Assert.Equal(2, atTopCorner.Count);
        Assert.NotEqual(atTopCorner[0], atTopCorner[1]);
        Assert.Contains(atTopCorner, n => Vector3.Distance(n, new Vector3(0, 1, 0)) < 1e-5f);
        failures.AssertNone();
    }

    [Fact]
    public void A_zero_vn_counts_as_absent()
    {
        using var failures = new LoaderFailures();
        var model = ModelLoader.Load(_world, Write("zero.obj", "v 0 0 0\nv 1 0 0\nv 0 1 0\nvn 0 0 0\nf 1//1 2//1 3//1\n"))!;
        AllFinite(model);
        var s = Assert.Single(model.Surfaces);
        Assert.Equal(3, s.VertexCount);
        for (var v = 0; v < 3; v++)
            Assert.Equal(new Vector3(0, 0, -1), s.GetNormal(v));   // the default matrix mirrors Z; the face's front side is -Z
        failures.AssertNone();
    }

    [Fact]
    public void A_front_face_normal_agrees_with_the_triangles_front_side()
    {
        using var failures = new LoaderFailures();
        // counter-clockwise seen from +Z in the file; after the Z mirror it faces -Z, and the triangle was reversed to match
        var s = Assert.Single(ModelLoader.Load(_world, Write("front.obj", "v 0 0 0\nv 1 0 0\nv 1 1 0\nv 0 1 0\nf 1 2 3 4\n"))!.Surfaces);
        for (var t = 0; t < s.TriangleCount; t++)
        {
            var c = Corners(s, t);
            var facing = Vector3.Normalize(Vector3.Cross(c[1] - c[0], c[2] - c[0]));
            Assert.Equal(new Vector3(0, 0, -1), facing);
            Assert.Equal(facing, s.GetNormal(s.TriangleVertex(t, 0)));
        }
        failures.AssertNone();
    }

    [Fact]
    public void A_concave_face_is_cut_inside_its_outline()
    {
        using var failures = new LoaderFailures();
        var text = "v 0 0 0\nv 2 0 0\nv 2 1 0\nv 1 1 0\nv 1 2 0\nv 0 2 0\nf 1 2 3 4 5 6\n";
        var s = Assert.Single(ModelLoader.Load(_world, Write("l.obj", text))!.Surfaces);
        Assert.Equal(4, s.TriangleCount);
        var area = 0f;
        for (var t = 0; t < 4; t++)
        {
            var c = Corners(s, t);
            area += Vector3.Cross(c[1] - c[0], c[2] - c[0]).Length() / 2;
            var m = (c[0] + c[1] + c[2]) / 3;
            Assert.False(m.X >= 1 && m.Y >= 1, $"a triangle covers the notch: {m}");
        }
        Assert.Equal(3f, area, 4);
        failures.AssertNone();
    }

    [Fact]
    public void A_face_without_area_makes_no_triangle_and_no_vertices()
    {
        using var failures = new LoaderFailures();
        var s = Assert.Single(ModelLoader.Load(_world, Write("flat.obj", "v 0 0 0\nv 1 0 0\nv 2 0 0\nv 0 1 0\nf 1 2 3\nf 1 2 4\n"))!.Surfaces);
        Assert.Equal(1, s.TriangleCount);
        Assert.Equal(3, s.VertexCount);
        failures.AssertNone();
    }

    [Fact]
    public void A_flat_face_and_a_smooth_face_sharing_a_position_keep_separate_normals()
    {
        using var failures = new LoaderFailures();
        // two triangles meeting at position 1: the first flat, the second smooth, in different planes
        var text = "v 0 0 0\nv 1 0 0\nv 0 1 0\nv 0 0 1\ns off\nf 1 2 3\ns 1\nf 1 4 2\n";
        var model = ModelLoader.Load(_world, Write("mixed.obj", text))!;
        AllFinite(model);
        var s = Assert.Single(model.Surfaces);
        Assert.Equal(6, s.VertexCount);
        var atOrigin = Enumerable.Range(0, s.VertexCount).Where(v => s.GetCoords(v) == Vector3.Zero).Select(v => s.GetNormal(v)).ToList();
        Assert.Equal(2, atOrigin.Count);
        Assert.NotEqual(atOrigin[0], atOrigin[1]);
        failures.AssertNone();
    }

    [Fact]
    public void Smoothing_does_not_cross_two_objects()
    {
        using var failures = new LoaderFailures();
        // the same group number in both, the same positions: each object's normals come from its own faces only
        var text = "v 0 0 0\nv 1 0 0\nv 0 1 0\nv 0 0 1\ns 1\no A\nf 1 2 3\no B\nf 1 4 2\n";
        var root = ModelLoader.LoadAnimated(_world, Write("objects.obj", text))!;
        Assert.Equal(2, root.Children.Count);
        foreach (var child in root.Children)
        {
            var s = Assert.Single(((Model)child).Surfaces);
            var c = Corners(s, 0);
            var facing = Vector3.Normalize(Vector3.Cross(c[1] - c[0], c[2] - c[0]));
            for (var v = 0; v < s.VertexCount; v++)
                Assert.True(Vector3.Distance(facing, s.GetNormal(v)) < 1e-5f, $"{child.Name}: {s.GetNormal(v)} is not {facing}");
        }
        failures.AssertNone();
    }

    [Fact]
    public void A_concave_face_under_the_default_mirroring_matrix_faces_as_its_outline_and_covers_its_area()
    {
        using var failures = new LoaderFailures();
        // the L, counter-clockwise seen from +Z in the file; the matrix mirrors Z, so it should face -Z afterwards
        var text = "v 2 1 0\nv 1 1 0\nv 1 2 0\nv 0 2 0\nv 0 0 0\nv 2 0 0\ns off\nf 1 2 3 4 5 6\n";
        var s = Assert.Single(ModelLoader.Load(_world, Write("lmirror.obj", text))!.Surfaces);
        Assert.Equal(4, s.TriangleCount);
        var area = Vector3.Zero;
        for (var t = 0; t < 4; t++)
        {
            var c = Corners(s, t);
            var cross = Vector3.Cross(c[1] - c[0], c[2] - c[0]);
            Assert.True(cross.Z < 0, "a triangle faces the wrong way");
            area += cross / 2;
            Assert.Equal(new Vector3(0, 0, -1), s.GetNormal(s.TriangleVertex(t, 0)));
        }
        Assert.Equal(-3f, area.Z, 4);
        failures.AssertNone();
    }

    #region materials

    const string OneTriangle = "v 0 0 0\nv 1 0 0\nv 0 1 0\n";

    /// <summary>A model of one triangle using material <paramref name="material"/> of <paramref name="mtl"/> (written
    /// beside it as m.mtl); the brush of its only surface.</summary>
    Brush BrushOf(string mtl, string material = "a", string fileName = "m")
    {
        Write(fileName + ".mtl", mtl);
        var model = ModelLoader.Load(_world, Write(fileName + ".obj", $"mtllib {fileName}.mtl\n" + OneTriangle + $"usemtl {material}\nf 1 2 3\n"))!;
        return Assert.Single(model.Surfaces).GetBrush();
    }

    void WriteTexture(string relative, byte r = 255)
    {
        var path = Path.Combine(_temp, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, B3dFiles.Bmp(r, 0, 0));
    }

    static string TextureName(Brush brush) => Path.GetFileName(brush.GetTexture()!.Name);

    [Fact]
    public void Kd_and_d_become_colour_and_alpha()
    {
        using var failures = new LoaderFailures();
        var brush = BrushOf("newmtl a\nKd 1 0.5 0.25\nd 0.5\n");
        Assert.Equal(new Vector3(1, 0.5f, 0.25f), brush.Rgb);
        Assert.Equal(0.5f, brush.Alpha);
        failures.AssertNone();
    }

    [Fact]
    public void Tr_is_used_only_without_d()
    {
        using var failures = new LoaderFailures();
        Assert.Equal(0.75f, BrushOf("newmtl a\nTr 0.25\n", fileName: "tr1").Alpha);
        Assert.Equal(0.5f, BrushOf("newmtl a\nd 0.5\nTr 0.25\n", fileName: "tr2").Alpha);
        Assert.Equal(0.5f, BrushOf("newmtl a\nTr 0.25\nd 0.5\n", fileName: "tr3").Alpha);
        failures.AssertNone();
    }

    [Fact]
    public void Alpha_is_clamped()
    {
        using var failures = new LoaderFailures();
        Assert.Equal(1f, BrushOf("newmtl a\nd 1.5\n", fileName: "c1").Alpha);
        Assert.Equal(0f, BrushOf("newmtl a\nd -1\n", fileName: "c2").Alpha);
        failures.AssertNone();
    }

    [Fact]
    public void A_textured_material_is_white_with_its_texture()
    {
        using var failures = new LoaderFailures();
        WriteTexture("t.bmp");
        var brush = BrushOf("newmtl a\nKd 1 0 0\nmap_Kd t.bmp\n");
        Assert.Equal(Vector3.One, brush.Rgb);
        Assert.Equal("t.bmp", TextureName(brush));
        failures.AssertNone();
    }

    [Fact]
    public void The_worlds_lookup_says_where_the_mtl_file_and_its_textures_are_read_from()
    {
        using var failures = new LoaderFailures();
        var other = Path.Combine(_temp, "other");
        Directory.CreateDirectory(other);
        File.WriteAllText(Path.Combine(other, "m.mtl"), "newmtl a\nmap_Kd t.bmp\n");
        File.WriteAllBytes(Path.Combine(other, "t.bmp"), B3dFiles.Bmp(255, 0, 0));
        var asked = new List<string>();
        _world.ModelFileLookup = path =>
        {
            asked.Add(path);
            var moved = Path.Combine(other, Path.GetFileName(path));
            return File.Exists(moved) ? moved : path;
        };
        var model = ModelLoader.Load(_world, Write("m.obj", "mtllib m.mtl\n" + OneTriangle + "usemtl a\nf 1 2 3\n"))!;
        var texture = Assert.Single(model.Surfaces).GetBrush().GetTexture()!;
        Assert.Equal(Path.Combine(other, "t.bmp"), texture.Name);
        Assert.Contains(Path.Combine(_temp, "m.mtl"), asked);   // the paths as the loader would open them
        Assert.Contains(asked, path => path.EndsWith("t.bmp", StringComparison.Ordinal) && !path.StartsWith(other, StringComparison.Ordinal));
        failures.AssertNone();
    }

    [Fact]
    public void Mtl_keywords_are_read_in_any_case_and_obj_keywords_are_not()
    {
        using var failures = new LoaderFailures();
        WriteTexture("t.bmp");
        Assert.Equal(new Vector3(1, 0, 0), BrushOf("newmtl a\nkd 1 0 0\n", fileName: "k1").Rgb);
        Assert.Equal(new Vector3(0, 1, 0), BrushOf("NEWMTL a\nKD 0 1 0\n", fileName: "k2").Rgb);
        Assert.Equal("t.bmp", TextureName(BrushOf("newmtl a\nmap_kd t.bmp\n", fileName: "k3")));
        Assert.Equal("t.bmp", TextureName(BrushOf("newmtl a\nMap_Kd t.bmp\n", fileName: "k4")));
        Assert.Null(ModelLoader.Load(_world, Write("upper.obj", "V 0 0 0\nV 1 0 0\nV 0 1 0\nF 1 2 3\n")));
        failures.AssertNone();
    }

    [Fact]
    public void A_hash_inside_a_material_name_is_part_of_the_name()
    {
        // 3ds Max names its materials "Material #25"; two of them must stay two materials
        using var failures = new LoaderFailures();
        Write("max.mtl", "# 3ds Max\nnewmtl Material #25\nKd 1 0 0\nnewmtl Material #26\nKd 0 0 1\n");
        var text = "mtllib max.mtl\n" + OneTriangle + "usemtl Material #25\nf 1 2 3\nusemtl Material #26\nf 1 3 2\n";
        var model = ModelLoader.Load(_world, Write("max.obj", text))!;
        Assert.Equal([new Vector3(1, 0, 0), new Vector3(0, 0, 1)],
            model.Surfaces.Select(s => s.GetBrush().Rgb).OrderByDescending(c => c.X));
        failures.AssertNone();
    }

    [Fact]
    public void A_hash_inside_names_of_objects_libraries_and_textures_is_kept()
    {
        using var failures = new LoaderFailures();
        WriteTexture("wood#2.bmp");
        Assert.Equal("wood#2.bmp", TextureName(BrushOf("newmtl a\nmap_Kd wood#2.bmp\n", fileName: "lib#1")));
        var root = ModelLoader.LoadAnimated(_world, Write("named.obj", "o part #3\n" + OneTriangle + "f 1 2 3\n"))!;
        Assert.Equal("part #3", Assert.Single(root.Children).Name);
        failures.AssertNone();
    }

    [Fact]
    public void A_hash_still_starts_a_comment_on_number_lines_and_at_the_start_of_any_line()
    {
        using var failures = new LoaderFailures();
        var text = "  # a comment line\n#o hidden\nv 0 0 0 # first\nv 1 0 0#second\nv 0 1 0\ns 1 # smooth\nf 1 2 3 # face\n";
        var root = ModelLoader.LoadAnimated(_world, Write("comments.obj", text))!;
        var child = Assert.Single(root.Children);
        Assert.Equal("", child.Name);
        Assert.Equal(1, Assert.Single(((Model)child).Surfaces).TriangleCount);
        failures.AssertNone();
    }

    [Fact]
    public void A_texture_is_loaded_when_its_material_is_first_used()
    {
        using var failures = new LoaderFailures();
        WriteTexture("t.bmp");
        WriteTexture("u.bmp");
        Write("lazy.mtl", "newmtl a\nmap_Kd t.bmp\nnewmtl b\nmap_Kd u.bmp\n");
        var path = Write("lazy.obj", "mtllib lazy.mtl\n" + OneTriangle + "usemtl a\nf 1 2 3\nusemtl a\nf 1 3 2\n");
        var context = new ModelReadContext(_world, path, File.ReadAllBytes(path), new Bolt.Scene.Geom.BTransform(), LoadHints.None, null);
        try
        {
            var model = new LoaderObj().Read(context)!;
            Assert.Equal(1, context.TextureFileCount);   // t.bmp only: u.bmp's material was never used
            Assert.Single(model.Children);
        }
        finally
        {
            context.ReleaseTextures();
            context.FreeAll();
        }
        failures.AssertNone();
    }

    [Fact]
    public void Map_options_are_skipped()
    {
        using var failures = new LoaderFailures();
        WriteTexture("t.bmp");
        var brush = BrushOf("newmtl a\nmap_Kd -s 2 2 1 -clamp on -bm 0.5 t.bmp\n");
        Assert.Equal("t.bmp", TextureName(brush));
        failures.AssertNone();
    }

    [Fact]
    public void Map_d_of_the_same_file_loads_the_texture_with_alpha()
    {
        using var failures = new LoaderFailures();
        WriteTexture("t.bmp");
        WriteTexture("u.bmp");
        Assert.True((BrushOf("newmtl a\nmap_Kd t.bmp\nmap_d t.bmp\n", fileName: "d1").GetTexture()!.Flags & TextureFlags.Alpha) != 0);
        Assert.True((BrushOf("newmtl a\nmap_d t.bmp\nmap_Kd t.bmp\n", fileName: "d2").GetTexture()!.Flags & TextureFlags.Alpha) != 0);
        Assert.True((BrushOf("newmtl a\nmap_Kd t.bmp\nmap_d u.bmp\n", fileName: "d3").GetTexture()!.Flags & TextureFlags.Alpha) == 0);
        failures.AssertNone();
    }

    [Theory]
    [InlineData(0.5, 250, 2, 0.125)]
    [InlineData(0.5, 900, 2, 0.45)]
    [InlineData(1, 5000, 2, 1.0)]
    [InlineData(1, 500, 1, 0.0)]
    [InlineData(1, 500, 0, 0.0)]
    public void Shininess_follows_the_rule(double ks, double ns, int illum, double expected)
    {
        var strength = new Bolt.Scene.Geom.BVector((float)ks, (float)ks, (float)ks);
        Assert.Equal((float)expected, ObjMaterials.Shininess(strength, (float)ns, illum), 5);
        Assert.Equal(0f, ObjMaterials.Shininess(null, (float)ns, illum));
        Assert.Equal(0f, ObjMaterials.Shininess(strength, null, illum));
    }

    [Fact]
    public void Shininess_without_illum_is_the_rule_and_Ks_is_averaged()
    {
        Assert.Equal(0.25f, ObjMaterials.Shininess(new Bolt.Scene.Geom.BVector(1, 0.5f, 0), 500, null), 5);
    }

    [Fact]
    public void Shininess_reaches_the_brush()
    {
        using var failures = new LoaderFailures();
        Assert.Equal(0.125f, BrushOf("newmtl a\nKs 0.5 0.5 0.5\nNs 250\nillum 2\n", fileName: "sh").Shininess, 5);
        failures.AssertNone();
    }

    [Fact]
    public void Usemtl_splits_surfaces_by_material()
    {
        using var failures = new LoaderFailures();
        Write("two.mtl", "newmtl red\nKd 1 0 0\nnewmtl blue\nKd 0 0 1\n");
        var text = "mtllib two.mtl\nv 0 0 0\nv 1 0 0\nv 0 1 0\nv 0 0 1\nv 1 0 1\nv 0 1 1\n"
            + "usemtl red\nf 1 2 3\nusemtl blue\nf 4 5 6\nusemtl red\nf 1 2 3\nusemtl blue\nf 4 5 6\n";
        var model = ModelLoader.Load(_world, Write("two.obj", text))!;
        Assert.Equal(2, model.Surfaces.Count);
        Assert.All(model.Surfaces, s => Assert.Equal(2, s.TriangleCount));
        Assert.Equal([new Vector3(1, 0, 0), new Vector3(0, 0, 1)], model.Surfaces.Select(s => s.GetBrush().Rgb).OrderByDescending(c => c.X));
        failures.AssertNone();
    }

    [Fact]
    public void Faces_without_a_material_are_white()
    {
        using var failures = new LoaderFailures();
        Write("w.mtl", "newmtl a\nKd 1 0 0\nd 0.5\n");
        foreach (var text in new[] { "f 1 2 3\n", "usemtl nothing\nf 1 2 3\n" })
        {
            var model = ModelLoader.Load(_world, Write("w.obj", "mtllib w.mtl\n" + OneTriangle + text))!;
            var brush = Assert.Single(model.Surfaces).GetBrush();
            Assert.Equal(Vector3.One, brush.Rgb);
            Assert.Equal(1f, brush.Alpha);
        }
        failures.AssertNone();
    }

    [Fact]
    public void A_missing_mtl_still_loads_the_geometry()
    {
        using var failures = new LoaderFailures();
        var model = ModelLoader.Load(_world, Write("none.obj", "mtllib none.mtl\n" + OneTriangle + "usemtl a\nf 1 2 3\n"))!;
        Assert.Equal(1, Assert.Single(model.Surfaces).TriangleCount);
        failures.AssertNone();
    }

    [Fact]
    public void Mtllib_names_with_spaces_are_tried_whole_then_split()
    {
        using var failures = new LoaderFailures();
        Assert.Equal(new Vector3(1, 0, 0), BrushOf("newmtl a\nKd 1 0 0\n", fileName: "my mats").Rgb);   // "mtllib my mats.mtl"
        Write("a.mtl", "newmtl ra\nKd 1 0 0\n");
        Write("b.mtl", "newmtl gb\nKd 0 1 0\n");
        var text = "mtllib a.mtl b.mtl\nv 0 0 0\nv 1 0 0\nv 0 1 0\nusemtl ra\nf 1 2 3\nusemtl gb\nf 1 3 2\n";
        var model = ModelLoader.Load(_world, Write("split.obj", text))!;
        Assert.Equal(2, model.Surfaces.Count);
        Assert.Equal([new Vector3(1, 0, 0), new Vector3(0, 1, 0)], model.Surfaces.Select(s => s.GetBrush().Rgb).OrderByDescending(c => c.X));
        failures.AssertNone();
    }

    [Fact]
    public void A_texture_with_spaces_and_a_Windows_path_is_found_beside_the_model()
    {
        using var failures = new LoaderFailures();
        WriteTexture("My Wood.bmp");
        var brush = BrushOf("newmtl a\nmap_Kd textures\\My Wood.bmp\n");
        Assert.Equal("My Wood.bmp", TextureName(brush));
        Assert.True(brush.GetTexture()!.FrameCount > 0, "the texture was not found");
        failures.AssertNone();
    }

    [Fact]
    public void A_texture_written_relative_to_the_mtl_folder_is_found()
    {
        using var failures = new LoaderFailures();
        Directory.CreateDirectory(Path.Combine(_temp, "m", "mats"));
        WriteTexture(Path.Combine("m", "mats", "tex", "t.bmp"));
        File.WriteAllText(Path.Combine(_temp, "m", "mats", "a.mtl"), "newmtl a\nmap_Kd tex/other.bmp\nmap_Kd tex/t.bmp\n");
        var model = ModelLoader.Load(_world, Write(Path.Combine("m", "r.obj"), "mtllib mats/a.mtl\n" + OneTriangle + "usemtl a\nf 1 2 3\n"))!;
        var texture = Assert.Single(model.Surfaces).GetBrush().GetTexture()!;
        Assert.Equal("t.bmp", Path.GetFileName(texture.Name));
        Assert.True(texture.FrameCount > 0, "the texture was not found");
        failures.AssertNone();
    }

    [Fact]
    public void A_later_newmtl_of_the_same_name_replaces_the_earlier()
    {
        using var failures = new LoaderFailures();
        Assert.Equal(new Vector3(0, 1, 0), BrushOf("newmtl a\nKd 1 0 0\nnewmtl a\nKd 0 1 0\n").Rgb);
        failures.AssertNone();
    }

    [Fact]
    public void A_network_mtl_name_is_never_opened()
    {
        using var failures = new LoaderFailures();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var model = ModelLoader.Load(_world, Write("net.obj", "mtllib \\\\server\\share\\a.mtl\n" + OneTriangle + "usemtl a\nf 1 2 3\n"))!;
        Assert.Equal(1, Assert.Single(model.Surfaces).TriangleCount);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), "a network name was probably opened");
        failures.AssertNone();
    }

    #endregion

    #region damage

    /// <summary>Every warning the world raises from now on, as (key, text).</summary>
    List<(string Key, string Text)> Warnings()
    {
        var seen = new List<(string, string)>();
        _world.Warning += (key, text) => seen.Add((key, text));
        return seen;
    }

    /// <summary>The time a load may take: these tests catch a hang or quadratic work, not speed, so the limit is far
    /// above what a load needs and a slow test node does not trip it.</summary>
    static readonly TimeSpan Quick = TimeSpan.FromSeconds(10);

    [Fact]
    public void A_face_naming_a_missing_position_is_skipped_and_warned()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        var path = Write("w.obj", Triangle3 + "f 1 2 3\nf 1 2 99\n");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var model = ModelLoader.Load(_world, path)!;
        Assert.True(watch.Elapsed < Quick);
        Assert.Equal(1, Assert.Single(model.Surfaces).TriangleCount);
        var (key, text) = Assert.Single(warnings);
        Assert.Equal("obj LoadMesh " + Path.GetFullPath(path), key);
        Assert.Equal("LoadMesh \"w.obj\": 1 line skipped; line 5: the face names position 99 of 3", text);
        failures.AssertNone();
    }

    [Fact]
    public void A_forward_reference_is_damage()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        var model = ModelLoader.Load(_world, Write("fwd.obj", "v 0 0 0\nv 1 0 0\nf 1 2 3\nv 0 1 0\nf 1 2 3\n"))!;
        Assert.Equal(1, Assert.Single(model.Surfaces).TriangleCount);
        Assert.Equal("LoadMesh \"fwd.obj\": 1 line skipped; line 3: the face names position 3 of 2", Assert.Single(warnings).Text);
        failures.AssertNone();
    }

    [Fact]
    public void Index_zero_and_huge_indices_are_skipped()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        var model = ModelLoader.Load(_world, Write("idx.obj", Triangle3 + "f 0 1 2\nf 1 2 1000000000000\nf 1 2 3\n"))!;
        Assert.Equal(1, Assert.Single(model.Surfaces).TriangleCount);
        Assert.Equal("LoadMesh \"idx.obj\": 2 lines skipped; line 4: the face names position 0 of 3", Assert.Single(warnings).Text);
        failures.AssertNone();
    }

    [Fact]
    public void A_bad_number_skips_its_line_but_keeps_the_numbering()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        var model = ModelLoader.Load(_world, Write("num.obj", "v 0 0 0\nv 1 x 0\nv 1 0 0\nv 0 1 0\nf 1 3 4\nf 1 2 3\n"))!;
        var s = Assert.Single(model.Surfaces);
        Assert.Equal(1, s.TriangleCount);
        Assert.Equal(Good, Corners(s, 0));
        Assert.Equal("LoadMesh \"num.obj\": 2 lines skipped; line 2: the number \"x\" cannot be read", Assert.Single(warnings).Text);
        failures.AssertNone();
    }

    [Theory]
    [InlineData("v nan 0 0", "the number \"nan\" cannot be read")]
    [InlineData("v 1e39 0 0", "the number \"1e39\" cannot be read")]
    [InlineData("v 0 -infinity 0", "the number \"-infinity\" cannot be read")]
    [InlineData("v 0 0", "the line needs 3 numbers")]
    public void NaN_and_infinity_are_bad_numbers(string line, string reason)
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        var model = ModelLoader.Load(_world, Write("nan.obj", line + "\n" + Triangle3 + "f 2 3 4\n"))!;
        Assert.Equal(1, Assert.Single(model.Surfaces).TriangleCount);
        Assert.Equal("LoadMesh \"nan.obj\": 1 line skipped; line 1: " + reason, Assert.Single(warnings).Text);
        failures.AssertNone();
    }

    [Fact]
    public void A_face_of_fewer_than_three_corners_is_skipped()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        var model = ModelLoader.Load(_world, Write("two.obj", Triangle3 + "f 1 2\nf 1 2 3\n"))!;
        Assert.Equal(1, Assert.Single(model.Surfaces).TriangleCount);
        Assert.Equal("LoadMesh \"two.obj\": 1 line skipped; line 4: the face has fewer than 3 corners", Assert.Single(warnings).Text);
        failures.AssertNone();
    }

    [Fact]
    public void A_vt_or_vn_that_does_not_exist_is_ignored_for_its_corner()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        var model = ModelLoader.Load(_world, Write("novt.obj", Triangle3 + "f 1/5/7 2/0 3//9\n"))!;
        Assert.Equal(1, Assert.Single(model.Surfaces).TriangleCount);
        Assert.Empty(warnings);
        failures.AssertNone();
    }

    [Fact]
    public void The_warning_counts_lines_and_names_the_first()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        ModelLoader.Load(_world, Write("three.obj", Triangle3 + "f 1 2 7\nf 1 8 3\nf 9 2 3\nf 1 2 3\n"));
        Assert.Equal("LoadMesh \"three.obj\": 3 lines skipped; line 4: the face names position 7 of 3", Assert.Single(warnings).Text);
        failures.AssertNone();
    }

    [Fact]
    public void The_warning_names_LoadAnimMesh_when_loaded_as_a_tree()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        Assert.NotNull(ModelLoader.LoadAnimated(_world, Write("tree.obj", Triangle3 + "f 1 2 3\nf 1 2 4\n")));
        Assert.Equal("LoadAnimMesh \"tree.obj\": 1 line skipped; line 5: the face names position 4 of 3", Assert.Single(warnings).Text);
        failures.AssertNone();
    }

    [Fact]
    public void A_file_without_triangles_gives_null()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        var rubbish = new byte[100_000];
        new Random(20261206).NextBytes(rubbish);
        var png = new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R', 0xFF, 0xFE, 0x80 };
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.Null(ModelLoader.Load(_world, Write("empty.obj", "")));
        Assert.Null(ModelLoader.Load(_world, Write("positions.obj", Triangle3)));
        Assert.Null(ModelLoader.Load(_world, WriteBytes("rubbish.obj", rubbish)));
        Assert.Null(ModelLoader.Load(_world, WriteBytes("image.obj", png)));
        Assert.True(watch.Elapsed < Quick);
        Assert.Empty(warnings);   // nothing loaded and nothing skipped: the null is the answer
        failures.AssertNone();
    }

    [Fact]
    public void A_file_cut_in_the_middle_of_a_line_loads_what_was_whole()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        var model = ModelLoader.Load(_world, Write("cut.obj", Triangle3 + "f 1 2 3\nf 1 2"))!;
        Assert.Equal(1, Assert.Single(model.Surfaces).TriangleCount);
        Assert.Single(warnings);
        var cutNumber = ModelLoader.Load(_world, Write("cut2.obj", Triangle3 + "f 1 2 3\nv 1 2 3e"))!;
        Assert.Equal(1, Assert.Single(cutNumber.Surfaces).TriangleCount);
        Assert.Equal(2, warnings.Count);
        failures.AssertNone();
    }

    [Fact]
    public void A_face_of_100000_corners_loads_quickly()
    {
        using var failures = new LoaderFailures();
        const int n = 100_000;
        var text = new StringBuilder();
        for (var k = 0; k < n; k++)
        {
            var angle = 2 * Math.PI * k / n;
            text.Append(System.Globalization.CultureInfo.InvariantCulture, $"v {Math.Cos(angle):R} {Math.Sin(angle):R} 0\n");
        }
        text.Append('f');
        for (var k = 1; k <= n; k++) text.Append(' ').Append(k);
        text.Append('\n');
        var path = Write("circle.obj", text.ToString());
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var model = ModelLoader.Load(_world, path)!;
        Assert.True(watch.Elapsed < Quick, $"took {watch.Elapsed}");
        // the fan drops the few triangles whose corners are collinear in single precision
        Assert.InRange(model.Surfaces.Sum(s => s.TriangleCount), n - 100, n - 2);
        failures.AssertNone();
    }

    [Fact]
    public void Five_megabytes_of_faces_without_positions_give_null_quickly()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        var path = Write("faces.obj", string.Concat(Enumerable.Repeat("f 1 2 3\n", 5 * 1024 * 1024 / 8)));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.Null(ModelLoader.Load(_world, path));
        Assert.True(watch.Elapsed < Quick, $"took {watch.Elapsed}");
        // a load that gives nothing still says what it skipped
        Assert.Equal($"LoadMesh \"faces.obj\": {5 * 1024 * 1024 / 8} lines skipped; line 1: the face names position 1 of 0",
            Assert.Single(warnings).Text);
        failures.AssertNone();
    }

    [Fact]
    public void A_load_that_gives_null_after_skipping_lines_warns()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        var path = Write("bad.obj", "v 1 2\nf 1 2 3\n");
        Assert.Null(ModelLoader.Load(_world, path));
        var (key, text) = Assert.Single(warnings);
        Assert.Equal("obj LoadMesh " + Path.GetFullPath(path), key);
        Assert.Equal("LoadMesh \"bad.obj\": 2 lines skipped; line 1: the line needs 3 numbers", text);
        failures.AssertNone();
    }

    [Fact]
    public void Distinct_missing_material_libraries_by_the_hundred_thousand_load_quickly()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        const int names = 100_000;
        var text = new StringBuilder();
        for (var k = 0; k < names; k++) text.Append("mtllib missing").Append(k).Append(".mtl\n");
        var path = Write("distinct.obj", text + Triangle3 + "f 1 2 3\n");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var model = ModelLoader.Load(_world, path)!;
        Assert.True(watch.Elapsed < Quick, $"took {watch.Elapsed}");
        Assert.Equal(1, Assert.Single(model.Surfaces).TriangleCount);
        Assert.Equal($"LoadMesh \"distinct.obj\": {names} lines skipped; line 1: the .mtl file \"missing0.mtl\" cannot be read",
            Assert.Single(warnings).Text);
        failures.AssertNone();
    }

    [Fact]
    public void An_mtl_that_is_an_obj_file_loads_no_material()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        var model = ModelLoader.Load(_world, Write("self.obj", "mtllib self.obj\n" + Triangle3 + "usemtl a\nf 1 2 3\n"))!;
        var brush = Assert.Single(model.Surfaces).GetBrush();
        Assert.Equal(Vector3.One, brush.Rgb);
        Assert.Equal("LoadMesh \"self.obj\": 1 line skipped; line 5: the material \"a\" is not defined", Assert.Single(warnings).Text);
        failures.AssertNone();
    }

    [Fact]
    public void Each_command_warns_once_per_file()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        var path = Write("cmd.obj", Triangle3 + "f 1 2 3\nf 1 2 9\n");
        ModelLoader.Load(_world, path);
        ModelLoader.LoadAnimated(_world, path);
        ModelLoader.Load(_world, path);
        Assert.Equal(2, warnings.Count);
        Assert.StartsWith("LoadMesh \"cmd.obj\"", warnings[0].Text);
        Assert.StartsWith("LoadAnimMesh \"cmd.obj\"", warnings[1].Text);
        failures.AssertNone();
    }

    [Fact]
    public void Text_quoted_from_the_file_is_cut_and_cleaned()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        ModelLoader.Load(_world, Write("long.obj", "v " + new string('x', 1 << 20) + " 0 0\n" + Triangle3 + "f 2 3 4\n"));
        var text = Assert.Single(warnings).Text;
        Assert.True(text.Length < 200, text.Length.ToString());
        Assert.Contains("...", text);
        ModelLoader.Load(_world, Write("ctl.obj", "v 1\u0001\u001b 0 0\n" + Triangle3 + "f 2 3 4\n"));
        Assert.Contains("\"1??\"", warnings[1].Text);
        failures.AssertNone();
    }

    [Fact]
    public void One_missing_number_is_singular()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        ModelLoader.Load(_world, Write("vt.obj", "vt\n" + Triangle3 + "f 1 2 3\n"));
        Assert.EndsWith("line 1: the line needs 1 number", Assert.Single(warnings).Text);
        failures.AssertNone();
    }

    [Fact]
    public void A_missing_mtl_is_warned_once_per_line()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        ModelLoader.Load(_world, Write("nomtl.obj", "mtllib gone.mtl\n" + Triangle3 + "f 1 2 3\n"));
        Assert.Equal("LoadMesh \"nomtl.obj\": 1 line skipped; line 1: the .mtl file \"gone.mtl\" cannot be read", Assert.Single(warnings).Text);
        failures.AssertNone();
    }

    [Fact]
    public void A_mtllib_line_with_several_unreadable_names_counts_once()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        ModelLoader.Load(_world, Write("many.obj", "mtllib a.mtl b.mtl c.mtl\n" + Triangle3 + "f 1 2 3\n"));
        Assert.StartsWith("LoadMesh \"many.obj\": 1 line skipped; line 1:", Assert.Single(warnings).Text);
        failures.AssertNone();
    }

    [Fact]
    public void The_same_mtl_named_by_many_lines_is_read_once()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        Write("a.mtl", "newmtl a\nKd 0 1 0\n");
        var text = string.Concat(Enumerable.Repeat("mtllib a.mtl\n", 100_000)) + Triangle3 + "usemtl a\nf 1 2 3\n";
        var path = Write("rep.obj", text);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var model = ModelLoader.Load(_world, path)!;
        Assert.True(watch.Elapsed < Quick, $"took {watch.Elapsed}");
        Assert.Equal(new Vector3(0, 1, 0), Assert.Single(model.Surfaces).GetBrush().Rgb);
        Assert.Empty(warnings);   // a repeat is not a skip
        failures.AssertNone();
    }

    [Fact]
    public void The_same_missing_mtl_named_by_many_lines_is_quick()
    {
        using var failures = new LoaderFailures();
        var warnings = Warnings();
        var path = Write("repgone.obj", string.Concat(Enumerable.Repeat("mtllib gone.mtl\n", 100_000)) + Triangle3 + "f 1 2 3\n");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.NotNull(ModelLoader.Load(_world, path));
        Assert.True(watch.Elapsed < Quick, $"took {watch.Elapsed}");
        Assert.StartsWith("LoadMesh \"repgone.obj\": 100000 lines skipped; line 1:", Assert.Single(warnings).Text);
        failures.AssertNone();
    }

    static readonly string[] Maps = ["map_Kd -s 1 1 1", "map_Kd -clamp on", "map_Kd -o 1", "map_Kd -o 1 2 3", "map_Kd -bm"];

    [Theory]
    [InlineData("map_Kd -s 1 1 1")]
    [InlineData("map_Kd -clamp on")]
    [InlineData("map_Kd -o 1")]
    [InlineData("map_Kd -o 1 2 3")]
    [InlineData("map_Kd -bm")]
    public void A_map_with_only_options_is_ignored_and_Kd_is_the_colour(string map)
    {
        using var failures = new LoaderFailures();
        var brush = BrushOf("newmtl a\nKd 1 0 0\n" + map + "\n", fileName: "opts" + Array.IndexOf(Maps, map));
        Assert.Equal(new Vector3(1, 0, 0), brush.Rgb);
        Assert.Null(brush.GetTexture());
        failures.AssertNone();
    }

    [Fact]
    public void An_origin_option_with_too_few_numbers_before_the_file_name_takes_the_name()
    {
        using var failures = new LoaderFailures();
        WriteTexture("t.bmp");
        var brush = BrushOf("newmtl a\nmap_Kd -o 1 t.bmp\n");   // -o takes up to three numbers: one is enough
        Assert.Equal("t.bmp", TextureName(brush));
        failures.AssertNone();
    }

    [Fact]
    public void An_mtl_naming_itself_does_not_recurse()
    {
        using var failures = new LoaderFailures();
        var brush = BrushOf("mtllib selfref.mtl\nnewmtl a\nKd 0 1 0\nmtllib selfref.mtl\n", fileName: "selfref");
        Assert.Equal(new Vector3(0, 1, 0), brush.Rgb);
        failures.AssertNone();
    }

    #endregion
}
