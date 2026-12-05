using System.Numerics;
using Bolt.Scene;
using Bolt.Tests.Graphics;

namespace Bolt.Tests.Mesh;

/// <summary>Swaps the classic shader's piece table for a test and puts the built-in table back afterwards.</summary>
internal sealed class PieceTable : IDisposable
{
    public PieceTable(params ShaderPiece[] pieces) => ClassicShader.Pieces = pieces;

    public void Dispose() => ClassicShader.Pieces = ClassicShader.BuiltInPieces;
}

/// <summary>
/// The classic shader's feature sets and hook points on the recording fake device: which programs a draw compiles,
/// where a piece's text lands, what a piece is told and can send, and that a draw using no piece is what it was.
/// </summary>
[Collection("GraphicsDevice")]
public class ShaderFeaturesTests
{
    /// <summary>A feature bit no engine piece uses.</summary>
    private const ShaderFeatures Spare = (ShaderFeatures)(1 << 20);
    private const ShaderFeatures Spare2 = (ShaderFeatures)(1 << 21);

    private static Vertex3D V(float x) => new() { Position = new Vector3(x, 0, 2), Normal = new Vector3(0, 0, -1) };

    private static readonly Vertex3D[] Three = [V(0), V(1), V(2)];
    private static readonly uint[] Triangle = [0u, 1u, 2u];

    /// <summary>A piece with a marker at every hook; on for materials with shininess 0.5.</summary>
    private static ShaderPiece Marked(ShaderFeatures feature = Spare, Action<ShaderUniforms, DrawContext>? send = null, bool lighting = true) => new(
        feature, c => c.Material.Shininess == 0.5f,
        VertexDeclarations: "uniform float uTestVertex;   // marker vertex declarations",
        VertexPosition: "position.x += uTestVertex;   // marker vertex position",
        FragmentDeclarations: "uniform float uTestFragment;   // marker fragment declarations",
        FragmentStart: "if (uTestFragment > 1.0) dropped = true;   // marker fragment start",
        LayerCoord: "uv += vec2(uTestFragment);   // marker layer coord",
        LayerStrength: "strength *= 0.5;   // marker layer strength",
        SurfaceNormal: lighting ? "N = -N;   // marker surface normal" : "",
        SpecularScale: lighting ? "scale *= 0.5;   // marker specular scale" : "",
        LightFactor: lighting ? "factor *= 0.5;   // marker light factor" : "",
        Send: send);

    private static Material On() => new() { Shininess = 0.5f };

    private static int ShadersCreated(FakeGpuDevice fake) => fake.Calls.Count(c => c == "CreateShader");

    private static void Draw(TestFrame tf, Bolt.Mesh mesh, Material material, SceneSettings? scene = null, Camera? camera = null,
        Matrix4x4? world = null, ReadOnlySpan<Matrix4x4> bones = default) =>
        tf.Frame.DrawMesh(mesh, material, world ?? Matrix4x4.Identity, camera ?? new Camera(), scene ?? new SceneSettings(), bones: bones);

    [Fact]
    public void The_feature_bits_are_the_planned_ones()
    {
        Assert.Equal(0, (int)ShaderFeatures.None);
        Assert.Equal(1, (int)ShaderFeatures.PerPixel);
        Assert.Equal(2, (int)ShaderFeatures.Cube);
        Assert.Equal(4, (int)ShaderFeatures.Skinned);
        Assert.Equal(8, (int)ShaderFeatures.Morphed);
        Assert.Equal(16, (int)ShaderFeatures.ClipPlane);
        Assert.Equal(32, (int)ShaderFeatures.Surfaces);
        Assert.Equal(64, (int)ShaderFeatures.Shadows);
        Assert.Equal(128, (int)ShaderFeatures.Instanced);
    }

    [Fact]
    public void A_scene_of_plain_skinned_morphed_and_cube_surfaces_compiles_exactly_the_programs_it_did_before()
    {
        var recorded = EngineShaderSources.Collect();   // pinned by hash in ShaderPreludeTests
        using var pieces = new PieceTable(Marked());    // registered, and off for every draw here
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["uBones"] = 3 * Bolt.Mesh.MaxBones;
        using var tf = new TestFrame(fake);
        fake.Calls.Clear();
        using var plain = Bolt.Mesh.Create(Three, Triangle);
        using var skinned = Bolt.Mesh.CreateSkinned(Three, new BoneWeights[3], Triangle);
        using var morphed = Bolt.Mesh.CreateMorphed(Three, new MorphTarget[3], Triangle);
        using var cube = CubeTexture.Create(2);
        var cubed = new Material();
        cubed.Layers[0] = new TextureLayer { Cube = cube };

        Draw(tf, plain, new Material());
        Assert.Equal(2, ShadersCreated(fake));   // the two plain programs, made with the shader
        Draw(tf, skinned, new Material(), bones: new Matrix4x4[1]);
        Draw(tf, morphed, new Material());
        Draw(tf, plain, cubed);
        Draw(tf, plain, new Material());
        Draw(tf, skinned, new Material(), bones: new Matrix4x4[1]);
        Assert.Equal(5, ShadersCreated(fake));

        string[] names = ["classic plain per-vertex", "classic skinned per-vertex", "classic morphed per-vertex", "classic plain per-vertex cube"];
        for (int i = 0; i < names.Length; i++)
        {
            var (vertex, fragment) = fake.ShaderSources[fake.DrawCalls[i].Shader.Id];
            Assert.Equal(recorded[names[i] + " vertex"], vertex);
            Assert.Equal(recorded[names[i] + " fragment"], fragment);
        }
        Assert.Equal(fake.DrawCalls[0].Shader, fake.DrawCalls[4].Shader);
        Assert.Equal(fake.DrawCalls[1].Shader, fake.DrawCalls[5].Shader);
        Assert.All(fake.ShaderSources.Values, s => Assert.DoesNotContain("marker", s.Vertex + s.Fragment));
    }

