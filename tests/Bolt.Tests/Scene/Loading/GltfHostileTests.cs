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
    /// <see cref="LoadBudget"/>, without an exception (<paramref name="failures"/>), and the world and its textures are
    /// as before. Every message starts with <paramref name="copy"/>, which says which copy it is. True when the
    /// animated read loaded.</summary>
    bool TryBoth(string path, string copy, LoaderFailures failures)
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
        failures.AssertNone(copy);
        Assert.True(_world.Entities.Count == 0, $"{copy}: {_world.Entities.Count} entities are left in the world");
        Assert.True(textures == _world.Textures.ActiveCount,
            $"{copy}: {_world.Textures.ActiveCount - textures} textures are left in the world");
        Assert.True(animatedTime <= LoadBudget && meshTime <= LoadBudget,
            $"{copy}: took {animatedTime.TotalSeconds:0.0} s (LoadAnimMesh) and {meshTime.TotalSeconds:0.0} s (LoadMesh)");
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
        Assert.True(TryBoth(path, fixture, failures), fixture + " itself does not load");

        var clock = Stopwatch.StartNew();
        int loaded = 0, refused = 0;
        bool Try(byte[] bytes, string copy)
        {
            File.WriteAllBytes(path, bytes);
            var ok = TryBoth(path, copy, failures);
            if (ok) loaded++;
            else refused++;
            return ok;
        }
        var truncatedLoaded = 0;
        for (var i = 0; i < Truncations; i++)
        {
            var length = (int)((long)i * whole.Length / Truncations);
            if (Try(whole[..length], $"{fixture} truncated to {length} of {whole.Length} bytes"))
                truncatedLoaded++;
        }
        var random = new Random(Seed);
        for (var i = 0; i < ByteChanges; i++)
        {
            var copy = (byte[])whole.Clone();
            var at = random.Next(copy.Length);
            var change = (byte)random.Next(1, 256);   // never 0: the byte changes
            copy[at] ^= change;
            Try(copy, $"{fixture} byte {at} ^= 0x{change:X2}");
        }
        var took = clock.Elapsed;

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
        Assert.Contains("says 300 values, but the file holds 3", Refused(w.WriteGltf(_temp, "count")));
    }

    [Fact]
    public void ABufferViewBeyondItsBuffer_IsRefused()
    {
        var w = Triangle();
        Item(w, "bufferViews", 0)["byteOffset"] = 1 << 20;
        Assert.Contains("out of bounds", Refused(w.WriteGltf(_temp, "view")));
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
        Assert.Contains("out of bounds", Refused(w.WriteGltf(_temp, "into")));
    }

    /// <summary>A buffer that says it is 2^40 bytes long: nothing is allocated from that number (the library takes it
    /// for a number it cannot hold and the file is refused), quickly and with little memory.</summary>
    [Fact]
    public void ABufferOfATeraByteByItsLength_IsRefusedWithoutAllocatingForIt()
    {
        var w = Triangle();
        Item(w, "buffers", 0)["byteLength"] = 1L << 40;
        var path = w.WriteGltf(_temp, "tera");
        var before = GC.GetAllocatedBytesForCurrentThread();
        var clock = Stopwatch.StartNew();
        var sentence = Refused(path);
        var took = clock.Elapsed;
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        output.WriteLine($"{allocated} bytes allocated, {took.TotalSeconds:0.00} s");
        Assert.Contains("out of bounds for an Int32", sentence);
        Assert.True(allocated < 64L << 20, $"{allocated} bytes allocated");
        Assert.True(took <= LoadBudget, $"took {took.TotalSeconds:0.0} s");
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
        var sentence = Refused(w.WriteGltf(_temp, "sparse"));
        Assert.Contains("no buffer view", sentence);
        Assert.Contains($"more than the {GltfLimits.MaxUnbackedAccessorElements} read", sentence);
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
        Assert.All(problems.Seen, sentence => Assert.Contains("could not be decoded", sentence));
        foreach (var sentence in problems.Seen) output.WriteLine(sentence);
        tree.Free();
        mesh.Free();
        Assert.Empty(_world.Entities);
        Assert.Equal(0, _world.Textures.ActiveCount);
    }

    /// <summary>The most processor time one read of a file naming <see cref="ManyImages"/> missing images may take (the
    /// wall clock where the system does not say: <see cref="ThreadCpuClock"/>): under <see cref="LoadBudget"/>, with room
    /// for a slower test node (a read takes under 1 s on the development machine, about 3 s on a busy Mac; before missing
    /// names were remembered and capped, 7 s).</summary>
    static readonly TimeSpan MissingFilesBudget = TimeSpan.FromSeconds(4);

    /// <summary>Images of the files naming missing images over and over.</summary>
    const int ManyImages = 200_000;

    /// <summary>A file of 200,000 images (none used) whose files are missing, all naming one file or each its own:
    /// both reads give the model, quickly. The missing names are remembered and, past
    /// <see cref="GltfLimits.MaxFilesNotServed"/>, not looked for at all.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ManyImagesOfMissingFiles_LoadQuickly(bool distinct)
    {
        var w = Triangle();
        var images = new JsonArray();
        for (var i = 0; i < ManyImages; i++)
            images.Add(new JsonObject { ["uri"] = distinct ? $"m{i}.png" : "m.png" });
        w.Json["images"] = images;
        var path = w.WriteGltf(_temp, distinct ? "distinct" : "same");

        using var failures = new LoaderFailures();
        using var problems = new LoaderProblems();
        File.ReadAllBytes(path);   // the system's first read of a new file (a virus scan) is not the loader's time
        Entity? tree = null;
        Model? mesh = null;
        var animated = ThreadCpuClock.Measure(() => tree = ModelLoader.LoadAnimated(_world, path));
        var meshOnly = ThreadCpuClock.Measure(() => mesh = ModelLoader.Load(_world, path));
        failures.AssertNone();
        output.WriteLine($"{new FileInfo(path).Length} bytes: LoadAnimMesh {Said(animated)}, LoadMesh {Said(meshOnly)}");
        Assert.NotNull(tree);
        Assert.NotNull(mesh);
        Assert.Empty(problems.Seen);   // no image is used, so none is missed
        tree.Free();
        mesh.Free();
        Assert.Empty(_world.Entities);
        // The work each read does (the thread's processor time; the wall clock where the system does not say): a busy
        // test node stretches the wall clock many times over.
        Assert.True(Work(animated) <= MissingFilesBudget && Work(meshOnly) <= MissingFilesBudget,
            $"took LoadAnimMesh {Said(animated)} and LoadMesh {Said(meshOnly)}");
    }

    static TimeSpan Work((TimeSpan Wall, TimeSpan? Cpu) time) => time.Cpu ?? time.Wall;

    static string Said((TimeSpan Wall, TimeSpan? Cpu) time) =>
        $"{time.Wall.TotalSeconds:0.000} s" + (time.Cpu is { } cpu ? $" ({cpu.TotalSeconds:0.000} s of processor time)" : "");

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
        // the library's own message: it looks the node up by its number
        Assert.Contains("ArgumentOutOfRangeException: Index was out of range", Refused(w.WriteGltf(_temp, "scene")));
    }
}
