using System.Numerics;
using Bolt.Scene;

namespace Bolt.SmokeTests;

/// <summary>
/// The material abilities BSP levels are drawn with (<see cref="Material.Ambient"/>,
/// <see cref="MaterialEffects.NoDirectionalLights"/>, <see cref="MaterialEffects.VertexGlow"/>) on the real GPU: a
/// small white quad facing the camera, drawn into a 64x64 render target, its centre pixel read back, lit per vertex and
/// per pixel. The quad is small and far, so a point or spot light on its normal reaches its corners as its centre.
/// Opens a window on screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class MaterialAbilitiesSmokeTests(GpuFixture fixture)
{
    private const int Size = 64;
    private const float Half = 0.05f, Distance = 4, LightRange = 2;

    private Window w => fixture.Window;

    private static void Gpu(Action test) => GpuThread.Run(test);

    private static void Near(Color expected, Color actual, int tolerance, string what) =>
        Assert.True(Math.Abs(expected.R - actual.R) <= tolerance && Math.Abs(expected.G - actual.G) <= tolerance
            && Math.Abs(expected.B - actual.B) <= tolerance, $"Expected {expected} but read {actual} ({what}).");

    private static readonly Vector3 Toward = new(0, 0, -1);

    private static Bolt.Mesh Quad(Color color)
    {
        Vertex3D V(float x, float y) => new() { Position = new Vector3(x, y, Distance), Normal = Toward, Color = color };
        return Bolt.Mesh.Create([V(-Half, Half), V(Half, Half), V(Half, -Half), V(-Half, -Half)], [0u, 1u, 2u, 2u, 3u, 0u]);
    }

    private static Camera Filling() => new() { Zoom = 1.25f * Distance / Half, Near = 0.05f, Far = 100 };

    private Color Render(Bolt.Mesh mesh, Material material, SceneSettings scene)
    {
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        f.DrawMesh(mesh, material, Matrix4x4.Identity, Filling(), scene);
        var pixels = new Color[Size * Size];
        f.ReadPixels(0, 0, Size, Size, pixels);
        return pixels[Size / 2 * Size + Size / 2];
    }

    /// <summary>Scene ambient 0.5, with the given lights.</summary>
    private static SceneSettings Scene(LightingMode lighting, params Light[] lights)
    {
        var scene = new SceneSettings { Lighting = lighting, AmbientRgb = new Vector3(0.5f) };
        scene.Lights.AddRange(lights);
        return scene;
    }

    private static Light Sun() => new() { Kind = LightKind.Directional, Rgb = Vector3.One, Direction = Vector3.UnitZ };

    /// <summary>A light of colour (0, 0.5, 0) on the quad's normal at its range from it: range over distance is 1.</summary>
    private static Light OnTheNormal(LightKind kind) => new()
    {
        Kind = kind, Rgb = new Vector3(0, 0.5f, 0), Range = LightRange, Position = new Vector3(0, 0, Distance - LightRange),
        Direction = Vector3.UnitZ, InnerConeDegrees = 60, OuterConeDegrees = 90,
    };

    private static readonly Vector3 LevelAmbient = new(0.2f, 0, 0);

    [Theory]
    [InlineData(LightingMode.PerVertex)]
    [InlineData(LightingMode.PerPixel)]
    public void A_plain_material_is_lit_by_the_scenes_ambient_and_the_directional_light(LightingMode lighting) => Gpu(() => {
        using var quad = Quad(Color.White);
        Near(new Color(255, 255, 255), Render(quad, new Material(), Scene(lighting, Sun())), 1, "0.5 + 1, clamped");
    });

    [Theory]
    [InlineData(LightingMode.PerVertex)]
    [InlineData(LightingMode.PerPixel)]
    public void Own_ambient_without_directional_lights_ignores_the_scenes_ambient_and_the_sun(LightingMode lighting) => Gpu(() => {
        using var quad = Quad(Color.White);
        var m = new Material { Ambient = LevelAmbient, Effects = MaterialEffects.NoDirectionalLights };
        Near(new Color(51, 0, 0), Render(quad, m, Scene(lighting, Sun())), 1, "own ambient only");
    });

    [Theory]
    [InlineData(LightingMode.PerVertex, LightKind.Point)]
    [InlineData(LightingMode.PerPixel, LightKind.Point)]
    [InlineData(LightingMode.PerVertex, LightKind.Spot)]
    [InlineData(LightingMode.PerPixel, LightKind.Spot)]
    public void Point_and_spot_lights_still_light_a_surface_without_directional_lights(LightingMode lighting, LightKind kind) => Gpu(() => {
        using var quad = Quad(Color.White);
        var m = new Material { Ambient = LevelAmbient, Effects = MaterialEffects.NoDirectionalLights };
        Near(new Color(51, 128, 0), Render(quad, m, Scene(lighting, Sun(), OnTheNormal(kind))), 2, $"own ambient and the {kind} light");
    });

    [Theory]
    [InlineData(LightingMode.PerVertex, MaterialEffects.None)]
    [InlineData(LightingMode.PerPixel, MaterialEffects.None)]
    [InlineData(LightingMode.PerVertex, MaterialEffects.FlatShaded)]
    [InlineData(LightingMode.PerPixel, MaterialEffects.FlatShaded)]
    public void Vertex_glow_adds_the_vertex_colour_to_the_lit_colour(LightingMode lighting, MaterialEffects other) => Gpu(() => {
        using var quad = Quad(new Color(0, 0, 100));
        var m = new Material { Ambient = LevelAmbient, Effects = other | MaterialEffects.VertexGlow };
        Near(new Color(51, 0, 100), Render(quad, m, Scene(lighting)), 1, "white material");
        m.Rgb = new Vector3(0.5f);
        Near(new Color(26, 0, 100), Render(quad, m, Scene(lighting)), 1, "material 0.5: the colour stays the material's");
    });

    [Theory]
    [InlineData(LightingMode.PerVertex)]
    [InlineData(LightingMode.PerPixel)]
    public void Vertex_glow_on_a_full_bright_surface_is_still_added(LightingMode lighting) => Gpu(() => {
        using var quad = Quad(new Color(0, 0, 100));
        var m = new Material { Rgb = new Vector3(0.2f, 0, 0), Effects = MaterialEffects.FullBright | MaterialEffects.VertexGlow };
        Near(new Color(51, 0, 100), Render(quad, m, Scene(lighting, Sun())), 1, "ambient white, no lights, glow added");
    });

    /// <summary>A level's draw source: a model's surface as ever, then the level's own ambient and effects.</summary>
    private sealed class LevelLikeSource : IDrawSource
    {
        public Bolt.Mesh GetMesh(in DrawItem item, out int triangles) => SurfaceDrawSource.Instance.GetMesh(item, out triangles);

        public void Combine(in DrawItem item, CombinedBrush into)
        {
            SurfaceDrawSource.Instance.Combine(item, into);
            into.Ambient = LevelAmbient;
            into.Effects |= MaterialEffects.NoDirectionalLights | MaterialEffects.VertexGlow;
        }
    }

    [Fact]
    public void Combined_brush_ambient_does_not_leak() => Gpu(() => {
        var world = new World();
        try
        {
            var cube = world.CreateCube();
            cube.SetPosition(0, 0, 5);
            var renderer = world.EnsureRenderer();
            var plain = new DrawItem(cube, SurfaceDrawSource.Instance, cube.Surfaces[0], DepthMode.TestAndWrite, false, 1,
                MaterialBlend.Replace, cube.WorldMatrix);
            var level = plain with { Source = new LevelLikeSource() };
            var camera = new Camera { Near = 0.05f, Far = 100 };
            var scene = new SceneSettings { AmbientRgb = new Vector3(0.3f) };

            Color Draw(params DrawItem[] items)
            {
                using var rt = RenderTarget.Create(Size, Size, depth: true);
                using var f = w.BeginFrame(Color.Black);
                f.SetTarget(rt);
                foreach (var item in items)
                {
                    f.Clear(Color.Black);
                    renderer.DrawItem(f, item, camera, scene);
                }
                var pixels = new Color[Size * Size];
                f.ReadPixels(0, 0, Size, Size, pixels);
                return pixels[Size / 2 * Size + Size / 2];
            }

            var alone = Draw(plain);
            Near(new Color(77, 77, 77), alone, 1, "the cube alone, scene ambient 0.3");
            Assert.NotEqual(alone, Draw(level));
            Assert.Equal(alone, Draw(level, plain));
        }
        finally
        {
            world.Dispose();
        }
    });
}
