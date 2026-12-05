using System.Diagnostics;
using System.Numerics;
using System.Text;
using Bolt.Scene;
using Bolt.Scene.Geom;
using Bolt.Scene.Loading;
using Xunit.Abstractions;
using static Bolt.Tests.Scene.Loading.Chunk3ds;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// <see cref="ModelLoader"/> with the <c>.3ds</c> loader (loader_3ds.cpp, meshloader.cpp, bbblitz3d.cpp
/// <c>bbLoadMesh</c>, <c>bbLoadAnimMesh</c>). Expected numbers were printed by real Blitz3D loading the same files
/// (confirmed on Blitz3D 1.98): <c>Oracle/3ds-*.txt</c>, made by <c>Oracle/xloader-probe.bb</c> (corpus models) and
/// <c>Oracle/3ds-synth.bb</c> (<c>Oracle/synth.3ds</c>, written by <see cref="Synth3ds"/>) through the oracle tool with a
/// copy of the model's folder. Headless.
/// </summary>
public sealed class Loader3dsTests : IDisposable
{
    readonly World _world = new();
    readonly string _temp = Path.Combine(Path.GetTempPath(), "bolt-3ds-" + Guid.NewGuid().ToString("N"));
    readonly ITestOutputHelper _output;

    public Loader3dsTests(ITestOutputHelper output)
    {
        _output = output;
        Directory.CreateDirectory(_temp);
    }

