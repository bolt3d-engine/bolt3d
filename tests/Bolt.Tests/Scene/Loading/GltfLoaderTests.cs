using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using Bolt.Scene;
using Bolt.Scene.Geom;
using Bolt.Scene.Loading;
using SharpGLTF.Schema2;
using Xunit.Abstractions;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// The glTF loader's node tree, meshes and coordinate space (<see cref="GltfLoader"/>, <see cref="GltfSpace"/>): each
/// test writes a file with <see cref="GltfWriter"/> (values in glTF's right-handed space), loads it through
/// <see cref="ModelLoader"/> and compares with what the design says the engine's left-handed tree must hold. No
/// exception may escape a format, so every test records them (<see cref="LoaderFailures"/>). Headless.
/// </summary>
public sealed class GltfLoaderTests(ITestOutputHelper output) : IDisposable
{
    readonly World _world = new();
    readonly string _temp = Path.Combine(Path.GetTempPath(), "bolt-gltf-loader-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        _world.Dispose();
        try { Directory.Delete(_temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    // ---------------------------------------------------------------- writing

    static readonly Vector3[] TrianglePositions = [new(0, 0, 0), new(1, 0, 0), new(0, 1, 0)];

    static readonly Vector3[] QuadPositions = [new(0, 0, 0), new(1, 0, 0), new(0, 1, 0), new(1, 1, 0)];

    static Dictionary<string, int> Attributes(GltfWriter w, Vector3[] positions, Vector3[]? normals = null)
    {
        var attributes = new Dictionary<string, int> { ["POSITION"] = w.AddAccessor<Vector3>(positions, "VEC3", GltfWriter.Float) };
        if (normals is not null) attributes["NORMAL"] = w.AddAccessor<Vector3>(normals, "VEC3", GltfWriter.Float);
        return attributes;
    }

    static Vector3[] Repeat(Vector3 value, int count) => [.. Enumerable.Repeat(value, count)];

    /// <summary>A mesh of one primitive over <paramref name="positions"/> with normals towards +Z, indexed with
    /// 16-bit indices when <paramref name="indices"/> is given.</summary>
    static int FlatMesh(GltfWriter w, Vector3[] positions, ushort[]? indices = null, int mode = 4) =>
        w.AddMesh(new GltfWriter.Primitive(Attributes(w, positions, Repeat(Vector3.UnitZ, positions.Length)),
            indices is null ? -1 : w.AddAccessor<ushort>(indices, "SCALAR", GltfWriter.UnsignedShort), Mode: mode));

    /// <summary>The triangle of the first test on a node named "triangle".</summary>
    static GltfWriter Triangle()
    {
        var w = new GltfWriter();
        w.SetMesh(w.AddNode("triangle"), FlatMesh(w, TrianglePositions, [0, 1, 2]));
        return w;
    }

    static JsonObject NodeJson(GltfWriter w, int node) => (JsonObject)w.Json["nodes"]![node]!;

    static JsonObject AccessorJson(GltfWriter w, int accessor) => (JsonObject)w.Json["accessors"]![accessor]!;

    /// <summary>Gives <paramref name="node"/> a matrix: 16 numbers in glTF's column-major order, which is the memory
    /// order of a matrix built the System.Numerics way (see <see cref="GltfWriter"/>).</summary>
    static void SetMatrix(GltfWriter w, int node, Matrix4x4 m) =>
        NodeJson(w, node)["matrix"] = new JsonArray(
            m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43, m.M44);

    // ---------------------------------------------------------------- loading

    Entity LoadAnimated(string path) =>
        ModelLoader.LoadAnimated(_world, path) ?? throw new Xunit.Sdk.XunitException(Path.GetFileName(path) + " did not load");

    Entity LoadAnimated(GltfWriter w, string name = "model") => LoadAnimated(w.WriteGltf(_temp, name));

    /// <summary>The file is refused: null, exactly one problem sentence (returned), nothing left in the world.</summary>
    string Refused(string path)
    {
        using var problems = new LoaderProblems();
        Assert.Null(ModelLoader.LoadAnimated(_world, path));
        Assert.Empty(_world.Entities);
        var sentence = Assert.Single(problems.Seen);
        Assert.False(string.IsNullOrWhiteSpace(sentence));
        output.WriteLine(sentence);
        return sentence;
    }

    static IEnumerable<Entity> Tree(Entity e) => new[] { e }.Concat(e.Children.SelectMany(Tree));

    static List<Model> ModelsWithSurfaces(Entity root) => [.. Tree(root).OfType<Model>().Where(m => m.Surfaces.Count > 0)];

    /// <summary>Every triangle of <paramref name="model"/> as its three corner positions, in corner order.</summary>
    static List<Vector3[]> Triangles(Model model)
    {
        var list = new List<Vector3[]>();
        foreach (var s in model.Surfaces)
            for (var t = 0; t < s.TriangleCount; t++)
                list.Add([s.GetCoords(s.TriangleVertex(t, 0)), s.GetCoords(s.TriangleVertex(t, 1)), s.GetCoords(s.TriangleVertex(t, 2))]);
        return list;
    }

    static List<Vector3> Vertices(Model model) =>
        [.. model.Surfaces.SelectMany(s => Enumerable.Range(0, s.VertexCount).Select(s.GetCoords))];

    /// <summary>The side a triangle's front is on, by the engine's rule: the cross product its own
    /// <c>UpdateNormals</c> forms (<see cref="Surface"/>), which for the triangles <see cref="World.CreateCube"/> winds
    /// points along the face's outward normal (asserted in the first test).</summary>
    static Vector3 Front(Vector3[] corners) => Vector3.Normalize(Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]));

    /// <summary>A vector to three decimals (a zero never written as "-0").</summary>
    static string Text(Vector3 v)
    {
        static float Rounded(float x) => MathF.Round(x, 3) + 0f;
        return string.Create(CultureInfo.InvariantCulture, $"({Rounded(v.X):0.###}, {Rounded(v.Y):0.###}, {Rounded(v.Z):0.###})");
    }

    /// <summary>A triangle as text that does not depend on which corner comes first.</summary>
    static string Text(Vector3[] corners)
    {
        var first = Enumerable.Range(0, 3).OrderBy(i => Text(corners[i]), StringComparer.Ordinal).First();
        return string.Join(" ", Enumerable.Range(0, 3).Select(i => Text(corners[(first + i) % 3])));
    }

    static List<string> SortedTriangles(Model model) => [.. Triangles(model).Select(Text).Order(StringComparer.Ordinal)];

    /// <summary>The whole tree as text: kind, name, local position and scale, where the rotation turns the Z axis,
    /// vertices, normals, colours and triangles.</summary>
    static string Describe(Entity e, string indent = "")
    {
        var text = new StringBuilder();
        text.Append(indent).Append(e.GetType().Name).Append(" \"").Append(e.Name).Append("\" at ").Append(Text(e.GetPosition()))
            .Append(" scale ").Append(Text(e.GetScale())).Append(" z to ").Append(Text((e.WorldRotation * new BVector(0, 0, 1)).ToNumerics()))
            .AppendLine();
        if (e is Model m)
            foreach (var s in m.Surfaces)
            {
                for (var i = 0; i < s.VertexCount; i++)
                    text.Append(indent).Append("  v ").Append(Text(s.GetCoords(i))).Append(" n ").Append(Text(s.GetNormal(i)))
                        .Append(" c ").Append(s.GetColor(i)).Append(" uv ").Append(s.GetTexCoords(i)).AppendLine();
                for (var t = 0; t < s.TriangleCount; t++)
                    text.Append(indent).Append("  t ").Append(s.TriangleVertex(t, 0)).Append(' ').Append(s.TriangleVertex(t, 1))
                        .Append(' ').Append(s.TriangleVertex(t, 2)).AppendLine();
            }
        foreach (var child in e.Children) text.Append(Describe(child, indent + "  "));
        return text.ToString();
    }

    static void AssertNear(Vector3 expected, Vector3 actual, float tolerance = 1e-5f) =>
        Assert.True(Vector3.Distance(expected, actual) <= tolerance, $"expected {expected}, got {actual}");

    // ---------------------------------------------------------------- space

    [Fact]
    public void Triangle_IsMirroredInXAndFacesTheSameWay()
    {
        using var failures = new LoaderFailures();
        var root = LoadAnimated(Triangle());
        failures.AssertNone();

        var model = Assert.Single(ModelsWithSurfaces(root));
        var surface = Assert.Single(model.Surfaces);
        Assert.Equal(3, surface.VertexCount);
        Assert.Equal(new[] { "(-1, 0, 0)", "(0, 0, 0)", "(0, 1, 0)" }, Vertices(model).Select(Text).Order(StringComparer.Ordinal));
        for (var i = 0; i < 3; i++) Assert.Equal(new Vector3(0, 0, 1), surface.GetNormal(i));

        // the engine's rule, from a shape it winds itself: a cube's triangle is front on the side its normal points to
        var cube = _world.CreateCube();
        var cubeSurface = cube.Surfaces[0];
        AssertNear(cubeSurface.GetNormal(cubeSurface.TriangleVertex(0, 0)), Front(Triangles(cube)[0]));

        // glTF: counter-clockwise seen from +Z is the front, and the normals say +Z; mirrored, the front is still +Z
        AssertNear(new Vector3(0, 0, 1), Front(Assert.Single(Triangles(model))));
    }

    [Fact]
    public void Space_ConvertsPointsRotationsAndMatrices()
    {
        Assert.Equal(new Vector3(-1, 2, 3), GltfSpace.Point(new Vector3(1, 2, 3)).ToNumerics());

        // glTF: a quarter turn about +Y takes +Z to +X and +X to -Z; mirrored in X: +Z to -X, and +X (the image of
        // glTF's -X) to the image of +Z, which is +Z
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        AssertNear(new Vector3(1, 0, 0), Vector3.Transform(Vector3.UnitZ, turn));
        var rotation = GltfSpace.Rotation(turn);
        AssertNear(new Vector3(-1, 0, 0), (rotation * new BVector(0, 0, 1)).ToNumerics());
        AssertNear(new Vector3(0, 0, 1), (rotation * new BVector(1, 0, 0)).ToNumerics());

        // a matrix does to a mirrored point what the file's matrix does to the point, mirrored
        var matrix = Matrix4x4.CreateScale(2, 3, 4) * Matrix4x4.CreateFromQuaternion(Quaternion.CreateFromYawPitchRoll(0.3f, 0.7f, -1.1f))
                     * Matrix4x4.CreateTranslation(5, 6, 7);
        var converted = GltfSpace.Matrix(matrix);
        foreach (var p in new[] { new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 0, 1), new Vector3(1, 2, 3) })
            AssertNear(GltfSpace.Point(Vector3.Transform(p, matrix)).ToNumerics(), (converted * GltfSpace.Point(p)).ToNumerics(), 1e-4f);
    }

