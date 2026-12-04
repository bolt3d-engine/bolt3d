using System.Numerics;
using Bolt.Scene;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// Shadows meet the other Milestone 5 tracks on the real GPU (task H5, the merge with milestone-5): instances,
/// normal maps, sway and masked textures, the camera's clip plane, a camera placed by <see cref="Entity.MirrorOf"/>
/// and camera effects. Worlds rendered into a target and read back at the pixels world points project to.
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class ShadowIntegrationSmokeTests(GpuFixture fixture)
{
    private const int Width = 320, Height = 240;
    private static readonly Vector3 Ambient = new(0.2f, 0.2f, 0.2f);

    private Color[] Render(World w)
    {
        using var rt = RenderTarget.Create(Width, Height, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        w.Render(f);
        var pixels = rt.ReadPixels();
        f.SetTarget(null);
        return pixels;
    }

    private static (World World, CameraEntity Camera) Scene(Vector3 eye, Vector3 target)
    {
        var w = new World { AmbientRgb = Ambient, Lighting = LightingMode.PerPixel };
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.SetPosition(eye.X, eye.Y, eye.Z);
        cam.PointAt(target);
        return (w, cam);
    }

    /// <summary>A directional light shining along <paramref name="direction"/> that casts shadows.</summary>
    private static LightEntity Sun(World w, Vector3 direction, float brightness = 0.6f)
    {
        var light = w.CreateLight();
        var from = -Vector3.Normalize(direction) * 50;
        light.SetPosition(from.X, from.Y, from.Z);
        light.PointAt(new Vector3(0, 0, direction.X == 0 && direction.Z == 0 ? 0.001f : 0));
        light.Rgb = new Vector3(brightness);
        light.Shadows = true;
        return light;
    }

    /// <summary>A slab whose top is the plane y = 0.</summary>
    private static Model Floor(World w, float half = 20)
    {
        var floor = w.CreateCube();
        floor.SetScale(half, 0.5f, half);
        floor.SetPosition(0, -0.5f, 0);
        return floor;
    }

    private static Model Box(World w, Vector3 centre, Vector3 half)
    {
        var cube = w.CreateCube();
        cube.SetScale(half.X, half.Y, half.Z);
        cube.SetPosition(centre.X, centre.Y, centre.Z);
        return cube;
    }

    private static Color At(Color[] pixels, CameraEntity cam, Vector3 point)
    {
        var p = cam.Project(point) ?? throw new InvalidOperationException($"{point} is not in front of the camera");
        Assert.InRange(p.X, 0, Width - 1);
        Assert.InRange(p.Y, 0, Height - 1);
        return pixels[(int)p.Y * Width + (int)p.X];
    }

    /// <summary>What <see cref="ClassicReference"/> gives a white surface point with the world's ambient and the given
    /// lights of the last render (by index).</summary>
    private static Color Reference(World w, CameraEntity cam, Vector3 point, Vector3 normal, params int[] lights)
    {
        var drawn = w.Renderer!.Scene;
        var scene = new SceneSettings { AmbientRgb = drawn.AmbientRgb };
        foreach (var i in lights) scene.Lights.Add(drawn.Lights[i]);
        return ClassicReference.Shade(point, normal, Color.White, Matrix4x4.Identity, new Material { Rgb = Vector3.One },
            scene, cam.WorldMatrix.Translation);
    }

    private static void Near(Color expected, Color actual, string what, int tolerance = 2) =>
        Assert.True(Math.Abs(expected.R - actual.R) <= tolerance && Math.Abs(expected.G - actual.G) <= tolerance &&
            Math.Abs(expected.B - actual.B) <= tolerance, $"{what}: expected {expected}, read {actual}");

    private static void AssertSamePicture(Color[] expected, Color[] actual, string what)
    {
        var c = PictureBaseline.Compare(expected, actual, Width, Height);
        Assert.True(c.Passes, $"{what}: {c.Different} of {c.Total} pixels differ by more than {PictureBaseline.Tolerance}; " +
            $"worst ({c.WorstX}, {c.WorstY}) by {c.WorstDifference}");
    }

    private static readonly Vector3 Up = Vector3.UnitY;

    // ---------------------------------------------------------------- (a) instances

    /// <summary>Instances drawn together (one instanced draw per surface, in the camera pass and in the shadow map)
    /// cast and receive exactly as plain copies drawn one by one: the same picture.</summary>
    [Fact]
    public void Instances_cast_and_receive_as_plain_copies_do() => GpuThread.Run(() =>
    {
        Color[] Picture(bool instances, bool shadows = true)
        {
            var (w, _) = Scene(new Vector3(0, 14, -18), Vector3.Zero);
            using var _w = w;
            Sun(w, new Vector3(1, -1.5f, 0.5f)).Shadows = shadows;
            Floor(w);
            var first = Box(w, new Vector3(-8, 1, -6), new Vector3(0.6f, 1, 0.6f));
            for (var i = 1; i < 40; i++)
            {
                var m = instances ? first.CopyInstance() : first.Copy();
                m.SetPosition(-8 + 2 * (i % 8), 1 + 0.5f * (i % 3), -6 + 2.5f * (i / 8));
            }
            var picture = Render(w);
            Assert.Equal(instances ? 2 : 41, w.DrawCallsLastRender);   // the floor, the boxes in one draw or each
            return picture;
        }
        var copies = Picture(instances: false);
        // the shadows themselves: against the same scene without them (where only the boxes' far sides are dark),
        // the floor in shadow adds many ambient-only pixels
        var unshadowed = Picture(instances: false, shadows: false);
        int Dark(Color[] p) => p.Count(c => c.R < 60);
        Assert.True(Dark(copies) - Dark(unshadowed) > 1000,
            $"the copies' shadows: {Dark(copies)} dark pixels, {Dark(unshadowed)} without shadows");
        AssertSamePicture(copies, Picture(instances: true), "instances against plain copies");
    });

    // ---------------------------------------------------------------- (c) surfaces

    /// <summary>A white floor whose normal map tilts stripes alternately left and right, half in the shadow of a long
    /// box under a slanted sun:
    /// the lit half shows the stripes as it does without shadows; the shadowed half is the ambient light alone
    /// (<see cref="ClassicReference"/>), the bump making no difference there.</summary>
    [Fact]
    public void A_normal_mapped_receiver_shows_the_bump_where_lit_and_ambient_only_in_shadow() => GpuThread.Run(() =>
    {
        Color[] Picture(bool shadows, out World world, out CameraEntity camera)
        {
            var (w, cam) = Scene(new Vector3(0, 10, -10), Vector3.Zero);
            var sun = Sun(w, new Vector3(1, -1, 0));
            sun.Shadows = shadows;
            var floor = Floor(w, 10);
            var map = WorldTexture.Create(64, 64);
            var pixels = new Color[64 * 64];
            for (var i = 0; i < pixels.Length; i++)
                pixels[i] = (i % 64) / 8 % 2 == 0 ? new Color(200, 128, 220) : new Color(56, 128, 220);
            map.SetPixels(0, pixels);
            map.Role = TextureRole.NormalMap;
            map.Scale = new Vector2(0.25f, 0.25f);
            floor.SetTexture(map);
            Box(w, new Vector3(-6.5f, 3, 0), new Vector3(3.5f, 0.2f, 12));   // x -10..-3: its shadow reaches x = 0.2
            (world, camera) = (w, cam);
            return Render(w);
        }
        var lit = Enumerable.Range(0, 40).Select(k => new Vector3(1 + k * 0.1f, 0, -2)).ToArray();   // seen past the box
        var plain = Picture(false, out var w0, out var cam0);
        var unshadowed = lit.Select(p => At(plain, cam0, p)).ToArray();
        w0.Dispose();
        var shaded = Picture(true, out var w, out var cam);
        using var _w = w;
        // lit half (x > 0): as without shadows, with the stripes visible
        for (var k = 0; k < lit.Length; k++) Near(unshadowed[k], At(shaded, cam, lit[k]), $"lit floor at {lit[k]}", 3);
        var reds = lit.Select(p => (int)At(shaded, cam, p).R).ToArray();
        Assert.True(reds.Max() - reds.Min() > 20, $"the bump on the lit half: red from {reds.Min()} to {reds.Max()}");
        // shadowed half (x < 0): the ambient light only, whichever way the stripes tilt
        foreach (var k in Enumerable.Range(0, 20))                  // x -1..-2.9: beyond, the camera sees the box
        {
            var p = new Vector3(-1 - k * 0.1f, 0, -2);
            Near(Reference(w, cam, p, Up), At(shaded, cam, p), $"shadowed floor at {p}");
        }
    });

    /// <summary>A tall pole sways (<see cref="Model.Sway"/>); its shadow, drawn through the same shader path, sways
    /// with it: the camera sees only the floor where the top's shadow falls, and that picture changes with
    /// <see cref="World.Time"/>.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]   // the pole and two instances of it, drawn into the map together
    public void A_swaying_caster_casts_a_swaying_shadow(bool instanced) => GpuThread.Run(() =>
    {
        var (w, cam) = Scene(new Vector3(2, 3, -0.01f), new Vector3(2, 0, 0));   // looking down at x -1..5
        using var _w = w;
        Sun(w, new Vector3(1, -0.5f, 0));
        Floor(w);
        var pole = Box(w, new Vector3(-6, 2, 0), new Vector3(0.3f, 2, 0.3f));   // y 0..4: its shadow reaches x = 2
        pole.Sway = (0.15f, 1);
        if (instanced)
            foreach (var z in new[] { -1.5f, 1.5f })
                pole.CopyInstance().SetPosition(-6, 2, z);   // shares the sway; each with its own phase
        Color[] At(float time)
        {
            w.Time = time;
            return Render(w);
        }
        var still = At(0);
        var later = At(1.3f);
        int Dark(Color[] p) => p.Count(c => c.R < 80);
        Assert.True(Dark(still) > 500 && Dark(later) > 500, $"the shadow: {Dark(still)} and {Dark(later)} dark pixels");
        var moved = still.Zip(later).Count(x => Math.Abs(x.First.R - x.Second.R) > 30);
        Assert.True(moved > 200, $"{moved} pixels changed: the shadow did not sway");
        Assert.Null(cam.Project(new Vector3(-6, 2, 0)) is { } q && q.X >= 0 && q.X < Width && q.Y >= 0 && q.Y < Height
            ? q : null);   // the pole itself is out of the picture
    });

    /// <summary>A thin board with a masked texture (a square hole in the middle of a solid frame, the same on its top
    /// and bottom faces however their coordinates run) in layer 0, and a normal map in layer 1 or none, casts with its
    /// hole under a slanted sun: the middle of its shadow on the floor is lit as if nothing were there, the frame's
    /// shadow has only the ambient light (<see cref="ClassicReference"/>).</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]   // the board and two instances of it out of view, drawn into the map together
    public void A_masked_and_normal_mapped_caster_keeps_its_holes(bool normalMap, bool instanced) => GpuThread.Run(() =>
    {
        var (w, cam) = Scene(new Vector3(3, 8, -6), new Vector3(3, 0, 0));
        using var _w = w;
        Sun(w, new Vector3(1, -1, 0));                        // the board's shadow lies 3 along +x: x 1..5
        Floor(w);
        var holes = WorldTexture.Create(64, 64, TextureFlags.Masked);
        var pixels = new Color[64 * 64];
        for (var i = 0; i < pixels.Length; i++)
            pixels[i] = Math.Abs(i % 64 - 31.5) < 16 && Math.Abs(i / 64 - 31.5) < 16 ? Color.Transparent : Color.White;   // the hole
        holes.SetPixels(0, pixels);
        var normals = WorldTexture.Create(8, 8);
        normals.SetPixels(0, Enumerable.Repeat(new Color(128, 128, 255), 64).ToArray());
        normals.Role = TextureRole.NormalMap;
        var board = Box(w, new Vector3(0, 3, 0), new Vector3(2, 0.02f, 2));   // x, z -2..2, the hole -1..1
        board.SetTexture(holes, 0, 0);
        if (normalMap) board.SetTexture(normals, 0, 1);
        if (instanced)
            foreach (var z in new[] { -12f, 12f })
                board.CopyInstance().SetPosition(0, 3, z);
        var picture = Render(w);
        int lit = 0, shadowed = 0;
        var reads = new List<string>();
        foreach (var (x, z) in new[] { (0f, 0f), (0.5f, -0.5f), (-1.6f, 0f), (1.6f, 0f), (0f, -1.6f), (0f, 1.6f) })
        {
            var p = new Vector3(x + 3, 0, z);
            var read = At(picture, cam, p);
            var sunlit = Reference(w, cam, p, Up, 0);
            var dark = Reference(w, cam, p, Up);
            reads.Add($"{p}: {read} (lit {sunlit}, dark {dark})");
            if (Math.Abs(read.R - sunlit.R) <= 3) lit++;
            else
            {
                Near(dark, read, $"the floor under the solid quarter at {p}");
                shadowed++;
            }
        }
        Assert.True(lit == 2 && shadowed == 4, string.Join("; ", reads));
    });

    // ---------------------------------------------------------------- (e) clip plane

    /// <summary>A camera clipping below y = 1 (<see cref="CameraEntity.ClipSurface"/>): a box below the plane, not
    /// drawn, still casts its shadow upward onto a wall above the plane, and the wall is shadowed as
    /// <see cref="ClassicReference"/> says (ambient only in the shadow, ambient and sun outside it).</summary>
    [Fact]
    public void A_caster_below_the_clip_plane_still_casts_onto_what_is_drawn_above_it() => GpuThread.Run(() =>
    {
        var (w, cam) = Scene(new Vector3(0, 3, -8), new Vector3(0, 3, 3));
        using var _w = w;
        Sun(w, new Vector3(0, 1, 1));                         // upward and away from the camera
        var wall = Box(w, new Vector3(0, 0, 3.5f), new Vector3(10, 10, 0.5f));   // front face z = 3
        var box = Box(w, new Vector3(0, 0.4f, 0), new Vector3(0.4f, 0.4f, 0.4f));   // y 0..0.8, below the plane
        var level = w.CreatePivot();
        level.SetPosition(0, 1, 0);
        cam.ClipSurface = level;
        var picture = Render(w);
        var face = -Vector3.UnitZ;
        // the box's shadow on the wall: its centre (0, 0.4, 0) moves 3 along +z and 3 up
        var inShadow = new Vector3(0, 3.4f, 3);
        Near(Reference(w, cam, inShadow, face), At(picture, cam, inShadow), "the wall in the clipped box's shadow");
        var outside = new Vector3(3, 3.4f, 3);
        Near(Reference(w, cam, outside, face, 0), At(picture, cam, outside), "the wall outside the shadow");
        // the box itself is not drawn: below the plane the wall is cut away too, so the pixel is the clear colour
        Assert.Equal(Color.Black, At(picture, cam, new Vector3(0, 0.4f, -0.4f)));
        _ = wall;
        _ = box;
    });

    // ---------------------------------------------------------------- (f) MirrorOf

    /// <summary>A camera placed at the mirror image of a level camera (<see cref="Entity.MirrorOf"/>) draws, with
    /// <see cref="CameraEntity.RenderTo"/>, the plain camera's shadowed picture flipped.</summary>
    [Fact]
    public void A_mirrored_camera_draws_the_shadowed_picture_flipped() => GpuThread.Run(() =>
    {
        var w = new World { AmbientRgb = Ambient, Lighting = LightingMode.PerPixel };
        using var _w = w;
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.Far = 50;
        cam.Hidden = true;
        var sun = w.CreateLight();                            // along +Z: its mirror image in y = 0 is itself
        sun.Shadows = true;
        Box(w, new Vector3(-2, 1.5f, 6), new Vector3(0.7f, 0.7f, 0.7f));
        Box(w, new Vector3(1.5f, -1.2f, 7), new Vector3(0.9f, 0.9f, 0.9f));
        Box(w, new Vector3(0, 0, 14), new Vector3(20, 20, 0.5f));   // the wall the shadows fall on, front z = 13.5
        var image = w.CreateCamera();
        image.Far = 50;
        image.Hidden = true;
        image.MirrorOf(cam, w.CreatePivot());
        var plainTexture = WorldTexture.Create(Width, Height, TextureFlags.Color);
        var imageTexture = WorldTexture.Create(Width, Height, TextureFlags.Color);
        using (var f = fixture.Window.BeginFrame(Color.Black))
        {
            cam.RenderTo(f, plainTexture);
            image.RenderTo(f, imageTexture);
        }
        var plain = plainTexture.GetPixels();
        // the plain picture has the shadows: the wall behind the first box, against the wall beside it
        var shadow = At(plain, cam, new Vector3(-2, 1.5f, 13.5f));
        var bright = At(plain, cam, new Vector3(-5, 4, 13.5f));
        Assert.True(shadow.R + 40 < bright.R, $"the shadow on the wall: {shadow} against {bright}");
        var flipped = new Color[plain.Length];
        for (var y = 0; y < Height; y++)
            Array.Copy(plain, (Height - 1 - y) * Width, flipped, y * Width, Width);
        AssertSamePicture(flipped, imageTexture.GetPixels(), "the mirrored camera's shadowed picture");
        plainTexture.Free();
        imageTexture.Free();
    });

    // ---------------------------------------------------------------- (g) camera effects

    /// <summary>A camera with a camera effect (a colour filter at half brightness, which runs after the pass) gets the
    /// same shadows: every pixel is half what it is without the effect.</summary>
    [Fact]
    public void A_camera_with_an_effect_keeps_its_shadows() => GpuThread.Run(() =>
    {
        var (w, cam) = Scene(new Vector3(0, 9, -12), new Vector3(1, 0, 0));
        using var _w = w;
        Sun(w, new Vector3(1, -1, 0), 0.8f);
        Floor(w);
        Box(w, new Vector3(0, 2, 0), Vector3.One);
        var plain = Render(w);
        var filter = new ColorFilter { Brightness = 0.5f };
        cam.Effects.Add(filter);
        var filtered = Render(w);
        var inShadow = new Vector3(2, 0, 0);
        var outside = new Vector3(-3, 0, -3);
        Assert.True(At(plain, cam, inShadow).R + 40 < At(plain, cam, outside).R, "the shadow");
        foreach (var p in new[] { inShadow, outside })
        {
            var a = At(plain, cam, p);
            var expected = new Color((byte)(a.R / 2), (byte)(a.G / 2), (byte)(a.B / 2));
            Near(expected, At(filtered, cam, p), $"filtered at {p}", 2);
        }
    });
}
