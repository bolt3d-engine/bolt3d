using System.Numerics;
using Bolt.Scene;

namespace Bolt.Tests.Mesh;

/// <summary>
/// The material abilities BSP levels are drawn with (<see cref="Material.Ambient"/>,
/// <see cref="MaterialEffects.NoDirectionalLights"/>, <see cref="MaterialEffects.VertexGlow"/>) on the recording fake
/// device: which program a draw selects and what it is sent, and that Blitz programs cannot reach the two effects.
/// The pixels are in <c>MaterialAbilitiesSmokeTests</c>.
/// </summary>
[Collection("GraphicsDevice")]
public class MaterialAbilitiesTests
{
    private static Vertex3D V(float x) => new() { Position = new Vector3(x, 0, 2), Normal = new Vector3(0, 0, -1) };

    private static readonly Vertex3D[] Three = [V(0), V(1), V(2)];
    private static readonly uint[] Triangle = [0u, 1u, 2u];

    private static void Draw(TestFrame tf, Bolt.Mesh mesh, Material material, SceneSettings? scene = null) =>
        tf.Frame.DrawMesh(mesh, material, Matrix4x4.Identity, new Camera(), scene ?? new SceneSettings());

    private static int LastShader(FakeGpuDevice fake) => fake.DrawCalls[^1].Shader.Id;

    [Fact]
    public void The_glow_feature_bit_follows_the_others()
    {
        Assert.Equal(256, (int)ShaderFeatures.VertexGlow);
        Assert.Equal(0x4000, (int)MaterialEffects.NoDirectionalLights);
        Assert.Equal(0x8000, (int)MaterialEffects.VertexGlow);
        Assert.Null(new Material().Ambient);
    }

