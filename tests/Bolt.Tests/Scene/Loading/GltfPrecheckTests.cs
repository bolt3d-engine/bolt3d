using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using Bolt.Scene;
using Bolt.Scene.Geom;
using Bolt.Scene.Loading;
using Xunit.Abstractions;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// The pre-check of a glTF file's JSON before SharpGLTF sees it (<see cref="GltfPrecheck"/>): one test per refusal,
/// each on a file from <see cref="GltfWriter"/> broken by hand, and the valid files let through. Also the problem
/// sentence a format reports (<see cref="ModelReadContext.Report"/>). Headless.
/// </summary>
public sealed class GltfPrecheckTests(ITestOutputHelper output) : IDisposable
{
    readonly string _temp = Path.Combine(Path.GetTempPath(), "bolt-gltf-precheck-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    static byte[] Bytes(JsonObject json) => Encoding.UTF8.GetBytes(json.ToJsonString());

    string Refused(byte[] file)
    {
        Assert.False(GltfPrecheck.Check(file, out var problem));
        Assert.False(string.IsNullOrWhiteSpace(problem));
        output.WriteLine(problem);
        return problem!;
    }

    string Refused(JsonObject json) => Refused(Bytes(json));

    /// <summary>A file of <paramref name="count"/> nodes in which node i is the only child of node i - 1.</summary>
    static JsonObject Chain(int count)
    {
        var nodes = new JsonArray();
        for (var i = 0; i < count; i++)
            nodes.Add(i + 1 < count ? new JsonObject { ["children"] = new JsonArray(i + 1) } : new JsonObject());
        return new JsonObject { ["asset"] = new JsonObject { ["version"] = "2.0" }, ["nodes"] = nodes };
    }

    static JsonObject Node(GltfWriter w, int node) => (JsonObject)w.Json["nodes"]![node]!;

    static JsonObject Accessor(GltfWriter w, int accessor) => (JsonObject)w.Json["accessors"]![accessor]!;

    /// <summary>The valid textured triangle as a <c>.glb</c>, its bytes.</summary>
    byte[] Glb() => File.ReadAllBytes(GltfWriterTests.TexturedTriangle(imageUri: null).WriteGlb(_temp, "t"));

    // ---------------------------------------------------------------- let through

    [Fact]
    public void The_three_valid_files_pass()
    {
        foreach (var path in new[]
                 {
                     GltfWriterTests.TexturedTriangle().WriteGltf(Path.Combine(_temp, "a"), "t"),
                     GltfWriterTests.TexturedTriangle().WriteGltfEmbedded(Path.Combine(_temp, "b"), "t"),
                     GltfWriterTests.TexturedTriangle(imageUri: null).WriteGlb(Path.Combine(_temp, "c"), "t"),
                 })
        {
            Assert.True(GltfPrecheck.Check(File.ReadAllBytes(path), out var problem), path);
            Assert.Null(problem);
        }
    }

    [Fact]
    public void A_chain_as_deep_as_the_limit_passes() =>
        Assert.True(GltfPrecheck.Check(Bytes(Chain(GltfLimits.MaxDepth)), out _));

    [Fact]
    public void The_unlit_extension_may_be_required()
    {
        var w = GltfWriterTests.TexturedTriangle();
        w.Json["extensionsUsed"] = new JsonArray("KHR_materials_unlit");
        w.Json["extensionsRequired"] = new JsonArray("KHR_materials_unlit");
        Assert.True(GltfPrecheck.Check(Bytes(w.Json), out _));
    }

    [Fact]
    public void A_byte_order_mark_is_skipped() =>
        Assert.True(GltfPrecheck.Check([0xEF, 0xBB, 0xBF, .. Bytes(Chain(2))], out _));

    [Fact]
    public void An_accessor_without_a_buffer_view_up_to_the_limit_passes()
    {
        var w = GltfWriterTests.TexturedTriangle();
        Accessor(w, 0).Remove("bufferView");
        Accessor(w, 0)["count"] = GltfLimits.MaxUnbackedAccessorElements;
        Assert.True(GltfPrecheck.Check(Bytes(w.Json), out _));
    }

    // ---------------------------------------------------------------- refused: the JSON

    [Fact]
    public void Not_json_is_refused() => Refused("solid cube\nfacet normal 0 0 1"u8.ToArray());

    [Fact]
    public void An_empty_file_is_refused() => Refused(Array.Empty<byte>());

    [Fact]
    public void Json_that_is_not_an_object_is_refused() => Refused("[1, 2, 3]"u8.ToArray());

    [Fact]
    public void A_cycle_hidden_behind_a_second_nodes_key_is_refused() =>
        Refused("""{"asset":{"version":"2.0"},"nodes":[{"children":[1]},{"children":[0]}],"nodes":[]}"""u8.ToArray());

    [Fact]
    public void A_duplicate_key_deeper_down_is_refused() =>
        Refused("""{"asset":{"version":"2.0"},"nodes":[{"children":[1],"children":[]},{"children":[0]}]}"""u8.ToArray());

    [Fact]
    public void Json_nested_deeper_than_the_parser_allows_is_refused() =>
        Refused(Encoding.UTF8.GetBytes("{\"a\":" + new string('[', 10_000) + new string(']', 10_000) + "}"));

    [Fact]
    public void A_required_extension_with_invalid_utf8_is_refused() =>
        Refused([.. """{"extensionsRequired":["""u8, (byte)'"', 0xC3, 0x28, (byte)'"', .. "]}"u8]);

    [Fact]
    public void A_required_extension_with_a_lone_surrogate_is_refused() =>
        Refused("""{"extensionsRequired":["\uD800"]}"""u8.ToArray());

    // ---------------------------------------------------------------- refused: the node graph

    [Fact]
    public void Too_many_nodes_are_refused()
    {
        var nodes = new JsonArray();
        for (var i = 0; i <= GltfLimits.MaxNodes; i++) nodes.Add(new JsonObject());
        Refused(new JsonObject { ["nodes"] = nodes });
    }

    [Fact]
    public void A_child_out_of_range_is_refused()
    {
        var w = GltfWriterTests.TexturedTriangle();
        Node(w, 0)["children"] = new JsonArray(1);
        Refused(w.Json);
        Node(w, 0)["children"] = new JsonArray(-1);
        Refused(w.Json);
    }

    [Fact]
    public void Children_that_are_not_node_numbers_are_refused()
    {
        var w = GltfWriterTests.TexturedTriangle();
        Node(w, 0)["children"] = new JsonArray("one");
        Refused(w.Json);
        Node(w, 0)["children"] = 1;
        Refused(w.Json);
        w.Json["nodes"] = new JsonArray(1, 2);
        Refused(w.Json);
    }

    [Fact]
    public void A_node_with_two_parents_is_refused()
    {
        var w = new GltfWriter();
        var a = w.AddNode("a");
        var b = w.AddNode("b");
        var child = w.AddNode("child", a);
        Node(w, b)["children"] = new JsonArray(child);
        Refused(w.Json);
    }

    [Fact]
    public void A_node_that_is_its_own_child_is_refused()
    {
        var w = new GltfWriter();
        var a = w.AddNode("a");
        Node(w, a)["children"] = new JsonArray(a);
        Refused(w.Json);
    }

    [Fact]
    public void A_two_node_cycle_is_refused_quickly()
    {
        var w = new GltfWriter();
        var a = w.AddNode("a");
        var b = w.AddNode("b", a);
        Node(w, b)["children"] = new JsonArray(a);
        var clock = Stopwatch.StartNew();
        Refused(w.Json);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(1), $"took {clock.Elapsed}");
    }

