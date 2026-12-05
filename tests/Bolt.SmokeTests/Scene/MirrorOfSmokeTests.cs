using System.Numerics;
using Bolt.Scene;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// <see cref="Entity.MirrorOf"/> on the real GPU: a camera placed at the mirror image of another draws, with
/// <see cref="CameraEntity.RenderTo"/> and <see cref="World.Render"/>, the other camera's picture flipped about the
/// plane's line (cubes, a sprite and a plane all drawn with reversed culling); a camera scaled negatively by the
/// program (no mark) draws as it did before marks existed (a baseline recorded before them); and the mesh layer's
/// mirrored camera writes the alpha it is given unless it is asked for opaque alpha. Opens a window on screen (the
/// shared one of the "Gpu" collection).
/// </summary>
/// <remarks>
/// The flip is exact up to rasterization because the plain camera sits in the mirror plane, level: the marked camera
/// is then at the same eye with its up axis turned over, so each pixel of its picture sees the same surface point,
/// at the same distance and with the same normal, as the vertically opposite pixel of the plain picture. Lighting
/// depends on the view only through specular, so every material keeps shininess 0; textures are left out, since a
/// sprite turns to face the marked camera upright (its picture would not be flipped).
/// </remarks>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class MirrorOfSmokeTests(GpuFixture fixture)
{
    private const int Width = 160, Height = 120;
    private static readonly Color Sky = new(0, 0, 64);

    private static Model Box(World w, Color color, float x, float y, float z, float scale)
    {
        var m = w.CreateCube();
        m.Color = color;
        m.SetPosition(x, y, z);
        m.SetScale(scale, scale, scale);
        return m;
    }

    /// <summary>A level camera at the origin looking along +Z (far 50), clearing to dark blue, with differently
    /// coloured cubes up left, up right, down left and down right (lit by a light along +Z and the ambient light), a
    /// magenta sprite up in the middle and a cyan full-bright plane standing at x = 4, facing the camera's side.</summary>
    private static (World World, CameraEntity Camera) Scene()
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.ClearColor = Sky;
        cam.Far = 50;
        w.CreateLight();   // directional, along +Z: its mirror image in y = 0 is itself
        Box(w, new Color(255, 40, 40), -2, 1.5f, 6, 0.7f);
        Box(w, new Color(40, 255, 40), 1.5f, 1.2f, 7, 0.9f);
        Box(w, new Color(60, 60, 255), -1.2f, -1.6f, 5, 0.5f);
        Box(w, new Color(255, 255, 40), 2, -1, 9, 1.2f);
        var sprite = w.CreateSprite();
        sprite.Color = new Color(255, 0, 255);
        sprite.Effects = MaterialEffects.FullBright;
        sprite.SetPosition(0, 2.2f, 8);
        sprite.SetScale(0.6f, 0.6f, 1);
        var wall = w.CreatePlane();
        wall.Color = new Color(0, 200, 200);
        wall.Effects = MaterialEffects.FullBright;
        wall.SetPosition(4, 0, 0);
        wall.SetRotation(0, 0, 90);   // its +y (the side it is seen from) along -X, towards the camera
        return (w, cam);
    }

    private Color[] Render(World w)
    {
        using var rt = RenderTarget.Create(Width, Height, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        w.Render(f);
        var pixels = new Color[Width * Height];
        f.ReadPixels(0, 0, Width, Height, pixels);
        return pixels;
    }

    private static Color[] FlippedVertically(Color[] p)
    {
        var flipped = new Color[p.Length];
        for (var y = 0; y < Height; y++)
            Array.Copy(p, (Height - 1 - y) * Width, flipped, y * Width, Width);
        return flipped;
    }

    private static void AssertSamePicture(Color[] expected, Color[] actual, string what)
    {
        var c = PictureBaseline.Compare(expected, actual, Width, Height);
        Assert.True(c.Passes, $"{what}: {c.Different} of {c.Total} pixels differ by more than {PictureBaseline.Tolerance}; " +
            $"worst ({c.WorstX}, {c.WorstY}) by {c.WorstDifference}: expected {expected[c.WorstY * Width + c.WorstX]}, " +
            $"drawn {actual[c.WorstY * Width + c.WorstX]}");
    }

    /// <summary>What the plain picture holds, so that the flip compares something: each cube, the sprite, the wall
    /// and the sky.</summary>
    private static void AssertTheSceneShows(Color[] p)
    {
        bool Any(Func<Color, bool> match) => p.Any(match);
        Assert.True(Any(c => c is { R: > 100, G: < 60, B: < 60 }), "the red cube");
        Assert.True(Any(c => c is { G: > 100, R: < 60, B: < 60 }), "the green cube");
        Assert.True(Any(c => c is { B: > 100, R: < 60, G: < 60 }), "the blue cube");
        Assert.True(Any(c => c is { R: > 100, G: > 100, B: < 60 }), "the yellow cube");
        Assert.True(Any(c => c is { R: > 200, G: < 40, B: > 200 }), "the sprite");
        Assert.True(Any(c => c is { R: < 20, G: > 180, B: > 180 }), "the wall");
        Assert.True(Any(c => c == Sky), "the sky");
    }

    /// <summary>The marked camera's <see cref="CameraEntity.RenderTo"/> picture is the plain camera's flipped about
    /// the water's line (the middle row): cubes, sprite and wall all drawn, none turned inside out.</summary>
    [Fact]
    public void A_marked_camera_draws_the_plain_picture_flipped_into_a_texture() => GpuThread.Run(() =>
    {
        var (w, cam) = Scene();
        using var _w = w;
        cam.Hidden = true;
        var image = w.CreateCamera();
        image.ClearColor = Sky;
        image.Far = 50;
        image.Hidden = true;
        image.MirrorOf(cam, w.CreatePivot());
        Assert.True(image.IsMirrored);
        var plainTexture = WorldTexture.Create(Width, Height, TextureFlags.Color);
        var imageTexture = WorldTexture.Create(Width, Height, TextureFlags.Color);
        using (var f = fixture.Window.BeginFrame(Color.Black))
        {
            cam.RenderTo(f, plainTexture);
            image.RenderTo(f, imageTexture);
        }
        var plain = plainTexture.GetPixels();
        AssertTheSceneShows(plain);
        AssertSamePicture(FlippedVertically(plain), imageTexture.GetPixels(), "the marked camera's picture");
        plainTexture.Free();
        imageTexture.Free();
    });

    /// <summary>The same through <see cref="World.Render"/>; and with the mark cleared by <see cref="Entity.SetScale"/>
    /// the camera's picture is no longer that flip.</summary>
    [Fact]
    public void A_marked_camera_draws_the_plain_picture_flipped_on_the_screen() => GpuThread.Run(() =>
    {
        var (w, cam) = Scene();
        using var _w = w;
        var plain = Render(w);
        AssertTheSceneShows(plain);
        var image = w.CreateCamera();
        image.ClearColor = Sky;
        image.Far = 50;
        image.MirrorOf(cam, w.CreatePivot());
        cam.Hidden = true;
        AssertSamePicture(FlippedVertically(plain), Render(w), "the marked camera's picture");

        image.SetScale(1, -1, 1);   // the same transform without the mark: culled the plain way, inside out
        Assert.False(image.IsMirrored);
        var c = PictureBaseline.Compare(FlippedVertically(plain), Render(w), Width, Height);
        Assert.False(c.Passes, "without the mark the picture differs");
    });

    /// <summary>The mesh layer: a <see cref="Bolt.Camera.Mirrored"/> camera writes an unblended draw's own alpha, as a
    /// plain one does; <see cref="Bolt.Camera.OpaqueAlpha"/> (a mirror's reflection pass, composited by alpha) writes
    /// 1.</summary>
    [Fact]
    public void A_mirrored_camera_writes_the_alpha_drawn_unless_asked_for_opaque_alpha() => GpuThread.Run(() =>
    {
        Vertex3D V(float x, float y) => new() { Position = new Vector3(x, y, 5), Normal = new Vector3(0, 0, -1), Color = Color.White };
        using var counter = Mesh.Create([V(-5, 5), V(5, 5), V(5, -5)], [0u, 2u, 1u]);
        var material = new Material { Effects = MaterialEffects.FullBright, Alpha = 0.5f };
        var scene = new SceneSettings();
        byte Alpha(Camera camera)
        {
            using var rt = RenderTarget.Create(32, 32, depth: true);
            using var f = fixture.Window.BeginFrame(Color.Black);
            f.SetTarget(rt);
            f.Clear(Color.Transparent);
            f.DrawMesh(counter, material, Matrix4x4.Identity, camera, scene, blend: MaterialBlend.Replace);
            var px = new Color[32 * 32];
            f.ReadPixels(0, 0, 32, 32, px);
            Assert.Equal(255, px[10 * 32 + 20].R);   // drawn
            return px[10 * 32 + 20].A;
        }
        Assert.InRange(Alpha(new Camera { Mirrored = true }), 126, 129);
        Assert.Equal(255, Alpha(new Camera { Mirrored = true, OpaqueAlpha = true }));
    });

    /// <summary>A camera the program scaled by -1 on y itself, with no mark, draws exactly as before
    /// <see cref="Entity.MirrorOf"/> existed (the baseline was recorded before marks were added).</summary>
    [Fact]
    public void A_camera_scaled_negatively_by_the_program_draws_as_before() => GpuThread.Run(() =>
    {
        var (w, cam) = Scene();
        using var _w = w;
        cam.SetPosition(0, 0.5f, -1);
        cam.SetScale(1, -1, 1);
        PictureBaseline.Check("mirror-of-negative-scale", Render(w), Width, Height);
    });
}