    [Theory]
    [InlineData(LightingMode.PerVertex)]
    [InlineData(LightingMode.PerPixel)]
    public void Own_ambient_and_no_directional_lights_draw_with_the_program_of_a_plain_material(LightingMode lighting)
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        var scene = new SceneSettings { Lighting = lighting };
        Draw(tf, mesh, new Material(), scene);
        int plain = LastShader(fake);
        int created = fake.Calls.Count(c => c == "CreateShader");
        Draw(tf, mesh, new Material { Ambient = new Vector3(0.2f, 0, 0), Effects = MaterialEffects.NoDirectionalLights }, scene);
        Assert.Equal(plain, LastShader(fake));
        Assert.Equal(created, fake.Calls.Count(c => c == "CreateShader"));
    }

    [Theory]
    [InlineData(LightingMode.PerVertex, MaterialEffects.None)]
    [InlineData(LightingMode.PerPixel, MaterialEffects.None)]
    [InlineData(LightingMode.PerVertex, MaterialEffects.FlatShaded)]
    [InlineData(LightingMode.PerPixel, MaterialEffects.FullBright)]
    public void Vertex_glow_selects_the_program_of_the_same_features_plus_glow(LightingMode lighting, MaterialEffects other)
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        var scene = new SceneSettings { Lighting = lighting };
        Draw(tf, mesh, new Material { Effects = other }, scene);
        int plain = LastShader(fake);
        Draw(tf, mesh, new Material { Effects = other | MaterialEffects.VertexGlow }, scene);
        int glow = LastShader(fake);
        Assert.NotEqual(plain, glow);

        var features = (lighting == LightingMode.PerPixel ? ShaderFeatures.PerPixel : ShaderFeatures.None) | ShaderFeatures.VertexGlow;
        int capacity = ClassicShader.BoneCapacity(Shader.MaxVertexUniformVectors);
        var (vertex, fragment) = fake.ShaderSources[glow];
        Assert.Equal(ClassicShader.VertexSource(features, capacity, []), vertex);
        Assert.Equal(ClassicShader.FragmentSource(features, []), fragment);
        Assert.Contains("classicGlow", vertex);
        Assert.Contains("+ classicGlow, 0.0, 1.0)", lighting == LightingMode.PerPixel ? fragment : vertex);
        var (plainVertex, plainFragment) = fake.ShaderSources[plain];
        Assert.DoesNotContain("Glow", plainVertex + plainFragment);
    }

    [Fact]
    public void Vertex_colour_wins_over_vertex_glow()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        Draw(tf, mesh, new Material { Effects = MaterialEffects.VertexColor });
        int vertexColour = LastShader(fake);
        Draw(tf, mesh, new Material { Effects = MaterialEffects.VertexColor | MaterialEffects.VertexGlow });
        Assert.Equal(vertexColour, LastShader(fake));
    }

    [Fact]
    public void Vertex_glow_builds_with_every_piece_and_engine_feature()
    {
        var table = ClassicShader.BuiltInPieces;
        for (int bits = 0; bits < 256; bits++)
        {
            var legacy = (ShaderFeatures)bits;
            if ((legacy & ShaderFeatures.Skinned) != 0 && (legacy & ShaderFeatures.Morphed) != 0) continue;
            var features = ClassicShader.WithImplied(legacy | ShaderFeatures.VertexGlow, table);
            var on = ClassicShader.PiecesOf(features, table);
            string vertex = ClassicShader.VertexSource(features, 128, on), fragment = ClassicShader.FragmentSource(features, on);
            bool perPixel = (features & ShaderFeatures.PerPixel) != 0;
            Assert.Contains("return clamp(base * (uAmbient + diffuse) + classicGlow, 0.0, 1.0);", perPixel ? fragment : vertex);
            Assert.Contains(perPixel ? "vGlow = vGlowFlat = aColor.rgb;" : "classicGlow = aColor.rgb;", vertex);
            if (perPixel) Assert.Contains("classicGlow = flatShaded ? vGlowFlat : vGlow;", fragment);
            Assert.Equal(on, ClassicShader.PiecesOf(features & ~ShaderFeatures.VertexGlow, table));   // glow is no piece
        }
    }

    [Theory]
    [InlineData(LightingMode.PerVertex)]
    [InlineData(LightingMode.PerPixel)]
    public void Own_ambient_is_sent_instead_of_the_scenes_and_full_bright_stays_white(LightingMode lighting)
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        var scene = new SceneSettings { Lighting = lighting, AmbientRgb = new Vector3(0.5f) };
        Draw(tf, mesh, new Material { Ambient = new Vector3(0.2f, 0, 0) }, scene);
        Assert.Equal([0.2f, 0, 0], fake.Uniforms[(LastShader(fake), "uAmbient")]);
        Draw(tf, mesh, new Material(), scene);
        Assert.Equal([0.5f, 0.5f, 0.5f], fake.Uniforms[(LastShader(fake), "uAmbient")]);
        Draw(tf, mesh, new Material { Ambient = new Vector3(0.2f, 0, 0), Effects = MaterialEffects.FullBright }, scene);
        Assert.Equal([1f, 1, 1], fake.Uniforms[(LastShader(fake), "uAmbient")]);
    }

    [Fact]
    public void No_directional_lights_sends_them_as_lights_that_reach_nothing_and_keeps_every_index()
    {
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["uLightPos"] = ClassicShader.MaxLights;
        fake.UniformArrayLengths["uLightDir"] = ClassicShader.MaxLights;
        fake.UniformArrayLengths["uLightColor"] = ClassicShader.MaxLights;
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        var scene = new SceneSettings();
        scene.Lights.Add(new Light { Kind = LightKind.Directional, Rgb = new Vector3(1, 0.5f, 0.25f) });
        scene.Lights.Add(new Light { Kind = LightKind.Point, Rgb = new Vector3(0, 0.5f, 0), Range = 3, Position = new Vector3(1, 2, 3) });
        scene.Lights.Add(new Light { Kind = LightKind.Spot, Rgb = new Vector3(0.25f), Range = 4 });

        Draw(tf, mesh, new Material { Effects = MaterialEffects.NoDirectionalLights }, scene);
        int shader = LastShader(fake);
        Assert.Equal([3f], fake.Uniforms[(shader, "uLightCount")]);
        float[] color = fake.Uniforms[(shader, "uLightColor")], pos = fake.Uniforms[(shader, "uLightPos")],
            dir = fake.Uniforms[(shader, "uLightDir")];
        Assert.Equal([0f, 0, 0], color[0..3]);                       // the directional light: no colour
        Assert.Equal(0f, dir[3]);                                    // and no reach, so no specular either
        Assert.Equal((float)LightKind.Point, pos[3]);
        Assert.Equal([0f, 0.5f, 0], color[4..7]);                    // the point light as ever, at its index
        Assert.Equal([1f, 2, 3, (float)LightKind.Point], pos[4..8]);
        Assert.Equal(3f, dir[7]);
        Assert.Equal([0.25f, 0.25f, 0.25f], color[8..11]);           // the spot light as ever
        Assert.Equal((float)LightKind.Spot, pos[11]);

        Draw(tf, mesh, new Material(), scene);                       // the next draw has them back
        color = fake.Uniforms[(shader, "uLightColor")];
        pos = fake.Uniforms[(shader, "uLightPos")];
        Assert.Equal([1f, 0.5f, 0.25f], color[0..3]);
        Assert.Equal((float)LightKind.Directional, pos[3]);
    }

    [Fact]
    public void Blitz_effects_cannot_reach_the_two_level_effects()
    {
        // EntityFX and BrushFX store the program's number as is (EntityCommands, BrushCommands): EntityFX mesh,$C000
        // must draw as EntityFX mesh,0.
        var w = new World();
        var model = w.CreateCube();
        var combined = new CombinedBrush();
        model.Surfaces[0].BrushState.Combine(model.BrushState, 1, combined);
        var none = combined.Effects;
        model.Effects = (MaterialEffects)0xC000;
        model.Surfaces[0].BrushState.Combine(model.BrushState, 1, combined);
        Assert.Equal(none, combined.Effects);
        Assert.Equal((MaterialEffects)0xC000, model.Effects);   // kept as set, for reading back

        var brush = new Brush { Effects = (MaterialEffects)0xC000 | MaterialEffects.FullBright };   // BrushFX
        brush.Combine(new Brush(), 1, combined);
        Assert.Equal(MaterialEffects.FullBright, combined.Effects);
    }

    [Fact]
    public void Combining_a_brush_leaves_no_ambient_of_its_own()
    {
        var combined = new CombinedBrush { Ambient = new Vector3(0.2f, 0, 0) };   // as a level's draw source leaves it
        new Brush().Combine(new Brush(), 1, combined);
        Assert.Null(combined.Ambient);
    }
}
