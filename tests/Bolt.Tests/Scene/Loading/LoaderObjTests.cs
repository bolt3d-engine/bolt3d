using System.Numerics;
using System.Text;
using Bolt.Scene;
using Bolt.Scene.Loading;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// <see cref="ModelLoader"/> with the <c>.obj</c> loader (<see cref="LoaderObj"/>): text reading, objects, triangle
/// geometry and the loader matrix. There is no real Blitz3D to compare with (it cannot load OBJ): the expected numbers
/// follow the design (docs/superpowers/specs/2026-12-06-obj-loader-design.md). Headless.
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
}