    // ---------------------------------------------------------------- the tree

    [Fact]
    public void Tree_NamesParentsOrderAndTransforms()
    {
        var w = new GltfWriter();
        var a = w.AddNode("a");
        w.AddNode("a1", a, new Vector3(1, 2, 3), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2), new Vector3(2, 2, 2));
        w.AddNode(null, a);
        var b = w.AddNode("b");
        SetMatrix(w, b, Matrix4x4.CreateTranslation(4, 5, 6));
        var c = w.AddNode("c", b);
        SetMatrix(w, c, Matrix4x4.CreateScale(2, 3, 4) * Matrix4x4.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2)
                        * Matrix4x4.CreateTranslation(1, 2, 3));
        w.SetMesh(a, FlatMesh(w, TrianglePositions));

        using var failures = new LoaderFailures();
        var root = LoadAnimated(w);
        failures.AssertNone();

        Assert.IsType<Model>(root);
        Assert.Equal("", root.Name);
        Assert.Null(root.Parent);
        Assert.Equal(new[] { "a", "b" }, root.Children.Select(e => e.Name));

        var ea = root.Children[0];
        Assert.IsType<Model>(ea);
        Assert.Equal(new[] { "a1", "" }, ea.Children.Select(e => e.Name));
        Assert.All(ea.Children, e => Assert.IsType<Pivot>(e));

        var a1 = root.FindByName("a1")!;
        Assert.Same(ea.Children[0], a1);
        AssertNear(new Vector3(-1, 2, 3), a1.GetPosition());
        AssertNear(new Vector3(2, 2, 2), a1.GetScale());
        AssertNear(new Vector3(-1, 0, 0), (a1.WorldRotation * new BVector(0, 0, 1)).ToNumerics());

        var eb = root.FindByName("b")!;
        Assert.IsType<Pivot>(eb);
        AssertNear(new Vector3(-4, 5, 6), eb.GetPosition());
        AssertNear(new Vector3(1, 1, 1), eb.GetScale());

        var ec = Assert.Single(eb.Children);
        Assert.Equal("c", ec.Name);
        AssertNear(new Vector3(-1, 2, 3), ec.GetPosition());
        AssertNear(new Vector3(2, 3, 4), ec.GetScale());
        AssertNear(new Vector3(-1, 0, 0), (ec.WorldRotation * new BVector(0, 0, 1)).ToNumerics());
        AssertNear(new Vector3(-5, 7, 9), ec.GetPosition(global: true));
    }

    [Fact]
    public void DuplicateNames_FindChildGivesTheFirst()
    {
        var w = new GltfWriter();
        var x = w.AddNode("x");
        w.AddNode("dup", x, new Vector3(0, 1, 0));
        w.AddNode("dup", t: new Vector3(0, 2, 0));

        using var failures = new LoaderFailures();
        var root = LoadAnimated(w);
        failures.AssertNone();

        Assert.Equal(3, Tree(root).Count(e => e.Name is "x" or "dup"));
        AssertNear(new Vector3(0, 1, 0), root.FindByName("dup")!.GetPosition());
    }

    [Fact]
    public void SceneChoice()
    {
        GltfWriter Two()
        {
            var w = new GltfWriter();
            w.AddNode("zero");
            w.AddNode("one-child", w.AddNode("one"));
            w.AddNode("three");
            return w;
        }
        string[] Names(Entity root) => [.. Tree(root).Skip(1).Select(e => e.Name)];
        using var failures = new LoaderFailures();

        // the default scene; the nodes of the other scene and of no scene are absent
        var w = Two();
        w.Json["scenes"] = new JsonArray(new JsonObject { ["nodes"] = new JsonArray(0) }, new JsonObject { ["nodes"] = new JsonArray(1) });
        w.Json["scene"] = 1;
        Assert.Equal(new[] { "one", "one-child" }, Names(LoadAnimated(w, "default")));

        // no default: the first scene
        w.Json.Remove("scene");
        Assert.Equal(new[] { "zero" }, Names(LoadAnimated(w, "first")));

        // no scenes: every node without a parent
        w.Json.Remove("scenes");
        Assert.Equal(new[] { "zero", "one", "one-child", "three" }, Names(LoadAnimated(w, "none")));
        failures.AssertNone();
    }

    [Fact]
    public void AnimationOnly_ReadsNodesAndNamesButNoMeshes()
    {
        var w = Triangle();
        w.AddNode("bone", 0, new Vector3(1, 0, 0));
        using var failures = new LoaderFailures();
        var root = ModelLoader.Read(_world, w.WriteGltf(_temp, "model"), LoadHints.AnimationOnly);
        failures.AssertNone();

        Assert.NotNull(root);
        Assert.Equal(new[] { "", "triangle", "bone" }, Tree(root).Select(e => e.Name));
        Assert.Empty(ModelsWithSurfaces(root));
        AssertNear(new Vector3(-1, 0, 0), root.FindByName("bone")!.GetPosition());
    }

    // ---------------------------------------------------------------- meshes

    [Fact]
    public void StripAndFan_GiveTheSameTrianglesAsTheList()
    {
        List<string> Load(string name, ushort[] indices, int mode)
        {
            var w = new GltfWriter();
            w.SetMesh(w.AddNode("quad"), FlatMesh(w, QuadPositions, indices, mode));
            var model = Assert.Single(ModelsWithSurfaces(LoadAnimated(w, name)));
            Assert.All(Triangles(model), t => AssertNear(new Vector3(0, 0, 1), Front(t)));
            return SortedTriangles(model);
        }
        using var failures = new LoaderFailures();

        var list = Load("list", [0, 1, 2, 2, 1, 3], 4);
        Assert.Equal(2, list.Count);
        Assert.Equal(list, Load("strip", [0, 1, 2, 3], 5));
        Assert.Equal(list, Load("fan", [1, 3, 2, 0], 6));
        failures.AssertNone();
    }

    [Fact]
    public void LinesAndPoints_AreSkippedWithAProblem()
    {
        var w = new GltfWriter();
        var attributes = Attributes(w, TrianglePositions, Repeat(Vector3.UnitZ, 3));
        w.SetMesh(w.AddNode("mixed"), w.AddMesh(
            new GltfWriter.Primitive(attributes, Mode: 1),
            new GltfWriter.Primitive(attributes, Mode: 0),
            new GltfWriter.Primitive(attributes),
            new GltfWriter.Primitive(attributes, Mode: 3)));

        using var failures = new LoaderFailures();
        using var problems = new LoaderProblems();
        var root = LoadAnimated(w);
        failures.AssertNone();

        Assert.Single(Triangles(Assert.Single(ModelsWithSurfaces(root))));
        output.WriteLine(Assert.Single(problems.Seen));
    }

    /// <summary>What a program hears of the sentences (<see cref="World.Warning"/>, the channel of the OBJ loader's
    /// warning, in its shape): one line per command and file, the first thing left out when the file loads, the
    /// reason when it does not; every sentence still reaches <see cref="ModelLoader.Problem"/>.</summary>
    [Fact]
    public void TheWorldWarnsOncePerCommandAndFile_TheFirstLeftOutOrTheReason()
    {
        var w = new GltfWriter();
        var attributes = Attributes(w, TrianglePositions, Repeat(Vector3.UnitZ, 3));
        w.SetMesh(w.AddNode("mixed"), w.AddMesh(new GltfWriter.Primitive(attributes, Mode: 1), new GltfWriter.Primitive(attributes)));
        SetMatrix(w, w.AddNode("sheared"), new Matrix4x4(1, 0, 0, 0, 1, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1));
        var good = w.WriteGltf(_temp, "leftout");
        var broken = Path.Combine(_temp, "broken.glb");
        var whole = File.ReadAllBytes(Triangle().WriteGlb(_temp, "whole"));
        File.WriteAllBytes(broken, whole[..(whole.Length / 2)]);

        var warnings = new List<(string Key, string Text)>();
        _world.Warning += (key, text) => warnings.Add((key, text));
        using var failures = new LoaderFailures();
        using var problems = new LoaderProblems();

        Assert.NotNull(ModelLoader.LoadAnimated(_world, good));
        var said = problems.Seen;
        Assert.Equal(2, said.Count);   // the lines, the sheared matrix
        var (key, text) = Assert.Single(warnings);
        Assert.Equal("model LoadAnimMesh " + Path.GetFullPath(good), key);
        Assert.Equal("LoadAnimMesh \"leftout.gltf\": " + said[0], text);

        Assert.NotNull(ModelLoader.LoadAnimated(_world, good));   // the same command and file: no second line
        Assert.Single(warnings);
        Assert.Equal(4, problems.Seen.Count);

        Assert.NotNull(ModelLoader.Load(_world, good));           // another command: its own line
        Assert.Equal(2, warnings.Count);
        Assert.StartsWith("LoadMesh \"leftout.gltf\": ", warnings[1].Text);

        var before = problems.Seen.Count;
        Assert.Null(ModelLoader.Load(_world, broken));
        Assert.Null(ModelLoader.Load(_world, broken));
        Assert.Equal(3, warnings.Count);
        Assert.Equal("LoadMesh \"broken.glb\": " + problems.Seen[^1], warnings[2].Text);   // the reason, said last
        Assert.Equal(before + 2, problems.Seen.Count);

        // LoadAnimSeq names itself
        var animated = ModelLoader.LoadAnimated(_world, Triangle().WriteGlb(_temp, "plain"))!;
        Assert.Equal(0, animated.LoadAnimSeq(broken));
        Assert.Equal(4, warnings.Count);
        Assert.StartsWith("LoadAnimSeq \"broken.glb\": ", warnings[3].Text);
        failures.AssertNone();
    }

    [Fact]
    public void PrimitiveWithoutPosition_IsSkipped()
    {
        var w = new GltfWriter();
        var normals = w.AddAccessor<Vector3>(Repeat(Vector3.UnitZ, 3), "VEC3", GltfWriter.Float);
        w.SetMesh(w.AddNode("mesh"), w.AddMesh(
            new GltfWriter.Primitive(new Dictionary<string, int> { ["NORMAL"] = normals }),
            new GltfWriter.Primitive(Attributes(w, TrianglePositions, Repeat(Vector3.UnitZ, 3)))));

        using var failures = new LoaderFailures();
        var root = LoadAnimated(w);
        failures.AssertNone();
        Assert.Single(Triangles(Assert.Single(ModelsWithSurfaces(root))));
    }

    [Fact]
    public void NoIndices()
    {
        var w = new GltfWriter();
        Vector3[] positions = [.. QuadPositions.Take(3), QuadPositions[2], QuadPositions[1], QuadPositions[3], new(9, 9, 9)];
        w.SetMesh(w.AddNode("quad"), FlatMesh(w, positions));

        using var failures = new LoaderFailures();
        var model = Assert.Single(ModelsWithSurfaces(LoadAnimated(w)));
        failures.AssertNone();

        // seven vertices: two triangles, the vertex left over is dropped
        Assert.Equal(2, Triangles(model).Count);
        Assert.Equal(6, Vertices(model).Count);
        Assert.All(Triangles(model), t => AssertNear(new Vector3(0, 0, 1), Front(t)));
    }

    [Theory]
    [InlineData(GltfWriter.UnsignedByte)]
    [InlineData(GltfWriter.UnsignedShort)]
    [InlineData(GltfWriter.UnsignedInt)]
    public void ByteAndShortIndices(int componentType)
    {
        var w = new GltfWriter();
        var indices = componentType switch
        {
            GltfWriter.UnsignedByte => w.AddAccessor<byte>([0, 1, 2, 2, 1, 3], "SCALAR", componentType),
            GltfWriter.UnsignedShort => w.AddAccessor<ushort>([0, 1, 2, 2, 1, 3], "SCALAR", componentType),
            _ => w.AddAccessor<uint>([0, 1, 2, 2, 1, 3], "SCALAR", componentType),
        };
        w.SetMesh(w.AddNode("quad"), w.AddMesh(new GltfWriter.Primitive(Attributes(w, QuadPositions, Repeat(Vector3.UnitZ, 4)), indices)));

        using var failures = new LoaderFailures();
        var model = Assert.Single(ModelsWithSurfaces(LoadAnimated(w)));
        failures.AssertNone();

        Assert.Equal(4, Vertices(model).Count);
        Assert.Equal(
            new[] { "(-1, 0, 0) (0, 0, 0) (0, 1, 0)", "(-1, 0, 0) (0, 1, 0) (-1, 1, 0)" }.Order(StringComparer.Ordinal),
            SortedTriangles(model));
        Assert.All(Triangles(model), t => AssertNear(new Vector3(0, 0, 1), Front(t)));
    }

    [Fact]
    public void MixedPrimitives_ColoursAndNormals()
    {
        var w = new GltfWriter();
        var coloured = Attributes(w, TrianglePositions, Repeat(Vector3.UnitZ, 3));
        coloured["COLOR_0"] = w.AddAccessor<Vector4>([.. Enumerable.Repeat(new Vector4(1, 0.5f, 0, 1), 3)], "VEC4", GltfWriter.Float);
        coloured["TEXCOORD_0"] = w.AddAccessor<Vector2>([new(0, 0), new(1, 0), new(0, 1)], "VEC2", GltfWriter.Float);
        coloured["TEXCOORD_1"] = w.AddAccessor<Vector2>([new(0.25f, 0.5f), new(0.75f, 0.5f), new(0.25f, 1)], "VEC2", GltfWriter.Float);
        var plain = Attributes(w, [.. TrianglePositions.Select(p => p + new Vector3(0, 0, 5))]);
        w.SetMesh(w.AddNode("mesh"), w.AddMesh(new GltfWriter.Primitive(coloured), new GltfWriter.Primitive(plain)));

        using var failures = new LoaderFailures();
        var model = Assert.Single(ModelsWithSurfaces(LoadAnimated(w)));
        failures.AssertNone();

        var seen = 0;
        foreach (var s in model.Surfaces)
            for (var i = 0; i < s.VertexCount; i++)
            {
                seen++;
                Assert.Equal(1, s.GetNormal(i).Length(), 5);
                var isColoured = s.GetCoords(i).Z == 0;
                Assert.Equal(isColoured ? new Color(255, 128, 0, 255) : new Color(255, 255, 255, 255), s.GetColor(i));
                if (!isColoured) continue;
                // texture coordinates as they are in the file, both sets
                var at = Array.IndexOf(TrianglePositions, s.GetCoords(i) * new Vector3(-1, 1, 1));
                Assert.Equal(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1) }[at], s.GetTexCoords(i));
                Assert.Equal(new[] { new Vector2(0.25f, 0.5f), new Vector2(0.75f, 0.5f), new Vector2(0.25f, 1) }[at], s.GetTexCoords(i, 1));
            }
        Assert.Equal(6, seen);
    }

    [Fact]
    public void Colours_AreClampedAndThreeChannelColoursAreOpaque()
    {
        var w = new GltfWriter();
        var attributes = Attributes(w, TrianglePositions, Repeat(Vector3.UnitZ, 3));
        attributes["COLOR_0"] = w.AddAccessor<Vector3>([new(2, -1, 0.2f), new(2, -1, 0.2f), new(2, -1, 0.2f)], "VEC3", GltfWriter.Float);
        w.SetMesh(w.AddNode("mesh"), w.AddMesh(new GltfWriter.Primitive(attributes)));

        using var failures = new LoaderFailures();
        var surface = Assert.Single(Assert.Single(ModelsWithSurfaces(LoadAnimated(w))).Surfaces);
        failures.AssertNone();
        Assert.Equal(new Color(255, 0, 51, 255), surface.GetColor(0));
    }

    [Fact]
    public void MeshOnTwoNodes_IsBuiltTwice()
    {
        var w = new GltfWriter();
        var mesh = FlatMesh(w, TrianglePositions, [0, 1, 2]);
        w.SetMesh(w.AddNode("first"), mesh);
        w.SetMesh(w.AddNode("second", t: new Vector3(10, 0, 0)), mesh);

        using var failures = new LoaderFailures();
        var root = LoadAnimated(w);
        failures.AssertNone();

        var models = ModelsWithSurfaces(root);
        Assert.Equal(new[] { "first", "second" }, models.Select(m => m.Name));
        Assert.NotSame(models[0].Surfaces[0], models[1].Surfaces[0]);
        Assert.Equal(SortedTriangles(models[0]), SortedTriangles(models[1]));
        AssertNear(new Vector3(-10, 0, 0), models[1].GetPosition());

        // each has a mesh of its own
        models[0].Surfaces[0].SetCoords(0, 7, 7, 7);
        Assert.DoesNotContain(new Vector3(7, 7, 7), Vertices(models[1]));
    }

    /// <summary>A tree of two meshes under turned, scaled and moved nodes.</summary>
    internal static GltfWriter PlacedTree()
    {
        var w = new GltfWriter();
        var outer = w.AddNode("outer", t: new Vector3(1, 2, 3), r: Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.6f), s: new Vector3(2, 1, 1));
        var inner = w.AddNode("inner", outer, new Vector3(0, 4, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.4f));
        w.SetMesh(outer, FlatMesh(w, TrianglePositions, [0, 1, 2]));
        w.SetMesh(inner, FlatMesh(w, QuadPositions, [0, 1, 2, 2, 1, 3]));
        return w;
    }

    [Fact]
    public void LoadMesh_CollapseEqualsThePlacedTree()
    {
        var path = PlacedTree().WriteGltf(_temp, "placed");
        using var failures = new LoaderFailures();
        var tree = LoadAnimated(path);
        var collapsed = ModelLoader.Load(_world, path);
        failures.AssertNone();

        Assert.NotNull(collapsed);
        var placed = ModelsWithSurfaces(tree)
            .SelectMany(m => Vertices(m).Select(v => (m.WorldTform * BVector.FromNumerics(v)).ToNumerics()))
            .Select(Text).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(7, placed.Count);
        Assert.Equal(placed, Vertices(collapsed).Select(Text).Order(StringComparer.Ordinal));

        // and the placed tree is the file's, mirrored: the inner quad's far corner
        var inner = Matrix4x4.CreateFromAxisAngle(Vector3.UnitX, -0.4f) * Matrix4x4.CreateTranslation(0, 4, 0);
        var outer = Matrix4x4.CreateScale(2, 1, 1) * Matrix4x4.CreateFromAxisAngle(Vector3.UnitY, 0.6f) * Matrix4x4.CreateTranslation(1, 2, 3);
        var corner = Vector3.Transform(new Vector3(1, 1, 0), inner * outer);
        Assert.Contains(Text(new Vector3(-corner.X, corner.Y, corner.Z)), placed);
    }

    // ---------------------------------------------------------------- containers and outside files

    [Fact]
    public void Glb_And_Embedded_GiveTheSameModel()
    {
        using var failures = new LoaderFailures();
        var expected = Describe(LoadAnimated(PlacedTree().WriteGltf(_temp, "files")));
        Assert.Equal(expected, Describe(LoadAnimated(PlacedTree().WriteGltfEmbedded(_temp, "embedded"))));
        Assert.Equal(expected, Describe(LoadAnimated(PlacedTree().WriteGlb(_temp, "binary"))));
        failures.AssertNone();
        Assert.Contains("Model \"inner\"", expected);
        output.WriteLine(expected);
    }

    [Fact]
    public void Container_IsToldByTheFilesFirstBytesNotItsName()
    {
        using var failures = new LoaderFailures();
        var expected = Describe(LoadAnimated(PlacedTree().WriteGltfEmbedded(_temp, "embedded")));

        // a .glb under the name .gltf, and JSON (with a byte order mark) under the name .glb
        var glb = Path.Combine(_temp, "really-binary.gltf");
        File.Copy(PlacedTree().WriteGlb(_temp, "binary"), glb);
        Assert.Equal(expected, Describe(LoadAnimated(glb)));

        var json = Path.Combine(_temp, "really-text.glb");
        File.WriteAllBytes(json, [0xEF, 0xBB, 0xBF, .. File.ReadAllBytes(Path.Combine(_temp, "embedded.gltf"))]);
        Assert.Equal(expected, Describe(LoadAnimated(json)));
        failures.AssertNone();
    }

    [Fact]
    public void ExternalBuffer_PercentEncodedName_IsFound()
    {
        var w = Triangle();
        w.Json["buffers"]![0]!["uri"] = "sub/my%20buffer.bin";
        var path = w.WriteGltf(_temp, "model");
        Directory.CreateDirectory(Path.Combine(_temp, "sub"));
        File.Move(Path.Combine(_temp, "model.bin"), Path.Combine(_temp, "sub", "my buffer.bin"));

        using var failures = new LoaderFailures();
        Assert.Single(ModelsWithSurfaces(LoadAnimated(path)));
        failures.AssertNone();
    }

    [Fact]
    public void ExternalBuffer_IsReadWhereTheWorldsLookupSays()
    {
        var w = Triangle();
        var path = w.WriteGltf(_temp, "model");
        var other = Path.Combine(_temp, "other");
        Directory.CreateDirectory(other);
        File.Move(Path.Combine(_temp, "model.bin"), Path.Combine(other, "model.bin"));
        _world.ModelFileLookup = file => Path.GetFileName(file) == "model.bin" ? Path.Combine(other, "model.bin") : file;

        using var failures = new LoaderFailures();
        Assert.Single(ModelsWithSurfaces(LoadAnimated(path)));
        failures.AssertNone();
    }

    const string NotBeside = "not a file beside the model";

    /// <summary>A buffer that is not a file beside the model refuses the file, and for that reason (not because the
    /// name happens to be missing): by the loader's rule, or for a name with a scheme or a drive by the library's own
    /// check of buffer URIs, which comes first.</summary>
    [Theory]
    [InlineData("rooted", NotBeside, "Invalid URI")]
    [InlineData("/model.bin", NotBeside, null)]
    [InlineData("//server/share/model.bin", NotBeside, null)]
    [InlineData("\\\\server\\share\\model.bin", NotBeside, null)]
    [InlineData("file:///model.bin", NotBeside, "Invalid URI")]
    [InlineData("http://localhost/model.bin", NotBeside, "Invalid URI")]
    [InlineData("missing.bin", "is missing", null)]
    public void ExternalBuffer_RootedOrNetworkUri_IsRefused(string uri, string reason, string? orReason)
    {
        var w = Triangle();
        // "rooted": the full path of the buffer that does exist, so only a rule can be what refuses it
        w.Json["buffers"]![0]!["uri"] = uri == "rooted" ? Path.Combine(_temp, "model.bin").Replace('\\', '/') : uri;
        var path = w.WriteGltf(_temp, "model");
        Assert.True(File.Exists(Path.Combine(_temp, "model.bin")));

        using var failures = new LoaderFailures();
        var sentence = Refused(path);
        failures.AssertNone();
        Assert.True(sentence.Contains(reason) || (orReason is not null && sentence.Contains(orReason)), sentence);
    }

    GltfLoader.Reading Read(string path, out Model? root)
    {
        var context = new ModelReadContext(_world, path, File.ReadAllBytes(path), BTransform.Identity, LoadHints.None, null);
        var reading = new GltfLoader.Reading(context);
        root = reading.File();
        context.ReleaseTextures();
        if (root is null) context.FreeAll();
        return reading;
    }

    /// <summary>An image is the materials' business: one that is not served leaves the read with a note under its
    /// name (<see cref="GltfLoader.Reading.NotServed"/>) and the model loads.</summary>
    [Theory]
    [InlineData("checker.png", null)]
    [InlineData("missing.png", "is missing")]
    [InlineData("rooted", NotBeside)]
    [InlineData("/checker.png", NotBeside)]
    [InlineData("//server/share/checker.png", NotBeside)]
    [InlineData("\\\\server\\share\\checker.png", NotBeside)]
    [InlineData("file:///checker.png", NotBeside)]
    [InlineData("http://localhost/checker.png", NotBeside)]
    public void Image_ThatIsNotBesideTheModel_IsNotReadAndTheModelStillLoads(string uri, string? reason)
    {
        var w = GltfWriterTests.TexturedTriangle();
        var written = uri == "rooted" ? Path.Combine(_temp, "checker.png").Replace('\\', '/') : uri;
        w.Json["images"]![0]!["uri"] = written;
        var path = w.WriteGltf(_temp, "model");
        Assert.True(File.Exists(Path.Combine(_temp, "checker.png")));

        var reading = Read(path, out var root);
        Assert.NotNull(root);
        Assert.Single(ModelsWithSurfaces(root));
        if (reason is null)
        {
            Assert.Empty(reading.NotServed);
            return;
        }
        var (name, why) = Assert.Single(reading.NotServed);
        Assert.Equal(written, name);
        Assert.Contains(reason, why);
        output.WriteLine(why);
    }

    /// <summary>The sentence for a buffer without bytes is that buffer's own, not the reason some other file of the
    /// model (here a missing image) was not read.</summary>
    [Fact]
    public void BufferWithoutBytes_IsRefusedForItsOwnReason()
    {
        // the buffer is in the file itself and empty; the image is missing
        var embedded = GltfWriterTests.TexturedTriangle();
        embedded.Json["images"]![0]!["uri"] = "missing.png";
        embedded.Json["buffers"]![0]!["uri"] = "data:application/octet-stream;base64,";
        var sentence = Refused(embedded.WriteGltf(_temp, "embedded"));
        Assert.DoesNotContain("missing.png", sentence);

        // both are missing: the sentence names the buffer
        var both = GltfWriterTests.TexturedTriangle();
        both.Json["images"]![0]!["uri"] = "missing.png";
        both.Json["buffers"]![0]!["uri"] = "gone.bin";
        sentence = Refused(both.WriteGltf(_temp, "both"));
        Assert.Contains("gone.bin", sentence);
        Assert.DoesNotContain("missing.png", sentence);
    }

    /// <summary>A name from the file is cut in a problem sentence.</summary>
    [Fact]
    public void LongNames_AreCutInProblemSentences()
    {
        var name = new string('a', 5000) + ".bin";
        var w = Triangle();
        w.Json["buffers"]![0]!["uri"] = name;
        var sentence = Refused(w.WriteGltf(_temp, "model"));
        Assert.Contains(new string('a', GltfLimits.MaxQuotedCharacters) + "...", sentence);
        Assert.True(sentence.Length < GltfLimits.MaxQuotedCharacters + 200, sentence.Length.ToString(CultureInfo.InvariantCulture));

        var image = GltfWriterTests.TexturedTriangle();
        image.Json["images"]![0]!["uri"] = "//server/" + new string('b', 5000);
        var reading = Read(image.WriteGltf(_temp, "image"), out var root);
        Assert.NotNull(root);
        Assert.True(Assert.Single(reading.NotServed).Value.Length < GltfLimits.MaxQuotedCharacters + 200);
        root.Free();

        Assert.Equal(GltfLimits.MaxQuotedCharacters + 3, GltfLoader.Short(new string('c', 100_000)).Length);
        Assert.Equal("short", GltfLoader.Short("short"));

        // and a required extension's name, in the pre-check's sentence
        var extension = Triangle();
        extension.Json["extensionsRequired"] = new JsonArray(new string('x', 5000));
        Assert.True(Refused(extension.WriteGltf(_temp, "extension")).Length < GltfLimits.MaxQuotedCharacters + 200);
    }

    // ---------------------------------------------------------------- mirrored nodes and matrices that are not exact

    /// <summary>The front of each of <paramref name="model"/>'s triangles where the entity stands: its corners moved
    /// by the entity's world transform, then the engine's rule.</summary>
    static List<Vector3> WorldFronts(Model model) =>
        [.. Triangles(model).Select(t => Front([.. t.Select(v => (model.WorldTform * BVector.FromNumerics(v)).ToNumerics())]))];

    /// <summary>The triangle of the first test under <paramref name="scale"/>, with normals towards +Z when
    /// <paramref name="normals"/>.</summary>
    static GltfWriter ScaledTriangle(Vector3 scale, bool normals = true)
    {
        var w = new GltfWriter();
        var node = w.AddNode("triangle", s: scale);
        var indices = w.AddAccessor<ushort>([0, 1, 2], "SCALAR", GltfWriter.UnsignedShort);
        w.SetMesh(node, w.AddMesh(new GltfWriter.Primitive(Attributes(w, TrianglePositions, normals ? Repeat(Vector3.UnitZ, 3) : null), indices)));
        return w;
    }

    [Fact]
    public void MirroredNode_StoresItsTrianglesTheOtherWayRound()
    {
        using var failures = new LoaderFailures();
        var plain = Assert.Single(ModelsWithSurfaces(LoadAnimated(ScaledTriangle(Vector3.One), "plain")));
        var mirrored = Assert.Single(ModelsWithSurfaces(LoadAnimated(ScaledTriangle(new Vector3(-1, 1, 1)), "mirrored")));

        // the same corners, in the opposite order
        var a = Assert.Single(Triangles(plain));
        var b = Assert.Single(Triangles(mirrored));
        Assert.Equal(Text(a), Text([b[0], b[2], b[1]]));
        Assert.NotEqual(Text(a), Text(b));

        // glTF: the triangle is counter-clockwise seen from +Z in its node; a mirror in X leaves that side facing +Z,
        // and the determinant rule keeps it the front. So in the world the front is +Z either way
        AssertNear(new Vector3(0, 0, 1), Assert.Single(WorldFronts(plain)));
        AssertNear(new Vector3(0, 0, 1), Assert.Single(WorldFronts(mirrored)));
        Assert.Equal(new Vector3(0, 0, 1), mirrored.Surfaces[0].GetNormal(0));

        // two mirrors on the way down are none: a mirrored child of a mirrored node is wound as an unmirrored one
        var w = ScaledTriangle(new Vector3(1, -1, 1));
        w.SetMesh(w.AddNode("child", 0, s: new Vector3(1, 1, -2)), 0);
        var twice = ModelsWithSurfaces(LoadAnimated(w, "twice"));
        AssertNear(new Vector3(0, 0, 1), Assert.Single(WorldFronts(twice[0])));
        AssertNear(new Vector3(0, 0, -1), Assert.Single(WorldFronts(twice[1])));   // z scaled by -2: the file's +Z side
        Assert.Equal(Text(a), Text(Assert.Single(Triangles(twice[1]))));
        failures.AssertNone();
    }

    /// <summary>The normals of a mirrored node point to the front of its faces: as drawn (the renderer turns normals
    /// by the inverse transpose of the world matrix) and after <c>LoadMesh</c> (the collapse turns them by the
    /// cofactor matrix), given by the file or computed.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MirroredNode_NormalsPointToTheFront(bool normals)
    {
        using var failures = new LoaderFailures();
        var path = ScaledTriangle(new Vector3(-1, 1, 1), normals).WriteGltf(_temp, "mirrored");

        var model = Assert.Single(ModelsWithSurfaces(LoadAnimated(path)));
        Assert.True(Matrix4x4.Invert(model.WorldTform.ToNumerics(), out var inverse));
        var drawn = Vector3.Normalize(Vector3.TransformNormal(model.Surfaces[0].GetNormal(0), Matrix4x4.Transpose(inverse)));
        AssertNear(new Vector3(0, 0, 1), drawn);
        AssertNear(drawn, Assert.Single(WorldFronts(model)));

        var collapsed = ModelLoader.Load(_world, path)!;
        AssertNear(new Vector3(0, 0, 1), Front(Assert.Single(Triangles(collapsed))));
        AssertNear(new Vector3(0, 0, 1), Vector3.Normalize(collapsed.Surfaces[0].GetNormal(0)));
        failures.AssertNone();
    }

    [Fact]
    public void MatrixWithAScaleOfZero_LoadsWithAProblemSentence()
    {
        var w = Triangle();
        var flat = w.AddNode("flat");
        SetMatrix(w, flat, Matrix4x4.CreateScale(0) * Matrix4x4.CreateTranslation(1, 2, 3));
        var thin = w.AddNode("thin");
        var turn = Matrix4x4.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        SetMatrix(w, thin, Matrix4x4.CreateScale(2, 0, 3) * turn * Matrix4x4.CreateTranslation(4, 5, 6));

        using var failures = new LoaderFailures();
        using var problems = new LoaderProblems();
        var root = LoadAnimated(w);
        failures.AssertNone();
        output.WriteLine(Assert.Single(problems.Seen));
        Assert.Contains("node 1", problems.Seen[0]);

        var eflat = root.FindByName("flat")!;
        AssertNear(new Vector3(-1, 2, 3), eflat.GetPosition());
        AssertNear(Vector3.Zero, eflat.GetScale());
        AssertNear(new Vector3(0, 0, 1), (eflat.WorldRotation * new BVector(0, 0, 1)).ToNumerics());

        // one axis flattened: the rotation is still the file's
        var ethin = root.FindByName("thin")!;
        AssertNear(new Vector3(-4, 5, 6), ethin.GetPosition());
        AssertNear(new Vector3(2, 0, 3), ethin.GetScale());
        AssertNear(new Vector3(-1, 0, 0), (ethin.WorldRotation * new BVector(0, 0, 1)).ToNumerics());
    }

    [Fact]
    public void TakeApart_MatricesExactAndNot()
    {
        // exact: the parts put together again are the matrix, mirrored or not
        foreach (var scale in new[] { new Vector3(2, 3, 4), new Vector3(-2, 3, 4), new Vector3(2, -3, -4), new Vector3(1, 1, -1) })
        {
            var m = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(Quaternion.CreateFromYawPitchRoll(0.3f, 0.7f, -1.1f))
                    * Matrix4x4.CreateTranslation(5, 6, 7);
            var (t, r, s, exact) = GltfLoader.TakeApart(m);
            Assert.True(exact);
            var again = Matrix4x4.CreateScale(s) * Matrix4x4.CreateFromQuaternion(r) * Matrix4x4.CreateTranslation(t);
            foreach (var p in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, new Vector3(1, 2, 3) })
                AssertNear(Vector3.Transform(p, m), Vector3.Transform(p, again), 1e-4f);
            Assert.Equal(1, r.Length(), 4);
        }

        // sheared: not exact; the X axis and the translation are kept
        var sheared = Matrix4x4.Identity;
        sheared.M21 = 0.5f;   // the Y axis leans towards X
        sheared.Translation = new Vector3(1, 2, 3);
        var apart = GltfLoader.TakeApart(sheared);
        Assert.False(apart.Exact);
        Assert.Equal(new Vector3(1, 2, 3), apart.Translation);
        AssertNear(Vector3.UnitX, Vector3.Transform(Vector3.UnitX, apart.Rotation));
        AssertNear(Vector3.UnitY, Vector3.Transform(Vector3.UnitY, apart.Rotation));

        // two axes along one line, and nothing at all: no rotation, finite numbers
        var line = new Matrix4x4(1, 0, 0, 0, 2, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);
        Assert.Equal((Quaternion.Identity, false), (GltfLoader.TakeApart(line).Rotation, GltfLoader.TakeApart(line).Exact));
        Assert.Equal((Quaternion.Identity, Vector3.Zero, false),
            (GltfLoader.TakeApart(default).Rotation, GltfLoader.TakeApart(default).Scale, GltfLoader.TakeApart(default).Exact));
    }

    // ---------------------------------------------------------------- signs, checked against the file's own space

    /// <summary>The mirror, written out here so that the tests do not check <see cref="GltfSpace"/> with itself.</summary>
    static Vector3 Mirror(Vector3 v) => new(-v.X, v.Y, v.Z);

    [Fact]
    public void Normals_AreMirroredInX()
    {
        var w = new GltfWriter();
        Vector3[] normals = [new(1, 0, 0), new(0.6f, 0.8f, 0), new(0, 0.6f, -0.8f)];
        w.SetMesh(w.AddNode("mesh"), w.AddMesh(new GltfWriter.Primitive(Attributes(w, TrianglePositions, normals))));

        using var failures = new LoaderFailures();
        var surface = Assert.Single(Assert.Single(ModelsWithSurfaces(LoadAnimated(w))).Surfaces);
        failures.AssertNone();

        for (var i = 0; i < 3; i++)
        {
            var at = Array.IndexOf(TrianglePositions, Mirror(surface.GetCoords(i)));
            Assert.Equal(Mirror(normals[at]), surface.GetNormal(i));
        }
        Assert.Contains(new Vector3(-1, 0, 0), Enumerable.Range(0, 3).Select(surface.GetNormal));
    }

    /// <summary>A rotation of the file, converted, does to a mirrored vector the mirror image of what the file's
    /// quaternion does to the vector in the file's space: the oracle is <see cref="Vector3.Transform(Vector3, Quaternion)"/>.</summary>
    [Fact]
    public void Rotation_AboutEveryAxis_IsTheFilesMirrored()
    {
        var turns = new List<Quaternion>();
        foreach (var axis in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
        {
            turns.Add(Quaternion.CreateFromAxisAngle(axis, MathF.PI / 2));
            turns.Add(Quaternion.CreateFromAxisAngle(axis, -0.7f));
        }
        turns.Add(Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, 2, 3)), 1.9f));

        foreach (var turn in turns)
            foreach (var v in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, new Vector3(1, 2, 3) })
                AssertNear(Mirror(Vector3.Transform(Mirror(v), turn)), (GltfSpace.Rotation(turn) * BVector.FromNumerics(v)).ToNumerics());

        // spelled out: glTF's quarter turn about +X takes +Y to +Z, and so it does mirrored; about +Z it takes +X to
        // +Y, mirrored -X to +Y, so +X to -Y
        AssertNear(new Vector3(0, 0, 1),
            (GltfSpace.Rotation(Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2)) * new BVector(0, 1, 0)).ToNumerics());
        AssertNear(new Vector3(0, -1, 0),
            (GltfSpace.Rotation(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2)) * new BVector(1, 0, 0)).ToNumerics());
    }

    /// <summary>The same through a file: nodes turned about X and about Z.</summary>
    [Fact]
    public void Tree_RotationsAboutXAndZ()
    {
        var w = new GltfWriter();
        var aboutX = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2);
        var aboutZ = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2);
        w.AddNode("x", r: aboutX);
        w.AddNode("z", r: aboutZ);
        SetMatrix(w, w.AddNode("zm"), Matrix4x4.CreateFromQuaternion(aboutZ));

        using var failures = new LoaderFailures();
        using var problems = new LoaderProblems();
        var root = LoadAnimated(w);
        failures.AssertNone();
        Assert.Empty(problems.Seen);

        foreach (var (name, turn) in new[] { ("x", aboutX), ("z", aboutZ), ("zm", aboutZ) })
            foreach (var v in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
                AssertNear(Mirror(Vector3.Transform(Mirror(v), turn)),
                    (root.FindByName(name)!.WorldRotation * BVector.FromNumerics(v)).ToNumerics());
    }

    // ---------------------------------------------------------------- attributes checked by their accessors' own numbers

    [Theory]
    [InlineData("NORMAL", "SCALAR")]
    [InlineData("NORMAL", "VEC4")]
    [InlineData("POSITION", "SCALAR")]
    [InlineData("POSITION", "VEC4")]
    [InlineData("TEXCOORD_0", "VEC3")]
    [InlineData("TEXCOORD_1", "SCALAR")]
    [InlineData("COLOR_0", "VEC2")]
    public void AttributeOfTheWrongType_IsRefused(string attribute, string type)
    {
        var w = new GltfWriter();
        var attributes = Attributes(w, TrianglePositions, Repeat(Vector3.UnitZ, 3));
        attributes["TEXCOORD_0"] = w.AddAccessor<Vector2>(new Vector2[3], "VEC2", GltfWriter.Float);
        attributes["TEXCOORD_1"] = w.AddAccessor<Vector2>(new Vector2[3], "VEC2", GltfWriter.Float);
        attributes["COLOR_0"] = w.AddAccessor<Vector4>(new Vector4[3], "VEC4", GltfWriter.Float);
        w.SetMesh(w.AddNode("mesh"), w.AddMesh(new GltfWriter.Primitive(attributes)));
        AccessorJson(w, attributes[attribute])["type"] = type;

        using var failures = new LoaderFailures();
        var sentence = Refused(w.WriteGltf(_temp, "model"));
        failures.AssertNone();
        Assert.Contains(attribute, sentence);
        Assert.Contains(type, sentence);
        Assert.DoesNotContain("library", sentence);
    }

    [Fact]
    public void AttributeCount_IsCheckedBeforeItsValuesAreAskedFor()
    {
        // normals whose sparse part names buffer views that do not exist: asking the library for the values fails
        GltfWriter Sparse(int count)
        {
            var w = new GltfWriter();
            var attributes = Attributes(w, TrianglePositions, Repeat(Vector3.UnitZ, 3));
            w.SetMesh(w.AddNode("mesh"), w.AddMesh(new GltfWriter.Primitive(attributes)));
            var normal = AccessorJson(w, attributes["NORMAL"]);
            normal["count"] = count;
            normal["sparse"] = new JsonObject
            {
                ["count"] = 1,
                ["indices"] = new JsonObject { ["bufferView"] = 99, ["componentType"] = GltfWriter.UnsignedInt },
                ["values"] = new JsonObject { ["bufferView"] = 99 },
            };
            return w;
        }
        using var failures = new LoaderFailures();
        Assert.Contains("library", Refused(Sparse(3).WriteGltf(_temp, "values")));

        // with the wrong count it never comes to that
        var sentence = Refused(Sparse(2).WriteGltf(_temp, "count"));
        Assert.Contains("2 values of NORMAL for 3 vertices", sentence);
        failures.AssertNone();
    }

    // ---------------------------------------------------------------- limits and broken files

    [Fact]
    public void Limits()
    {
        // a million vertices that need no bytes (an accessor without a buffer view is all zeros), on enough nodes to
        // pass the limit: refused from the counts alone
        const int vertices = 1_000_000;
        var w = new GltfWriter();
        w.Json["accessors"] = new JsonArray(new JsonObject { ["componentType"] = GltfWriter.Float, ["count"] = vertices, ["type"] = "VEC3" });
        var mesh = w.AddMesh(new GltfWriter.Primitive(new Dictionary<string, int> { ["POSITION"] = 0 }));
        for (var i = 0; i <= GltfLimits.MaxVertices / vertices; i++) w.SetMesh(w.AddNode("copy " + i), mesh);
        var path = w.WriteGltf(_temp, "many");

        using var failures = new LoaderFailures();
        var before = GC.GetAllocatedBytesForCurrentThread();
        var sentence = Refused(path);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        failures.AssertNone();

        output.WriteLine($"{allocated} bytes allocated");
        Assert.True(allocated < 64L << 20, $"{allocated} bytes allocated");
        Assert.Contains("vertices", sentence);
    }

    [Fact]
    public void Limits_Triangles()
    {
        // few vertices, many triangles: an index accessor without a buffer view (every index 0)
        const int indices = 3_000_000;
        var w = Triangle();
        var all = w.Json["accessors"]!.AsArray();
        all.Add(new JsonObject { ["componentType"] = GltfWriter.UnsignedInt, ["count"] = indices, ["type"] = "SCALAR" });
        ((JsonObject)w.Json["meshes"]![0]!["primitives"]![0]!)["indices"] = all.Count - 1;
        for (var i = 0; i <= GltfLimits.MaxTriangles / (indices / 3); i++) w.SetMesh(w.AddNode("copy " + i), 0);

        using var failures = new LoaderFailures();
        var before = GC.GetAllocatedBytesForCurrentThread();
        var sentence = Refused(w.WriteGltf(_temp, "many"));
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        failures.AssertNone();
        output.WriteLine($"{allocated} bytes allocated");
        Assert.True(allocated < 64L << 20, $"{allocated} bytes allocated");
        Assert.Contains("triangles", sentence);
    }

    [Fact]
    public void IndexBeyondTheVertices_IsRefused()
    {
        var w = new GltfWriter();
        w.SetMesh(w.AddNode("triangle"), FlatMesh(w, TrianglePositions, [0, 1, 3]));
        using var failures = new LoaderFailures();
        Refused(w.WriteGltf(_temp, "model"));
        failures.AssertNone();
    }

    [Fact]
    public void NonFiniteNumbers_AreRefused()
    {
        using var failures = new LoaderFailures();

        var position = new GltfWriter();
        position.SetMesh(position.AddNode("triangle"), FlatMesh(position, [new(0, 0, 0), new(float.NaN, 0, 0), new(0, 1, 0)], [0, 1, 2]));
        Refused(position.WriteGltf(_temp, "position"));

        var normal = new GltfWriter();
        normal.SetMesh(normal.AddNode("triangle"), normal.AddMesh(new GltfWriter.Primitive(
            Attributes(normal, TrianglePositions, [Vector3.UnitZ, new(0, float.PositiveInfinity, 0), Vector3.UnitZ]))));
        Refused(normal.WriteGltf(_temp, "normal"));

        // a number too large for a float, and a rotation of length zero (which normalizes to nothing)
        var translation = Triangle();
        NodeJson(translation, 0)["translation"] = new JsonArray(1e300, 0, 0);
        Refused(translation.WriteGltf(_temp, "translation"));

        var matrix = Triangle();
        SetMatrix(matrix, 0, Matrix4x4.Identity);
        NodeJson(matrix, 0)["matrix"]![12] = 1e300;
        Refused(matrix.WriteGltf(_temp, "matrix"));

        var rotation = Triangle();
        NodeJson(rotation, 0)["rotation"] = new JsonArray(0, 0, 0, 0);
        Refused(rotation.WriteGltf(_temp, "rotation"));
        failures.AssertNone();
    }

    [Fact]
    public void AccessorsThatDoNotFit_AreRefused()
    {
        using var failures = new LoaderFailures();

        // more vertices than the buffer view holds
        var count = Triangle();
        AccessorJson(count, 0)["count"] = 4;
        Refused(count.WriteGltf(_temp, "count"));

        // normals for fewer vertices than there are positions
        var normals = new GltfWriter();
        normals.SetMesh(normals.AddNode("triangle"), normals.AddMesh(new GltfWriter.Primitive(Attributes(normals, TrianglePositions, Repeat(Vector3.UnitZ, 2)))));
        Refused(normals.WriteGltf(_temp, "normals"));

        // a buffer view past the end of the buffer, an accessor that names no buffer view, a mesh that does not exist
        var view = Triangle();
        ((JsonObject)view.Json["bufferViews"]![0]!)["byteOffset"] = 1 << 20;
        Refused(view.WriteGltf(_temp, "view"));

        var missingView = Triangle();
        AccessorJson(missingView, 0)["bufferView"] = 99;
        Refused(missingView.WriteGltf(_temp, "missing-view"));

        var missingMesh = Triangle();
        NodeJson(missingMesh, 0)["mesh"] = 5;
        Refused(missingMesh.WriteGltf(_temp, "missing-mesh"));

        var positionType = Triangle();
        AccessorJson(positionType, 0)["type"] = "VEC2";
        Refused(positionType.WriteGltf(_temp, "position-type"));
        failures.AssertNone();
    }

    [Fact]
    public void Scene_ListingAChildNode_LoadsItAsARootWithoutItsParent()
    {
        // Kenney's kits: the scene lists only the model, which is the child of an unlisted "tmpParent"
        var w = new GltfWriter();
        var parent = w.AddNode("tmpParent", t: new Vector3(5, 0, 0));
        var model = w.AddNode("terrain", parent, new Vector3(1, 2, 3));
        w.SetMesh(model, FlatMesh(w, TrianglePositions));
        w.Json["scenes"] = new JsonArray(new JsonObject { ["nodes"] = new JsonArray(model) });

        using var failures = new LoaderFailures();
        var root = LoadAnimated(w, "kenney");
        failures.AssertNone();

        var e = Assert.Single(root.Children);
        Assert.Equal("terrain", e.Name);
        AssertNear(new Vector3(-1, 2, 3), e.GetPosition());     // its own transform; the parent's is not applied
        Assert.Null(root.FindByName("tmpParent"));
        Assert.Single(ModelsWithSurfaces(root));
    }

    [Fact]
    public void Scene_ListingANodeAndItsChild_LoadsTheChildOnceUnderItsParent()
    {
        var w = Triangle();
        var c = w.AddNode("child", 0);
        w.Json["scenes"]![0]!["nodes"] = new JsonArray(0, c);

        using var failures = new LoaderFailures();
        var root = LoadAnimated(w, "both");
        failures.AssertNone();

        Assert.Equal(new[] { "triangle", "child" }, Tree(root).Skip(1).Select(e => e.Name));
        Assert.Equal("triangle", root.FindByName("child")!.Parent!.Name);
    }

    [Fact]
    public void Scene_ThatIsNotAForestOfRoots_IsRefused()
    {
        using var failures = new LoaderFailures();

        // a scene listing a node twice, and a node that does not exist
        var twice = Triangle();
        twice.Json["scenes"]![0]!["nodes"] = new JsonArray(0, 0);
        Refused(twice.WriteGltf(_temp, "twice"));

        var missing = Triangle();
        missing.Json["scenes"]![0]!["nodes"] = new JsonArray(0, 7);
        Refused(missing.WriteGltf(_temp, "missing"));

        var scene = Triangle();
        scene.Json["scene"] = 3;
        Refused(scene.WriteGltf(_temp, "scene"));
        failures.AssertNone();
    }

    // ---------------------------------------------------------------- the loader's own check of the library's nodes

    // The pre-check and the library read the same JSON with two parsers. No file is known on which they disagree
    // about the node graph, so these tests hand the loader's own check a model the library built in memory: the check
    // is then the only thing that can refuse.

    static ModelRoot Chain(int count)
    {
        var model = ModelRoot.CreateModel();
        var node = model.UseScene(0).CreateNode();
        for (var i = 1; i < count; i++) node = node.CreateNode();
        return model;
    }

    /// <summary>A node's child list inside the library, to make graphs its own methods refuse to build.</summary>
    static List<int> ChildList(Node node)
    {
        var field = typeof(Node).GetField("_children", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return Assert.IsType<List<int>>(field.GetValue(node));
    }

    /// <summary>The loader's own check as the read makes it: the child lists copied out of the library, then the
    /// forest checked.</summary>
    static string? OwnCheck(ModelRoot model, out int[] parents)
    {
        parents = [];
        return GltfLoader.ChildLists(model, out var problem) is { } children ? GltfLoader.CheckForest(children, out parents) : problem;
    }

    string GraphRefused(ModelRoot model)
    {
        var problem = OwnCheck(model, out _);
        Assert.False(string.IsNullOrWhiteSpace(problem));
        output.WriteLine(problem);
        return problem!;
    }

    [Fact]
    public void OwnCheck_PassesAForestAndGivesEachNodesParent()
    {
        var model = Chain(GltfLimits.MaxDepth);
        model.UseScene(0).CreateNode().CreateNode();
        Assert.Null(OwnCheck(model, out var parents));
        Assert.Equal(GltfLimits.MaxDepth + 2, parents.Length);
        Assert.Equal(-1, parents[0]);
        Assert.Equal(GltfLimits.MaxDepth - 2, parents[GltfLimits.MaxDepth - 1]);
        Assert.Equal(-1, parents[GltfLimits.MaxDepth]);
        Assert.Equal(GltfLimits.MaxDepth, parents[GltfLimits.MaxDepth + 1]);
    }

    [Fact]
    public void OwnCheck_RefusesNodesNestedTooDeep() =>
        Assert.Contains("deep", GraphRefused(Chain(GltfLimits.MaxDepth + 1)));

    [Fact]
    public void OwnCheck_RefusesTooManyNodes()
    {
        var model = ModelRoot.CreateModel();
        for (var i = 0; i <= GltfLimits.MaxNodes; i++) model.CreateLogicalNode();
        Assert.Contains("nodes", GraphRefused(model));
    }

    [Fact]
    public void OwnCheck_RefusesANodeWithTwoParents()
    {
        var model = Chain(3);
        var other = model.UseScene(0).CreateNode();
        ChildList(other).Add(2);
        Assert.Contains("both", GraphRefused(model));
    }

    [Fact]
    public void OwnCheck_RefusesCycles()
    {
        // 0 -> 1 -> 2 -> 0, reached from nowhere; and a node that is its own child
        var ring = Chain(3);
        ChildList(ring.LogicalNodes[2]).Add(0);
        Assert.Contains("ancestor", GraphRefused(ring));

        var self = Chain(1);
        ChildList(self.LogicalNodes[0]).Add(0);
        Assert.Contains("ancestor", GraphRefused(self));
    }

    [Fact]
    public void OwnCheck_RefusesAChildThatIsNoNode()
    {
        var model = Chain(2);
        ChildList(model.LogicalNodes[1]).Add(9);
        GraphRefused(model);
    }

    // ---------------------------------------------------------------- damaged files

    /// <summary>Every damaged copy gives a model or null, never an exception, and a refusal leaves nothing behind. The
    /// format is called as <see cref="ModelLoader.Read"/> calls it, without that method's catch, so an exception fails
    /// the test where it is thrown (and no file is written for each of the thousands of copies).</summary>
    [Fact]
    public void TruncatedAndFlippedFiles_NeverFailByException()
    {
        var files = new[]
        {
            File.ReadAllBytes(PlacedTree().WriteGlb(_temp, "binary")),
            File.ReadAllBytes(PlacedTree().WriteGltfEmbedded(_temp, "embedded")),
        };
        var path = Path.Combine(_temp, "damaged.glb");
        int loaded = 0, refused = 0;
        void Try(byte[] bytes)
        {
            var context = new ModelReadContext(_world, path, bytes, BTransform.Identity, LoadHints.None, null);
            if (GltfLoader.Shared.Read(context) is { } root)
            {
                loaded++;
                root.Free();
            }
            else
            {
                refused++;
                context.FreeAll();
            }
            context.ReleaseTextures();
            Assert.Empty(_world.Entities);
        }
        foreach (var file in files)
        {
            for (var length = 0; length < file.Length; length++) Try(file[..length]);
            for (var at = 0; at < file.Length; at++)
            {
                var copy = (byte[])file.Clone();
                copy[at] ^= (byte)(1 << (at % 8));
                Try(copy);
            }
        }
        output.WriteLine($"{loaded} loaded, {refused} refused");
        Assert.True(refused > 0 && loaded > 0);
    }
}
