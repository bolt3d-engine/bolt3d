using System.Numerics;
using Bolt.Scene;

namespace Bolt.Tests.Mesh;

/// <summary>
/// Fresnel (<see cref="TextureLayer.Fresnel"/>) and distortion (<see cref="TextureLayer.Distortion"/>) settings on the
/// recording fake device: the setters' checks, which layers turn the surfaces piece on, what it is sent per layer place,
/// that materials without them compile and send nothing new, and that the scene layer carries them. What the pictures
/// look like is in <c>FresnelSmokeTests</c> and <c>DistortionSmokeTests</c>.
/// </summary>
[Collection("GraphicsDevice")]
public class FresnelTests
{
    private static Vertex3D V(float x) => new() { Position = new Vector3(x, 0, 2), Normal = new Vector3(0, 0, -1) };

    private static readonly Vertex3D[] Three = [V(0), V(1), V(2)];
    private static readonly uint[] Triangle = [0u, 1u, 2u];

    private static void Draw(TestFrame tf, Bolt.Mesh mesh, Material material, SceneSettings? scene = null) =>
        tf.Frame.DrawMesh(mesh, material, Matrix4x4.Identity, new Camera(), scene ?? new SceneSettings());

    private static (string Vertex, string Fragment) SourcesOfLastDraw(FakeGpuDevice fake) =>
        fake.ShaderSources[fake.DrawCalls[^1].Shader.Id];

    [Fact]
    public void Fresnel_is_off_by_default_clamps_facing_and_refuses_a_power_that_is_NaN_negative_or_infinite()
    {
        var layer = new TextureLayer();
        Assert.Null(layer.Fresnel);
        layer.Fresnel = (0.2f, 5);
        Assert.Equal((0.2f, 5f), layer.Fresnel);
        layer.Fresnel = (-3, 0);   // facing clamped to 0..1; power 0 is allowed (the factor is then 1)
        Assert.Equal((0f, 0f), layer.Fresnel);
        layer.Fresnel = (7, 2);
        Assert.Equal((1f, 2f), layer.Fresnel);
        layer.Fresnel = null;
        Assert.Null(layer.Fresnel);
        foreach (var power in new[] { float.NaN, -0.001f, -1, float.NegativeInfinity, float.PositiveInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => layer.Fresnel = (0.5f, power));
            Assert.Null(layer.Fresnel);   // unchanged
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => layer.Fresnel = (float.NaN, 2));
    }

