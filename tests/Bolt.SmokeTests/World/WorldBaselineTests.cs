using System.Numerics;
using Bolt.World;

namespace Bolt.SmokeTests.World;

/// <summary>
/// Eight world-layer scenes drawn into a 256x192 render target, per vertex and per pixel, and compared with the
/// pictures in <c>World/Baselines</c> (<see cref="PictureBaseline"/>; recorded on the owner's machine, see
/// docs/testing.md). No scene depends on time. Opens a window on screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class WorldBaselineTests(GpuFixture fixture)
{
    private const int Width = 256, Height = 192;

    private static void Gpu(Action test) => GpuThread.Run(test);

    public static TheoryData<string, LightingMode> Scenes()
    {
        var data = new TheoryData<string, LightingMode>();
        foreach (var scene in new[] { "lights", "effects", "blends", "layers", "fog", "wireframe", "ordering", "viewports" })
            foreach (var mode in new[] { LightingMode.PerVertex, LightingMode.PerPixel })
                data.Add(scene, mode);
        return data;
    }

    [Theory]
    [MemberData(nameof(Scenes))]
    public void The_scene_looks_as_recorded(string scene, LightingMode mode) => Gpu(() =>
    {
        using var w = new Bolt.World.World { Lighting = mode };
        var textures = new List<WorldTexture>();
        Build(scene, w, textures);
        using var rt = RenderTarget.Create(Width, Height, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        w.Render(f);
        var pixels = new Color[Width * Height];
        f.ReadPixels(0, 0, Width, Height, pixels);
        foreach (var t in textures) t.Free();
        PictureBaseline.Check($"{scene}-{(mode == LightingMode.PerVertex ? "per-vertex" : "per-pixel")}", pixels, Width, Height);
    });

    private static void Build(string scene, Bolt.World.World w, List<WorldTexture> textures)
    {
        switch (scene)
        {
            case "lights": Lights(w); break;
            case "effects": Effects(w); break;
            case "blends": Blends(w, textures); break;
            case "layers": Layers(w, textures); break;
            case "fog": Fog(w); break;
            case "wireframe": Wireframe(w); break;
            case "ordering": Ordering(w); break;
            case "viewports": Viewports(w); break;
            default: throw new ArgumentException(scene);
        }
    }

    /// <summary>A camera at (0, 2, -6) looking at the origin, clearing to a dark blue.</summary>
    private static CameraEntity Camera(Bolt.World.World w)
    {
        var cam = w.CreateCamera();
        cam.SetPosition(0, 2, -6);
        cam.PointAt(Vector3.Zero);
        cam.SetClearColor(new Color(20, 24, 40));
        return cam;
    }

    private static Model Floor(Bolt.World.World w, Color color)
    {
        var floor = w.CreateCube();
        floor.SetScale(4, 0.1f, 4);
        floor.SetPosition(0, -1.1f, 0);
        floor.SetColor(color);
        return floor;
    }

    private static Model Shape(Model m, float x, float y, float z, Color color, float scale = 0.8f)
    {
        m.SetPosition(x, y, z);
        m.SetScale(scale, scale, scale);
        m.SetColor(color);
        return m;
    }

    private static WorldTexture Texture(List<WorldTexture> textures, int size, Func<int, int, Color> pixel, int flags = 0)
    {
        var t = WorldTexture.Create(size, size, flags);
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = pixel(x, y);
        t.GetFrame()!.SetPixels(0, 0, size, size, pixels);
        textures.Add(t);
        return t;
    }

    private static WorldTexture Checker(List<WorldTexture> textures) =>
        Texture(textures, 32, (x, y) => (x / 8 + y / 8) % 2 == 0 ? new Color(230, 230, 230) : new Color(60, 90, 160));

    /// <summary>The three light kinds on a floor, a sphere and a cube: a warm directional light from the upper left,
    /// a blue point light in front, a green spot light shining straight down on the cube.</summary>
    private static void Lights(Bolt.World.World w)
    {
        Camera(w);
        w.SetAmbient(new Color(30, 30, 30));
        Floor(w, new Color(200, 200, 200));
        Shape(w.CreateSphere(24), -1.2f, 0, 0, new Color(220, 220, 220));
        var cube = Shape(w.CreateCube(), 1.3f, -0.2f, 0, new Color(220, 220, 220), 0.7f);
        cube.SetRotation(0, 30, 0);

        var sun = w.CreateLight(LightKind.Directional);
        sun.SetRotation(40, -40, 0);
        sun.SetColor(new Color(200, 150, 100));
        var point = w.CreateLight(LightKind.Point);
        point.SetPosition(-0.5f, 0.3f, -1.5f);
        point.SetColor(new Color(60, 100, 255));
        point.Range = 1.5f;
        var spot = w.CreateLight(LightKind.Spot);
        spot.SetPosition(1.3f, 2.5f, 0);
        spot.SetRotation(90, 0, 0);
        spot.SetConeAngles(20, 50);
        spot.SetColor(new Color(80, 255, 80));
        spot.Range = 3;
    }

    /// <summary>Five spheres and a cylinder under one light: shiny, full bright, flat shaded, vertex coloured, an open
    /// two-sided cylinder seen from above (its inside shows), and a plain one-sided open cylinder beside it.</summary>
    private static void Effects(Bolt.World.World w)
    {
        var cam = Camera(w);
        cam.SetPosition(0, 1.5f, -7);
        cam.PointAt(new Vector3(0, 0, 0));
        w.SetAmbient(new Color(40, 40, 40));
        var sun = w.CreateLight();
        sun.SetRotation(30, -30, 0);

        Shape(w.CreateSphere(16), -3, 0.9f, 0, new Color(200, 60, 60)).Shininess = 1;
        Shape(w.CreateSphere(16), -1, 0.9f, 0, new Color(60, 200, 60)).Effects = MaterialEffects.FullBright;
        Shape(w.CreateSphere(16), 1, 0.9f, 0, new Color(60, 60, 200)).Effects = MaterialEffects.FlatShaded;
        var coloured = Shape(w.CreateSphere(16), 3, 0.9f, 0, Color.White);
        coloured.Effects = MaterialEffects.VertexColor;
        var s = coloured.Surfaces[0];
        for (int i = 0; i < s.VertexCount; i++)
        {
            var p = s.GetCoords(i);
            s.SetColor(i, (p.X + 1) * 127, (p.Y + 1) * 127, (p.Z + 1) * 127);
        }
        var twoSided = Shape(w.CreateCylinder(16, solid: false), -1.5f, -1, 0, new Color(230, 180, 60));
        twoSided.Effects = MaterialEffects.TwoSided;
        twoSided.SetRotation(-60, 0, 0);
        var oneSided = Shape(w.CreateCylinder(16, solid: false), 1.5f, -1, 0, new Color(230, 180, 60));
        oneSided.SetRotation(-60, 0, 0);
    }

    /// <summary>Over a checkered wall: a red cube at alpha 0.5, a yellow cube multiplied, a blue cube added, and a
    /// white sphere at alpha 0.5 behind the red cube.</summary>
    private static void Blends(Bolt.World.World w, List<WorldTexture> textures)
    {
        var cam = Camera(w);
        cam.SetPosition(0, 0, -6);
        cam.SetRotation(0, 0, 0);
        w.SetAmbient(new Color(80, 80, 80));
        var sun = w.CreateLight();
        sun.SetRotation(20, -20, 0);

        var wall = w.CreateCube();
        wall.SetScale(5, 4, 0.1f);
        wall.SetPosition(0, 0, 3);
        wall.SetTexture(Checker(textures));
        wall.Effects = MaterialEffects.FullBright;

        Shape(w.CreateSphere(16), -2, 0.3f, 1.5f, Color.White).Alpha = 0.5f;
        Shape(w.CreateCube(), -1.8f, 0, 0, new Color(255, 40, 40), 0.7f).Alpha = 0.5f;
        Shape(w.CreateCube(), 0, 0, 0, new Color(255, 230, 60), 0.7f).Blend = MaterialBlend.Multiply;
        Shape(w.CreateCube(), 1.8f, 0, 0, new Color(40, 60, 255), 0.7f).Blend = MaterialBlend.Add;
        foreach (var m in w.Entities.OfType<Model>().Skip(1)) m.Turn(20, 30, 0);
    }

    /// <summary>Texture layers: a checkered cube; a cube with a gradient added over the checker in layer 1; a sphere
    /// with a masked texture (rings with holes); a cube with the checker scaled and turned; a sphere-mapped sphere.</summary>
    private static void Layers(Bolt.World.World w, List<WorldTexture> textures)
    {
        var cam = Camera(w);
        cam.SetPosition(0, 1, -6.5f);
        cam.PointAt(new Vector3(0, 0, 0));
        w.SetAmbient(new Color(70, 70, 70));
        var sun = w.CreateLight();
        sun.SetRotation(30, -30, 0);

        var checker = Checker(textures);
        var gradient = Texture(textures, 32, (x, y) => new Color((byte)(x * 8), 0, (byte)(255 - y * 8)));
        gradient.Blend = LayerBlend.Add;
        var masked = Texture(textures, 32, (x, y) =>
        {
            int r = (int)MathF.Sqrt((x - 16) * (x - 16) + (y - 16) * (y - 16));
            return r / 4 % 2 == 0 ? new Color(255, 200, 40) : new Color(0, 0, 0, 0);
        }, WorldTexture.FlagColor | WorldTexture.FlagMasked);
        var turned = Texture(textures, 32, (x, y) => (x / 8 + y / 8) % 2 == 0 ? new Color(250, 250, 250) : new Color(160, 40, 40));
        turned.Scale = new Vector2(0.5f, 0.5f);
        turned.RotationDegrees = 30;
        var shiny = Texture(textures, 32, (x, y) => new Color((byte)(x * 8), (byte)(y * 8), 200),
            WorldTexture.FlagColor | WorldTexture.FlagSphereMap);

        Shape(w.CreateCube(), -2.4f, 0.9f, 0, Color.White, 0.6f).SetTexture(checker);
        var twoLayers = Shape(w.CreateCube(), 0, 0.9f, 0, Color.White, 0.6f);
        twoLayers.SetTexture(checker, layer: 0);
        twoLayers.SetTexture(gradient, layer: 1);
        var rings = Shape(w.CreateSphere(16), 2.4f, 0.9f, 0, Color.White, 0.7f);
        rings.SetTexture(masked);
        rings.Effects = MaterialEffects.TwoSided;
        Shape(w.CreateCube(), -1.2f, -0.9f, 0, Color.White, 0.6f).SetTexture(turned);
        Shape(w.CreateSphere(16), 1.2f, -0.9f, 0, Color.White, 0.7f).SetTexture(shiny);
        foreach (var m in w.Entities.OfType<Model>()) if (m.Surfaces.Count > 0) m.Turn(15, 25, 0);
    }

    /// <summary>Linear fog from 4 to 20: a diagonal row of cubes going away into it, and a sphere far away on the left with NoFog.</summary>
    private static void Fog(Bolt.World.World w)
    {
        var cam = Camera(w);
        cam.SetPosition(0, 1, -4);
        cam.SetRotation(5, 0, 0);
        cam.FogMode = FogMode.Linear;
        cam.FogNear = 4;
        cam.FogFar = 20;
        cam.SetFogColor(new Color(120, 130, 160));
        cam.SetClearColor(new Color(120, 130, 160));
        w.SetAmbient(new Color(60, 60, 60));
        var sun = w.CreateLight();
        sun.SetRotation(30, -30, 0);
        for (int i = 0; i < 6; i++)
        {
            var c = Shape(w.CreateCube(), -2.5f + i * 1.3f, 0, i * 2.5f, new Color(220, 80, 40), 0.7f);
            c.Turn(0, 30, 0);
        }
        Shape(w.CreateSphere(16), -2, 0.5f, 11, new Color(60, 220, 120), 1).Effects = MaterialEffects.NoFog;
    }

    /// <summary>World.Wireframe: a lit sphere, a turned cube and a cone drawn as edges.</summary>
    private static void Wireframe(Bolt.World.World w)
    {
        Camera(w);
        w.Wireframe = true;
        w.SetAmbient(new Color(60, 60, 60));
        var sun = w.CreateLight();
        sun.SetRotation(30, -30, 0);
        Shape(w.CreateSphere(12), -1.8f, 0, 0, new Color(240, 240, 120));
        Shape(w.CreateCube(), 0, 0, 0, new Color(120, 240, 240), 0.7f).Turn(20, 30, 0);
        Shape(w.CreateCone(12), 1.8f, 0, 0, new Color(240, 120, 240));
    }

    /// <summary>Entity order: a red cube with order 1 in front is drawn first and covered by the big unordered green
    /// cube behind it; a blue cube with order -1 far behind is drawn last, over everything; two overlapping
    /// transparent spheres are drawn far to near.</summary>
    private static void Ordering(Bolt.World.World w)
    {
        var cam = Camera(w);
        cam.SetPosition(0, 0, -6);
        cam.SetRotation(0, 0, 0);
        w.SetAmbient(new Color(255, 255, 255));
        Shape(w.CreateCube(), -1.5f, 0, -1, new Color(230, 40, 40), 0.6f).Order = 1;
        Shape(w.CreateCube(), -1, 0, 2, new Color(40, 200, 40), 1.5f);
        Shape(w.CreateCube(), -0.3f, 0.6f, 8, new Color(40, 60, 230), 0.8f).Order = -1;
        var near = Shape(w.CreateSphere(16), 1.6f, -0.2f, -0.5f, new Color(255, 200, 0), 0.8f);
        near.Alpha = 0.6f;
        var far = Shape(w.CreateSphere(16), 2.2f, 0.4f, 1, new Color(0, 200, 255), 1);
        far.Alpha = 0.6f;
    }

    /// <summary>Three cameras on one scene: the left half (dark red) from the front, the right half (dark blue) from
    /// the side, and a small orthographic camera at the top right that keeps the colour below it (no clear) and
    /// clears depth.</summary>
    private static void Viewports(Bolt.World.World w)
    {
        w.SetAmbient(new Color(50, 50, 50));
        var sun = w.CreateLight();
        sun.SetRotation(30, -30, 0);
        Floor(w, new Color(160, 160, 160));
        Shape(w.CreateCube(), -0.8f, -0.3f, 0, new Color(220, 80, 60), 0.6f).Turn(0, 30, 0);
        Shape(w.CreateSphere(16), 0.8f, -0.2f, 0.5f, new Color(80, 160, 230), 0.7f);
        Shape(w.CreateCone(16), 0, -0.3f, -1, new Color(230, 200, 60), 0.6f);

        var left = Camera(w);
        left.SetViewport(0, 0, Width / 2, Height);
        left.SetClearColor(new Color(60, 20, 20));
        var right = w.CreateCamera();
        right.SetViewport(Width / 2, 0, Width / 2, Height);
        right.SetClearColor(new Color(20, 20, 60));
        right.SetPosition(6, 2, 0);
        right.PointAt(Vector3.Zero);
        var top = w.CreateCamera();
        top.SetViewport(Width - 80, 8, 72, 54);
        top.ProjectionMode = CameraProjection.Orthographic;
        top.Zoom = 0.1f;
        top.ClearColorEnabled = false;
        top.SetPosition(0, 10, 0);
        top.SetRotation(90, 0, 0);
    }
}
