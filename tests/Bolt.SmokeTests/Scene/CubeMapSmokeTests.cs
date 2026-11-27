using System.Numerics;
using Bolt.Scene;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// Cube maps in the world layer on the real GPU: <see cref="World.RenderCubeMap(Frame, WorldTexture, Vector3, CameraEntity, Entity?)"/>
/// draws the surroundings into a cube texture that a sphere then reflects, and a loaded six-in-a-row image gives each
/// square to the face Blitz3D gives it, the right way round. Opens a window on screen (the shared one of the "Gpu"
/// collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class CubeMapSmokeTests(GpuFixture fixture)
{
    private const int Width = 160, Height = 120;

    private static readonly Color Red = new(255, 0, 0), Green = new(0, 255, 0), Blue = new(0, 0, 96);

    private static void Near(Color expected, Color actual, string what, int tolerance = 40)
    {
        bool near = Math.Abs(expected.R - actual.R) <= tolerance && Math.Abs(expected.G - actual.G) <= tolerance
            && Math.Abs(expected.B - actual.B) <= tolerance;
        Assert.True(near, $"Expected about {expected} but read {actual} {what}.");
    }

    private static Model Wall(World w, Color color, float x)
    {
        var m = w.CreateCube();
        m.Color = color;
        m.Effects = MaterialEffects.FullBright;
        m.SetScale(0.1f, 3, 3);
        m.SetPosition(x, 0, 0);
        return m;
    }

    /// <summary>A white, full-bright sphere of radius 1.5 at the origin between a red wall at x = -3 and a green wall
    /// at x = +3, a camera at z = -3 clearing to dark blue, and a 64-pixel cube map on the sphere (reflection,
    /// multiply).</summary>
    private static (World World, CameraEntity Camera, Model Sphere, WorldTexture Cube) ReflectiveScene(LightingMode mode)
    {
        var w = new World { Lighting = mode };
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.SetPosition(0, 0, -3);
        cam.ClearColor = Blue;
        Wall(w, Red, -3);
        Wall(w, Green, 3);
        var sphere = w.CreateSphere(32);
        sphere.SetScale(1.5f, 1.5f, 1.5f);
        sphere.Effects = MaterialEffects.FullBright;
        var cube = WorldTexture.Create(64, 64, TextureFlags.Color | TextureFlags.CubeMap);
        sphere.SetTexture(cube);
        return (w, cam, sphere, cube);
    }

    public static TheoryData<LightingMode> Modes() => new(LightingMode.PerVertex, LightingMode.PerPixel);

    [Theory]
    [MemberData(nameof(Modes))]
    public void A_sphere_reflects_the_red_wall_on_its_left_and_the_green_wall_on_its_right(LightingMode mode) => GpuThread.Run(() =>
    {
        var (w, cam, sphere, cube) = ReflectiveScene(mode);
        using var _w = w;
        using var rt = RenderTarget.Create(Width, Height, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        w.RenderCubeMap(f, cube, sphere.GetPosition(global: true), cam, hide: sphere);
        Assert.Same(rt, f.Target);
        f.Clear(Color.Black);
        w.Render(f);
        var pixels = new Color[Width * Height];
        f.ReadPixels(0, 0, Width, Height, pixels);

        // The sphere covers about 46 pixels either side of the centre (80, 60).
        Color At(int x, int y) => pixels[y * Width + x];
        Near(Red, At(80 - 36, 60), "on the sphere's left");
        Near(Green, At(80 + 36, 60), "on the sphere's right");
        Near(Blue, At(80, 60), "in the middle (it reflects what is behind the camera: nothing)");

        // The faces themselves: the walls straight to each side, nothing ahead
        Near(Red, cube.GetFacePixels(0, CubeFace.Left)[32 * 64 + 32], "in the middle of the Left face", 2);
        Near(Green, cube.GetFacePixels(0, CubeFace.Right)[32 * 64 + 32], "in the middle of the Right face", 2);
        Near(Blue, cube.GetFacePixels(0, CubeFace.Forward)[32 * 64 + 32], "in the middle of the Forward face", 2);

        cube.Free();
        PictureBaseline.Check($"cubemap-{(mode == LightingMode.PerVertex ? "per-vertex" : "per-pixel")}", pixels, Width, Height);
    });

    [Fact]
    public void The_hidden_entity_and_its_children_are_not_drawn_into_the_cube_map() => GpuThread.Run(() =>
    {
        var (w, cam, sphere, cube) = ReflectiveScene(LightingMode.PerVertex);
        using var _w = w;
        var marker = w.CreateCube(sphere);   // a white block between the sphere and the green wall, child of the sphere
        marker.Effects = MaterialEffects.FullBright;
        marker.SetPosition(1.2f, 0, 0, global: true);
        marker.SetScale(0.1f, 0.1f, 0.1f, global: true);
        using var f = fixture.Window.BeginFrame(Color.Black);

        w.RenderCubeMap(f, cube, Vector3.Zero, cam);   // the sphere samples the cube, so it is left out anyway
        Near(Color.White, cube.GetFacePixels(0, CubeFace.Right)[32 * 64 + 32], "with the child drawn", 2);
        w.RenderCubeMap(f, cube, Vector3.Zero, cam, hide: sphere);
        Near(Green, cube.GetFacePixels(0, CubeFace.Right)[32 * 64 + 32], "with the sphere's subtree hidden", 2);
        Assert.False(sphere.Hidden);
        cube.Free();
    });

    [Fact]
    public void The_simple_overload_clears_to_black_and_sees_up_to_1000() => GpuThread.Run(() =>
    {
        var (w, _, sphere, cube) = ReflectiveScene(LightingMode.PerVertex);
        using var _w = w;
        var far = Wall(w, Red, 0);
        far.SetPosition(0, 0, 900);
        far.SetScale(400, 400, 1);
        using var f = fixture.Window.BeginFrame(Color.Black);
        w.RenderCubeMap(f, cube, Vector3.Zero, hide: sphere);
        Near(Red, cube.GetFacePixels(0, CubeFace.Forward)[32 * 64 + 32], "ahead, 900 away", 2);
        Near(Color.Black, cube.GetFacePixels(0, CubeFace.Backward)[32 * 64 + 32], "behind", 2);
        far.SetPosition(0, 0, 1100);
        w.RenderCubeMap(f, cube, Vector3.Zero, hide: sphere);
        Near(Color.Black, cube.GetFacePixels(0, CubeFace.Forward)[32 * 64 + 32], "ahead, 1100 away", 2);
        cube.Free();
    });

    /// <summary>The Up, Down and Backward faces of a <see cref="World.RenderCubeMap(Frame, WorldTexture, Vector3, Entity?)"/>
    /// result are the right way round (no roll or mirror): a yellow square above the centre at +X -Z, a magenta one below
    /// at +X -Z and a cyan one behind at +X +Y land in the quadrants the face table gives, read back through
    /// <see cref="WorldTexture.GetFacePixels"/> in the same frame as the drawing (still pending on the GPU), and a sphere
    /// looked up by its normal shows each where its normal points at it and black at the mirrored place.</summary>
    [Fact]
    public void The_up_down_and_backward_faces_are_the_right_way_round_and_read_back_in_the_same_frame() => GpuThread.Run(() =>
    {
        using var w = new World();
        w.SetDefaultViewport(0, 0, Width, Height);
        Color yellow = new(255, 255, 0), magenta = new(255, 0, 255), cyan = new(0, 255, 255);
        Model Block(Color color, float x, float y, float z, float sx, float sy, float sz)
        {
            var m = w.CreateCube();
            m.Color = color;
            m.Effects = MaterialEffects.FullBright;
            m.SetScale(sx, sy, sz);
            m.SetPosition(x, y, z);
            return m;
        }
        Model[] markers = [Block(yellow, 1, 3, -1, 1, 0.1f, 1), Block(magenta, 1, -3, -1, 1, 0.1f, 1), Block(cyan, 1, 1, -3, 1, 1, 0.1f)];
        var cam = w.CreateCamera();
        cam.SetPosition(0, 0, -10);
        cam.Projection = CameraProjection.Orthographic;
        cam.Zoom = 0.5f;                                    // 40 pixels a unit
        var sphere = w.CreateSphere(48);
        sphere.SetScale(1.2f, 1.2f, 1.2f);                  // 48 pixels from the middle to the edge
        sphere.Effects = MaterialEffects.FullBright;
        var cube = WorldTexture.Create(64, 64, TextureFlags.Color | TextureFlags.CubeMap);
        cube.CubeMode = CubeMode.Normal;
        sphere.SetTexture(cube);

        using var rt = RenderTarget.Create(Width, Height, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        w.RenderCubeMap(f, cube, Vector3.Zero);   // the sphere samples the cube: left out
        Color Face(CubeFace face, int x, int y) => cube.GetFacePixels(0, face)[y * 64 + x];
        // Up: picture up -Z, right +X; Down: up +Z, right +X; Backward: up +Y, right -X
        Near(yellow, Face(CubeFace.Up, 48, 16), "in Up's top right", 2);
        Near(Color.Black, Face(CubeFace.Up, 16, 16), "in Up's top left", 2);
        Near(Color.Black, Face(CubeFace.Up, 48, 48), "in Up's bottom right", 2);
        Near(magenta, Face(CubeFace.Down, 48, 48), "in Down's bottom right", 2);
        Near(Color.Black, Face(CubeFace.Down, 48, 16), "in Down's top right", 2);
        Near(Color.Black, Face(CubeFace.Down, 16, 48), "in Down's bottom left", 2);
        Near(cyan, Face(CubeFace.Backward, 16, 16), "in Backward's top left", 2);
        Near(Color.Black, Face(CubeFace.Backward, 48, 16), "in Backward's top right", 2);
        Near(Color.Black, Face(CubeFace.Backward, 16, 48), "in Backward's bottom left", 2);

        foreach (var m in markers) m.Hidden = true;   // the behind marker would cover the sphere
        f.Clear(Color.Black);
        w.Render(f);
        var pixels = new Color[Width * Height];
        f.ReadPixels(0, 0, Width, Height, pixels);
        Color At(int x, int y) => pixels[y * Width + x];
        // the normal (±0.41, ±0.82, -0.41) is 20 pixels across and 39 up or down; (±0.41, 0.41, -0.82) 20 and 20
        Near(yellow, At(100, 21), "where the normal points up at +X -Z");
        Near(Color.Black, At(60, 21), "where it points up at -X -Z");
        Near(magenta, At(100, 99), "where the normal points down at +X -Z");
        Near(Color.Black, At(60, 99), "where it points down at -X -Z");
        Near(cyan, At(100, 40), "where the normal points back at +X +Y");
        Near(Color.Black, At(60, 40), "where it points back at -X +Y");
        cube.Free();
    });

    /// <summary>A six-in-a-row image (16-pixel squares, square k a colour of its own, square 3 in four coloured quarters)
    /// loaded as a cube map onto a sphere looked up by its normal, seen from z = -3 through an orthographic camera.</summary>
    [Fact]
    public void A_loaded_strip_gives_each_square_to_its_face_the_right_way_round() => GpuThread.Run(() =>
    {
        Color[] faceColour = [new(255, 0, 0), new(255, 255, 255), new(0, 255, 0), default, new(255, 0, 255), new(0, 255, 255)];
        Color[] quarters = [new(255, 128, 0), new(0, 0, 255), new(128, 0, 255), new(255, 255, 0)];   // TL TR BL BR
        const int s = 16;
        var image = new Color[6 * s * s];
        for (var y = 0; y < s; y++)
            for (var x = 0; x < 6 * s; x++)
            {
                int k = x / s, u = x % s;
                image[y * 6 * s + x] = k == 3 ? quarters[(y < s / 2 ? 0 : 2) + (u < s / 2 ? 0 : 1)] : faceColour[k];
            }
        var dir = Directory.CreateTempSubdirectory("bolt-g4-").FullName;
        try
        {
            var path = Path.Combine(dir, "strip.png");
            WritePng(path, image, 6 * s, s);
            using var w = new World();
            w.SetDefaultViewport(0, 0, Width, Height);
            var cam = w.CreateCamera();
            cam.SetPosition(0, 0, -3);
            cam.Projection = CameraProjection.Orthographic;   // the whole front half of the sphere is seen
            cam.Zoom = 0.5f;                                   // 4 units across: 40 pixels a unit
            var sphere = w.CreateSphere(32);
            sphere.SetScale(1.2f, 1.2f, 1.2f);                 // 48 pixels from the middle to the edge
            sphere.Effects = MaterialEffects.FullBright;
            var cube = w.Textures.Load(path, TextureFlags.Color | TextureFlags.CubeMap);
            cube.CubeMode = CubeMode.Normal;
            sphere.SetTexture(cube);

            using var rt = RenderTarget.Create(Width, Height, depth: true);
            using var f = fixture.Window.BeginFrame(Color.Black);
            f.SetTarget(rt);
            w.Render(f);
            var pixels = new Color[Width * Height];
            f.ReadPixels(0, 0, Width, Height, pixels);
            Color At(int x, int y) => pixels[y * Width + x];

            // the engine cube holds square k as face k, top row first
            var engine = cube.GetCubeFrame()!;
            for (var k = 0; k < 6; k++)
                Assert.Equal(image.Where((_, i) => i % (6 * s) / s == k).ToArray(), engine.ReadPixels((CubeFace)k));

            // by the normal: the sphere's left limb looks Left, its right limb Right, its top Up, its bottom Down
            Near(faceColour[0], At(80 - 40, 60), "at the left limb (Left)", 2);
            Near(faceColour[2], At(80 + 40, 60), "at the right limb (Right)", 2);
            Near(faceColour[4], At(80, 60 - 40), "at the top (Up)", 2);
            Near(faceColour[5], At(80, 60 + 40), "at the bottom (Down)", 2);
            // facing the camera, Backward: its picture's right is -x, so the image's left half shows on the screen's right
            Near(quarters[0], At(80 + 20, 60 - 20), "up and right of the middle (Backward's top left)", 2);
            Near(quarters[1], At(80 - 20, 60 - 20), "up and left of the middle (Backward's top right)", 2);
            Near(quarters[2], At(80 + 20, 60 + 20), "down and right of the middle (Backward's bottom left)", 2);
            Near(quarters[3], At(80 - 20, 60 + 20), "down and left of the middle (Backward's bottom right)", 2);
            cube.Free();
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    });

    /// <summary>An 8-bit RGB PNG through the baseline writer.</summary>
    private static void WritePng(string path, Color[] pixels, int width, int height) =>
        PictureBaseline.WritePng(path, pixels, width, height);
}
