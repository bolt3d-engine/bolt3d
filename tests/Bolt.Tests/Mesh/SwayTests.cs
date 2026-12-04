using System.Numerics;
using Bolt.Scene;

namespace Bolt.Tests.Mesh;

/// <summary>
/// Sway (<see cref="Material.Sway"/>, <see cref="Brush.Sway"/>, <see cref="Model.Sway"/>) on the recording fake device:
/// the settings and their checks, how the brush keeps, copies, compares and combines them, which kinds of model sway,
/// which program a swaying surface brings and what it is sent, and that a material with amount 0 is untouched. Where
/// the vertices go is in <c>SwaySmokeTests</c>.
/// </summary>
[Collection("GraphicsDevice")]
public class SwayTests
{
    private static Vertex3D V(float x) => new() { Position = new Vector3(x, 0, 2), Normal = new Vector3(0, 0, -1) };

    private static readonly Vertex3D[] Three = [V(0), V(1), V(2)];
    private static readonly uint[] Triangle = [0u, 1u, 2u];

    private static void Draw(TestFrame tf, Bolt.Mesh mesh, Material material, SceneSettings? scene = null,
        ReadOnlySpan<Matrix4x4> bones = default) =>
        tf.Frame.DrawMesh(mesh, material, Matrix4x4.Identity, new Camera(), scene ?? new SceneSettings(), bones: bones);

    private static (string Vertex, string Fragment) SourcesOfLastDraw(FakeGpuDevice fake) =>
        fake.ShaderSources[fake.DrawCalls[^1].Shader.Id];

    private static float[] SwayOfLastDraw(FakeGpuDevice fake) => fake.Uniforms[(fake.DrawCalls[^1].Shader.Id, "surfacesSway")];

    /// <summary>time * speed as the shader is sent it: wrapped to -pi..pi, worked out in double precision.</summary>
    private static float Angle(float time, float speed) => (float)Math.IEEERemainder((double)time * speed, 2 * Math.PI);

    [Fact]
    public void A_material_does_not_sway_by_default_and_refuses_a_NaN_or_infinite_amount_or_speed()
    {
        var m = new Material();
        Assert.Equal(Vector2.Zero, m.Sway);
        m.Sway = new Vector2(-0.3f, 2);   // a negative amount sways the other way
        Assert.Equal(new Vector2(-0.3f, 2), m.Sway);
        foreach (var bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Sway = new Vector2(bad, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Sway = new Vector2(0.1f, bad));
        }
        Assert.Equal(new Vector2(-0.3f, 2), m.Sway);
    }

    /// <summary>A huge finite amount times a tall mesh's height could reach infinity in the vertex shader (and infinity
    /// times 0 is NaN): amounts and speeds beyond <see cref="Material.MaxSway"/> either way are refused.</summary>
    [Fact]
    public void A_material_and_a_brush_refuse_an_amount_or_speed_beyond_a_million()
    {
        Assert.Equal(1_000_000f, Material.MaxSway);
        var m = new Material();
        var brush = new Brush();
        foreach (var edge in new[] { 1_000_000f, -1_000_000f })
        {
            m.Sway = new Vector2(edge, edge);
            Assert.Equal(new Vector2(edge, edge), m.Sway);
            brush.Sway = (edge, edge);
            Assert.Equal((edge, edge), brush.Sway);
        }
        m.Sway = new Vector2(0.5f, 1);
        brush.Sway = (0.5f, 1);
        foreach (var bad in new[] { 1_000_001f, -1_000_001f, 1e30f, -1e30f, float.MaxValue })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Sway = new Vector2(bad, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.Sway = new Vector2(0.1f, bad));
            Assert.Throws<ArgumentOutOfRangeException>(() => brush.Sway = (bad, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => brush.Sway = (0.1f, bad));
        }
        Assert.Equal(new Vector2(0.5f, 1), m.Sway);
        Assert.Equal((0.5f, 1f), brush.Sway);
    }

