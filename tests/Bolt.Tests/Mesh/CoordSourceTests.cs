using System.Numerics;
using Bolt.Scene;

namespace Bolt.Tests.Mesh;

/// <summary>
/// Texture coordinate sources (<see cref="TextureCoordSource"/>) on the recording fake device: the values and the int
/// <see cref="TextureLayer.CoordSet"/> mapped onto them, which layers turn the surfaces piece on, what it is sent, and
/// that the scene layer keeps Blitz3D's reading of <c>TextureCoords</c> numbers while the enum reaches the new sources.
/// What the pictures look like is in <c>CoordSourceSmokeTests</c>.
/// </summary>
[Collection("GraphicsDevice")]
public class CoordSourceTests
{
    private static Vertex3D V(float x) => new() { Position = new Vector3(x, 0, 2), Normal = new Vector3(0, 0, -1) };

    private static readonly Vertex3D[] Three = [V(0), V(1), V(2)];
    private static readonly uint[] Triangle = [0u, 1u, 2u];

    private static void Draw(TestFrame tf, Bolt.Mesh mesh, Material material, SceneSettings? scene = null) =>
        tf.Frame.DrawMesh(mesh, material, Matrix4x4.Identity, new Camera(), scene ?? new SceneSettings());

    private static (string Vertex, string Fragment) SourcesOfLastDraw(FakeGpuDevice fake) =>
        fake.ShaderSources[fake.DrawCalls[^1].Shader.Id];

    [Fact]
    public void The_sources_have_Blitz3Ds_numbers_and_the_int_coordinate_set_maps_onto_them()
    {
        Assert.Equal([0, 1, 2, 3], Enum.GetValues<TextureCoordSource>().Select(s => (int)s));
        var layer = new TextureLayer();
        Assert.Equal(TextureCoordSource.Uv0, layer.CoordSource);
        Assert.Equal(0, layer.CoordSet);
        foreach (var source in Enum.GetValues<TextureCoordSource>())
        {
            layer.CoordSet = (int)source;
            Assert.Equal(source, layer.CoordSource);
            layer.CoordSource = source;
            Assert.Equal((int)source, layer.CoordSet);
        }
        foreach (int other in new[] { -1, 4, 5, 65536, int.MinValue })
        {
            layer.CoordSet = other;   // drew the first set before: still does
            Assert.Equal(TextureCoordSource.Uv0, layer.CoordSource);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => layer.CoordSource = (TextureCoordSource)4);
        Assert.Throws<ArgumentOutOfRangeException>(() => layer.CoordSource = (TextureCoordSource)(-1));
    }

    [Fact]
    public void Vertex_coordinate_sets_compile_no_new_program_and_send_the_set_as_before()
    {
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["uLayerInfo"] = 8;
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        using var texture = Texture.Create(1, 1);
        var m = new Material();
        m.Layers[0] = new TextureLayer { Texture = texture, CoordSource = TextureCoordSource.Uv0 };
        m.Layers[1] = new TextureLayer { Texture = texture, CoordSource = TextureCoordSource.Uv1 };
        Draw(tf, mesh, new Material());   // the classic shader is made, with its two plain programs
        fake.Calls.Clear();
        Draw(tf, mesh, m);
        Draw(tf, mesh, m, new SceneSettings { Lighting = LightingMode.PerPixel });
        Assert.DoesNotContain("CreateShader", fake.Calls);
        Assert.DoesNotContain(fake.Calls, c => c.Contains("surfaces"));
        var info = fake.Uniforms[(fake.DrawCalls[^1].Shader.Id, "uLayerInfo")];
        Assert.Equal([0f, 1f], new[] { info[1], info[5] });   // y: the coordinate set
    }

    [Theory]
    [InlineData(TextureCoordSource.Screen)]
    [InlineData(TextureCoordSource.WorldTop)]
    public void A_screen_or_world_layer_brings_the_surfaces_program_lit_per_pixel_and_is_sent_its_source_and_the_target_size(
        TextureCoordSource source)
    {
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["surfacesLayer"] = 8;
        fake.UniformArrayLengths["uLayerInfo"] = 8;
        using var tf = new TestFrame(fake, 96, 48);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        using var texture = Texture.Create(1, 1);
        var m = new Material();
        m.Layers[0] = new TextureLayer { Texture = texture };
        m.Layers[2] = new TextureLayer { Texture = texture, CoordSource = source };
        Draw(tf, mesh, m, new SceneSettings { Lighting = LightingMode.PerVertex });
        var (vertex, fragment) = SourcesOfLastDraw(fake);
        Assert.Contains("#define PER_PIXEL 1", vertex);
        Assert.Contains("uniform vec2 surfacesTargetSize;", fragment);
        int shader = fake.DrawCalls[^1].Shader.Id;
        var layers = fake.Uniforms[(shader, "surfacesLayer")];
        Assert.Equal([0f, (float)source], new[] { layers[0 * 4 + 1], layers[1 * 4 + 1] });   // y, by place
        Assert.Equal([0f, 0f], new[] { layers[0], layers[4] });   // x: colour layers
        Assert.Equal([96f, 48f], fake.Uniforms[(shader, "surfacesTargetSize")]);
        var info = fake.Uniforms[(shader, "uLayerInfo")];
        Assert.Equal(0f, info[4 + 1]);   // the vertex set is not used: uLayerInfo keeps 0 or 1
    }