    [Fact]
    public void A_cycle_entered_from_a_root_is_refused()   // its entry node has two parents
    {
        var w = new GltfWriter();
        var root = w.AddNode("root");
        var a = w.AddNode("a", root);
        var b = w.AddNode("b", a);
        var c = w.AddNode("c", b);
        Node(w, c)["children"] = new JsonArray(b);
        Refused(w.Json);
    }

    [Fact]
    public void A_chain_deeper_than_the_limit_is_refused() => Refused(Chain(GltfLimits.MaxDepth + 1));

    [Fact]
    public void A_chain_of_as_many_nodes_as_allowed_is_refused_quickly_by_its_depth()
    {
        var file = Bytes(Chain(GltfLimits.MaxNodes));
        var clock = Stopwatch.StartNew();
        Assert.Contains("deep", Refused(file));
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(1), $"took {clock.Elapsed}");
    }

    [Fact]
    public void A_chain_of_100_000_nodes_is_refused_quickly()
    {
        var file = Bytes(Chain(100_000));
        var clock = Stopwatch.StartNew();
        Refused(file);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(1), $"took {clock.Elapsed}");
    }

    // ---------------------------------------------------------------- refused: accessors and extensions

    [Fact]
    public void An_accessor_with_a_negative_count_is_refused()
    {
        var w = GltfWriterTests.TexturedTriangle();
        Accessor(w, 0)["count"] = -1;
        Refused(w.Json);
    }

    [Fact]
    public void An_accessor_count_that_is_not_a_whole_number_is_refused()
    {
        var w = GltfWriterTests.TexturedTriangle();
        Accessor(w, 0)["count"] = 1e20;
        Refused(w.Json);
        Accessor(w, 0)["count"] = "3";
        Refused(w.Json);
    }

    [Fact]
    public void An_accessor_without_a_buffer_view_above_the_limit_is_refused()
    {
        var w = GltfWriterTests.TexturedTriangle();
        Accessor(w, 0).Remove("bufferView");
        Accessor(w, 0)["count"] = GltfLimits.MaxUnbackedAccessorElements + 1;
        Refused(w.Json);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2.5)]
    [InlineData(1e30)]
    public void An_accessor_whose_buffer_view_is_not_an_index_counts_as_unbacked(double view)
    {
        var w = GltfWriterTests.TexturedTriangle();
        Accessor(w, 0)["bufferView"] = view;
        Accessor(w, 0)["count"] = GltfLimits.MaxUnbackedAccessorElements + 1;
        Assert.Contains("no buffer view", Refused(w.Json));
    }

    [Fact]
    public void A_required_unknown_extension_is_refused_by_name()
    {
        var w = GltfWriterTests.TexturedTriangle();
        w.Json["extensionsUsed"] = new JsonArray("KHR_materials_unlit", "EXT_meshopt_compression");
        w.Json["extensionsRequired"] = new JsonArray("KHR_materials_unlit", "EXT_meshopt_compression");
        Assert.Contains("EXT_meshopt_compression", Refused(w.Json));
    }

    // ---------------------------------------------------------------- refused: the GLB container

    [Fact]
    public void A_glb_of_another_version_is_refused()
    {
        var glb = Glb();
        BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(4), 1);
        Refused(glb);
    }

    [Fact]
    public void A_glb_longer_than_its_file_is_refused()
    {
        var glb = Glb();
        Refused(glb[..^4]);
    }

    [Fact]
    public void A_glb_shorter_than_its_headers_is_refused() => Refused(Glb()[..18]);

    [Fact]
    public void A_glb_whose_first_chunk_is_not_json_is_refused()
    {
        var glb = Glb();
        BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(16), 0x004E4942);   // "BIN\0"
        Refused(glb);
    }

    [Fact]
    public void A_glb_whose_json_chunk_runs_past_the_file_is_refused()
    {
        var glb = Glb();
        BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(12), (uint)glb.Length);
        Refused(glb);
        BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(12), uint.MaxValue);
        Refused(glb);
    }

    [Fact]
    public void A_glb_with_broken_json_is_refused()
    {
        var glb = Glb();
        glb[20] = (byte)'#';
        Refused(glb);
    }

    // ---------------------------------------------------------------- the problem report

    [Fact]
    public void A_reported_problem_reaches_the_loader_report()
    {
        using var problems = new LoaderProblems();
        using var world = new World();
        var context = new ModelReadContext(world, "x.gltf", [], BTransform.Identity, LoadHints.None, null);
        context.Report("the file has 70000 nodes, more than 65536");
        Assert.Equal(["the file has 70000 nodes, more than 65536"], problems.Seen);
    }
}
