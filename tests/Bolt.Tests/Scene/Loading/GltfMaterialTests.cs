using System.Numerics;
using System.Text.Json.Nodes;
using Bolt.Scene;
using Bolt.Scene.Loading;
using Xunit.Abstractions;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// The glTF loader's materials and textures (<see cref="GltfMaterials"/>): each test writes a file with
/// <see cref="GltfWriter"/>, loads it through <see cref="ModelLoader"/> and checks the loaded surface's brush against
/// the design's materials table (docs/superpowers/specs/2026-12-06-gltf-loader-design.md, "Materials"). Headless,
/// except where a test reads the pixels a texture was given: then a fake graphics device takes the upload
/// (<see cref="DeviceScope"/>), which is why the class runs in the device's collection.
/// </summary>
[Collection("GraphicsDevice")]
public sealed class GltfMaterialTests : IDisposable
{
    readonly ITestOutputHelper _output;
    readonly World _world = new();
    readonly string _temp = Path.Combine(Path.GetTempPath(), "bolt-gltf-materials-" + Guid.NewGuid().ToString("N"));

    public GltfMaterialTests(ITestOutputHelper output)
    {
        _output = output;
        GraphicsDevice.Set(null);
    }

    public void Dispose()
    {
        _world.Dispose();
        try { Directory.Delete(_temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    // ---------------------------------------------------------------- writing

    static readonly Vector3[] Positions = [new(0, 0, 0), new(1, 0, 0), new(0, 1, 0)];

    /// <summary>A 2x1 image whose two pixels have alphas 100 and 200 (RGBA), or the same colours without an alpha
    /// channel (RGB).</summary>
    static byte[] TwoAlphas(bool alphaChannel = true) =>
        GltfWriter.Png(2, 1, (x, _) => x == 0 ? new Color(10, 20, 30, 100) : new Color(40, 50, 60, 200), alphaChannel);

    /// <summary>A node with a one-triangle mesh in <paramref name="material"/> (-1: none): normals, both texture
    /// coordinate sets, and <c>COLOR_0</c> when <paramref name="colour"/> is given.</summary>
    static int AddTriangle(GltfWriter w, int material, Vector4? colour = null, string name = "mesh")
    {
        var attributes = new Dictionary<string, int>
        {
            ["POSITION"] = w.AddAccessor<Vector3>(Positions, "VEC3", GltfWriter.Float),
            ["NORMAL"] = w.AddAccessor<Vector3>([Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ], "VEC3", GltfWriter.Float),
            ["TEXCOORD_0"] = w.AddAccessor<Vector2>([new(0, 0), new(1, 0), new(0, 1)], "VEC2", GltfWriter.Float),
            ["TEXCOORD_1"] = w.AddAccessor<Vector2>([new(0, 0), new(1, 0), new(0, 1)], "VEC2", GltfWriter.Float),
        };
        if (colour is { } c)
            attributes["COLOR_0"] = w.AddAccessor<Vector4>([c, c, c], "VEC4", GltfWriter.Float);
        var node = w.AddNode(name);
        w.SetMesh(node, w.AddMesh(new GltfWriter.Primitive(attributes, Material: material)));
        return node;
    }

    /// <summary>A file of one triangle in the material <paramref name="material"/> makes (given the writer, to add
    /// its textures; null: no material).</summary>
    static GltfWriter OneTriangle(Func<GltfWriter, JsonObject?> material, Vector4? colour = null)
    {
        var w = new GltfWriter();
        var m = material(w) is { } json ? w.AddMaterial(json) : -1;
        AddTriangle(w, m, colour);
        return w;
    }

    /// <summary>A texture of a new image (in the buffer unless <paramref name="uri"/> is given).</summary>
    static int Texture(GltfWriter w, byte[]? image = null, string? uri = null, JsonObject? sampler = null) =>
        w.AddTexture(w.AddImage(image ?? TwoAlphas(), uri), sampler);

    static JsonObject TextureInfo(int texture, int texCoord = 0) => new() { ["index"] = texture, ["texCoord"] = texCoord };

    /// <summary>A material with a base colour texture, the alpha mode and the base colour factor.</summary>
    static JsonObject Textured(int texture, string? alphaMode = null, float[]? factor = null, int texCoord = 0)
    {
        var pbr = new JsonObject { ["baseColorTexture"] = TextureInfo(texture, texCoord) };
        if (factor is not null) pbr["baseColorFactor"] = new JsonArray([.. factor.Select(f => (JsonNode)f)]);
        var material = new JsonObject { ["pbrMetallicRoughness"] = pbr };
        if (alphaMode is not null) material["alphaMode"] = alphaMode;
        return material;
    }

    static JsonObject Factor(params float[] factor) =>
        new() { ["pbrMetallicRoughness"] = new JsonObject { ["baseColorFactor"] = new JsonArray([.. factor.Select(f => (JsonNode)f)]) } };

    // ---------------------------------------------------------------- loading

    /// <summary>The file loaded: the root, after checking that no exception escaped.</summary>
    Entity Load(GltfWriter w, string name = "model")
    {
        using var failures = new LoaderFailures();
        var root = ModelLoader.LoadAnimated(_world, w.WriteGltf(_temp, name));
        failures.AssertNone();
        return root ?? throw new Xunit.Sdk.XunitException(name + " did not load");
    }

    static IEnumerable<Entity> Tree(Entity e) => new[] { e }.Concat(e.Children.SelectMany(Tree));

    /// <summary>The brush of the one surface of the model named <paramref name="name"/>.</summary>
    static Brush BrushOf(Entity root, string name = "mesh") =>
        Assert.Single(Assert.Single(Tree(root).OfType<Model>(), m => m.Name == name).Surfaces).BrushState;

    /// <summary>The one-triangle file loaded with a fake device: its brush's layer 0 flags and the alphas of the two
    /// pixels uploaded for it. The model is freed before the device goes, and with it every texture.</summary>
    (TextureFlags Flags, byte[] Alphas) Uploaded(Func<GltfWriter, JsonObject?> material)
    {
        using var scope = new DeviceScope(out var fake);
        var root = Load(OneTriangle(material));
        var brush = BrushOf(root);
        Assert.Equal(1, brush.LayerCount);
        var flags = brush.GetTexture(0)!.Flags;
        var pixels = fake.LastTexturePixels;
        Assert.Equal(8, pixels.Length);
        root.Free();
        Assert.Equal(0, _world.Textures.ActiveCount);
        return (flags, [pixels[3], pixels[7]]);
    }

    static void AssertRgb(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(expected.X, actual.X, 6);
        Assert.Equal(expected.Y, actual.Y, 6);
        Assert.Equal(expected.Z, actual.Z, 6);
    }

    // ---------------------------------------------------------------- the materials table, row by row

    [Fact]
    public void NoMaterial_IsADefaultWhiteBrush()
    {
        var brush = BrushOf(Load(OneTriangle(_ => null)));
        AssertRgb(Vector3.One, brush.Rgb);
        Assert.Equal(1, brush.Alpha);
        Assert.Equal(MaterialEffects.None, brush.Effects);
        Assert.Equal(0, brush.LayerCount);
    }

    /// <summary>Base colour factor RGB: the brush colour. Its alpha is ignored when opaque; metallic, roughness and
    /// emissive are ignored and the shininess stays 0.</summary>
    [Fact]
    public void BaseColourFactor_IsTheBrushColour()
    {
        var material = Factor(0.2f, 0.4f, 0.6f, 0.5f);
        material["pbrMetallicRoughness"]!["metallicFactor"] = 0.3f;
        material["pbrMetallicRoughness"]!["roughnessFactor"] = 0.1f;
        material["emissiveFactor"] = new JsonArray(1f, 0f, 0f);
        var brush = BrushOf(Load(OneTriangle(_ => material)));
        AssertRgb(new Vector3(0.2f, 0.4f, 0.6f), brush.Rgb);
        Assert.Equal(1, brush.Alpha);
        Assert.Equal(0, brush.Shininess);
        Assert.Equal(MaterialEffects.None, brush.Effects);
        Assert.Equal(0, brush.LayerCount);
    }

    [Theory]
    [InlineData("BLEND", 0.5f)]
    [InlineData("MASK", 1f)]
    [InlineData("OPAQUE", 1f)]
    public void FactorAlpha_IsTheBrushAlphaOnlyWhenBlended(string mode, float alpha)
    {
        var material = Factor(1, 1, 1, 0.5f);
        material["alphaMode"] = mode;
        Assert.Equal(alpha, BrushOf(Load(OneTriangle(_ => material))).Alpha);
    }

    [Fact]
    public void BaseColourTexture_IsLayer0()
    {
        var brush = BrushOf(Load(OneTriangle(w => Textured(Texture(w)))));
        Assert.Equal(1, brush.LayerCount);
        var texture = brush.GetTexture(0)!;
        Assert.Equal(0, texture.CoordSet);
        Assert.Equal(TextureRole.Color, texture.Role);
        Assert.Equal(1, texture.FrameCount);
        Assert.Equal((2, 1), (texture.Width, texture.Height));
    }

    [Fact]
    public void SecondCoordSet()
    {
        var texture = BrushOf(Load(OneTriangle(w => Textured(Texture(w), texCoord: 1)))).GetTexture(0)!;
        Assert.Equal(1, texture.CoordSet);
        Assert.Equal(TextureRole.Color, texture.Role);
    }

    [Fact]
    public void Opaque_SetsEveryAlphaTo255()
    {
        var (flags, alphas) = Uploaded(w => Textured(Texture(w), "OPAQUE"));
        Assert.Equal(TextureFlags.Color, flags);
        Assert.Equal(new byte[] { 255, 255 }, alphas);
    }

    [Fact]
    public void Blend_KeepsTheAlpha()
    {
        var (flags, alphas) = Uploaded(w => Textured(Texture(w), "BLEND"));
        Assert.Equal(TextureFlags.Color | TextureFlags.Alpha, flags);
        Assert.Equal(new byte[] { 100, 200 }, alphas);
    }

    [Fact]
    public void Blend_ImageWithoutAlphaChannel_HasNoAlphaFlag()
    {
        var (flags, alphas) = Uploaded(w => Textured(Texture(w, TwoAlphas(alphaChannel: false)), "BLEND"));
        Assert.Equal(TextureFlags.Color, flags);
        Assert.Equal(new byte[] { 255, 255 }, alphas);
    }

    /// <summary><c>MASK</c>: alpha/255 times the factor's alpha against the cutoff gives 0 or 255; the texture is
    /// masked (which adds the alpha flag).</summary>
    [Theory]
    [InlineData(1f, 0.5f, 0, 255)]
    [InlineData(0.5f, 0.3f, 0, 255)]
    [InlineData(0.5f, 0.15f, 255, 255)]
    [InlineData(1f, 0.9f, 0, 0)]
    public void Mask_CutoffAfterTheFactorAlpha(float factorAlpha, float cutoff, int first, int second)
    {
        var (flags, alphas) = Uploaded(w =>
        {
            var material = Textured(Texture(w), "MASK", [1, 1, 1, factorAlpha]);
            material["alphaCutoff"] = cutoff;
            return material;
        });
        Assert.Equal(TextureFlags.Color | TextureFlags.Alpha | TextureFlags.Masked, flags);
        Assert.Equal(new[] { (byte)first, (byte)second }, alphas);
    }

    /// <summary><c>MASK</c> at its boundaries: the default cutoff (0.5) between alphas 127 and 128, a cutoff of 0,
    /// and alphas exactly at the cutoff (kept).</summary>
    [Theory]
    [InlineData(127, null, 1f, 0)]
    [InlineData(128, null, 1f, 255)]
    [InlineData(0, 0f, 1f, 255)]
    [InlineData(51, 0.2f, 1f, 255)]
    [InlineData(255, 1f, 1f, 255)]
    public void Mask_Boundaries(int alpha, float? cutoff, float factorAlpha, int expected)
    {
        var png = GltfWriter.Png(2, 1, (_, _) => new Color(10, 20, 30, (byte)alpha));
        var (_, alphas) = Uploaded(w =>
        {
            var material = Textured(Texture(w, png), "MASK", [1, 1, 1, factorAlpha]);
            if (cutoff is { } c) material["alphaCutoff"] = c;
            return material;
        });
        Assert.Equal(new[] { (byte)expected, (byte)expected }, alphas);
    }

    [Fact]
    public void DoubleSided()
    {
        var material = Factor(1, 1, 1, 1);
        material["doubleSided"] = true;
        Assert.Equal(MaterialEffects.TwoSided, BrushOf(Load(OneTriangle(_ => material))).Effects);
    }

    [Fact]
    public void Unlit()
    {
        var w = OneTriangle(_ => new JsonObject
        {
            ["pbrMetallicRoughness"] = new JsonObject { ["baseColorFactor"] = new JsonArray(0.5f, 0.5f, 0.5f, 1f) },
            ["extensions"] = new JsonObject { ["KHR_materials_unlit"] = new JsonObject() },
        });
        w.Json["extensionsUsed"] = new JsonArray("KHR_materials_unlit");
        var brush = BrushOf(Load(w));
        Assert.Equal(MaterialEffects.FullBright, brush.Effects);
        AssertRgb(new Vector3(0.5f), brush.Rgb);
    }

    /// <summary><c>COLOR_0</c>: the base colour factor is multiplied into the vertex colours, the brush draws them
    /// (FX 2) and stays white.</summary>
    [Fact]
    public void VertexColours_TimesFactor()
    {
        var root = Load(OneTriangle(_ => Factor(0.5f, 1, 1, 1), colour: new Vector4(1, 1, 0, 1)));
        var surface = Assert.Single(Assert.Single(Tree(root).OfType<Model>(), m => m.Name == "mesh").Surfaces);
        var stored = surface.GetColor(0);
        Assert.InRange(stored.R, 127, 129);
        Assert.Equal((255, 0, 255), (stored.G, stored.B, stored.A));
        Assert.Equal(MaterialEffects.VertexColor, surface.BrushState.Effects);
        AssertRgb(Vector3.One, surface.BrushState.Rgb);
        Assert.Equal(1, surface.BrushState.Alpha);
    }

    /// <summary><c>COLOR_0</c> in <c>BLEND</c> mode: also FX 32, with the factor's alpha multiplied into the vertex
    /// alphas instead of being the brush's.</summary>
    [Fact]
    public void VertexColours_Blend_FactorAlphaGoesIntoTheVertices()
    {
        var material = Factor(1, 1, 1, 0.5f);
        material["alphaMode"] = "BLEND";
        var root = Load(OneTriangle(_ => material, colour: new Vector4(1, 1, 1, 0.8f)));
        var surface = Assert.Single(Assert.Single(Tree(root).OfType<Model>(), m => m.Name == "mesh").Surfaces);
        Assert.InRange(surface.GetColor(0).A, 101, 103);
        Assert.Equal(MaterialEffects.VertexColor | MaterialEffects.VertexAlpha, surface.BrushState.Effects);
        Assert.Equal(1, surface.BrushState.Alpha);
    }

    /// <summary>No material and <c>COLOR_0</c>: the default material's white, so the vertex colours as they are.</summary>
    [Fact]
    public void VertexColours_WithoutMaterial()
    {
        var root = Load(OneTriangle(_ => null, colour: new Vector4(1, 0.5f, 0, 1)));
        var surface = Assert.Single(Assert.Single(Tree(root).OfType<Model>(), m => m.Name == "mesh").Surfaces);
        Assert.Equal(new Color(255, 128, 0), surface.GetColor(0));
        Assert.Equal(MaterialEffects.VertexColor, surface.BrushState.Effects);
    }

    /// <summary>The normal texture: the layer after the colour layer, with the normal-map role, opaque, its own
    /// coordinate set; its scale is ignored. Layer 0 when there is no colour texture.</summary>
    [Fact]
    public void NormalMap()
    {
        var brush = BrushOf(Load(OneTriangle(w =>
        {
            var material = Textured(Texture(w), "BLEND");
            material["normalTexture"] = new JsonObject { ["index"] = Texture(w), ["texCoord"] = 1, ["scale"] = 2f };
            return material;
        })));
        Assert.Equal(2, brush.LayerCount);
        Assert.Equal(TextureRole.Color, brush.GetTexture(0)!.Role);
        Assert.Equal(0, brush.GetTexture(0)!.CoordSet);
        var normal = brush.GetTexture(1)!;
        Assert.Equal(TextureRole.NormalMap, normal.Role);
        Assert.Equal(1, normal.CoordSet);
        Assert.Equal(TextureFlags.Color, normal.Flags);

        var alone = BrushOf(Load(OneTriangle(w => new JsonObject { ["normalTexture"] = TextureInfo(Texture(w)) }), "alone"));
        Assert.Equal(1, alone.LayerCount);
        Assert.Equal(TextureRole.NormalMap, alone.GetTexture(0)!.Role);
    }

    [Theory]
    [InlineData(33071, 10497, TextureFlags.ClampU)]
    [InlineData(10497, 33071, TextureFlags.ClampV)]
    [InlineData(33071, 33071, TextureFlags.ClampU | TextureFlags.ClampV)]
    [InlineData(33648, 33648, TextureFlags.None)]   // mirrored repeat is drawn as repeat
    [InlineData(10497, 10497, TextureFlags.None)]
    public void ClampWrap(int wrapS, int wrapT, TextureFlags clamps)
    {
        var sampler = new JsonObject { ["wrapS"] = wrapS, ["wrapT"] = wrapT, ["magFilter"] = 9728, ["minFilter"] = 9728 };
        var texture = BrushOf(Load(OneTriangle(w => Textured(Texture(w, sampler: sampler))))).GetTexture(0)!;
        Assert.Equal(TextureFlags.Color | clamps, texture.Flags);
    }

    // ---------------------------------------------------------------- textures

    [Fact]
    public void TextureFilters_DoNotApply()
    {
        _world.Textures.AddFilter("", TextureFlags.Masked);
        var texture = BrushOf(Load(OneTriangle(w => Textured(Texture(w, uri: "picture.png"))))).GetTexture(0)!;
        Assert.Equal(TextureFlags.Color, texture.Flags);
    }

    /// <summary>The texture's name: the file name of the image's URI, else the image's glTF name, else empty.</summary>
    [Fact]
    public void TextureNames()
    {
        var w = new GltfWriter();
        var image = TwoAlphas();
        AddTriangle(w, w.AddMaterial(Textured(w.AddTexture(w.AddImage(image, "textures/b.png")))), name: "uri");
        var named = w.AddImage(image, null);
        w.Json["images"]![named]!["name"] = "picture";
        AddTriangle(w, w.AddMaterial(Textured(w.AddTexture(named))), name: "named");
        AddTriangle(w, w.AddMaterial(Textured(w.AddTexture(w.AddImage(image, null)))), name: "unnamed");
        var root = Load(w);
        Assert.Equal("b.png", BrushOf(root, "uri").GetTexture(0)!.Name);
        Assert.Equal("picture", BrushOf(root, "named").GetTexture(0)!.Name);
        Assert.Equal("", BrushOf(root, "unnamed").GetTexture(0)!.Name);
    }

    /// <summary>Image URIs are percent-decoded, may name a subfolder, and are found in another case.</summary>
    [Fact]
    public void ExternalTexture_PercentEscapesSubfolderAndCase()
    {
        var w = new GltfWriter();
        string[] uris = ["tex%20one.png", "textures/b.png", "A.PNG"];
        for (var i = 0; i < uris.Length; i++)
            AddTriangle(w, w.AddMaterial(Textured(w.AddTexture(w.AddImage(TwoAlphas(), uris[i])))), name: "mesh" + i);
        var path = w.WriteGltf(_temp, "model");
        File.Move(Path.Combine(_temp, "tex%20one.png"), Path.Combine(_temp, "tex one.png"));
        File.Move(Path.Combine(_temp, "A.PNG"), Path.Combine(_temp, "a.png"));

        using var problems = new LoaderProblems();
        using var failures = new LoaderFailures();
        var root = ModelLoader.LoadAnimated(_world, path);
        failures.AssertNone();
        Assert.NotNull(root);
        Assert.Empty(problems.Seen);
        for (var i = 0; i < uris.Length; i++)
            Assert.Equal(1, BrushOf(root, "mesh" + i).LayerCount);
    }

    [Fact]
    public void MissingTexture_LeavesTheLayerEmptyAndReports()
    {
        var w = OneTriangle(w => Textured(Texture(w, uri: "missing.png")));
        var path = w.WriteGltf(_temp, "model");
        File.Delete(Path.Combine(_temp, "missing.png"));
        AssertLayerLeftEmpty(path, "missing.png");
    }

    [Fact]
    public void UndecodableTexture_LeavesTheLayerEmptyAndReports()
    {
        var w = OneTriangle(w => Textured(Texture(w, image: [1, 2, 3, 4, 5], uri: "broken.png")));
        AssertLayerLeftEmpty(w.WriteGltf(_temp, "model"), "broken.png");
    }

    /// <summary>Undecodable bytes in a GLB buffer view: the same as beside the model.</summary>
    [Fact]
    public void UndecodableTexture_InAGlbChunk_LeavesTheLayerEmptyAndReports()
    {
        var glb = OneTriangle(w => Textured(Texture(w, image: [1, 2, 3, 4, 5])));
        AssertLayerLeftEmpty(glb.WriteGlb(_temp, "chunk"), "image 0");
    }

    /// <summary>Undecodable bytes in a data URI labelled <c>image/png</c>: the library itself refuses the file while
    /// opening it (it checks a data URI image's bytes against its type), before any material is read. Today that is
    /// a clean refusal; leaving the layer empty instead needs the loader's opening changed (an open decision, see
    /// the task 6 report, fix round 1).</summary>
    [Fact]
    public void UndecodableTexture_InADataUri_IsRefusedByTheLibraryCleanly()
    {
        var embedded = OneTriangle(w => Textured(Texture(w, image: [1, 2, 3, 4, 5], uri: "broken.png")));
        using var problems = new LoaderProblems();
        using var failures = new LoaderFailures();
        Assert.Null(ModelLoader.LoadAnimated(_world, embedded.WriteGltfEmbedded(_temp, "model")));
        failures.AssertNone();
        Assert.Empty(_world.Entities);
        Assert.Equal(0, _world.Textures.ActiveCount);
        _output.WriteLine(Assert.Single(problems.Seen));
    }

    /// <summary>An image in a data URI is named by its glTF name, else "": never by a piece of the URI.</summary>
    [Fact]
    public void DataUriImage_IsNamedByItsGltfName()
    {
        var w = new GltfWriter();
        var named = w.AddImage(TwoAlphas(), "a.png");
        w.Json["images"]![named]!["name"] = "picture";
        AddTriangle(w, w.AddMaterial(Textured(w.AddTexture(named))), name: "named");
        AddTriangle(w, w.AddMaterial(Textured(w.AddTexture(w.AddImage(TwoAlphas(), "b.png")))), name: "unnamed");
        using var failures = new LoaderFailures();
        var root = ModelLoader.LoadAnimated(_world, w.WriteGltfEmbedded(_temp, "model"));
        failures.AssertNone();
        Assert.NotNull(root);
        Assert.Equal("picture", BrushOf(root, "named").GetTexture(0)!.Name);
        Assert.Equal("", BrushOf(root, "unnamed").GetTexture(0)!.Name);
    }

    /// <summary>However many images are missing, at most <see cref="GltfLimits.MaxSentences"/> sentences are
    /// written, then one with the count of the rest; the model loads.</summary>
    [Fact]
    public void ManyMissingImages_SentencesAreCapped()
    {
        const int count = 100;
        var w = new GltfWriter();
        for (var i = 0; i < count; i++)
            AddTriangle(w, w.AddMaterial(Textured(w.AddTexture(w.AddImage(TwoAlphas(), $"missing{i}.png")))), name: "mesh" + i);
        var path = w.WriteGltf(_temp, "model");
        for (var i = 0; i < count; i++) File.Delete(Path.Combine(_temp, $"missing{i}.png"));

        using var problems = new LoaderProblems();
        using var failures = new LoaderFailures();
        var root = ModelLoader.LoadAnimated(_world, path);
        failures.AssertNone();
        Assert.NotNull(root);
        Assert.Equal(GltfLimits.MaxSentences + 1, problems.Seen.Count);
        Assert.Contains((count - GltfLimits.MaxSentences).ToString(System.Globalization.CultureInfo.InvariantCulture), problems.Seen[^1]);
        _output.WriteLine(problems.Seen[^1]);
    }

    /// <summary>A real model of a few hundred textures, a third of them missing, two meshes naming each: every
    /// present texture is drawn, every missing one leaves its layers empty, and the sentences are as for any missing
    /// image (capped, then the count).</summary>
    [Fact]
    public void HundredsOfTextures_SomeMissing_ThePresentOnesLoad()
    {
        const int count = 300;
        var w = new GltfWriter();
        for (var i = 0; i < count; i++)
        {
            var material = w.AddMaterial(Textured(w.AddTexture(w.AddImage(TwoAlphas(), $"t{i}.png"))));
            AddTriangle(w, material, name: $"a{i}");
            AddTriangle(w, material, name: $"b{i}");
        }
        var path = w.WriteGltf(_temp, "model");
        var missing = 0;
        for (var i = 0; i < count; i += 3, missing++) File.Delete(Path.Combine(_temp, $"t{i}.png"));

        using var problems = new LoaderProblems();
        using var failures = new LoaderFailures();
        var root = ModelLoader.LoadAnimated(_world, path);
        failures.AssertNone();
        Assert.NotNull(root);
        for (var i = 0; i < count; i++)
        {
            var layers = i % 3 == 0 ? 0 : 1;
            Assert.Equal(layers, BrushOf(root, $"a{i}").LayerCount);
            Assert.Equal(layers, BrushOf(root, $"b{i}").LayerCount);
        }
        Assert.Equal(GltfLimits.MaxSentences + 1, problems.Seen.Count);
        Assert.Contains("\"t0.png\" beside the model is missing", problems.Seen[0]);
        Assert.Contains((missing - GltfLimits.MaxSentences).ToString(System.Globalization.CultureInfo.InvariantCulture), problems.Seen[^1]);
    }

    /// <summary>Past <see cref="GltfLimits.MaxFilesNotServed"/> names not served, no further file is looked for: a
    /// file already read is still given (here by another image naming it), a file not read yet is not, and the
    /// sentence says why; the model loads.</summary>
    [Fact]
    public void PastTheNamesNotServed_NoFurtherFileIsLookedFor()
    {
        var w = new GltfWriter();
        AddTriangle(w, w.AddMaterial(Textured(w.AddTexture(w.AddImage(TwoAlphas(), "read.png")))), name: "first");
        for (var i = 0; i < GltfLimits.MaxFilesNotServed; i++)
            w.AddImage(TwoAlphas(), $"gone{i}.png");   // unused, and deleted below
        var again = (JsonObject)w.Json["images"]![0]!.DeepClone();
        ((JsonArray)w.Json["images"]!).Add(again);
        AddTriangle(w, w.AddMaterial(Textured(w.AddTexture(((JsonArray)w.Json["images"]!).Count - 1))), name: "again");
        AddTriangle(w, w.AddMaterial(Textured(w.AddTexture(w.AddImage(TwoAlphas(), "late.png")))), name: "late");
        var path = w.WriteGltf(_temp, "model");
        for (var i = 0; i < GltfLimits.MaxFilesNotServed; i++) File.Delete(Path.Combine(_temp, $"gone{i}.png"));

        using var problems = new LoaderProblems();
        using var failures = new LoaderFailures();
        var root = ModelLoader.LoadAnimated(_world, path);
        failures.AssertNone();
        Assert.NotNull(root);
        Assert.Equal(1, BrushOf(root, "first").LayerCount);
        Assert.Equal(1, BrushOf(root, "again").LayerCount);
        Assert.Equal(0, BrushOf(root, "late").LayerCount);
        var sentence = Assert.Single(problems.Seen);
        Assert.Contains("\"late.png\" beside the model was not looked for", sentence);
        _output.WriteLine(sentence);
    }

    void AssertLayerLeftEmpty(string path, string named)
    {
        using var problems = new LoaderProblems();
        using var failures = new LoaderFailures();
        var root = ModelLoader.LoadAnimated(_world, path);
        failures.AssertNone();
        Assert.True(root is not null, string.Join("\n", problems.Seen));
        var brush = BrushOf(root);
        Assert.Equal(0, brush.LayerCount);
        Assert.Null(brush.GetTexture(0));
        var sentence = Assert.Single(problems.Seen);
        Assert.Contains(named, sentence);
        _output.WriteLine(sentence);
    }

    /// <summary>Two materials on one image (same alpha treatment and wrap): one texture's frames under both layers,
    /// each layer with its own settings; the textures go with the model.</summary>
    [Fact]
    public void SameImageTwice_IsDecodedOnce()
    {
        var w = new GltfWriter();
        var image = w.AddImage(TwoAlphas(), "shared.png");
        AddTriangle(w, w.AddMaterial(Textured(w.AddTexture(image))), name: "a");
        AddTriangle(w, w.AddMaterial(Textured(w.AddTexture(image), texCoord: 1)), name: "b");
        var root = Load(w);
        WorldTexture a = BrushOf(root, "a").GetTexture(0)!, b = BrushOf(root, "b").GetTexture(0)!;
        Assert.Same(a.Data.Frames, b.Data.Frames);
        Assert.Equal((0, 1), (a.CoordSet, b.CoordSet));
        Assert.Equal(1, _world.Textures.ActiveCount);

        root.Free();
        Assert.Equal(0, _world.Textures.ActiveCount);
    }

    /// <summary>One image in two alpha treatments: two textures.</summary>
    [Fact]
    public void SameImage_TwoAlphaModes_AreTwoTextures()
    {
        var w = new GltfWriter();
        var image = w.AddImage(TwoAlphas(), "shared.png");
        AddTriangle(w, w.AddMaterial(Textured(w.AddTexture(image), "OPAQUE")), name: "a");
        AddTriangle(w, w.AddMaterial(Textured(w.AddTexture(image), "BLEND")), name: "b");
        var root = Load(w);
        Assert.NotSame(BrushOf(root, "a").GetTexture(0)!.Data.Frames, BrushOf(root, "b").GetTexture(0)!.Data.Frames);
        Assert.Equal(2, _world.Textures.ActiveCount);
    }

    /// <summary>A file refused after its textures were made leaves none behind and says only why it was refused.</summary>
    [Fact]
    public void RefusedFile_LeavesNoTexture()
    {
        var w = OneTriangle(w => Textured(Texture(w)));
        var bad = w.AddNode("bad");
        w.SetMesh(bad, w.AddMesh(new GltfWriter.Primitive(
            new Dictionary<string, int> { ["POSITION"] = w.AddAccessor<Vector3>(Positions, "VEC3", GltfWriter.Float) },
            w.AddAccessor<ushort>([0, 1, 9], "SCALAR", GltfWriter.UnsignedShort))));
        using var problems = new LoaderProblems();
        using var failures = new LoaderFailures();
        Assert.Null(ModelLoader.LoadAnimated(_world, w.WriteGltf(_temp, "model")));
        failures.AssertNone();
        Assert.Empty(_world.Entities);
        Assert.Equal(0, _world.Textures.ActiveCount);
        Assert.Contains("index", Assert.Single(problems.Seen));
    }

    /// <summary>A material naming a texture the file does not have is a broken file, not a missing picture.</summary>
    [Fact]
    public void TextureNumberThatNamesNoTexture_IsRefused()
    {
        var w = OneTriangle(w =>
        {
            Texture(w);
            return Textured(99);
        });
        using var problems = new LoaderProblems();
        using var failures = new LoaderFailures();
        Assert.Null(ModelLoader.LoadAnimated(_world, w.WriteGltf(_temp, "model")));
        failures.AssertNone();
        Assert.Empty(_world.Entities);
        Assert.Equal(0, _world.Textures.ActiveCount);
        _output.WriteLine(Assert.Single(problems.Seen));
    }
}