    public void Dispose()
    {
        _world.Dispose();
        try { Directory.Delete(_temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    /// <summary>Copies a folder (with its textures) to a temporary folder; the model's path there.</summary>
    string CopyFolder(string source, string file, params string[] only)
    {
        var target = Path.Combine(_temp, Path.GetFileName(source));
        foreach (var path in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            if (only.Length > 0 && !only.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)) continue;
            var copy = Path.Combine(target, Path.GetRelativePath(source, path));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(path, copy, overwrite: true);
        }
        return Path.Combine(target, file);
    }

    string Write(string name, byte[] data)
    {
        var path = Path.Combine(_temp, name);
        File.WriteAllBytes(path, data);
        return path;
    }

    // ---------------------------------------------------------------- the corpus models, against real Blitz3D

    [XSamplesTheory]
    [InlineData("robotic", "mak/anim/makbot", "mak_robotic.3DS")]   // 58 objects (7 empty bones), 3 textures, keyed hierarchy
    [InlineData("running", "mak/anim/makbot", "mak_running.3DS")]
    [InlineData("skull", "birdie/LodMesh", "skull.3ds")]            // no node ids: the hierarchy is dropped; mirrored matrices; pivot
    [InlineData("skeleton", "birdie/LodMesh", "SKELETON.3DS")]      // 28 objects, 26 nodes in a hierarchy, pivots
    [InlineData("eyepiece", "RobHutchinson/WingPilot/model_source", "eye_piece1.3ds")]   // 2 textures, a keyframer without nodes
    public void A_corpus_model_loads_as_on_Blitz3D(string name, string folder, string file)
    {
        using var failures = new LoaderFailures();
        var path = CopyFolder(Path.Combine(XCorpus.SamplesRoot!, folder), file, file, "panels.jpg", "dkshine.jpg", "blshine.jpg",
            "grscreen.bmp", "frame.bmp");
        XLoaderProbe.AssertSameAsBlitz(XLoaderProbe.Expected($"3ds-{name}.txt"), XLoaderProbe.Corpus(_world, path), $"3ds-{name}.txt", _output);
        failures.AssertNone();
    }

    [XSamplesFact]
    public void Every_3ds_file_of_the_samples_and_the_3d_examples_loads()
    {
        // No real file depends on a list being read past its chunk (refused here: see Loader3ds): every .3ds of the
        // Blitz3D samples and of the 3d_examples media loads both ways, with no exception inside the loader.
        using var failures = new LoaderFailures();
        var roots = new[] { XCorpus.SamplesRoot, XCorpus.MediaRoot }.Where(r => r is not null).Select(r => r!);
        var files = roots.SelectMany(r => Directory.EnumerateFiles(r, "*.3ds", new EnumerationOptions { RecurseSubdirectories = true, MatchCasing = MatchCasing.CaseInsensitive })).ToList();
        Assert.True(files.Count >= 5, $"{files.Count} files");
        var n = 0;
        foreach (var file in files)
        {
            var copy = Write($"all{n++}.3ds", File.ReadAllBytes(file));
            var mesh = ModelLoader.Load(_world, copy);
            Assert.True(mesh is not null, $"LoadMesh refused {file}");
            mesh.Free();
            var tree = ModelLoader.LoadAnimated(_world, copy);
            Assert.True(tree is not null, $"LoadAnimMesh refused {file}");
            tree.Free();
        }
        _output.WriteLine($"{files.Count} .3ds files loaded");
        failures.AssertNone();
    }

    [Media3dsFact]
    public void The_oil_drum_of_the_3d_examples_loads_as_on_Blitz3D()
    {
        // Two materials (one textured), one object with a pivot and one key of each kind.
        var path = CopyFolder(Path.Combine(XCorpus.MediaRoot!, "oil-drum"), "oildrum.3ds");
        XLoaderProbe.AssertSameAsBlitz(XLoaderProbe.Expected("3ds-oildrum.txt"), XLoaderProbe.Corpus(_world, path), "3ds-oildrum.txt", _output);
    }

    // ---------------------------------------------------------------- a small file, against real Blitz3D

    [Fact]
    public void The_checked_in_synthetic_file_is_what_the_writer_builds()
    {
        var bytes = Synth3ds.Build();
        if (Environment.GetEnvironmentVariable("BOLT_WRITE_SYNTH3DS") is { Length: > 0 } target)
            File.WriteAllBytes(target, bytes);   // to remake Oracle/synth.3ds
        Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Scene", "Loading", "Oracle", "synth.3ds")));
    }

    [Fact]
    public void Materials_faces_pivots_dummies_hierarchy_and_keys_as_on_Blitz3D()
    {
        // synth.3ds (see Synth3ds): byte and float colours, a material without colour (black), a missing texture
        // (white, merging with untextured white faces), a material name not found (default brush), faces without
        // material, local matrices with translation and rotation, pivots (LoadMesh moves the vertices by them), a
        // dummy, a node naming a mesh already placed, a node whose parent is itself or a later node (ignored), a node
        // without id, keys after the header's length (dropped), spline flags, cumulative rotation keys, an axis of
        // length 0, a negative scale key; poses after SetAnimTime 0..10 (10 wraps to 0). Then the same with the
        // identity loader matrix (no conversion, no mirroring).
        using var failures = new LoaderFailures();
        var path = Path.Combine(_temp, "synth.3ds");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Scene", "Loading", "Oracle", "synth.3ds"), path);
        var o = new StringBuilder();
        XLoaderProbe.Synth3ds(o, _world, path);
        o.AppendLine("identity");
        _world.SetLoaderMatrix("3ds", Matrix4x4.Identity);
        XLoaderProbe.Synth3ds(o, _world, path);
        XLoaderProbe.AssertSameAsBlitz(XLoaderProbe.Expected("3ds-synth.txt"), o.ToString(), "3ds-synth.txt", _output);
        failures.AssertNone();
    }

    // ---------------------------------------------------------------- animation keys (no oracle read-back for keys)

    static void Close(double expected, float actual, double within = 1e-5) =>
        Assert.True(Math.Abs(expected - actual) <= within, $"expected {expected}, got {actual}");

    static void Close(double[] expected, BVector v, double within = 1e-5)
    {
        Close(expected[0], v.X, within);
        Close(expected[1], v.Y, within);
        Close(expected[2], v.Z, within);
    }

    static void Close(double[] expected, BQuat q, double within = 1e-5)
    {
        Close(expected[0], q.W, within);
        Close(expected[1], q.V.X, within);
        Close(expected[2], q.V.Y, within);
        Close(expected[3], q.V.Z, within);
    }

    [XSamplesFact]
    public void The_robot_animation_has_the_keys_loader_3ds_builds()
    {
        // Hand-decoded from mak_robotic.3DS's keyframer chunk (an independent script reading the chunks): header
        // length 415 (AnimLength 415, confirmed on Blitz3D 1.98); 58 object nodes, all placed and all with keys;
        // 7505 rotation, 58 scale and 2483 position keys at frames up to 415. The track of node "bone": positions at
        // frames 0..415, the first (0, 18.1835003, 0) and the last (0, 17.8927116, 0) after the Y/Z swap; rotations
        // at frames 0..414, each key's axis-angle (angle negated, axis swapped: the default loader matrix mirrors)
        // turning the previous key's rotation: first (w, x, y, z) = (0.0310407638, -0.0378320476, 0.998801185,
        // 0.00118326916), last (-0.408014924, -0.0937596583, 0.908146662, -0.00160893688) (computed in double: 414
        // single-precision products drift, so the last is compared within 1e-4); one scale key (0.99999994,
        // 0.99999994, 0.999999881). "bone L Thi": first rotation (-0.0574300467, 0.0710814573, 0.343864409,
        // 0.934562188), first position (-2.35043144, 2.42676425, 0.247499749).
        var path = CopyFolder(Path.Combine(XCorpus.SamplesRoot!, "mak/anim/makbot"), "mak_robotic.3DS", "mak_robotic.3DS");
        var root = ModelLoader.LoadAnimated(_world, path)!;
        var animation = LoadedAnimation.Of(root)!;
        Assert.Equal(415, animation.Length);
        Assert.Same(root, animation.Nodes[0].Node);
        Assert.Equal(59, animation.Nodes.Count);   // the root and 58 nodes
        Assert.Equal(58, animation.Nodes.Count(n => n.Rotations.Count + n.Scales.Count + n.Positions.Count > 0));
        Assert.Equal(7505, animation.Nodes.Sum(n => n.Rotations.Count));
        Assert.Equal(58, animation.Nodes.Sum(n => n.Scales.Count));
        Assert.Equal(2483, animation.Nodes.Sum(n => n.Positions.Count));

        var bone = animation.Nodes.Single(n => n.Node.Name == "bone");
        Assert.Equal(Enumerable.Range(0, 416), bone.Positions.Keys);
        Assert.Equal(Enumerable.Range(0, 415), bone.Rotations.Keys);
        Close([0, 18.1835003, 0], bone.Positions.Values[0]);
        Close([0, 17.8927116, 0], bone.Positions.Values[^1]);
        Close([0.0310407638, -0.0378320476, 0.998801185, 0.00118326916], bone.Rotations.Values[0]);
        Close([-0.408014924, -0.0937596583, 0.908146662, -0.00160893688], bone.Rotations.Values[^1], 1e-4);
        Close([0.99999994, 0.99999994, 0.999999881], bone.Scales.Values[0]);
        var thigh = animation.Nodes.Single(n => n.Node.Name == "bone L Thi");
        Close([-0.0574300467, 0.0710814573, 0.343864409, 0.934562188], thigh.Rotations.Values[0]);
        Close([-2.35043144, 2.42676425, 0.247499749], thigh.Positions.Values[0]);
    }

    [XSamplesFact]
    public void The_running_animation_has_the_keys_loader_3ds_builds()
    {
        // Hand-decoded as above from mak_running.3DS: length 23; 471 rotation, 58 scale, 196 position keys; "bone"
        // positions at 0..23 from (0, 18.2321701, 0) to (0, 18.2793827, 0), rotations at 0..23 from (0.65147565,
        // -0.0223346912, -0.758266514, -0.0106081275) to (0.61399626, -0.0256565551, -0.788797155, -0.01222219).
        var path = CopyFolder(Path.Combine(XCorpus.SamplesRoot!, "mak/anim/makbot"), "mak_running.3DS", "mak_running.3DS");
        var animation = LoadedAnimation.Of(ModelLoader.LoadAnimated(_world, path)!)!;
        Assert.Equal(23, animation.Length);
        Assert.Equal(471, animation.Nodes.Sum(n => n.Rotations.Count));
        Assert.Equal(58, animation.Nodes.Sum(n => n.Scales.Count));
        Assert.Equal(196, animation.Nodes.Sum(n => n.Positions.Count));
        var bone = animation.Nodes.Single(n => n.Node.Name == "bone");
        Assert.Equal(24, bone.Positions.Count);
        Assert.Equal(23, bone.Rotations.Count);
        Close([0, 18.2321701, 0], bone.Positions.Values[0]);
        Close([0, 18.2793827, 0], bone.Positions.Values[^1]);
        Close([0.65147565, -0.0223346912, -0.758266514, -0.0106081275], bone.Rotations.Values[0]);
        Close([0.61399626, -0.0256565551, -0.788797155, -0.01222219], bone.Rotations.Values[^1], 1e-4);
    }

    // ---------------------------------------------------------------- entry points

    static byte[] Triangle(string name = "T") =>
        Chunk3ds.Object(name, Vertices(0, 0, 0, 1, 0, 0, 0, 1, 0), Faces([0, 1, 2]));

    [Fact]
    public void Load_reads_no_animation_and_a_file_without_keyframer_has_none()
    {
        using var failures = new LoaderFailures();
        var withKeys = Write("keys.3ds", File3ds(Chunk3ds.Scene(Triangle()), KeyFramer(5, Node(0, "T", 65535, Track(Chunk3ds.Position, Key(0, 0, 1, 2, 3))))));
        var plain = Write("plain.3ds", File3ds(Chunk3ds.Scene(Triangle())));
        Assert.Null(LoadedAnimation.Of(ModelLoader.Load(_world, withKeys)!));
        var animated = ModelLoader.LoadAnimated(_world, withKeys)!;
        Assert.Equal(5, LoadedAnimation.Of(animated)!.Length);
        Assert.Equal(new Vector3(1, 3, 2), animated.Children[0].GetPosition());   // posed at frame 0, Y and Z swapped
        // No keyframer chunk: Blitz3D makes no animator (AnimLength -1)
        var bare = ModelLoader.LoadAnimated(_world, plain)!;
        Assert.Null(LoadedAnimation.Of(bare));
        Assert.Single(bare.Children);
        failures.AssertNone();
    }

    [Fact]
    public void The_extension_is_matched_ignoring_case_and_the_result_goes_under_the_parent()
    {
        var parent = _world.CreatePivot();
        var m = ModelLoader.Load(_world, Write("UPPER.3DS", File3ds(Chunk3ds.Scene(Triangle()))), parent)!;
        Assert.Same(parent, m.Parent);
        Assert.Equal(1, m.Surfaces[0].TriangleCount);
    }

    [Fact]
    public void An_empty_main_chunk_gives_an_empty_root_and_another_first_chunk_gives_null()
    {
        using var failures = new LoaderFailures();
        var empty = ModelLoader.LoadAnimated(_world, Write("empty.3ds", C(0x4D4D)))!;
        Assert.Empty(empty.Children);
        Assert.Null(ModelLoader.Load(_world, Write("other.3ds", C(0x3D3D, Triangle()))));
        failures.AssertNone();
    }

    // ---------------------------------------------------------------- Review Focus 1: broken and hostile files

    void AssertRefused(byte[] data)
    {
        using var failures = new LoaderFailures();
        var path = Write("bad.3ds", data);
        Assert.Null(ModelLoader.Load(_world, path));
        Assert.Null(ModelLoader.LoadAnimated(_world, path));
        Assert.Empty(_world.Entities);
        failures.AssertNone();
    }

    public static TheoryData<string, byte[]> RefusedFiles => new()
    {
        { "empty file", [] },
        { "header only, cut", [0x4D, 0x4D, 0x10] },
        { "a chunk length of 0", File3ds(Claiming(0x3D3D, 0, Triangle())) },
        { "a chunk length of 5", File3ds(Claiming(0x3D3D, 5, Triangle())) },
        { "a negative chunk length", File3ds(Claiming(0x3D3D, -100, Triangle())) },
        { "a main chunk shorter than its header", Claiming(0x4D4D, 3) },
        { "a chunk past the end of the file", File3ds(Claiming(0x3D3D, 1 << 30, Triangle())) },
        { "a main chunk past the end of the file", Claiming(0x4D4D, 1000, Chunk3ds.Scene(Triangle())) },
        { "a child past its parent", File3ds(Chunk3ds.Scene(Claiming(0x4000, 200, S("T"))), Chunk3ds.Scene(Triangle())) },
        { "a vertex count past the end of the file", File3ds(Chunk3ds.Scene(Chunk3ds.Object("T", C(0x4110, U16(60000), F(0, 0, 0))))) },
        { "a face count past the end of the file", File3ds(Chunk3ds.Scene(Chunk3ds.Object("T", Vertices(0, 0, 0, 1, 0, 0, 0, 1, 0), C(0x4120, U16(65535), U16(0))))) },
        { "a face naming a vertex beyond the list", File3ds(Chunk3ds.Scene(Chunk3ds.Object("T", Vertices(0, 0, 0, 1, 0, 0, 0, 1, 0), Faces([0, 1, 3])))) },
        { "a face before any vertex", File3ds(Chunk3ds.Scene(Chunk3ds.Object("T", Faces([0, 1, 2])))) },
        { "a face-material entry beyond the faces", File3ds(Chunk3ds.Scene(Chunk3ds.Object("T", Vertices(0, 0, 0, 1, 0, 0, 0, 1, 0), Faces([0, 1, 2], FaceMaterial("M", 1)))))},
        { "a mapping list longer than the vertices", File3ds(Chunk3ds.Scene(Chunk3ds.Object("T", Vertices(0, 0, 0), Mapping(0, 0, 1, 1)))) },
        { "a mapping list past its chunk", File3ds(Chunk3ds.Scene(Chunk3ds.Object("T", Vertices(0, 0, 0, 1, 0, 0, 0, 1, 0), C(0x4140, U16(2), F(0, 0)), Faces([0, 1, 2])))) },
        { "a face-material list past its chunk", File3ds(Chunk3ds.Scene(Chunk3ds.Object("T", Vertices(0, 0, 0, 1, 0, 0, 0, 1, 0), Faces([0, 1, 2], C(0x4130, S("M"), U16(1)), FaceMaterial("N", 0))))) },
        { "an unterminated object name", Cat(U16(0x4D4D), I32(6 + 6 + 3), U16(0x3D3D), I32(6 + 3), [(byte)'a', (byte)'b', (byte)'c']) },
    };

    [Theory]
    [MemberData(nameof(RefusedFiles))]
    public void A_broken_file_is_refused_cleanly(string what, byte[] data)
    {
        _ = what;
        AssertRefused(data);
    }

    [Fact]
    public void A_key_count_past_the_end_of_the_file_is_refused_when_keys_are_read()
    {
        // LoadMesh skips the tracks (HINT_COLLAPSE), so only LoadAnimMesh reads past the file.
        using var failures = new LoaderFailures();
        var path = Write("keys.3ds", File3ds(Chunk3ds.Scene(Triangle()), KeyFramer(10, Node(0, "T", 65535, C(Chunk3ds.Rotation, U16(0), new byte[8], I32(65535), Key(0, 0, 1, 0, 0, 1))))));
        Assert.NotNull(ModelLoader.Load(_world, path));
        Assert.Null(ModelLoader.LoadAnimated(_world, path));
        failures.AssertNone();
    }

    [Fact]
    public void A_key_running_past_its_track_chunk_is_refused_when_keys_are_read()
    {
        // One key claimed in a track chunk holding none; the two pivot chunks after it (36 bytes) would be read as it.
        using var failures = new LoaderFailures();
        var path = Write("key.3ds", File3ds(Chunk3ds.Scene(Triangle()),
            KeyFramer(10, Node(0, "T", 65535, C(Chunk3ds.Position, U16(0), new byte[8], I32(1)), Pivot(0, 0, 0), Pivot(0, 0, 0)))));
        Assert.NotNull(ModelLoader.Load(_world, path));
        Assert.Null(ModelLoader.LoadAnimated(_world, path));
        failures.AssertNone();
    }

    [Fact]
    public void A_list_running_past_its_chunk_is_refused_though_inside_the_file()
    {
        // The C++ reads the vertex list from the stream whatever the chunk's length, then seeks to the chunk's end:
        // a count of 4 in a chunk holding 3 would take the next 12 bytes (the face list's header and first corners)
        // as the fourth vertex. Here a list that does not fit its chunk breaks the file: read on, every small chunk
        // could add 65,535 vertices or keys out of whatever follows it.
        AssertRefused(File3ds(Chunk3ds.Scene(Chunk3ds.Object("T", C(0x4110, U16(4), F(0, 0, 0, 1, 0, 0, 0, 1, 0)), Faces([0, 1, 2])))));
    }

    [Fact]
    public void Many_small_chunks_each_claiming_a_full_list_are_refused_without_reading_the_lists()
    {
        // 20 vertex-list chunks of 8 bytes each claiming 65,535 vertices, with 800 KB of file after them to read
        // from (an unknown chunk): read on past their chunks they would add 1.3 million vertices. The same with
        // 20-byte track chunks each claiming 65,535 keys.
        using var failures = new LoaderFailures();
        var filler = C(0x7777, new byte[800_000]);
        var lists = Enumerable.Range(0, 20).Select(_ => C(0x4110, U16(65535))).ToArray();
        var tracks = Enumerable.Range(0, 20).Select(_ => C(Chunk3ds.Position, U16(0), new byte[8], I32(65535))).ToArray();
        var vertices = Write("lists.3ds", File3ds(Chunk3ds.Scene(Chunk3ds.Object("T", Cat(lists), filler))));
        var keys = Write("tracks.3ds", File3ds(Chunk3ds.Scene(Triangle()), KeyFramer(10, Node(0, "T", 65535, Cat(tracks), filler))));
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Null(ModelLoader.Load(_world, vertices));
        Assert.Null(ModelLoader.LoadAnimated(_world, vertices));
        Assert.Null(ModelLoader.LoadAnimated(_world, keys));
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(allocated < 8 << 20, $"{allocated} bytes");   // the three reads of the file itself are 2.4 MB
        Assert.Empty(_world.Entities);
        failures.AssertNone();
    }

    [Fact]
    public void Unknown_material_names_and_bad_parent_ids_load_as_loader_3ds_does()
    {
        // A face material not found is the default (white) brush; a node whose parent id is itself or a later node is
        // ignored (its mesh stays under the root, its keys are lost); a parent id seen earlier is used.
        using var failures = new LoaderFailures();
        var data = File3ds(
            Chunk3ds.Scene(Chunk3ds.Object("A", Vertices(0, 0, 0, 1, 0, 0, 0, 1, 0), Faces([0, 1, 2], FaceMaterial("Missing", 0))), Triangle("B"), Triangle("C")),
            KeyFramer(10,
                Node(0, "A", 0, Track(Chunk3ds.Position, Key(0, 0, 5, 5, 5))),
                Node(1, "B", 2, Track(Chunk3ds.Position, Key(0, 0, 5, 5, 5))),
                Node(2, "C", 65535),
                Node(3, "$$$DUMMY", 2, Instance("D"))));
        var root = ModelLoader.LoadAnimated(_world, Write("ids.3ds", data))!;
        Assert.Equal(["A", "B", "C"], root.Children.Select(c => c.Name));
        Assert.Equal(Vector3.Zero, root.Children[0].GetPosition());
        Assert.Equal(Vector3.One, ((Model)root.Children[0]).Surfaces[0].BrushState.Rgb);
        Assert.Equal(["D"], root.Children[2].Children.Select(c => c.Name));
        failures.AssertNone();
    }

    static byte[] DummyChain(int depth) =>
        File3ds(KeyFramer(10, Enumerable.Range(0, depth).Select(i => Node(i, "$$$DUMMY", i == 0 ? 65535 : i - 1, Instance("d"))).ToArray()));

    [Fact]
    public void A_hierarchy_deeper_than_256_is_refused_quickly()
    {
        // Each node's parent may be any earlier node: a chain of dummies 20,000 deep would make entity operations that
        // recurse per level (posing, freeing, LoadMesh's collapse) overflow the stack.
        using var failures = new LoaderFailures();
        var path = Write("deep.3ds", DummyChain(20_000));
        var watch = Stopwatch.StartNew();
        Assert.Null(ModelLoader.Load(_world, path));
        Assert.Null(ModelLoader.LoadAnimated(_world, path));
        Assert.Empty(_world.Entities);
        Assert.True(watch.ElapsedMilliseconds < 10_000, $"{watch.ElapsedMilliseconds} ms");
        Assert.Null(ModelLoader.LoadAnimated(_world, Write("257.3ds", DummyChain(257))));
        failures.AssertNone();
    }

    [Fact]
    public void A_hierarchy_of_200_levels_loads()
    {
        using var failures = new LoaderFailures();
        var path = Write("chain.3ds", DummyChain(200));
        var root = ModelLoader.LoadAnimated(_world, path)!;
        var depth = 0;
        for (var e = root; e.Children.Count > 0; e = e.Children[0]) depth++;
        Assert.Equal(200, depth);
        root.Free();
        ModelLoader.Load(_world, path)!.Free();
        Assert.NotNull(ModelLoader.LoadAnimated(_world, Write("256.3ds", DummyChain(256))));
        failures.AssertNone();
    }

    [Theory]
    [InlineData(0f)]            // singular: all zero
    [InlineData(float.NaN)]
    public void A_singular_or_NaN_local_matrix_loads_without_throwing(float value)
    {
        using var failures = new LoaderFailures();
        var m = Enumerable.Repeat(value, 12).ToArray();
        var data = File3ds(Chunk3ds.Scene(Chunk3ds.Object("T", Vertices(0, 0, 0, 1, 0, 0, 0, 1, 0), Matrix(m), Faces([0, 1, 2]))),
            KeyFramer(10, Node(0, "T", 65535, Pivot(1, 0, 0))));
        var path = Write("singular.3ds", data);
        Assert.NotNull(ModelLoader.Load(_world, path));
        Assert.NotNull(ModelLoader.LoadAnimated(_world, path));
        failures.AssertNone();
    }

    [Fact]
    public void A_negative_key_frame_is_kept_and_a_late_header_does_not_keep_earlier_keys()
    {
        // time <= anim_len keeps frame -5; with the header after the nodes anim_len is still 0 while their keys are
        // read (frames above 0 dropped), and the animation's length is the header's.
        using var failures = new LoaderFailures();
        var node = Node(0, "T", 65535, Track(Chunk3ds.Position, Key(-5, 0, 1, 0, 0), Key(0, 0, 2, 0, 0), Key(4, 0, 3, 0, 0)));
        var early = ModelLoader.LoadAnimated(_world, Write("early.3ds", File3ds(Chunk3ds.Scene(Triangle()), KeyFramer(10, node))))!;
        Assert.Equal([-5, 0, 4], LoadedAnimation.Of(early)!.Nodes.Single(n => n.Node.Name == "T").Positions.Keys);
        var late = File3ds(Chunk3ds.Scene(Triangle()),
            C(0xB000, node, C(0xB00A, U16(5), S(""), U16(10))));
        var root = ModelLoader.LoadAnimated(_world, Write("late.3ds", late))!;
        var animation = LoadedAnimation.Of(root)!;
        Assert.Equal(10, animation.Length);
        Assert.Equal([-5, 0], animation.Nodes.Single(n => n.Node.Name == "T").Positions.Keys);
        failures.AssertNone();
    }

    [Fact]
    public void Every_truncation_of_a_model_gives_a_model_or_null_quickly()
    {
        using var failures = new LoaderFailures();
        var full = Synth3ds.Build();
        var watch = Stopwatch.StartNew();
        for (var n = 0; n < full.Length; n++)
        {
            var path = Write("cut.3ds", full[..n]);
            ModelLoader.Load(_world, path)?.Free();
            ModelLoader.LoadAnimated(_world, path)?.Free();
        }
        Assert.Empty(_world.Entities);
        Assert.True(watch.ElapsedMilliseconds < 20_000, $"{watch.ElapsedMilliseconds} ms");
        failures.AssertNone();
    }

    [Fact]
    public void Random_damage_never_throws()
    {
        using var failures = new LoaderFailures();
        var full = Synth3ds.Build();
        var random = new Random(4321);
        var watch = Stopwatch.StartNew();
        for (var i = 0; i < 500; i++)
        {
            var data = (byte[])full.Clone();
            for (var k = 0; k < 3; k++)
                data[random.Next(data.Length)] = (byte)random.Next(256);
            var path = Write("damaged.3ds", data);
            ModelLoader.Load(_world, path)?.Free();
            ModelLoader.LoadAnimated(_world, path)?.Free();
        }
        Assert.Empty(_world.Entities);
        Assert.True(watch.ElapsedMilliseconds < 20_000, $"{watch.ElapsedMilliseconds} ms");
        failures.AssertNone();
    }

    [Fact]
    public void Huge_claims_are_refused_without_allocating_by_them()
    {
        using var failures = new LoaderFailures();
        var path = Write("huge.3ds", File3ds(Chunk3ds.Scene(Chunk3ds.Object("T", C(0x4110, U16(65535)), C(0x4120, U16(65535)))),
            KeyFramer(10, Node(0, "T", 65535, C(Chunk3ds.Position, U16(0), new byte[8], I32(65535))))));
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Null(ModelLoader.Load(_world, path));
        Assert.Null(ModelLoader.LoadAnimated(_world, path));
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 1 << 20);
        failures.AssertNone();
    }
}

/// <summary>A fact that needs Blitz3D's 3d_examples media: skipped with a reason without them.</summary>
public sealed class Media3dsFactAttribute : FactAttribute
{
    public Media3dsFactAttribute()
    {
        if (XCorpus.MediaRoot is null)
            Skip = "Blitz3D's 3d_examples media (BOLT_BLITZ3D or Original/Blitz3D) were not found";
    }
}
