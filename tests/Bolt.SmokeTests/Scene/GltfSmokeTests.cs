using System.Numerics;
using Bolt.Scene;
using Bolt.Scene.Loading;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// The glTF loader on the real GPU, with the files Blender's own exporter wrote (tools/BlenderExport/gltf_fixtures.py;
/// the <c>.glb</c> files of the loader tests' <c>Exported/</c> folder, linked into this project): the box with the
/// letter F on its front, and the skinned strip at the end of each of its two actions. Each picture is taken from
/// where the script put Blender's own camera (Blender (x, y, z) is Bolt (-x, z, -y)), so it can be laid beside
/// Blender's render of the same file in docs/reports/pictures/gltf; the baselines were compared with those by eye
/// before they were recorded. Opens a window on screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class GltfSmokeTests(GpuFixture fixture)
{
    /// <summary>The size of Blender's renders.</summary>
    private const int Width = 320, Height = 240;

    private static string Exported(string name) => Path.Combine(AppContext.BaseDirectory, "Scene", "Models", name);

    /// <summary>A point of Blender's space in Bolt's: the exporter's Z up to Y up, then the loader's mirror in X.</summary>
    private static Vector3 FromBlender(float x, float y, float z) => new(-x, z, -y);

    /// <summary>A world with the file loaded and a camera where Blender's render camera stood, looking the same
    /// way: Blender's looks along +Y, which is Bolt -Z, so the camera is turned half round about Y. The default
    /// zoom is Blender's 90 degrees across. One light shining the way the camera looks.</summary>
    private static (World World, CameraEntity Camera, Entity Model) Scene(string file, Vector3 blenderCamera)
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.SetPosition(blenderCamera.X, blenderCamera.Y, blenderCamera.Z);
        cam.SetRotation(0, 180, 0);
        var light = w.CreateLight();
        light.SetRotation(0, 180, 0);
        var model = ModelLoader.LoadAnimated(w, Exported(file)) ?? throw new Xunit.Sdk.XunitException(file + " did not load");
        return (w, cam, model);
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

    /// <summary>The pixel at which the camera sees a point given in Blender's space.</summary>
    private static Color At(Color[] pixels, CameraEntity cam, float x, float y, float z)
    {
        var point = FromBlender(x, y, z);
        var p = cam.Project(point) ?? throw new InvalidOperationException($"{point} is not in view");
        return pixels[(int)p.Y * Width + (int)p.X];
    }

    private static bool IsRed(Color c) => c.R > 150 && c.G < 60 && c.B < 60;

    private static bool IsBlue(Color c) => c.B > 150 && c.R < 60 && c.G < 60;

    private static bool IsWhite(Color c) => c.R > 150 && c.G > 150 && c.B > 150;

    private static bool IsBlack(Color c) => c.R < 20 && c.G < 20 && c.B < 20;

    /// <summary>Poses the last frame of <paramref name="sequence"/>: played backwards one-shot, it is posed at its
    /// end at once (<c>SetAnimTime</c> wraps a time equal to the length to 0, as Blitz3D's).</summary>
    private static void PoseEnd(Entity e, int sequence) => Assert.True(e.Animate(3, -1, sequence));

    /// <summary>The box seen from in front of its front: Blender's camera at (0, -3, 0), Bolt (0, 0, 3) looking
    /// along -Z. The F reads the right way round: its stem (image x 40 to 52 of 128, y 8 to 56 of 64) is left of
    /// the middle, at Blender x = 2 * 46 / 128 - 1 = -0.28 on the front (y = -0.5); the same place on the other
    /// side of the middle, x = +0.28, is white at mid height (the bars are above it).</summary>
    [Fact]
    public void The_box_shows_its_F_the_right_way_round()
    {
        GpuThread.Run(() =>
        {
            var (w, cam, _) = Scene("box_f.glb", FromBlender(0, -3, 0));
            using var _w = w;
            var pixels = Render(w);
            Assert.True(IsRed(At(pixels, cam, -0.28f, -0.5f, 0)), "the stem of the F is on Blender's left of the front");
            Assert.True(IsWhite(At(pixels, cam, 0.28f, -0.5f, 0)), "the other side of the middle is white");
            Assert.True(IsRed(At(pixels, cam, 0.2f, -0.5f, 0.3f)), "the top bar reaches right, above the middle");
            Assert.True(IsWhite(At(pixels, cam, 0.2f, -0.5f, -0.3f)), "below the bars it is white");
            Assert.True(IsBlack(At(pixels, cam, 1.2f, -0.5f, 0)), "beside the box there is nothing");
            PictureBaseline.Check("gltf-box", pixels, Width, Height);
        });
    }

    /// <summary>The strip at the end of "bend" (sequence 0, frame 30), from Blender's camera at (0, -4, 1.5): bone2
    /// has turned 60 degrees and the top comes towards the camera. Blender has the top row at (+-0.25, -1.732051, 2)
    /// and row 9 at (+-0.25, -1.082532, 1.625); half way between them the strip is drawn, its Blender -X half red
    /// and its +X half blue, and where the top stood at rest, (x, 0, 2.9), there is nothing.</summary>
    [Fact]
    public void The_strip_bends_towards_the_camera_at_the_end_of_bend()
    {
        GpuThread.Run(() =>
        {
            var (w, cam, strip) = Scene("strip.glb", FromBlender(0, -4, 1.5f));
            using var _w = w;
            var rest = Render(w);
            Assert.True(IsRed(At(rest, cam, -0.125f, 0, 2.9f)), "at rest the top stands up, red on Blender's left");
            Assert.True(IsBlue(At(rest, cam, 0.125f, 0, 2.9f)), "and blue on Blender's right");

            PoseEnd(strip, 0);
            Assert.Equal(30, strip.AnimTime);
            var pixels = Render(w);
            Assert.True(IsRed(At(pixels, cam, -0.125f, -1.407f, 1.8125f)), "the bent top is drawn where Blender has it, red half");
            Assert.True(IsBlue(At(pixels, cam, 0.125f, -1.407f, 1.8125f)), "the bent top is drawn where Blender has it, blue half");
            Assert.True(IsBlack(At(pixels, cam, -0.125f, 0, 2.9f)), "the place of the top at rest is empty");
            Assert.True(IsRed(At(pixels, cam, -0.125f, 0, 0.5f)), "the foot has not moved");
            PictureBaseline.Check("gltf-strip-bend-f30", pixels, Width, Height);
        });
    }

    /// <summary>The strip at the end of "twist" (sequence 1, frame 20), from the same camera: bone3 has turned 90
    /// degrees about its length, so the top is edge on (Blender has the top row at (-+0.014897, -+0.235103, 3)) and
    /// the places its two halves had at rest are empty; the foot stands as it stood.</summary>
    [Fact]
    public void The_strip_is_edge_on_at_its_top_at_the_end_of_twist()
    {
        GpuThread.Run(() =>
        {
            var (w, cam, strip) = Scene("strip.glb", FromBlender(0, -4, 1.5f));
            using var _w = w;
            PoseEnd(strip, 1);
            Assert.Equal(20, strip.AnimTime);
            var pixels = Render(w);
            Assert.True(IsBlack(At(pixels, cam, -0.15f, 0, 2.9f)), "the red half of the top has turned away");
            Assert.True(IsBlack(At(pixels, cam, 0.15f, 0, 2.9f)), "the blue half of the top has turned away");
            Assert.True(IsRed(At(pixels, cam, -0.125f, 0, 0.5f)), "the foot is red on Blender's left");
            Assert.True(IsBlue(At(pixels, cam, 0.125f, 0, 0.5f)), "and blue on Blender's right");
            PictureBaseline.Check("gltf-strip-twist-f20", pixels, Width, Height);
        });
    }
}
