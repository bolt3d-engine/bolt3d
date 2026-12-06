using System.Diagnostics;
using System.Numerics;
using System.Text.Json.Nodes;
using Bolt.Scene;
using Bolt.Scene.Loading;
using Xunit.Abstractions;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// Hostile glTF files (design, "Limits and hostile files"): every damaged copy of five whole fixtures, and a list of
/// files broken on purpose, gives a model or null through <see cref="ModelLoader"/>, never an exception, leaves
/// nothing in the world when it gives null, and takes bounded time. Both reads are tried, <c>LoadAnimMesh</c>'s and
/// <c>LoadMesh</c>'s (whose skins are baked into the stored vertices). Headless.
/// </summary>
public sealed class GltfHostileTests(ITestOutputHelper output) : IDisposable
{
    /// <summary>Truncated lengths tried per fixture, evenly spaced from 0.</summary>
    const int Truncations = 64;

    /// <summary>Single-byte changes tried per fixture, at positions from <see cref="Seed"/>.</summary>
    const int ByteChanges = 200;

    const int Seed = 12345;

    /// <summary>The longest one damaged load may take.</summary>
    static readonly TimeSpan LoadBudget = TimeSpan.FromSeconds(5);

    /// <summary>The longest the sweep of one fixture may take: the five together stay under a minute.</summary>
    static readonly TimeSpan SweepBudget = TimeSpan.FromSeconds(12);

