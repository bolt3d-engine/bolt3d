using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using SharpGLTF.Validation;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// The test writer (<see cref="GltfWriter"/>) checked by an independent reader: each of its three outputs opens in
/// SharpGLTF with strict validation and reads back the positions it was given. Headless.
/// </summary>
public sealed class GltfWriterTests : IDisposable
{
    readonly string _temp = Path.Combine(Path.GetTempPath(), "bolt-gltf-writer-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    static readonly Vector3[] Positions = [new(0, 0, 0), new(1, 0, 0), new(0, 1, 0)];

    /// <summary>One textured triangle on one node, its texture an image file beside the model
    /// (<paramref name="imageUri"/>) or inside the buffer (null).</summary>
    internal static GltfWriter TexturedTriangle(string? imageUri = "checker.png")
    {
        var w = new GltfWriter();
        var position = w.AddAccessor<Vector3>(Positions, "VEC3", GltfWriter.Float);
        var uv = w.AddAccessor<Vector2>([new(0, 0), new(1, 0), new(0, 1)], "VEC2", GltfWriter.Float);
        var indices = w.AddAccessor<ushort>([0, 1, 2], "SCALAR", GltfWriter.UnsignedShort);
        var png = GltfWriter.Png(2, 2, (x, y) => (x + y) % 2 == 0 ? new Color(255, 255, 255) : new Color(255, 0, 0));
        var texture = w.AddTexture(w.AddImage(png, imageUri));
        var material = w.AddMaterial(new JsonObject
        {
            ["pbrMetallicRoughness"] = new JsonObject { ["baseColorTexture"] = new JsonObject { ["index"] = texture } },
        });
        var mesh = w.AddMesh(new GltfWriter.Primitive(
            new Dictionary<string, int> { ["POSITION"] = position, ["TEXCOORD_0"] = uv }, indices, material));
        w.SetMesh(w.AddNode("triangle"), mesh);
        return w;
    }

    static void AssertReadsBack(string path)
    {
        var model = ModelRoot.Load(path, new ReadSettings { Validation = ValidationMode.Strict });
        var primitive = model.LogicalMeshes[0].Primitives[0];
        Assert.Equal(Positions, primitive.GetVertexAccessor("POSITION").AsVector3Array().ToArray());
        Assert.Equal([0, 1, 2], primitive.GetIndices().ToArray());
        Assert.Single(model.LogicalImages);
        Assert.Equal("triangle", model.LogicalNodes[0].Name);
    }

    [Fact]
    public void Gltf_with_files_beside_it_reads_back_strictly()
    {
        var path = TexturedTriangle().WriteGltf(_temp, "triangle");
        Assert.True(File.Exists(Path.Combine(_temp, "triangle.bin")));
        Assert.True(File.Exists(Path.Combine(_temp, "checker.png")));
        AssertReadsBack(path);
    }

    [Fact]
    public void Gltf_with_data_uris_reads_back_strictly()
    {
        var path = TexturedTriangle().WriteGltfEmbedded(_temp, "triangle");
        Assert.Equal(["triangle.gltf"], Directory.GetFiles(_temp).Select(Path.GetFileName));
        AssertReadsBack(path);
    }

    [Fact]
    public void Glb_with_its_image_in_the_buffer_reads_back_strictly()
    {
        var path = TexturedTriangle(imageUri: null).WriteGlb(_temp, "triangle");
        Assert.Equal(["triangle.glb"], Directory.GetFiles(_temp).Select(Path.GetFileName));
        AssertReadsBack(path);
    }

    [Fact]
    public void Strict_validation_refuses_a_position_accessor_without_min()
    {
        var w = TexturedTriangle();
        ((JsonObject)w.Json["accessors"]![0]!).Remove("min");
        var path = w.WriteGltf(_temp, "triangle");
        Assert.ThrowsAny<Exception>(() => ModelRoot.Load(path, new ReadSettings { Validation = ValidationMode.Strict }));
    }

    [Fact]
    public void Glb_chunks_are_padded_to_four_bytes()
    {
        var bytes = File.ReadAllBytes(TexturedTriangle(imageUri: null).WriteGlb(_temp, "triangle"));
        Assert.Equal(0, bytes.Length % 4);
        Assert.Equal(bytes.Length, BitConverter.ToInt32(bytes, 8));
        var jsonLength = BitConverter.ToInt32(bytes, 12);
        Assert.Equal(0, jsonLength % 4);
        Assert.Equal(0, BitConverter.ToInt32(bytes, 20 + jsonLength) % 4);
    }

    [Fact]
    public void Nodes_keep_their_parents_and_transforms_as_given()
    {
        var w = new GltfWriter();
        var root = w.AddNode("root", t: new Vector3(1, 2, 3));
        var child = w.AddNode("child", root, r: Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.5f), s: new Vector3(2, 2, 2));
        var model = ModelRoot.Load(w.WriteGltf(_temp, "tree"), new ReadSettings { Validation = ValidationMode.Strict });
        Assert.Equal(new Vector3(1, 2, 3), model.LogicalNodes[root].LocalTransform.Translation);
        Assert.Same(model.LogicalNodes[root], model.LogicalNodes[child].VisualParent);
        Assert.Equal(Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.5f), model.LogicalNodes[child].LocalTransform.Rotation);
        Assert.Equal(new Vector3(2, 2, 2), model.LogicalNodes[child].LocalTransform.Scale);
    }

    [Fact]
    public void Skins_and_animations_read_back_strictly()
    {
        var w = TexturedTriangle();
        var bone = w.AddNode("bone");
        var skin = w.AddSkin([bone], [Matrix4x4.CreateTranslation(0, -1, 0)]);
        var mesh = w.AddMesh(new GltfWriter.Primitive(new Dictionary<string, int>
        {
            ["POSITION"] = w.AddAccessor<Vector3>(Positions, "VEC3", GltfWriter.Float),
            ["JOINTS_0"] = w.AddAccessor<byte>(new byte[12], "VEC4", GltfWriter.UnsignedByte),
            ["WEIGHTS_0"] = w.AddAccessor<Vector4>([Vector4.UnitX, Vector4.UnitX, Vector4.UnitX], "VEC4", GltfWriter.Float),
        }));
        w.SetMesh(w.AddNode("skinned"), mesh, skin);
        w.AddAnimation("bend",
            new GltfWriter.Channel(bone, "translation", [0, 1], [0, 0, 0, 0, 1, 0]),
            new GltfWriter.Channel(bone, "rotation", [0, 1], [0, 0, 0, 1, 0, 0, 0, 1], "STEP"));
        var model = ModelRoot.Load(w.WriteGltf(_temp, "skinned"), new ReadSettings { Validation = ValidationMode.Strict });
        Assert.Equal(Matrix4x4.CreateTranslation(0, -1, 0), model.LogicalSkins[0].GetJoint(0).InverseBindMatrix);
        Assert.Equal("bend", model.LogicalAnimations[0].Name);
        Assert.Equal(2, model.LogicalAnimations[0].Channels.Count);
    }

    [Fact]
    public void Png_is_read_back_by_the_engine()
    {
        var png = GltfWriter.Png(3, 2, (x, y) => new Color((byte)(x * 100), (byte)(y * 100), 7, (byte)(200 + x)));
        var pixels = Texture.DecodePixels(png, 16, 256, out var width, out var height, out var hasAlpha);
        Assert.Equal((3, 2, true), (width, height, hasAlpha));
        Assert.Equal(new Color(200, 100, 7, 202), pixels[1 * 3 + 2]);
    }
}
