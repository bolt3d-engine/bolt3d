using System.Diagnostics;
using System.Numerics;
using Bolt.Scene;
using Bolt.Scene.Geom;
using Bolt.Scene.Loading;
using Xunit.Abstractions;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// The <c>.b3d</c> loader (loader_b3d.cpp, meshloader.cpp <c>addBone</c>/<c>endMesh</c>, meshmodel.cpp
/// <c>createBones</c>). No <c>.b3d</c> exists in the corpus: <see cref="B3dFiles"/> writes small ones, checked in under
/// <c>Oracle/b3d/</c>; real Blitz3D 1.98 loaded those same files through <c>Oracle/b3d-probe.bb</c> and printed
/// <c>Oracle/b3d-probe.txt</c> (confirmed on Blitz3D 1.98). Headless.
/// </summary>
public sealed class LoaderB3dTests(ITestOutputHelper output) : IDisposable
{
    readonly World _world = new();
    readonly string _temp = Path.Combine(Path.GetTempPath(), "bolt-b3d-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        _world.Dispose();
        try { Directory.Delete(_temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    static string OracleFolder => Path.Combine(AppContext.BaseDirectory, "Scene", "Loading", "Oracle", "b3d");

    /// <summary>The oracle files copied to a temporary folder; that folder.</summary>
    string CopyFiles()
    {
        Directory.CreateDirectory(_temp);
        foreach (var f in Directory.EnumerateFiles(OracleFolder))
            File.Copy(f, Path.Combine(_temp, Path.GetFileName(f)), overwrite: true);
        return _temp;
    }

    string Write(string name, byte[] bytes)
    {
        Directory.CreateDirectory(_temp);
        var path = Path.Combine(_temp, name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    Entity LoadAnimated(string file) => ModelLoader.LoadAnimated(_world, Path.Combine(CopyFiles(), file))
        ?? throw new Xunit.Sdk.XunitException(file + " did not load");

    // ---------------------------------------------------------------- the files real Blitz3D loaded

    [Fact]
    public void The_writer_makes_the_files_real_Blitz3D_loaded()
    {
        foreach (var (name, bytes) in B3dFiles.All())
            Assert.True(bytes.AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(OracleFolder, name))), name);
    }

    /// <summary>The values that differ from real Blitz3D in the last printed digits (x87 arithmetic), allowed by the
    /// owner's ruling; any other difference fails.</summary>
    static readonly string[] KnownLoose = [];

    [Fact]
    public void Static_tree_and_bend_files_load_as_on_Blitz3D()
    {
        // One documented difference (docs/blitz-differences.md, depth limits): real Blitz3D loads deep1024.b3d
        // ("deep1024 1", then a line for its last node); here 256 levels are the most, so it is refused.
        var expected = B3dProbe.Expected("b3d-probe.txt").ToList();
        var deep = expected.IndexOf("deep1024 1");
        Assert.StartsWith(" last 1 1024.0", expected[deep + 1]);
        expected.RemoveAt(deep + 1);
        expected[deep] = "deep1024 0";
        var loose = B3dProbe.Compare([.. expected], B3dProbe.All(_world, CopyFiles()));
        foreach (var l in loose) output.WriteLine(l);
        Assert.Equal(KnownLoose, loose);
    }

    // ---------------------------------------------------------------- brushes and textures

    [Fact]
    public void An_animation_only_read_looks_for_no_texture_file()
    {
        // LoadAnimSeq reads with the animation-only hint, takes the keys and frees the tree: the textures the file
        // names are not looked for or decoded (static.b3d names tex_a.bmp and tex_b.bmp, both beside it); the TEXS
        // chunk is still read, so brushes naming its textures are valid.
        var path = Path.Combine(CopyFiles(), "static.b3d");
        var tree = ModelLoader.Read(_world, path, LoadHints.AnimationOnly)!;
        Assert.Equal(0, _world.Textures.ActiveCount);
        Assert.Equal("static", tree.Name);
        tree.Free();
        var loaded = ModelLoader.Read(_world, path, LoadHints.None)!;
        Assert.True(_world.Textures.ActiveCount > 0);   // an ordinary read does load them
        loaded.Free();
        Assert.Equal(0, _world.Textures.ActiveCount);
    }

    [Fact]
    public void Textures_take_the_file_settings_as_Blitz3D_stores_them()
    {
        var m = (Model)LoadAnimated("static.b3d");
        // surfaces in brush order: blue (r 0) first, then red, then the default brush
        var blue = m.Surfaces[0].BrushState;
        var red = m.Surfaces[1].BrushState;
        var plain = m.Surfaces[2].BrushState;
        Assert.Equal(new Vector3(0, 0, 1), blue.Rgb);
        Assert.Equal(0.5f, blue.Alpha);
        Assert.Equal(0f, blue.Shininess);
        Assert.Equal((MaterialBlend)3, blue.Blend);
        Assert.Equal((MaterialEffects)2, blue.Effects);
        Assert.Equal(new Vector3(1, 0, 0), red.Rgb);
        Assert.Equal(1f, red.Alpha);
        Assert.Equal(0.5f, red.Shininess);
        Assert.Equal((MaterialBlend)1, red.Blend);
        Assert.Null(red.GetTexture(1));
        Assert.Null(plain.GetTexture(0));
        Assert.Equal(new Vector3(1, 1, 1), plain.Rgb);

        // TEXS stores Blitz3D's inner values: ScaleTexture u,v sets 1/u, 1/v; PositionTexture -u, -v; RotateTexture
        // -angle in radians. Bolt keeps the values a program gives those commands.
        var a = blue.GetTexture(0)!;
        var b = blue.GetTexture(1)!;
        Assert.Same(a.Data, red.GetTexture(0)!.Data);   // one texture of the file, shared by both brushes
        Assert.Equal(LayerBlend.Multiply, a.Blend);
        Assert.Equal(0, a.CoordSet);
        Assert.False(a.Data.MatrixUsed);
        Assert.Equal(TextureFlags.Color | TextureFlags.Mipmap, a.Flags);
        Assert.Equal(LayerBlend.Add, b.Blend);
        Assert.Equal(1, b.CoordSet);   // flag 0x10000: TEX_COORDS2
        Assert.Equal(new Vector2(-0.25f, -0.5f), b.Position);
        Assert.Equal(new Vector2(1 / 2f, 1 / 4f), b.Scale);
        Assert.Equal(-0.5f * BGeom.RadToDeg, b.RotationDegrees);

        // the mesh's master brush becomes the entity brush
        Assert.Equal(new Vector3(1, 0, 0), m.Rgb);
        Assert.Equal(0.5f, m.Shininess);
        Assert.Same(a.Data, m.BrushState.GetTexture(0)!.Data);
    }

    // ---------------------------------------------------------------- animation and skin data

    [Fact]
    public void A_node_animation_covers_the_subtree_and_is_posed_at_frame_0()
    {
        var root = LoadAnimated("tree.b3d");
        var anim = LoadedAnimation.Of(root)!;
        Assert.Equal(5, anim.Length);
        Assert.Equal(new[] { "root", "child", "grand", "piv" }, anim.Nodes.Select(n => n.Node.Name));
        var piv = anim.Nodes[3];
        Assert.IsType<Pivot>(piv.Node);
        Assert.Equal(new[] { 0, 5 }, piv.Positions.Keys);
        Assert.Equal(new BVector(0, 3, -2), piv.Positions[5]);
        Assert.Empty(piv.Rotations);
        Assert.Null(LoadedSkin.Of((Model)root));
        Assert.Null(LoadedAnimation.Of(root.Children[0]));
    }

    [Fact]
    public void A_mesh_with_bones_gets_their_animation_and_skin()
    {
        var strip = (Model)LoadAnimated("bend.b3d");
        var bone0 = strip.FindByName("bone0")!;
        var bone1 = strip.FindByName("bone1")!;
        var anim = LoadedAnimation.Of(strip)!;
        Assert.Equal(20, anim.Length);
        Assert.Equal(new Entity[] { strip, bone0, bone1 }, anim.Nodes.Select(n => n.Node));
        Assert.Equal(new[] { 0, 20 }, anim.Nodes[1].Rotations.Keys);
        Assert.Equal(new BQuat(0.8f, new BVector(0.2f, 0.4f, 0.4f)), anim.Nodes[1].Rotations[20]);
        Assert.Equal(new[] { 0, 10, 20 }, anim.Nodes[2].Positions.Keys);

        var skin = LoadedSkin.Of(strip)!;
        Assert.Equal(new Entity[] { strip, bone0, bone1 }, skin.Bones);
        // meshmodel.cpp createBones: the inverse of each bone's world transform when the mesh node ended (bind pose)
        Assert.Equal(new BTransform(), skin.InverseBind[0]);
        Assert.Equal(new BTransform(), skin.InverseBind[1]);
        Assert.Equal(new BTransform(new BVector(0, -2, 0)), skin.InverseBind[2]);

        var s = strip.Surfaces[0];
        var weights = skin.Surfaces[0];
        Assert.Equal(s.VertexCount, weights.Length);
        for (var v = 0; v < s.VertexCount; v++)
        {
            var row = s.GetCoords(v).Y;
            var w = weights[v];
            // index 0 is the mesh itself, bones count from 1 in file order; 255 = no bone
            if (row < 2) Assert.Equal(new LoadedVertexBones(1, 255, 255, 255, 1, 0, 0, 0), w);
            else if (row == 2) Assert.Equal(new LoadedVertexBones(1, 2, 255, 255, 0.5f, 0.5f, 0, 0), w);
            else Assert.Equal(new LoadedVertexBones(2, 255, 255, 255, 1, 0, 0, 0), w);
        }
    }

    static byte[] Skinned(Action<B3dWriter> bones, int vertices = 3)
    {
        var w = new B3dWriter().File();
        w.Node("m", (0, 0, 0));
        w.Begin("MESH").Int(-1);
        w.Begin("VRTS").Int(0, 0, 0);
        for (var i = 0; i < vertices; i++) w.Float(i, i % 2, 0);
        w.End();
        w.Tris(-1, (0, 1, 2));
        w.End();
        bones(w);
        w.End();
        return w.End().ToArray();
    }

    LoadedVertexBones WeightsOfVertex0(byte[] file)
    {
        var m = (Model)ModelLoader.LoadAnimated(_world, Write("w.b3d", file))!;
        var skin = LoadedSkin.Of(m)!;
        var s = m.Surfaces[0];
        for (var v = 0; v < s.VertexCount; v++)
            if (s.GetCoords(v) == Vector3.Zero) return skin.Surfaces[0][v];
        throw new Xunit.Sdk.XunitException("vertex 0 not found");
    }

    [Fact]
    public void Bone_weights_are_kept_largest_first_at_most_four_and_normalized()
    {
        // meshloader.cpp addBone: insert before the first smaller weight (an equal one stays first), drop the fifth;
        // endMesh divides by the sum of those kept (t = 1/sum; w *= t)
        float[] given = [0.1f, 0.4f, 0.2f, 0.4f, 0.3f];
        var file = Skinned(w =>
        {
            foreach (var g in given)
            {
                w.Node("b", (0, 0, 0)).Bone((0, g)).End();
            }
        });
        var t = 1.0f / (0.4f + 0.4f + 0.3f + 0.2f);
        Assert.Equal(new LoadedVertexBones(2, 4, 5, 3, 0.4f * t, 0.4f * t, 0.3f * t, 0.2f * t), WeightsOfVertex0(file));
    }

    [Fact]
    public void A_zero_weight_sum_gives_NaN_weights()
    {
        var w = WeightsOfVertex0(Skinned(b => b.Node("b", (0, 0, 0)).Bone((0, 0f)).End()));
        Assert.Equal(1, w.B0);
        Assert.Equal(255, w.B1);
        Assert.True(float.IsNaN(w.W0) && float.IsNaN(w.W1) && float.IsNaN(w.W3));
    }

    [Fact]
    public void Bone_numbers_are_stored_in_a_byte()
    {
        // bone 256 of the list is stored as 0 (unsigned char), which then names the mesh itself
        var w = WeightsOfVertex0(Skinned(b =>
        {
            for (var i = 0; i < 255; i++) b.Node("b", (0, 0, 0)).Bone().End();
            b.Node("last", (0, 0, 0)).Bone((0, 1f)).End();
        }));
        Assert.Equal(0, w.B0);
        Assert.Equal(1f, w.W0);
    }

    [Fact]
    public void Vertices_without_bones_and_meshes_without_bones()
    {
        var w = WeightsOfVertex0(Skinned(b => b.Node("b", (0, 0, 0)).Bone((1, 1f)).End()));
        Assert.Equal(new LoadedVertexBones(255, 255, 255, 255, 0, 0, 0, 0), w);
        Assert.Null(LoadedSkin.Of((Model)LoadAnimated("static.b3d")));
        var collapsed = ModelLoader.Load(_world, Path.Combine(CopyFiles(), "bend.b3d"))!;
        Assert.Null(LoadedSkin.Of(collapsed));
        Assert.Null(LoadedAnimation.Of(collapsed));
    }

    [Fact]
    public void B3d_is_registered_ignoring_case()
    {
        var folder = CopyFiles();
        File.Copy(Path.Combine(folder, "tree.b3d"), Path.Combine(folder, "UPPER.B3D"), true);
        Assert.NotNull(ModelLoader.LoadAnimated(_world, Path.Combine(folder, "UPPER.B3D")));
    }

    // ---------------------------------------------------------------- broken and hostile files (Review Focus 1)

    /// <summary>The loader itself, not through ModelLoader's catch-all, so an exception fails the test; null must
    /// leave nothing in the world.</summary>
    Model? ReadDirect(byte[] data, LoadHints hints = LoadHints.None)
    {
        var path = Path.Combine(_temp, "direct.b3d");
        var context = new ModelReadContext(_world, path, data, new BTransform(), hints, null);
        var model = new LoaderB3d().Read(context);
        context.ReleaseTextures();
        if (model is null) Assert.Empty(_world.Entities);
        return model;
    }

    void AssertRefused(byte[] data, string why)
    {
        var watch = Stopwatch.StartNew();
        Assert.True(ReadDirect(data) is null, why);
        Assert.True(watch.ElapsedMilliseconds < 2000, $"{why}: {watch.ElapsedMilliseconds} ms");
    }

    /// <summary>A file with one mesh node whose MESH chunk <paramref name="mesh"/> writes (inside it, after the
    /// master brush), and textures and brushes before.</summary>
    static byte[] WithMesh(Action<B3dWriter> mesh, int masterBrush = -1, Action<B3dWriter>? head = null)
    {
        var w = new B3dWriter().File();
        if (head is not null) head(w);
        else
        {
            w.Begin("TEXS").Texture("none.bmp", 1, 2, (0, 0), (1, 1), 0).End();
            w.Begin("BRUS").Int(1).Brush("b", (1, 1, 1, 1), 0, 1, 0, 0).End();
        }
        w.Node("n", (0, 0, 0));
        w.Begin("MESH").Int(masterBrush);
        mesh(w);
        w.End();
        w.End();
        return w.End().ToArray();
    }

    static void Triangle(B3dWriter w, int brush = -1, (int, int, int)? tri = null)
    {
        w.Begin("VRTS").Int(0, 0, 0).Float(0, 0, 0, 1, 0, 0, 0, 1, 0).End();
        w.Tris(brush, tri ?? (0, 1, 2));
    }

    public static IEnumerable<object[]> Refused()
    {
        object[] Case(string why, Func<byte[]> make) => [why, make];
        yield return Case("not BB3D", () => { var d = B3dFiles.Tree(); d[3] = (byte)'X'; return d; });
        yield return Case("version 2", () => new B3dWriter().File(2).Node("n", (0, 0, 0)).End().End().ToArray());
        yield return Case("empty", () => []);
        yield return Case("header only", () => [(byte)'B', (byte)'B', (byte)'3', (byte)'D']);
        yield return Case("no node", () => new B3dWriter().File().End().ToArray());
        yield return Case("chunk past its parent",
            () => WithMesh(w => { w.Begin("VRTS").Int(0, 0, 0).Float(0, 0, 0).End(40); w.Tris(-1); }));
        yield return Case("negative chunk size",
            () => WithMesh(w => { w.Begin("VRTS").Int(0, 0, 0).Float(0, 0, 0).End(-8); }));
        yield return Case("chunk past the file", () => { var d = B3dFiles.Tree(); return d[..^10]; });
        yield return Case("vertex data not a whole vertex",
            () => WithMesh(w => { w.Begin("VRTS").Int(0, 0, 0).Float(0, 0, 0, 1).End(); }));
        yield return Case("texture coordinate size 5",
            () => WithMesh(w => { w.Begin("VRTS").Int(0, 1, 5).Float(0, 0, 0, 1, 2, 3, 4, 5).End(); }));
        yield return Case("texture coordinate size -1",
            () => WithMesh(w => { w.Begin("VRTS").Int(0, 1, -1).Float(0, 0, 0).End(); }));
        yield return Case("huge texture coordinate sets",
            () => WithMesh(w => { w.Begin("VRTS").Int(0, 0x40000000, 4).Float(0, 0, 0).End(); }));
        yield return Case("triangle index beyond the vertices", () => WithMesh(w => Triangle(w, tri: (0, 1, 3))));
        yield return Case("negative triangle index", () => WithMesh(w => Triangle(w, tri: (0, -1, 2))));
        yield return Case("triangle brush beyond the brushes", () => WithMesh(w => Triangle(w, brush: 1)));
        yield return Case("master brush beyond the brushes", () => WithMesh(w => Triangle(w), masterBrush: 1));
        yield return Case("master brush -2", () => WithMesh(w => Triangle(w), masterBrush: -2));
        yield return Case("texture id beyond the textures", () => WithMesh(w => Triangle(w),
            head: w => w.Begin("BRUS").Int(1).Brush("b", (1, 1, 1, 1), 0, 1, 0, 0).End()));
        yield return Case("nine texture slots", () => WithMesh(w => Triangle(w),
            head: w => w.Begin("BRUS").Int(9).Brush("b", (1, 1, 1, 1), 0, 1, 0, -1, -1, -1, -1, -1, -1, -1, -1, -1).End()));
        yield return Case("negative texture slot count", () => WithMesh(w => Triangle(w),
            head: w => w.Begin("BRUS").Int(-1).Brush("b", (1, 1, 1, 1), 0, 1, 0).End()));
        yield return Case("bone vertex beyond the vertices", () => Skinned(w => w.Node("b", (0, 0, 0)).Bone((3, 1f)).End()));
        yield return Case("negative bone vertex", () => Skinned(w => w.Node("b", (0, 0, 0)).Bone((-1, 1f)).End()));
        yield return Case("bone weights with no mesh being built",
            () => new B3dWriter().File().Node("r", (0, 0, 0)).Node("b", (0, 0, 0)).Bone((0, 1f)).End().End().End().ToArray());
        yield return Case("the root is a bone", () => new B3dWriter().File().Node("r", (0, 0, 0)).Bone().End().End().ToArray());
        yield return Case("string running to the end of the file",
            () => new B3dWriter().File().Begin("NODE").Raw((byte)'a', (byte)'b').End().End().ToArray());
        yield return Case("100,000 nested nodes", () => B3dFiles.Deep(100_000));
        yield return Case("257 nested nodes", () => B3dFiles.Deep(LoaderB3d.MaxDepth + 1));
    }

    [Theory]
    [MemberData(nameof(Refused))]
    public void A_broken_file_gives_null_quickly(string why, Func<byte[]> make) => AssertRefused(make(), why);

    [Fact]
    public void Odd_but_harmless_values_load()
    {
        // TRIS brush -2: any negative id is the default brush (brush_id>=0 ? brushes[id] : Brush())
        var negative = ReadDirect(WithMesh(w => Triangle(w, brush: -2)))!;
        Assert.Equal(new Vector3(1, 1, 1), negative.Surfaces[0].BrushState.Rgb);
        negative.Free();
        // huge set count with size 0 reads nothing per set
        var watch = Stopwatch.StartNew();
        var sets = ReadDirect(WithMesh(w =>
        {
            w.Begin("VRTS").Int(0, int.MaxValue, 0).Float(0, 0, 0, 1, 0, 0, 0, 1, 0).End();
            w.Tris(-1, (0, 1, 2));
        }))!;
        Assert.True(watch.ElapsedMilliseconds < 2000);
        Assert.Equal(3, sets.Surfaces[0].VertexCount);
        sets.Free();
        // an ANIM chunk shorter than its three values reads on into what follows (then goes back to its end, where
        // the 7 and 0.0 read as a chunk header of an unknown tag and size 0)
        var short_ = new B3dWriter().File().Node("n", (0, 0, 0)).Begin("ANIM").Int(0).End().Int(7).Float(0)
            .End().End().ToArray();
        var m = ReadDirect(short_)!;
        Assert.Equal(7, LoadedAnimation.Of(m)!.Length);
        m.Free();
        // the deepest nesting allowed (real Blitz3D loads deeper: 1024 levels in b3d-probe.txt)
        var deep = ReadDirect(B3dFiles.Deep(LoaderB3d.MaxDepth))!;
        Assert.Equal(LoaderB3d.MaxDepth, deep.SelfAndDescendants().Count());
        deep.Free();
        var collapsed = ModelLoader.Load(_world, Write("deep.b3d", B3dFiles.Deep(LoaderB3d.MaxDepth)))!;
        Assert.Equal(1, collapsed.Surfaces[0].TriangleCount);
        Assert.Equal(LoaderB3d.MaxDepth, collapsed.Surfaces[0].GetCoords(0).Y);
        collapsed.Free();
        Assert.Empty(_world.Entities);
    }

    [Fact]
    public void Every_truncation_gives_null_without_an_exception()
    {
        var full = B3dFiles.Static();
        for (var n = 0; n < full.Length; n++)
            Assert.Null(ReadDirect(full[..n]));
    }

    [Fact]
    public void Random_damage_never_throws()
    {
        var rng = new Random(3);
        byte[][] sources = [B3dFiles.Static(), B3dFiles.Bend(), B3dFiles.Tree()];
        for (var i = 0; i < 600; i++)
        {
            var copy = (byte[])sources[i % 3].Clone();
            for (var k = 0; k < 1 + i % 5; k++)
                copy[rng.Next(copy.Length)] = (byte)rng.Next(256);
            ReadDirect(copy)?.Free();
            foreach (var e in _world.Entities.ToArray()) e.Free();
        }
    }

    [Fact]
    public void Leftover_entities_of_odd_trees_are_freed()
    {
        // two top-level nodes: Blitz3D returns the last and leaks the first as an unreachable root entity
        var w = new B3dWriter().File();
        w.Node("first", (0, 0, 0)).End();
        w.Node("second", (0, 0, 0)).End();
        var m = ReadDirect(w.End().ToArray())!;
        Assert.Equal("second", m.Name);
        Assert.Equal(new Entity[] { m }, _world.Entities);
    }
}