    readonly World _world = new();
    readonly string _temp = Path.Combine(Path.GetTempPath(), "bolt-gltf-hostile-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        _world.Dispose();
        try { Directory.Delete(_temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    // ---------------------------------------------------------------- the fixtures

    /// <summary>The skinned strip of <see cref="GltfSkinTests"/> with two animations: "bend" turns j1 (linear),
    /// "lift" moves j2 (step).</summary>
    static GltfWriter AnimatedStrip()
    {
        var w = GltfSkinTests.Make().W;
        int Node(string name) =>
            ((JsonArray)w.Json["nodes"]!).Select((n, i) => (n, i)).Single(x => (string?)x.n!["name"] == name).i;
        var turned = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.8f);
        w.AddAnimation("bend", new GltfWriter.Channel(Node("j1"), "rotation", [0, 1],
            [0, 0, 0, 1, turned.X, turned.Y, turned.Z, turned.W]));
        w.AddAnimation("lift", new GltfWriter.Channel(Node("j2"), "translation", [0, 0.5f, 2],
            [0, 1, 0, 0, 1.5f, 0, 0, 2, 0], "STEP"));
        return w;
    }

    /// <summary>The five fixtures, each written into a folder of its own (with the files it names beside it); the
    /// path of the model file.</summary>
    string Fixture(string name) => name switch
    {
        "textured.gltf" => GltfWriterTests.TexturedTriangle().WriteGltf(Path.Combine(_temp, name), "model"),
        "textured.glb" => GltfWriterTests.TexturedTriangle(imageUri: null).WriteGlb(Path.Combine(_temp, name), "model"),
        "embedded.gltf" => GltfWriterTests.TexturedTriangle().WriteGltfEmbedded(Path.Combine(_temp, name), "model"),
        "strip.glb" => AnimatedStrip().WriteGlb(Path.Combine(_temp, name), "model"),
        "hierarchy.gltf" => GltfLoaderTests.PlacedTree().WriteGltf(Path.Combine(_temp, name), "model"),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "no such fixture"),
    };

    // ---------------------------------------------------------------- loading

    /// <summary>Both reads of the file at <paramref name="path"/>: each gives a model (freed here) or null, within
    /// <see cref="LoadBudget"/>, and the world and its textures are as before. True when the animated read loaded.</summary>
    bool TryBoth(string path)
    {
        var textures = _world.Textures.ActiveCount;
        var clock = Stopwatch.StartNew();
        var tree = ModelLoader.LoadAnimated(_world, path);
        var animatedTime = clock.Elapsed;
        tree?.Free();
        clock.Restart();
        var mesh = ModelLoader.Load(_world, path);
        var meshTime = clock.Elapsed;
        mesh?.Free();
        Assert.Empty(_world.Entities);
        Assert.Equal(textures, _world.Textures.ActiveCount);
        Assert.True(animatedTime <= LoadBudget && meshTime <= LoadBudget,
            $"a damaged copy took {animatedTime.TotalSeconds:0.0} s (LoadAnimMesh) and {meshTime.TotalSeconds:0.0} s (LoadMesh)");
        return tree is not null;
    }

    /// <summary>The file is refused by both reads: null, one problem sentence each, the same (returned), nothing
    /// left in the world, no exception.</summary>
    string Refused(string path)
    {
        using var failures = new LoaderFailures();
        using var problems = new LoaderProblems();
        Assert.Null(ModelLoader.LoadAnimated(_world, path));
        Assert.Null(ModelLoader.Load(_world, path));
        failures.AssertNone();
        Assert.Empty(_world.Entities);
        Assert.Equal(2, problems.Seen.Count);
        Assert.Equal(problems.Seen[0], problems.Seen[1]);
        output.WriteLine(problems.Seen[0]);
        return problems.Seen[0];
    }

    // ---------------------------------------------------------------- damaged copies of the fixtures

    [Theory]
    [InlineData("textured.gltf")]
    [InlineData("textured.glb")]
    [InlineData("embedded.gltf")]
    [InlineData("strip.glb")]
    [InlineData("hierarchy.gltf")]
    public void DamagedCopies_GiveAModelOrNull_NeverAnException(string fixture)
    {
        var path = Fixture(fixture);
        var whole = File.ReadAllBytes(path);
        using var failures = new LoaderFailures();
        using var problems = new LoaderProblems();   // kept out of the test's output
        Assert.True(TryBoth(path), fixture + " itself does not load");

        var clock = Stopwatch.StartNew();
        int loaded = 0, refused = 0;
        bool Try(byte[] bytes)
        {
            File.WriteAllBytes(path, bytes);
            var ok = TryBoth(path);
            if (ok) loaded++;
            else refused++;
            return ok;
        }
        var truncatedLoaded = 0;
        for (var i = 0; i < Truncations; i++)
            if (Try(whole[..(int)((long)i * whole.Length / Truncations)]))
                truncatedLoaded++;
        var random = new Random(Seed);
        for (var i = 0; i < ByteChanges; i++)
        {
            var copy = (byte[])whole.Clone();
            copy[random.Next(copy.Length)] ^= (byte)random.Next(1, 256);   // never 0: the byte changes
            Try(copy);
        }
        var took = clock.Elapsed;

        failures.AssertNone();
        output.WriteLine($"{fixture}: {whole.Length} bytes, {loaded} loaded, {refused} refused, {took.TotalSeconds:0.00} s");
        Assert.Equal(0, truncatedLoaded);   // a cut JSON does not parse, a cut .glb is shorter than it says
        Assert.True(took <= SweepBudget, $"the sweep of {fixture} took {took.TotalSeconds:0.0} s");
    }

    // ---------------------------------------------------------------- files broken on purpose

    static readonly Vector3[] TrianglePositions = [new(0, 0, 0), new(1, 0, 0), new(0, 1, 0)];

    /// <summary>One triangle on one node: <c>POSITION</c> is accessor 0, the indices accessor 1, each in a buffer
    /// view of its own.</summary>
    static GltfWriter Triangle()
    {
        var w = new GltfWriter();
        var position = w.AddAccessor<Vector3>(TrianglePositions, "VEC3", GltfWriter.Float);
        var indices = w.AddAccessor<ushort>([0, 1, 2], "SCALAR", GltfWriter.UnsignedShort);
        w.SetMesh(w.AddNode("triangle"),
            w.AddMesh(new GltfWriter.Primitive(new Dictionary<string, int> { ["POSITION"] = position }, indices)));
        return w;
    }

    static JsonObject Item(GltfWriter w, string list, int index) => (JsonObject)w.Json[list]![index]!;

    [Fact]
    public void AnAccessorLargerThanItsBufferView_IsRefused()
    {
        var w = Triangle();
        Item(w, "accessors", 0)["count"] = 300;
        Refused(w.WriteGltf(_temp, "count"));
    }

    [Fact]
    public void ABufferViewBeyondItsBuffer_IsRefused()
    {
        var w = Triangle();
        Item(w, "bufferViews", 0)["byteOffset"] = 1 << 20;
        Refused(w.WriteGltf(_temp, "view"));
    }

    /// <summary>A buffer that says it is longer than its <c>.bin</c>: what is read is the bytes that are there, so a
    /// file whose buffer views all lie within them loads as it would with the right length; a view reaching into the
    /// bytes that are not there is refused.</summary>
    [Fact]
    public void ABufferLongerThanItsFile_LoadsWhatIsThere_AndAViewIntoTheRestIsRefused()
    {
        var w = Triangle();
        var buffer = Item(w, "buffers", 0);
        var length = buffer["byteLength"]!.GetValue<long>();
        buffer["byteLength"] = length + 1000;
        using (var failures = new LoaderFailures())
        using (new LoaderProblems())
        {
            var mesh = ModelLoader.Load(_world, w.WriteGltf(_temp, "length"));
            failures.AssertNone();
            Assert.NotNull(mesh);
            Assert.Equal(3, mesh.Surfaces.Single().VertexCount);
            mesh.Free();
        }

        Item(w, "bufferViews", 1)["byteLength"] = 500;   // the indices' view, past the .bin's end
        Item(w, "accessors", 1)["count"] = 250;
        Refused(w.WriteGltf(_temp, "into"));
    }

    [Fact]
    public void ASparseAccessorOfAThousandMillionElementsWithoutABufferView_IsRefusedQuickly()
    {
        var w = Triangle();
        var sparseIndices = w.AddAccessor<uint>([0], "SCALAR", GltfWriter.UnsignedInt);
        var sparseValues = w.AddAccessor<Vector3>([Vector3.One], "VEC3", GltfWriter.Float);
        var huge = new JsonObject
        {
            ["componentType"] = GltfWriter.Float,
            ["count"] = 1 << 30,
            ["type"] = "VEC3",
            ["sparse"] = new JsonObject
            {
                ["count"] = 1,
                ["indices"] = new JsonObject
                {
                    ["bufferView"] = Item(w, "accessors", sparseIndices)["bufferView"]!.GetValue<int>(),
                    ["componentType"] = GltfWriter.UnsignedInt,
                },
                ["values"] = new JsonObject { ["bufferView"] = Item(w, "accessors", sparseValues)["bufferView"]!.GetValue<int>() },
            },
        };
        ((JsonArray)w.Json["accessors"]!).Add(huge);
        var mesh = Item(w, "meshes", 0);
        ((JsonObject)mesh["primitives"]![0]!["attributes"]!)["POSITION"] = ((JsonArray)w.Json["accessors"]!).Count - 1;
        var clock = Stopwatch.StartNew();
        Refused(w.WriteGltf(_temp, "sparse"));
        Assert.True(clock.Elapsed <= LoadBudget, $"took {clock.Elapsed.TotalSeconds:0.0} s");
    }

    [Fact]
    public void AnImageOfTenBytes_LoadsWithoutIt()
    {
        var w = GltfWriterTests.TexturedTriangle();
        var path = w.WriteGltfEmbedded(_temp, "tiny");
        var json = (JsonObject)JsonNode.Parse(File.ReadAllText(path))!;
        json["images"]![0]!["uri"] = "data:image/png;base64," + Convert.ToBase64String([0x89, (byte)'P', (byte)'N', (byte)'G', 1, 2, 3, 4, 5, 6]);
        File.WriteAllText(path, json.ToJsonString());

        using var failures = new LoaderFailures();
        using var problems = new LoaderProblems();
        var tree = ModelLoader.LoadAnimated(_world, path);
        var mesh = ModelLoader.Load(_world, path);
        failures.AssertNone();
        Assert.NotNull(tree);
        Assert.NotNull(mesh);
        Assert.NotEmpty(problems.Seen);
        foreach (var sentence in problems.Seen) output.WriteLine(sentence);
        tree.Free();
        mesh.Free();
        Assert.Empty(_world.Entities);
        Assert.Equal(0, _world.Textures.ActiveCount);
    }

    [Fact]
    public void ARequiredDracoExtension_IsRefusedByName()
    {
        var w = Triangle();
        w.Json["extensionsUsed"] = new JsonArray("KHR_draco_mesh_compression");
        w.Json["extensionsRequired"] = new JsonArray("KHR_draco_mesh_compression");
        Assert.Contains("KHR_draco_mesh_compression", Refused(w.WriteGltf(_temp, "draco")));
    }

    [Fact]
    public void ASceneNamingANodeThatDoesNotExist_IsRefused()
    {
        var w = Triangle();
        ((JsonArray)Item(w, "scenes", 0)["nodes"]!).Add(5);
        Refused(w.WriteGltf(_temp, "scene"));
    }
}