    [Fact]
    public void Sphere_mapped_cube_and_unused_layers_ignore_the_source()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        using var texture = Texture.Create(1, 1);
        using var cube = CubeTexture.Create(2);
        var m = new Material();
        m.Layers[0] = new TextureLayer { Texture = texture, SphereMap = true, CoordSource = TextureCoordSource.Screen };
        m.Layers[1] = new TextureLayer { Cube = cube, CoordSource = TextureCoordSource.WorldTop };
        m.Layers[2] = new TextureLayer { Texture = texture, Blend = LayerBlend.None, CoordSource = TextureCoordSource.Screen };
        Draw(tf, mesh, m);
        Assert.DoesNotContain("surfaces", SourcesOfLastDraw(fake).Fragment);
    }

    [Fact]
    public void A_world_texture_keeps_Blitz3Ds_reading_of_any_number_and_takes_the_new_sources_by_the_enum()
    {
        var w = new World();
        var t = w.Textures.Create(4, 4);
        Assert.Equal(TextureCoordSource.Uv0, t.CoordSource);
        // TextureCoords numbers: drawn by the lowest bit (gxscene.cpp tests TEX_COORDS2), kept as given.
        foreach (var (given, drawn) in new[] { (1, TextureCoordSource.Uv1), (2, TextureCoordSource.Uv0), (3, TextureCoordSource.Uv1),
                     (0, TextureCoordSource.Uv0), (-1, TextureCoordSource.Uv1), (65536, TextureCoordSource.Uv0) })
        {
            t.CoordSet = given;
            Assert.Equal(given, t.CoordSet);
            Assert.Equal(drawn, t.CoordSource);
        }
        foreach (var source in Enum.GetValues<TextureCoordSource>())
        {
            t.CoordSource = source;
            Assert.Equal(source, t.CoordSource);
            Assert.Equal((int)source, t.CoordSet);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => t.CoordSource = (TextureCoordSource)7);
        var other = t.Share();   // shared by every handle
        Assert.Equal(TextureCoordSource.WorldTop, other.CoordSource);
        w.Dispose();
    }

    [Fact]
    public void Surfaces_whose_textures_differ_only_in_source_do_not_merge_and_raw_numbers_merge_as_before()
    {
        var frames = new TextureFrames(4, 4, new Texture?[1]);
        frames.AddReference();
        var a = new WorldTexture(new TextureData(4, 4, TextureFlags.Color, "same.png", frames));
        var b = new WorldTexture(new TextureData(4, 4, TextureFlags.Color, "same.png", frames));
        Brush x = new(), y = new();
        x.SetTexture(a);
        y.SetTexture(b);
        Assert.True(x.DrawsLike(y));
        a.CoordSet = 2;   // Blitz3D's render state holds the number: no merge, as before
        Assert.False(x.DrawsLike(y));
        b.CoordSource = TextureCoordSource.Screen;   // the same number, drawn differently: still no merge
        Assert.False(x.DrawsLike(y));
        a.CoordSource = TextureCoordSource.Screen;
        Assert.True(x.DrawsLike(y));
    }

    [Fact]
    public void The_world_gives_each_layer_its_textures_source()
    {
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["surfacesLayer"] = 8;
        fake.UniformArrayLengths["uLayerInfo"] = 8;
        using var tf = new TestFrame(fake, 64, 64);
        var w = new World();
        w.SetDefaultViewport(0, 0, 64, 64);
        w.CreateCamera();
        var box = w.CreateCube();
        box.SetPosition(0, 0, 5);
        var screen = w.Textures.Create(4, 4);
        var top = w.Textures.Create(4, 4);
        var second = w.Textures.Create(4, 4);
        screen.CoordSource = TextureCoordSource.Screen;
        top.CoordSource = TextureCoordSource.WorldTop;
        second.CoordSet = 3;   // a number: the second vertex set, as Blitz3D draws it
        box.SetTexture(screen, 0, 0);
        box.SetTexture(top, 0, 1);
        box.SetTexture(second, 0, 2);
        w.Render(tf.Frame);
        var shader = fake.DrawCalls[^1].Shader.Id;
        var layers = fake.Uniforms[(shader, "surfacesLayer")];
        Assert.Equal([2f, 3f, 0f], new[] { layers[1], layers[5], layers[9] });
        Assert.Equal(1f, fake.Uniforms[(shader, "uLayerInfo")][9]);
        w.Dispose();
    }

    [Fact]
    public void Preparing_a_draw_with_screen_and_world_layers_allocates_nothing_once_its_program_is_warm()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var texture = Texture.Create(1, 1);
        var scene = new SceneSettings();
        var camera = new Camera();
        var projection = camera.GetProjection(100, 100);
        var m = new Material();
        m.Layers[0] = new TextureLayer { Texture = texture, CoordSource = TextureCoordSource.Screen };
        m.Layers[1] = new TextureLayer { Texture = texture, CoordSource = TextureCoordSource.WorldTop };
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