    [Fact]
    public void Amount_0_compiles_no_new_program_and_sends_nothing_new()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        Draw(tf, mesh, new Material());   // the classic shader is made, with its two plain programs
        fake.Calls.Clear();
        var still = new Material { Sway = new Vector2(0, 5) };   // a speed alone does not sway
        Draw(tf, mesh, still, new SceneSettings { Time = 3 });
        Draw(tf, mesh, still, new SceneSettings { Time = 3, Lighting = LightingMode.PerPixel });
        Assert.DoesNotContain("CreateShader", fake.Calls);
        Assert.DoesNotContain(fake.Calls, c => c.Contains("surfaces"));
        Assert.All(fake.ShaderSources.Values, s => Assert.DoesNotContain("surfaces", s.Vertex));
    }

    [Fact]
    public void A_swaying_material_brings_the_surfaces_program_lit_per_pixel_and_is_sent_its_amount_and_angle()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        var m = new Material { Sway = new Vector2(0.25f, 3) };
        Draw(tf, mesh, m, new SceneSettings { Time = 0.5f, Lighting = LightingMode.PerVertex });
        var (vertex, fragment) = SourcesOfLastDraw(fake);
        Assert.Contains("#define PER_PIXEL 1", vertex);
        Assert.Contains("uniform vec2 surfacesSway;", vertex);
        Assert.Contains("uniform vec4 surfacesLayer[8];", fragment);
        Assert.Equal([0.25f, Angle(0.5f, 3)], SwayOfLastDraw(fake));

        // A long-running clock: the angle is wrapped in double precision, so it stays exact to a float's precision.
        Draw(tf, mesh, m, new SceneSettings { Time = 100000.25f });
        var sent = SwayOfLastDraw(fake);
        Assert.InRange(sent[1], -MathF.PI, MathF.PI);
        Assert.Equal(Angle(100000.25f, 3), sent[1]);
        Assert.Equal(Math.Sin(100000.25 * 3), Math.Sin(sent[1]), 4);

        // A clock that is not a number sways nothing rather than losing the surface.
        Draw(tf, mesh, m, new SceneSettings { Time = float.NaN });
        Assert.Equal([0.25f, 0f], SwayOfLastDraw(fake));

        // A negative amount is sent as it is.
        Draw(tf, mesh, new Material { Sway = new Vector2(-0.25f, 3) }, new SceneSettings { Time = 0.5f });
        Assert.Equal([-0.25f, Angle(0.5f, 3)], SwayOfLastDraw(fake));
    }

    [Fact]
    public void A_skinned_mesh_that_sways_draws_with_the_skinned_surfaces_program()
    {
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["uBones"] = 3 * Bolt.Mesh.MaxBones;
        using var tf = new TestFrame(fake);
        using var skinned = Bolt.Mesh.CreateSkinned(Three, [new BoneWeights { W0 = 1 }, new BoneWeights { W0 = 1 }, new BoneWeights { W0 = 1 }], Triangle);
        Draw(tf, skinned, new Material { Sway = new Vector2(0.1f, 1) }, bones: [Matrix4x4.Identity]);
        var (vertex, _) = SourcesOfLastDraw(fake);
        Assert.Contains("#define SKINNED 1", vertex);
        Assert.Contains("uniform vec2 surfacesSway;", vertex);
        // The hook runs after animate(): the sway sees the animated position.
        Assert.True(vertex.IndexOf("animate(position, normal);", StringComparison.Ordinal)
            < vertex.IndexOf("hookVertexPosition(position, normal, worldMatrix, normalMatrix);", StringComparison.Ordinal));
        Assert.Single(fake.DrawCalls);
    }

    [Fact]
    public void A_brush_does_not_sway_by_default_keeps_a_negative_amount_and_refuses_NaN_or_infinity()
    {
        var brush = new Brush();
        Assert.Equal((0f, 0f), brush.Sway);
        brush.Sway = (-0.2f, 1.5f);
        Assert.Equal((-0.2f, 1.5f), brush.Sway);
        foreach (var bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => brush.Sway = (bad, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => brush.Sway = (0.1f, bad));
        }
        Assert.Equal((-0.2f, 1.5f), brush.Sway);
        brush.Free();
        Assert.Throws<ObjectDisposedException>(() => brush.Sway);
        Assert.Throws<ObjectDisposedException>(() => brush.Sway = (1, 1));
    }

    [Fact]
    public void A_brush_copies_and_compares_its_sway()
    {
        var a = new Brush { Sway = (0.1f, 2) };
        var copy = a.Clone();
        Assert.Equal((0.1f, 2f), copy.Sway);
        Assert.True(a.DrawsLike(copy));
        copy.Sway = (0.1f, 3);
        Assert.False(a.DrawsLike(copy));
        copy.Sway = (0.2f, 2);
        Assert.False(a.DrawsLike(copy));
        Assert.True(new Brush().DrawsLike(new Brush { Sway = (0, 0) }));
    }

    [Fact]
    public void The_entity_brushs_sway_applies_to_every_surface_and_a_surface_keeps_its_own_when_the_entity_has_none()
    {
        var combined = new CombinedBrush();
        var surface = new Brush { Sway = (0.3f, 1) };
        surface.Combine(new Brush { Sway = (0.1f, 2) }, 1, combined);
        Assert.Equal(new Vector2(0.1f, 2), combined.Sway);
        new Brush().Combine(new Brush { Sway = (0.1f, 2) }, 1, combined);
        Assert.Equal(new Vector2(0.1f, 2), combined.Sway);
        surface.Combine(new Brush { Sway = (0, 7) }, 1, combined);   // amount 0: the entity does not sway
        Assert.Equal(new Vector2(0.3f, 1), combined.Sway);
        surface.Combine(new Brush { Sway = (0.1f, 2) }, 1, combined, sways: false);
        Assert.Equal(Vector2.Zero, combined.Sway);
    }

    [Fact]
    public void A_models_sway_is_its_brushs_kept_by_copies_and_replaced_by_paint()
    {
        var w = new World();
        var model = w.CreateCube();
        Assert.Equal((0f, 0f), model.Sway);
        model.Sway = (0.05f, 1.5f);
        Assert.Equal((0.05f, 1.5f), model.Sway);
        Assert.Equal((0.05f, 1.5f), model.BrushState.Sway);
        var brush = model.GetBrush();
        Assert.Equal((0.05f, 1.5f), brush.Sway);
        Assert.Equal((0.05f, 1.5f), model.Copy().Sway);
        Assert.Throws<ArgumentOutOfRangeException>(() => model.Sway = (float.NaN, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => model.Sway = (1, float.PositiveInfinity));
        model.Paint(new Brush());
        Assert.Equal((0f, 0f), model.Sway);
        model.Paint(brush);
        Assert.Equal((0.05f, 1.5f), model.Sway);
        brush.Free();
        w.Dispose();
    }

    [Fact]
    public void The_world_sends_a_swaying_models_amount_and_its_clocks_angle_and_sprites_planes_and_terrain_do_not_sway()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var w = new World();
        w.SetDefaultViewport(0, 0, 64, 64);
        w.CreateCamera();
        w.Time = 2.5f;
        var cube = w.CreateCube();
        cube.SetPosition(0, 0, 5);
        cube.Sway = (0.2f, 4);
        w.Render(tf.Frame);
        Assert.Contains("surfacesSway", SourcesOfLastDraw(fake).Vertex);
        Assert.Equal([0.2f, Angle(2.5f, 4)], SwayOfLastDraw(fake));
        w.Time = 3;
        w.Render(tf.Frame);
        Assert.Equal([0.2f, Angle(3, 4)], SwayOfLastDraw(fake));

        // The surface's own brush sways too when the entity's does not.
        cube.Sway = (0, 0);
        cube.Surfaces[0].BrushState.Sway = (0.4f, 1);
        w.Render(tf.Frame);
        Assert.Equal([0.4f, Angle(3, 1)], fake.Uniforms[(fake.DrawCalls.Last(c => fake.ShaderSources[c.Shader.Id].Vertex.Contains("surfacesSway")).Shader.Id, "surfacesSway")]);
        cube.Free();

        foreach (var make in new Func<Model>[] { () => w.CreateSprite(), () => w.CreatePlane(), () => w.CreateTerrain(4) })
        {
            var model = make();
            model.SetPosition(0, -1, 5);
            model.Sway = (0.3f, 2);
            Assert.Equal((0.3f, 2f), model.Sway);   // kept, read back, but not drawn
            fake.DrawCalls.Clear();
            w.Render(tf.Frame);
            Assert.NotEmpty(fake.DrawCalls);
            Assert.All(fake.DrawCalls, c => Assert.DoesNotContain("surfacesSway", fake.ShaderSources[c.Shader.Id].Vertex));
            model.Free();
        }
        w.Dispose();
    }

    [Fact]
    public void Preparing_a_swaying_draw_allocates_nothing_once_its_program_is_warm()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        var scene = new SceneSettings { Time = 1.25f };
        var camera = new Camera();
        var projection = camera.GetProjection(100, 100);
        var m = new Material { Sway = new Vector2(0.1f, 2) };
        var classic = ClassicShader.ForCurrentDevice();

        // The time stays the same: a changed uniform is sent to the device, and the fake device records each call as
        // a string. The engine side of a change (ShaderUniforms copying into the array it keeps) allocates nothing.
        void Prepare()
        {
            Assert.NotNull(classic.Prepare(m, Matrix4x4.Identity, camera, projection, scene, MeshAnimation.None, default, 0,
                out _, out _, out _, targetWidth: 100, targetHeight: 100));
            classic.ForgetTextures();
        }

        for (int i = 0; i < 3; i++) Prepare();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) Prepare();
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
