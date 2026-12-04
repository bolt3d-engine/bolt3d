using System.Numerics;
using Bolt.Scene;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// Shadow maps on demand (task H4) on the real GPU: split-screen cameras at different distances, each with cascades
/// fitted to it, and a camera rendered into a texture before the frame's <see cref="World.Render"/>. Expected colours
/// from <see cref="ClassicReference"/>: in the shadow, ambient only; outside, ambient and the sun. Opens a window on
/// screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class ShadowCamerasSmokeTests(GpuFixture fixture)
{
    private const int Width = 320, Height = 240;
    private static readonly Vector3 Ambient = new(0.2f, 0.2f, 0.2f);
    private static readonly Vector3 Up = Vector3.UnitY;

    // in the shadow of a cube floating at y 1..3 over the origin under a sun shining along (1, -1, 0): x 0..4, z -1..1
    private static readonly Vector3[] Inside = [new(2, 0, 0), new(0.8f, 0, -0.5f), new(3.2f, 0, 0.5f)];
    private static readonly Vector3[] Outside = [new(-3, 0, 0), new(2, 0, -2.5f), new(5.5f, 0, 0), new(-2.5f, 0, 3)];

    /// <summary>A sun, ambient 0.2, and an island at the origin: a floor that casts and receives with a cube floating
    /// over it.</summary>
    private static World Scene()
    {
        var w = new World { AmbientRgb = Ambient };
        w.SetDefaultViewport(0, 0, Width, Height);
        var sun = w.CreateLight();
        sun.SetPosition(-35, 35, 0);
        sun.PointAt(Vector3.Zero);
        sun.Rgb = new Vector3(0.6f);
        sun.Shadows = true;
        Island(w, Vector3.Zero);
        return w;
    }

    /// <summary>A floor 60 units square whose top is y = 0 around <paramref name="centre"/>, with a cube floating at
    /// y 1..3 over the centre.</summary>
    private static void Island(World w, Vector3 centre)
    {
        var floor = w.CreateCube();
        floor.SetScale(30, 0.5f, 30);
        floor.SetPosition(centre.X, -0.5f, centre.Z);
        w.CreateCube().SetPosition(centre.X, 2, centre.Z);
    }

    private static CameraEntity Camera(World w, Vector3 eye, Rect viewport, Vector3 centre = default)
    {
        var cam = w.CreateCamera();
        cam.SetViewport((int)viewport.X, (int)viewport.Y, (int)viewport.Width, (int)viewport.Height);
        cam.SetPosition(eye.X, eye.Y, eye.Z);
        cam.PointAt(centre + new Vector3(1, 0, 0));
        return cam;
    }

    /// <summary>The colour at the pixel of <paramref name="pixels"/> (a picture <paramref name="width"/> wide) that
    /// <paramref name="point"/> projects to through <paramref name="cam"/>.</summary>
    private static Color At(Color[] pixels, int width, CameraEntity cam, Vector3 point)
    {
        var p = cam.Project(point) ?? throw new InvalidOperationException($"{point} is not in front of the camera");
        var vp = cam.Viewport;
        Assert.InRange(p.X, 0, vp.Width - 1);
        Assert.InRange(p.Y, 0, vp.Height - 1);
        return pixels[((int)vp.Y + (int)p.Y) * width + (int)vp.X + (int)p.X];
    }

    private static Color Reference(World w, CameraEntity cam, Vector3 point, bool sun)
    {
        var drawn = w.Renderer!.Scene;
        var scene = new SceneSettings { AmbientRgb = drawn.AmbientRgb };
        if (sun) scene.Lights.Add(drawn.Lights[0]);
        return ClassicReference.Shade(point, Up, Color.White, Matrix4x4.Identity, new Material(), scene,
            cam.WorldMatrix.Translation);
    }

    private static void Near(Color expected, Color actual, string what, int tolerance = 2)
    {
        bool near = Math.Abs(expected.R - actual.R) <= tolerance && Math.Abs(expected.G - actual.G) <= tolerance &&
            Math.Abs(expected.B - actual.B) <= tolerance;
        Assert.True(near, $"{what}: expected {expected}, read {actual}");
    }

    private static void CheckShadow(World w, CameraEntity cam, Color[] pixels, int width, string who, Vector3 centre = default)
    {
        foreach (var o in Inside)
            Near(Reference(w, cam, centre + o, sun: false), At(pixels, width, cam, centre + o), $"{who}: in the shadow at {centre + o}");
        foreach (var o in Outside)
            Near(Reference(w, cam, centre + o, sun: true), At(pixels, width, cam, centre + o), $"{who}: outside the shadow at {centre + o}");
    }

    [Fact]
    public void Two_split_screen_cameras_at_different_distances_each_show_the_shadow() => GpuThread.Run(() =>
    {
        using var w = Scene();
        // the far camera looks at an island of its own, 300 units away: no cascade fitted to the near camera reaches it
        var away = new Vector3(300, 0, 0);
        Island(w, away);
        var near = Camera(w, new Vector3(0, 5, -7), new Rect(0, 0, Width / 2, Height));
        var far = Camera(w, away + new Vector3(-5, 18, -20), new Rect(Width / 2, 0, Width / 2, Height), away);
        using var rt = RenderTarget.Create(Width, Height, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        w.Render(f);
        var pixels = rt.ReadPixels();
        f.SetTarget(null);
        // the shadow lies in a different cascade for each: the near camera's first, the far camera's second
        var ends = w.Renderer!.ShadowPass!.Set.Lights[0].Tiles.ToArray().Select(t => t.CascadeEnd).ToArray();
        Assert.InRange(Vector3.Distance(near.WorldMatrix.Translation, new Vector3(2, 0, 0)), 0, ends[0] * 0.85f);
        Assert.InRange(Vector3.Distance(far.WorldMatrix.Translation, away + new Vector3(2, 0, 0)), ends[0] * 1.1f, ends[1] * 0.85f);
        CheckShadow(w, near, pixels, Width, "the near camera");
        CheckShadow(w, far, pixels, Width, "the far camera", away);
        Assert.Equal(6, w.ShadowMapsRendered);           // three cascades for each camera
    });

    [Fact]
    public void A_camera_rendered_into_a_texture_before_the_frames_render_shows_the_shadow() => GpuThread.Run(() =>
    {
        using var w = Scene();
        const int Size = 256;
        var helper = Camera(w, new Vector3(0, 8, -11), new Rect(0, 0, Size, Size));
        helper.Hidden = true;
        var main = Camera(w, new Vector3(0, 8, -11), new Rect(0, 0, Width, Height));
        var texture = WorldTexture.Create(Size, Size);
        using var rt = RenderTarget.Create(Width, Height, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        helper.RenderTo(f, texture);                     // the first render of the frame: it makes the maps
        Assert.Equal(3, w.ShadowMapsRendered);
        var pictured = texture.GetPixels();
        f.Clear(Color.Black);
        w.Render(f);
        var pixels = rt.ReadPixels();
        f.SetTarget(null);
        CheckShadow(w, helper, pictured, Size, "the texture");
        CheckShadow(w, main, pixels, Width, "the frame");
    });
}