    [Fact]
    public void A_piece_that_is_on_is_pasted_at_every_hook_and_its_Send_runs_once_per_draw()
    {
        int sends = 0;
        using var pieces = new PieceTable(Marked(send: (u, c) => { sends++; u.Set("uTestFragment", c.Material.Alpha); }));
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        var material = On();
        Draw(tf, mesh, material);
        Assert.Equal(1, sends);

        var shader = fake.DrawCalls[^1].Shader;
        var (vertex, fragment) = fake.ShaderSources[shader.Id];
        foreach (string marker in new[] { "vertex declarations", "vertex position" }) Assert.Contains("// marker " + marker, vertex);
        foreach (string marker in new[] { "fragment declarations", "fragment start", "layer coord", "layer strength", "surface normal",
                     "specular scale", "light factor" })
            Assert.Contains("// marker " + marker, fragment);
        Assert.DoesNotContain("marker fragment", vertex);
        Assert.DoesNotContain("marker vertex", fragment);

        // Where the hooks run.
        Assert.Contains("hookVertexPosition(position, normal, worldMatrix, normalMatrix);", vertex);
        Assert.Contains("vec4 world = worldMatrix * vec4(position, 1.0);", vertex);
        Assert.Contains("vec3 n = mat3(normalMatrix) * normal;", vertex);
        Assert.Contains("out vec3 vWorldPosition;", vertex);
        Assert.Contains("out vec3 vWorldNormal;", vertex);
        Assert.Contains("in vec3 vWorldPosition;", fragment);
        Assert.Contains("in vec3 vWorldNormal;", fragment);
        Assert.Contains("hookFragmentStart();", fragment);
        for (int k = 0; k < Material.MaxLayers; k++)
        {
            Assert.Contains($"hookLayerCoord({k}, layerCoord(uLayerInfo[{k}], uLayerMatrix[{k}], uLayerOffset[{k}]))", fragment);
            Assert.Contains($"hookLayerStrength({k})", fragment);
        }
        Assert.Contains("hookSurfaceNormal(n);", fragment);
        Assert.Contains("classicShininess = uShininess * hookSpecularScale();", fragment);
        Assert.Contains("factor *= hookLightFactor(i, P, N, L);", fragment);
        Assert.Contains("if (dropped) discard;", fragment);
        int main = fragment.IndexOf("void main()", StringComparison.Ordinal);
        Assert.True(fragment.IndexOf("hookFragmentStart();", main, StringComparison.Ordinal) <
                    fragment.IndexOf("classicLight(", main, StringComparison.Ordinal), "FragmentStart runs before the lighting");

        // What Send set reached the draw's program, and is sent again only when it changed.
        Assert.Equal([1f], fake.Uniforms[(shader.Id, "uTestFragment")]);
        fake.Calls.Clear();
        Draw(tf, mesh, material);
        Assert.Equal(2, sends);
        Assert.DoesNotContain(fake.Calls, c => c.Contains("uTestFragment"));
        Assert.DoesNotContain(fake.Calls, c => c == "CreateShader");   // the same feature set: the same program
        Assert.Equal(shader, fake.DrawCalls[^1].Shader);
        material.Alpha = 0.25f;
        Draw(tf, mesh, material);
        Assert.Equal([0.25f], fake.Uniforms[(shader.Id, "uTestFragment")]);
    }

    [Fact]
    public void A_piece_that_is_off_for_a_draw_costs_it_nothing()
    {
        int sends = 0;
        using var pieces = new PieceTable(Marked(send: (_, _) => sends++));
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        Draw(tf, mesh, On());
        var with = fake.DrawCalls[^1].Shader;
        Draw(tf, mesh, new Material());
        Assert.Equal(1, sends);
        Assert.NotEqual(with, fake.DrawCalls[^1].Shader);
        var (vertex, fragment) = fake.ShaderSources[fake.DrawCalls[^1].Shader.Id];
        Assert.DoesNotContain("marker", vertex + fragment);
        Assert.DoesNotContain("hook", vertex + fragment);
        Assert.DoesNotContain("vWorldPosition", vertex + fragment);
    }