    [Fact]
    public void Distortion_is_0_02_by_default_and_refuses_NaN_and_infinity()
    {
        var layer = new TextureLayer();
        Assert.Equal(0.02f, layer.Distortion);
        layer.Distortion = -0.5f;   // the other way: allowed
        Assert.Equal(-0.5f, layer.Distortion);
        layer.Distortion = 0;
        Assert.Equal(0f, layer.Distortion);
        foreach (var amount in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            Assert.Throws<ArgumentOutOfRangeException>(() => layer.Distortion = amount);
        Assert.Equal(0f, layer.Distortion);
    }

    [Fact]
    public void Colour_layers_with_fresnel_off_and_a_distortion_strength_compile_no_new_program_and_send_nothing_new()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        using var texture = Texture.Create(1, 1);
        using var cube = CubeTexture.Create(2);
        var m = new Material();
        m.Layers[0] = new TextureLayer { Texture = texture, Distortion = 0.3f };   // a colour layer: the strength is unused
        m.Layers[1] = new TextureLayer { Cube = cube };
        m.Layers[2] = new TextureLayer { Texture = texture, Blend = LayerBlend.None, Fresnel = (0.1f, 4) };   // not drawn
        Draw(tf, mesh, new Material());
        Draw(tf, mesh, m);   // the cube program
        fake.Calls.Clear();
        Draw(tf, mesh, m);
        Draw(tf, mesh, new Material());
        Assert.DoesNotContain("CreateShader", fake.Calls);
        Assert.All(fake.ShaderSources.Values, s => Assert.DoesNotContain("surfaces", s.Fragment));
        Assert.DoesNotContain(fake.Calls, c => c.Contains("surfaces"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Fresnel_on_a_2D_or_cube_layer_brings_the_surfaces_program_lit_per_pixel_and_is_sent_by_place(bool cubeLayer)
    {
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["surfacesLayer"] = 8;
        fake.UniformArrayLengths["surfacesFresnel"] = 8;
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        using var texture = Texture.Create(1, 1);
        using var cube = CubeTexture.Create(2);
        var m = new Material();
        m.Layers[0] = new TextureLayer { Texture = texture };
        m.Layers[1] = null;
        m.Layers[3] = cubeLayer ? new TextureLayer { Cube = cube, Fresnel = (0.25f, 3) } : new TextureLayer { Texture = texture, Fresnel = (0.25f, 3) };
        Draw(tf, mesh, m, new SceneSettings { Lighting = LightingMode.PerVertex });
        var (vertex, fragment) = SourcesOfLastDraw(fake);
        Assert.Contains("#define PER_PIXEL 1", vertex);
        Assert.Contains("uniform vec4 surfacesFresnel[8];", fragment);
        var fresnel = fake.Uniforms[(fake.DrawCalls[^1].Shader.Id, "surfacesFresnel")];
        Assert.Equal([0f, -1f], fresnel[0..2]);       // place 0: off (power -1)
        Assert.Equal([0.25f, 3f], fresnel[4..6]);     // place 1: material layer 3
    }

    [Fact]
    public void A_distortion_layer_is_sent_its_strength_by_place_and_only_a_distortion_layer_is()
    {
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["surfacesLayer"] = 8;
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        using var texture = Texture.Create(1, 1);
        var m = new Material();
        m.Layers[0] = new TextureLayer { Texture = texture, CoordSource = TextureCoordSource.Screen, Distortion = 0.7f };
        m.Layers[2] = new TextureLayer { Texture = texture, Role = TextureRole.Distortion };
        m.Layers[3] = new TextureLayer { Texture = texture, Role = TextureRole.Distortion, Distortion = -0.25f };
        m.Layers[4] = new TextureLayer { Texture = texture, Role = TextureRole.NormalMap, Distortion = 0.5f };
        Draw(tf, mesh, m);
        var layers = fake.Uniforms[(fake.DrawCalls[^1].Shader.Id, "surfacesLayer")];
        Assert.Equal([0f, 0.02f, -0.25f, 0f], new[] { layers[0 * 4 + 2], layers[1 * 4 + 2], layers[2 * 4 + 2], layers[3 * 4 + 2] });   // z
    }

    [Fact]
    public void A_world_texture_carries_distortion_and_fresnel_for_every_handle_with_the_same_checks()
    {
        var w = new World();
        var t = w.Textures.Create(4, 4);
        Assert.Equal(0.02f, t.Distortion);
        Assert.Null(t.Fresnel);
        t.Distortion = 0.1f;
        t.Fresnel = (2, 1.5f);
        var other = t.Share();
        Assert.Equal(0.1f, other.Distortion);
        Assert.Equal((1f, 1.5f), other.Fresnel);
        Assert.Throws<ArgumentOutOfRangeException>(() => t.Distortion = float.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => t.Fresnel = (0.5f, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => t.Fresnel = (0.5f, float.NaN));
        Assert.Equal((1f, 1.5f), t.Fresnel);
        w.Dispose();
    }

    [Fact]
    public void Surfaces_whose_textures_differ_only_in_distortion_or_fresnel_do_not_merge()
    {
        var frames = new TextureFrames(4, 4, new Texture?[1]);
        frames.AddReference();
        var a = new WorldTexture(new TextureData(4, 4, TextureFlags.Color, "same.png", frames));
        var b = new WorldTexture(new TextureData(4, 4, TextureFlags.Color, "same.png", frames));
        Brush x = new(), y = new();
        x.SetTexture(a);
        y.SetTexture(b);
        Assert.True(x.DrawsLike(y));
        a.Fresnel = (0.1f, 2);
        Assert.False(x.DrawsLike(y));
        b.Fresnel = (0.1f, 2);
        Assert.True(x.DrawsLike(y));
        a.Distortion = 0.5f;
        Assert.False(x.DrawsLike(y));
        b.Distortion = 0.5f;
        Assert.True(x.DrawsLike(y));
    }

    [Fact]
    public void The_world_gives_each_layer_its_textures_distortion_and_fresnel()
    {
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["surfacesLayer"] = 8;
        fake.UniformArrayLengths["surfacesFresnel"] = 8;
        using var tf = new TestFrame(fake, 64, 64);
        var w = new World();
        w.SetDefaultViewport(0, 0, 64, 64);
        w.CreateCamera();
        var box = w.CreateCube();
        box.SetPosition(0, 0, 5);
        var reflection = w.Textures.Create(4, 4);
        var wobble = w.Textures.Create(4, 4);
        reflection.CoordSource = TextureCoordSource.Screen;
        reflection.Fresnel = (0.3f, 4);
        wobble.Role = TextureRole.Distortion;
        wobble.Distortion = 0.05f;
        box.SetTexture(reflection, 0, 0);
        box.SetTexture(wobble, 0, 1);
        w.Render(tf.Frame);
        var shader = fake.DrawCalls[^1].Shader.Id;
        Assert.Equal(0.05f, fake.Uniforms[(shader, "surfacesLayer")][4 + 2]);
        var fresnel = fake.Uniforms[(shader, "surfacesFresnel")];
        Assert.Equal([0.3f, 4f], fresnel[0..2]);
        Assert.Equal([0f, -1f], fresnel[4..6]);   // the distortion layer: off
        w.Dispose();
    }

    [Fact]
    public void Preparing_a_draw_with_distortion_and_fresnel_allocates_nothing_once_its_program_is_warm()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var texture = Texture.Create(1, 1);
        using var cube = CubeTexture.Create(2);
        var scene = new SceneSettings();
        var camera = new Camera();
        var projection = camera.GetProjection(100, 100);
        var m = new Material();
        m.Layers[0] = new TextureLayer { Texture = texture, CoordSource = TextureCoordSource.Screen, Fresnel = (0.1f, 5) };
        m.Layers[1] = new TextureLayer { Texture = texture, Role = TextureRole.Distortion };
        m.Layers[2] = new TextureLayer { Cube = cube, Fresnel = (0, 2) };
        var classic = ClassicShader.ForCurrentDevice();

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