    [Fact]
    public void A_piece_is_told_the_material_camera_scene_world_matrix_and_target_of_the_draw()
    {
        DrawContext seen = default;
        using var pieces = new PieceTable(new ShaderPiece(Spare, c => { seen = c; return false; }));
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 120, 80);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        var material = new Material();
        var camera = new Camera();
        var scene = new SceneSettings { Time = 3 };
        var world = Matrix4x4.CreateTranslation(1, 2, 3);
        Draw(tf, mesh, material, scene, camera, world);
        Assert.Same(material, seen.Material);
        Assert.Same(camera, seen.Camera);
        Assert.Same(scene, seen.Scene);
        Assert.Equal(world, seen.World);
        Assert.Equal(camera.GetProjection(120, 80), seen.Projection);
        Assert.False(seen.Instanced);
        Assert.Equal((120, 80), (seen.TargetWidth, seen.TargetHeight));
    }

    [Theory]
    [InlineData(32, false, true)]         // Surfaces, the feature itself: such surfaces are lit per pixel
    [InlineData(64, false, true)]         // Shadows
    [InlineData(16, false, false)]        // ClipPlane, nothing about lighting: the scene's mode stays
    [InlineData(128, false, false)]       // Instanced
    [InlineData(1 << 20, true, true)]     // any piece with a lighting hook
    [InlineData(1 << 20, false, false)]
    public void Surfaces_shadows_and_pieces_with_a_lighting_hook_are_lit_per_pixel_whatever_the_scene_says(
        int feature, bool lightingHooks, bool perPixel)
    {
        using var pieces = new PieceTable(Marked((ShaderFeatures)feature, lighting: lightingHooks));
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        Draw(tf, mesh, On(), new SceneSettings { Lighting = LightingMode.PerVertex });
        var (vertex, fragment) = fake.ShaderSources[fake.DrawCalls[^1].Shader.Id];
        Assert.Contains($"#define PER_PIXEL {(perPixel ? 1 : 0)}", vertex);
        Assert.Contains($"#define PER_PIXEL {(perPixel ? 1 : 0)}", fragment);
        Assert.Contains("in vec3 vWorldPosition;", fragment);   // also in the per-vertex-lit variant
        Assert.Contains("uniform vec3 uCameraPos;", fragment);

        Draw(tf, mesh, new Material(), new SceneSettings { Lighting = LightingMode.PerVertex });   // off: the scene's mode
        Assert.Contains("#define PER_PIXEL 0", fake.ShaderSources[fake.DrawCalls[^1].Shader.Id].Vertex);
    }

    [Fact]
    public void Two_pieces_are_pasted_in_table_order_each_in_a_block_of_its_own()
    {
        var first = new ShaderPiece(Spare, _ => true, FragmentStart: "float same = 1.0;   // first", VertexPosition: "float same = 1.0;   // first");
        var second = new ShaderPiece(Spare2, _ => true, FragmentStart: "float same = 2.0;   // second", VertexPosition: "float same = 2.0;   // second");
        using var pieces = new PieceTable(first, second);
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        Draw(tf, mesh, new Material());
        var (vertex, fragment) = fake.ShaderSources[fake.DrawCalls[^1].Shader.Id];
        foreach (string source in new[] { vertex, fragment })
        {
            int a = source.IndexOf("// first", StringComparison.Ordinal), b = source.IndexOf("// second", StringComparison.Ordinal);
            Assert.True(a > 0 && b > a, "table order");
            Assert.Contains("}", source[a..b]);   // the first block is closed before the second opens
        }
    }

    [Fact]
    public void Every_subset_of_the_four_engine_features_builds_with_every_old_combination()
    {
        ShaderPiece[] table =
        [
            new(ShaderFeatures.Instanced, _ => true, VertexPosition: "// instanced"),
            new(ShaderFeatures.ClipPlane, _ => true, FragmentStart: "// clip"),
            new(ShaderFeatures.Surfaces, _ => true, SurfaceNormal: "// surfaces"),
            new(ShaderFeatures.Shadows, _ => true, LightFactor: "// shadows"),
        ];
        for (int old = 0; old < 16; old++)
        {
            var legacy = (ShaderFeatures)old;
            if ((legacy & ShaderFeatures.Skinned) != 0 && (legacy & ShaderFeatures.Morphed) != 0) continue;
            for (int subset = 0; subset < 16; subset++)
            {
                var features = ClassicShader.WithImplied(legacy | (ShaderFeatures)(subset << 4), table);
                var on = ClassicShader.PiecesOf(features, table);
                Assert.Equal(System.Numerics.BitOperations.PopCount((uint)subset), on.Length);
                string vertex = ClassicShader.VertexSource(features, 128, on), fragment = ClassicShader.FragmentSource(features, on);
                Assert.Equal((features & ShaderFeatures.Instanced) != 0, vertex.Contains("// instanced"));
                Assert.Equal((features & ShaderFeatures.ClipPlane) != 0, fragment.Contains("// clip"));
                Assert.Equal((features & ShaderFeatures.Surfaces) != 0, fragment.Contains("// surfaces"));
                Assert.Equal((features & ShaderFeatures.Shadows) != 0, fragment.Contains("// shadows"));
                if ((features & (ShaderFeatures.Surfaces | ShaderFeatures.Shadows)) != 0)
                    Assert.Contains("#define PER_PIXEL 1", fragment);
                Assert.Contains($"#define CUBE {((features & ShaderFeatures.Cube) != 0 ? 1 : 0)}", fragment);
                Assert.Contains($"#define SKINNED {((features & ShaderFeatures.Skinned) != 0 ? 1 : 0)}", vertex);
            }
        }
    }

    [Fact]
    public void A_feature_program_that_fails_is_tried_once_draws_nothing_and_leaves_the_plain_draw_working()
    {
        using var pieces = new PieceTable(Marked());
        using var scope = new DeviceScope(out var fake);
        var log = new List<string>();
        Diagnostics.Enabled = true;
        Diagnostics.Log = log.Add;
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        fake.ShaderFails = vertex => vertex.Contains("marker vertex position");

        Draw(tf, mesh, On());   // no ShaderException out of the draw
        int tried = ShadersCreated(fake);
        Draw(tf, mesh, On());
        Assert.Equal(tried, ShadersCreated(fake));
        Assert.Empty(fake.DrawCalls);
        Assert.Single(log);
        Assert.Contains("failed to compile or link", log[0]);

        Draw(tf, mesh, new Material());   // the programs that did link still draw
        Assert.Single(fake.DrawCalls);
    }

    [Fact]
    public void A_skinned_feature_program_that_fails_falls_back_to_the_unanimated_program_of_the_same_features()
    {
        using var pieces = new PieceTable(Marked());
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["uBones"] = 3 * Bolt.Mesh.MaxBones;
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.CreateSkinned(Three, new BoneWeights[3], Triangle);
        fake.ShaderFails = vertex => vertex.Contains("#define SKINNED 1");
        Draw(tf, mesh, On(), bones: new Matrix4x4[1]);
        var call = Assert.Single(fake.DrawCalls);
        var (vertex, _) = fake.ShaderSources[call.Shader.Id];
        Assert.Contains("#define SKINNED 0", vertex);
        Assert.Contains("marker vertex position", vertex);
    }

    private static Material WithCubes(CubeTexture cube, int count, Texture? first = null)
    {
        var m = new Material();
        for (int k = 0; k < Material.MaxLayers; k++)
            m.Layers[k] = k >= Material.MaxLayers - count ? new TextureLayer { Cube = cube } : new TextureLayer { Texture = first };
        return m;
    }

    [Fact]
    public void A_material_with_eight_cube_layers_draws_the_first_seven_and_warns_once()
    {
        Assert.Equal(7, CubeTexture.MaxPerDraw);
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["uLayerInfo"] = 8;
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        using var cube = CubeTexture.Create(2);
        var scene = new SceneSettings();
        var warnings = new List<(string Key, string Text)>();
        scene.Warning += (key, text) => warnings.Add((key, text));

        Draw(tf, mesh, WithCubes(cube, 8), scene);
        Draw(tf, mesh, WithCubes(cube, 8), scene);
        Assert.Equal(2, fake.DrawCalls.Count);
        var call = fake.DrawCalls[^1];
        Assert.Equal(7, call.CubeTextureCount);
        for (int i = 0; i < 7; i++) Assert.Equal(cube.Handle, call.CubeTextures[i]);
        Assert.Equal([7f], fake.Uniforms[(call.Shader.Id, "uLayerCount")]);
        var warning = Assert.Single(warnings);
        Assert.Equal("CubeLayerLimit", warning.Key);
        Assert.Contains("7 cube", warning.Text);

        var fragment = fake.ShaderSources[call.Shader.Id].Fragment;
        Assert.Contains("uniform samplerCube uCube7;", fragment);   // declared as ever; with eight cubes no unit is left for it
        Assert.False(fake.Uniforms.ContainsKey((call.Shader.Id, "uCube7")));
    }

    [Fact]
    public void A_cube_in_the_eighth_place_borrows_the_cube_unit_of_a_place_without_a_cube()
    {
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["uLayerInfo"] = 8;
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        using var cube = CubeTexture.Create(2);
        using var other = CubeTexture.Create(2);
        using var texture = Texture.Create(1, 1);
        var scene = new SceneSettings();
        int warnings = 0;
        scene.Warning += (_, _) => warnings++;

        // Seven cubes in places 0..6: uCube7 stays on the last cube unit, where the device put it. Nothing is sent.
        var seven = WithCubes(cube, 7, texture);
        seven.Layers[0] = null;
        Draw(tf, mesh, seven, scene);
        int shader = fake.DrawCalls[^1].Shader.Id;
        Assert.Equal([7f], fake.Uniforms[(shader, "uLayerCount")]);
        Assert.False(fake.Uniforms.ContainsKey((shader, "uCube7")));

        // Seven 2D layers and a cube in the eighth place: it takes slot 0 (place 0 has no cube), and uCube7 reads unit 8.
        var last = WithCubes(other, 1, texture);
        Draw(tf, mesh, last, scene);
        var call = fake.DrawCalls[^1];
        Assert.Equal(shader, call.Shader.Id);
        Assert.Equal([8f], fake.Uniforms[(shader, "uLayerCount")]);
        Assert.Equal(7, call.CubeTextureCount);
        Assert.Equal(other.Handle, call.CubeTextures[0]);
        for (int i = 1; i < 7; i++) Assert.NotEqual(other.Handle, call.CubeTextures[i]);   // the white filler
        Assert.Equal([8f], fake.Uniforms[(shader, "uCube7")]);
        Assert.Contains($"SetUniform {shader} uCube7 Int1 [8]", fake.Calls);
        Assert.Equal(2f, fake.Uniforms[(shader, "uLayerInfo")][7 * 4 + 3]);   // layer 7 is a cube (reflection)
        Assert.NotEqual(texture.Handle, call.Textures[7]);                          // its 2D unit holds the filler

        // Cubes in places 0, 1, 2 and 7: the eighth takes the first place without a cube, slot 3 (unit 11).
        var mixed = WithCubes(other, 1, texture);
        for (int k = 0; k < 3; k++) mixed.Layers[k] = new TextureLayer { Cube = cube };
        fake.Calls.Clear();
        Draw(tf, mesh, mixed, scene);
        call = fake.DrawCalls[^1];
        for (int i = 0; i < 3; i++) Assert.Equal(cube.Handle, call.CubeTextures[i]);
        Assert.Equal(other.Handle, call.CubeTextures[3]);
        Assert.Equal([11f], fake.Uniforms[(shader, "uCube7")]);
        fake.Calls.Clear();
        Draw(tf, mesh, mixed, scene);
        Assert.DoesNotContain(fake.Calls, c => c.Contains("uCube7"));   // unchanged: not sent again

        // Back to a material that does not need it: uCube7 goes back to the last cube unit.
        Draw(tf, mesh, seven, scene);
        Assert.Equal([14f], fake.Uniforms[(shader, "uCube7")]);
        Assert.Equal(0, warnings);
    }

    [Fact]
    public void Depth_only_and_polygon_offset_reach_the_draws_state_and_the_defaults_change_nothing()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        Draw(tf, mesh, new Material());
        var plain = fake.DrawCalls[^1];
        Assert.Equal(new RenderState(BlendMode.None, DepthMode.TestAndWrite, CullMode.Back), plain.State);
        Assert.True(plain.State.ColorWrite);
        Assert.Equal(default, plain.State.Offset);

        int shaders = ShadersCreated(fake);
        tf.Frame.DrawMesh(mesh, new Material(), Matrix4x4.Identity, new Camera(), new SceneSettings(),
            colorWrite: false, offset: new PolygonOffset(2, 4));
        var depthOnly = fake.DrawCalls[^1];
        Assert.Equal(plain.State with { ColorWrite = false, Offset = new PolygonOffset(2, 4) }, depthOnly.State);
        Assert.Equal(plain.Shader, depthOnly.Shader);            // the same program: masked pixels are still discarded
        Assert.Equal(shaders, ShadersCreated(fake));
    }

    [Fact]
    public void A_piece_learns_a_layers_place_among_the_layers_in_use_without_repeating_the_packing_rule()
    {
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["uLayerInfo"] = 8;
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        using var cube = CubeTexture.Create(2);
        using var texture = Texture.Create(1, 1);

        var sparse = new Material();
        sparse.Layers[1] = new TextureLayer { Texture = texture, Blend = LayerBlend.Add };
        sparse.Layers[2] = new TextureLayer { Texture = texture, Blend = LayerBlend.None };
        sparse.Layers[5] = new TextureLayer { Cube = cube, Blend = LayerBlend.Alpha };
        sparse.Layers[7] = new TextureLayer { Texture = texture, Blend = LayerBlend.Multiply2x };
        var context = new DrawContext { Material = sparse };
        Assert.Equal([-1, 0, -1, -1, -1, 1, -1, 2], Enumerable.Range(0, 8).Select(context.LayerPlace));
        Assert.Equal(-1, context.LayerPlace(-1));
        Assert.Equal(-1, context.LayerPlace(8));

        // The places are those the shader is sent: the blend of place p is the blend of the layer that says p.
        Draw(tf, mesh, sparse);
        var info = fake.Uniforms[(fake.DrawCalls[^1].Shader.Id, "uLayerInfo")];
        for (int layer = 0; layer < 8; layer++)
            if (context.LayerPlace(layer) is >= 0 and var place)
                Assert.Equal((float)sparse.Layers[layer]!.Blend, info[place * 4]);

        var eightCubes = new DrawContext { Material = WithCubes(cube, 8) };
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, -1], Enumerable.Range(0, 8).Select(eightCubes.LayerPlace));   // the eighth is not drawn
        var cubeLast = new DrawContext { Material = WithCubes(cube, 1, texture) };
        Assert.Equal(7, cubeLast.LayerPlace(7));                                                          // borrowed unit: drawn
    }

    [Fact]
    public void A_feature_program_that_fails_raises_the_scenes_warning_once_per_feature_set()
    {
        using var pieces = new PieceTable(Marked(ShaderFeatures.ClipPlane, lighting: false));
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["uBones"] = 3 * Bolt.Mesh.MaxBones;
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        using var skinned = Bolt.Mesh.CreateSkinned(Three, new BoneWeights[3], Triangle);
        var scene = new SceneSettings();
        var warnings = new List<(string Key, string Text)>();
        scene.Warning += (key, text) => warnings.Add((key, text));
        fake.ShaderFails = vertex => vertex.Contains("marker vertex position") && !vertex.Contains("#define PER_PIXEL 1");

        Draw(tf, mesh, On(), scene);
        Draw(tf, mesh, On(), scene);
        var warning = Assert.Single(warnings);
        Assert.Equal("ShaderFailed:ClipPlane", warning.Key);
        Assert.Contains("not drawn", warning.Text);
        Draw(tf, skinned, On(), scene, bones: new Matrix4x4[1]);   // another set fails: its own warning; the fallback fails silently
        Assert.Equal(["ShaderFailed:ClipPlane", "ShaderFailed:Skinned, ClipPlane"], warnings.Select(w => w.Key));
        Assert.Contains("bind pose", warnings[1].Text);
        Draw(tf, mesh, new Material(), scene);
        Draw(tf, mesh, On(), new SceneSettings { Lighting = LightingMode.PerPixel });   // a set that links draws
        Assert.Equal(2, warnings.Count);
        Assert.Equal(2, fake.DrawCalls.Count);
    }

    [Fact]
    public void A_shadows_program_that_fails_draws_the_surface_lit_without_shadows_and_warns_once()
    {
        // The table's Shadows piece fails to build (its marker is in the vertex text); the set without it builds.
        using var pieces = new PieceTable(Marked(ShaderFeatures.Shadows));
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        var scene = new SceneSettings();
        var warnings = new List<(string Key, string Text)>();
        scene.Warning += (key, text) => warnings.Add((key, text));
        fake.ShaderFails = vertex => vertex.Contains("marker vertex position");

        Draw(tf, mesh, On(), scene);
        Draw(tf, mesh, On(), scene);
        Assert.Equal(2, fake.DrawCalls.Count);   // drawn, not lost
        var warning = Assert.Single(warnings);
        Assert.Equal("ShaderFailed:PerPixel, Shadows", warning.Key);
        Assert.Contains("lit, without shadows", warning.Text);
        // Lit per pixel, as a shadowed surface is, by the program without the piece.
        Assert.Equal(fake.DrawCalls[0].Shader.Id, fake.DrawCalls[1].Shader.Id);
        Assert.Contains((fake.DrawCalls[0].Shader.Id, "uLightCount"), fake.Uniforms.Keys);
        Assert.DoesNotContain(fake.Uniforms.Keys, k => k.Item1 == fake.DrawCalls[0].Shader.Id && k.Item2 == "uTestFragment");
    }

    [Fact]
    public void When_the_program_without_shadows_fails_too_its_failure_is_warned_of_and_nothing_is_drawn()
    {
        using var pieces = new PieceTable(Marked(ShaderFeatures.Shadows), Marked(ShaderFeatures.ClipPlane, lighting: false));
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        var scene = new SceneSettings();
        var warnings = new List<string>();
        scene.Warning += (key, _) => warnings.Add(key);
        fake.ShaderFails = vertex => vertex.Contains("marker vertex position");

        Draw(tf, mesh, On(), scene);
        Draw(tf, mesh, On(), scene);
        Assert.Empty(fake.DrawCalls);
        Assert.Equal(["ShaderFailed:PerPixel, ClipPlane, Shadows", "ShaderFailed:PerPixel, ClipPlane"], warnings);
    }

    [Fact]
    public void The_fragment_stage_gives_pieces_the_normal_the_pixel_is_lit_with()
    {
        var table = new[] { Marked() };
        string perPixel = ClassicShader.FragmentSource(ShaderFeatures.PerPixel | Spare, table);
        int main = perPixel.IndexOf("void main()", StringComparison.Ordinal);
        Assert.Contains("vec3 surfaceNormal;", perPixel[..main]);
        int interpolated = perPixel.IndexOf("surfaceNormal = dot(vWorldNormal, vWorldNormal) > 0.0 ? normalize(vWorldNormal) : vec3(0.0);", main, StringComparison.Ordinal);
        int start = perPixel.IndexOf("hookFragmentStart();", main, StringComparison.Ordinal);
        int bent = perPixel.IndexOf("hookSurfaceNormal(n);\n    surfaceNormal = n;", main, StringComparison.Ordinal);
        int layers = perPixel.IndexOf("hookLayerStrength(0)", main, StringComparison.Ordinal);
        Assert.True(main < interpolated && interpolated < start && start < bent && bent < layers);
    }

    [Fact]
    public void Preparing_a_draw_allocates_nothing_once_its_program_is_warm()
    {
        using var pieces = new PieceTable(Marked(send: (u, c) => u.Set("uTestFragment", c.Material.Alpha)));
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var cube = CubeTexture.Create(2);
        using var texture = Texture.Create(1, 1);
        var scene = new SceneSettings();
        scene.Lights.Add(new Light());
        var camera = new Camera();
        var projection = camera.GetProjection(100, 100);
        var world = Matrix4x4.CreateTranslation(1, 2, 3);
        Material[] materials = [new(), On(), WithCubes(cube, 1, texture)];   // one per program, so nothing changes between rounds
        var classic = ClassicShader.ForCurrentDevice();

        void PrepareAll()
        {
            foreach (var material in materials)
            {
                Assert.NotNull(classic.Prepare(material, world, camera, projection, scene, MeshAnimation.None, default, 0,
                    out _, out _, out _, targetWidth: 100, targetHeight: 100));
                classic.ForgetTextures();
            }
        }

        for (int i = 0; i < 3; i++) PrepareAll();   // programs made, uniforms sent, the warning raised
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) PrepareAll();
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void A_scene_warning_is_raised_once_per_key()
    {
        var scene = new SceneSettings();
        var seen = new List<string>();
        scene.Warn("early", "nobody listens yet");   // not lost for good: raised again once someone listens
        scene.Warning += (key, text) => seen.Add(key + ": " + text);
        scene.Warn("a", "first");
        scene.Warn("a", "again");
        scene.Warn("b", "other");
        scene.Warn("early", "now heard");
        Assert.Equal(["a: first", "b: other", "early: now heard"], seen);
    }

    [Fact]
    public void A_raw_draw_takes_at_most_seven_cube_textures()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        using var cube = CubeTexture.Create(2);
        using var shader = Shader.Create("v", "f");
        tf.Frame.Draw(mesh.Geometry, shader, new RenderState(), cubeTextures: Enumerable.Repeat(cube, 7).ToArray());
        var e = Assert.Throws<ArgumentException>(() =>
            tf.Frame.Draw(mesh.Geometry, shader, new RenderState(), cubeTextures: Enumerable.Repeat(cube, 8).ToArray()));
        Assert.Contains("at most 7", e.Message);
    }

    [Fact]
    public void A_piece_hands_the_shadow_atlas_to_the_draw_and_the_shader_lets_go_of_it_afterwards()
    {
        Texture? atlas = null;
        using var pieces = new PieceTable(new ShaderPiece(Spare, c => c.Material.Shininess == 0.5f,
            FragmentDeclarations: "uniform sampler2D uShadowAtlas;", Send: (u, _) => u.ShadowAtlas = atlas));
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        using var texture = Texture.Create(4, 4);
        atlas = texture;
        Draw(tf, mesh, On());
        Assert.Equal(texture.Handle, fake.DrawCalls[^1].ShadowTexture);
        Assert.EndsWith($" shadow={texture.Handle.Id}", fake.Calls.Last(c => c.StartsWith("Draw ")));

        atlas = null;   // the piece sets none this time: none is bound, not the last one
        Draw(tf, mesh, On());
        Assert.False(fake.DrawCalls[^1].ShadowTexture.IsValid);
        Draw(tf, mesh, new Material());
        Assert.False(fake.DrawCalls[^1].ShadowTexture.IsValid);
        Assert.DoesNotContain("shadow=", fake.Calls.Last(c => c.StartsWith("Draw ")));
    }

    [Fact]
    public void The_cached_setter_sends_every_kind_and_only_what_changed()
    {
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["uArray"] = 4;
        fake.UniformArrayLengths["uMatrices"] = 2;
        using var shader = Shader.Create("uniform vec4 uArray[4]; uniform mat4 uMatrices[2];", "f");
        var uniforms = new ShaderUniforms(shader);
        int id = shader.Handle.Id;
        fake.Calls.Clear();
        void SetAll(float x)
        {
            uniforms.Set("uFloat", x);
            uniforms.Set("uInt", 3);
            uniforms.Set("uVec2", new Vector2(x, 2));
            uniforms.Set("uVec3", new Vector3(x, 2, 3));
            uniforms.Set("uVec4", new Vector4(x, 2, 3, 4));
            uniforms.Set("uMatrix", Matrix4x4.CreateTranslation(x, 2, 3));
            uniforms.Set("uArray", [new Vector4(x), new Vector4(2)]);
            uniforms.Set("uMatrices", [Matrix4x4.Identity, Matrix4x4.CreateScale(x)]);
        }
        SetAll(1);
        Assert.Equal(8, fake.Calls.Count);
        Assert.Equal([1f], fake.Uniforms[(id, "uFloat")]);
        Assert.Equal([3f], fake.Uniforms[(id, "uInt")]);
        Assert.Contains($"SetUniform {id} uInt Int1 [3]", fake.Calls);
        Assert.Equal([1f, 2f], fake.Uniforms[(id, "uVec2")]);
        Assert.Equal([1f, 2f, 3f], fake.Uniforms[(id, "uVec3")]);
        Assert.Equal([1f, 2f, 3f, 4f], fake.Uniforms[(id, "uVec4")]);
        Assert.Equal(Matrix4x4.CreateTranslation(1, 2, 3), fake.LastMatrix("uMatrix"));
        Assert.Equal([1f, 1f, 1f, 1f, 2f, 2f, 2f, 2f], fake.Uniforms[(id, "uArray")]);
        Assert.Equal(32, fake.Uniforms[(id, "uMatrices")].Length);
        SetAll(1);
        Assert.Equal(8, fake.Calls.Count);   // nothing changed: nothing sent
        SetAll(5);
        Assert.Equal(8 + 7, fake.Calls.Count);   // all but the int
        uniforms.Set("uArray", [new Vector4(5)]);   // a shorter array that agrees with what was sent: nothing to send
        Assert.Equal(15, fake.Calls.Count);
        uniforms.Set("uArray", [new Vector4(5), new Vector4(2), new Vector4(9)]);   // a longer one: sent
        Assert.Equal(16, fake.Calls.Count);
    }

    [Fact]
    public void World_time_reaches_a_pieces_uniform_and_the_engines_warning_reaches_the_world_once()
    {
        using var pieces = new PieceTable(new ShaderPiece(Spare, _ => true, VertexDeclarations: "uniform float uTestTime;",
            Send: (u, c) =>
            {
                u.Set("uTestTime", c.Scene.Time);
                c.Warn("test", "a piece's warning");
            }));
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var w = new World();
        var warnings = new List<string>();
        w.Warning += (key, text) => warnings.Add(key + ": " + text);
        w.SetDefaultViewport(0, 0, 64, 64);
        w.CreateCamera();
        var box = w.CreateCube();
        box.SetPosition(0, 0, 5);
        Assert.Equal(0f, w.Time);

        w.Time = 2.5f;
        w.Render(tf.Frame);
        var shader = fake.DrawCalls[^1].Shader.Id;
        Assert.Equal([2.5f], fake.Uniforms[(shader, "uTestTime")]);
        w.Time = 4;
        w.Render(tf.Frame);
        Assert.Equal([4f], fake.Uniforms[(shader, "uTestTime")]);
        Assert.Equal(["test: a piece's warning"], warnings);   // two renders, one warning
        w.Dispose();
    }

    [Fact]
    public void A_world_surface_with_eight_cube_layers_raises_the_worlds_warning_once()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var w = new World();
        var warnings = new List<string>();
        w.Warning += (key, _) => warnings.Add(key);
        w.SetDefaultViewport(0, 0, 64, 64);
        w.CreateCamera();
        var ball = w.CreateSphere();
        ball.SetPosition(0, 0, 5);
        var cube = w.Textures.Create(8, 8, TextureFlags.Color | TextureFlags.CubeMap);
        for (int layer = 0; layer < 8; layer++) ball.SetTexture(cube, 0, layer);
        w.Render(tf.Frame);
        w.Render(tf.Frame);
        Assert.Equal(7, fake.DrawCalls[^1].CubeTextureCount);
        Assert.Equal(["CubeLayerLimit"], warnings);
        w.Dispose();
    }

    [Fact]
    public void The_placeholders_of_the_tracks_exist_with_their_defaults_and_do_nothing_yet()
    {
        Assert.Null(new Camera().ClipPlane);
        Assert.Null(new SceneSettings().Shadows);
        Assert.Equal(0f, new SceneSettings().Time);
        Assert.True(new Material().ReceivesShadows);
        Assert.Equal(Vector2.Zero, new Material().Sway);
        // instancing (P4), the clip plane (F9), surfaces (S1-S4) and shadows (H3) are all real
        Assert.Equal([ClassicShader.InstancedPiece, ClassicShader.ClipPlanePiece, ClassicShader.SurfacesPiece,
            ClassicShader.ShadowsPiece], ClassicShader.BuiltInPieces);
        Assert.Same(ClassicShader.BuiltInPieces, ClassicShader.Pieces);

        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);

        // Set, they change nothing a draw sends.
        fake.Calls.Clear();
        Draw(tf, mesh, new Material());
        var plain = fake.Calls.ToArray();
        fake.Calls.Clear();
        Draw(tf, mesh, new Material { ReceivesShadows = false },   // Sway moves vertices since task S4 (SwayTests)
            new SceneSettings { Time = 9 });
        Assert.Equal(plain.Where(c => c.StartsWith("Draw ")), fake.Calls.Where(c => c.StartsWith("Draw ")));
        Assert.DoesNotContain(fake.Calls, c => c == "CreateShader");
    }
}
