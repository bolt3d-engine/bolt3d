using System.Numerics;
using Bolt.Scene;
using Bolt.Scene.Loading;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// The four Milestone 5 tracks together on the real GPU (task I1): surfaces (normal maps, the scene texture), shadows,
/// camera effects and placement (instances, mirror images, clip planes), in the combinations the shadow integration
/// (<see cref="ShadowIntegrationSmokeTests"/>) did not cover. Each picture is checked against a second configuration
/// that reaches it another way (plain copies for instances, a picture flipped by hand for a mirrored camera, a texture
/// holding the same pixels for a camera drawn into one) or against <see cref="ClassicReference"/>. Worlds rendered
/// into a target and read back.
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class CombinationSmokeTests(GpuFixture fixture)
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

    private static Model Box(World w, Vector3 centre, Vector3 half)
    {
        var cube = w.CreateCube();
        cube.SetScale(half.X, half.Y, half.Z);
        cube.SetPosition(centre.X, centre.Y, centre.Z);
        return cube;
    }

    private static Color At(Color[] pixels, CameraEntity cam, Vector3 point, int width = Width, int height = Height)
    {
        var p = cam.Project(point) ?? throw new InvalidOperationException($"{point} is not in front of the camera");
        Assert.InRange(p.X, 0, width - 1);
        Assert.InRange(p.Y, 0, height - 1);
        return pixels[(int)p.Y * width + (int)p.X];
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

    private static bool IsNear(Color a, Color b, int tolerance) =>
        Math.Abs(a.R - b.R) <= tolerance && Math.Abs(a.G - b.G) <= tolerance && Math.Abs(a.B - b.B) <= tolerance;

    private static void Near(Color expected, Color actual, string what, int tolerance = 2) =>
        Assert.True(IsNear(expected, actual, tolerance), $"{what}: expected {expected}, read {actual}");

    private static void AssertSamePicture(Color[] expected, Color[] actual, string what, int width = Width, int height = Height)
    {
        var c = PictureBaseline.Compare(expected, actual, width, height);
        Assert.True(c.Passes, $"{what}: {c.Different} of {c.Total} pixels differ by more than {PictureBaseline.Tolerance}; " +
            $"worst ({c.WorstX}, {c.WorstY}) by {c.WorstDifference}");
    }

    /// <summary>How many pixels of two pictures differ by more than <paramref name="tolerance"/> in a channel.</summary>
    private static int Differing(Color[] a, Color[] b, int tolerance = 4)
    {
        Assert.Equal(a.Length, b.Length);
        var n = 0;
        for (var i = 0; i < a.Length; i++)
            if (!IsNear(a[i], b[i], tolerance)) n++;
        return n;
    }

    private static Color Times(Color c, Color tint) =>
        new((byte)(c.R * tint.R / 255), (byte)(c.G * tint.G / 255), (byte)(c.B * tint.B / 255), c.A);

    private static string Bend => Path.Combine(AppContext.BaseDirectory, "Scene", "Models", "bend.b3d");

    private static readonly Vector3 Up = Vector3.UnitY, Toward = -Vector3.UnitZ;

    // ---------------------------------------------------------------- 300 instances

    /// <summary>
    /// 300 trees, each a trunk with a crown under it, all instances of the first (<see cref="Entity.CopyInstance"/>),
    /// on a floor under a slanted sun: the picture is the one 300 plain copies drawn one by one give, the trees' shadows
    /// on the floor and on each other included (it differs from the picture without shadows), and each shadow map tile
    /// holds the trunks in one draw and the crowns in another (the floor in a third).
    /// </summary>
    [Fact]
    public void Three_hundred_instances_cast_and_receive_as_plain_copies_with_one_depth_draw_per_surface_per_tile() =>
        GpuThread.Run(() =>
    {
        Color[] Picture(bool instances, bool shadows, out int casterDraws, out int tiles, out int drawCalls)
        {
            var (w, _) = Scene(new Vector3(0, 14, -26), new Vector3(0, 0, -2));
            using var _w = w;
            Sun(w, new Vector3(0.8f, -1, 0.6f)).Shadows = shadows;
            Box(w, new Vector3(0, -0.5f, 0), new Vector3(30, 0.5f, 30));
            var trunk = Box(w, new Vector3(0, 0.6f, 0), new Vector3(0.15f, 0.6f, 0.15f));
            trunk.Color = new Color(110, 80, 50);
            var crown = w.CreateCube(trunk);
            crown.SetScale(4, 1.2f, 4, global: false);
            crown.SetPosition(0, 2.2f, 0, global: false);
            crown.Color = new Color(40, 140, 50);
            for (var i = 1; i < 300; i++)
            {
                var t = instances ? trunk.CopyInstance() : trunk.Copy();
                t.SetPosition(-23.2f + 0.8f * (i * 37 % 59), 0.6f, -22 + 0.8f * (i * 53 % 43));
                t.SetRotation(0, i * 29, 0);
            }
            var picture = Render(w);
            (casterDraws, tiles) = shadows ? (w.Renderer!.ShadowPass!.CasterDraws, w.Renderer.ShadowPass.TilesDrawn) : (0, 0);
            drawCalls = w.DrawCallsLastRender;
            return picture;
        }

        var copies = Picture(instances: false, shadows: true, out var copyDraws, out var copyTiles, out var copyCalls);
        var instanced = Picture(instances: true, shadows: true, out var draws, out var tiles, out var calls);
        var unshadowed = Picture(instances: true, shadows: false, out _, out _, out _);
        AssertSamePicture(copies, instanced, "instances against plain copies");
        var shadowed = Differing(unshadowed, instanced, 20);
        Assert.True(shadowed > 5000, $"the shadows: {shadowed} pixels");
        Assert.Equal(3, calls);                                 // the floor, the trunks, the crowns
        Assert.True(copyCalls > 300, $"plain copies: {copyCalls} draws");
        Assert.True(tiles > 0 && draws <= 3 * tiles, $"{draws} caster draws in {tiles} tiles");
        Assert.True(copyDraws > 300, $"plain copies: {copyDraws} caster draws in {copyTiles} tiles");
    });

    // ---------------------------------------------------------------- a skinned, normal-mapped receiver

    /// <summary>
    /// The skinned strip of <c>bend.b3d</c> (in its bind pose x 0..1, y 0..4, facing the camera), carried half a unit
    /// left and half a unit up by its root bone, so it stands at x -0.5..0.5, y 0.5..4.5, and normal-mapped with stripes
    /// tilted alternately left and right, stands in a sun shining from the camera's right; a box off to the right shades
    /// x 0 and beyond, the strip's right half as it stands. The left half is lit exactly as without the box, the stripes
    /// showing; the right half has the ambient light alone (<see cref="ClassicReference"/>), whichever way its stripes
    /// tilt. A receiver that looked its shadow up at the bind-pose position (x 0..1, all of it at x 0 or beyond) would
    /// find the whole strip in shadow, the lit half included.
    /// </summary>
    [Fact]
    public void A_normal_mapped_skinned_model_half_in_shadow_is_dark_on_its_right_half() => GpuThread.Run(() =>
    {
        Color[] Picture(bool caster, out World world, out CameraEntity camera)
        {
            var (w, cam) = Scene(new Vector3(0, 2.5f, -4), new Vector3(0, 2.5f, 0));
            Sun(w, new Vector3(-1, 0, 1));
            var strip = (Model)ModelLoader.LoadAnimated(w, Bend)!;
            MeshOps.UpdateNormals(strip);
            strip.SetAnimTime(0);
            strip.FindByName("bone0")!.SetPosition(-0.5f, 0.5f, 0);   // the skin carries the strip to x -0.5..0.5, y 0.5..4.5
            var map = WorldTexture.Create(64, 64);
            var pixels = new Color[64 * 64];
            for (var i = 0; i < pixels.Length; i++)
                pixels[i] = (i % 64) / 8 % 2 == 0 ? new Color(218, 128, 218) : new Color(38, 128, 218);
            map.SetPixels(0, pixels);
            map.Role = TextureRole.NormalMap;
            strip.SetTexture(map);
            map.Free();
            // x 2..3.5 at z -2: under the sun along (-1, 0, 1) its shadow on the strip's plane z = 0 is x 0..1.5
            if (caster) Box(w, new Vector3(2.75f, 2.5f, -2), new Vector3(0.75f, 4, 0.02f));
            (world, camera) = (w, cam);
            return Render(w);
        }

        var plain = Picture(caster: false, out var w0, out var cam0);
        using var _w0 = w0;
        var shaded = Picture(caster: true, out var w, out var cam);
        using var _w = w;
        // the skin moved the strip: nothing where its bind pose had its lower right corner, the strip up to 4.5
        Assert.Equal(Color.Black, At(shaded, cam, new Vector3(0.2f, 0.3f, 0)));
        Assert.Equal(Color.Black, At(shaded, cam, new Vector3(0.7f, 2.5f, 0)));
        Assert.NotEqual(Color.Black, At(shaded, cam, new Vector3(-0.3f, 4.3f, 0)));

        // the lit half: in the bind pose these points of the mesh were at x 0.03..0.3, where the box's shadow falls
        var reds = new List<int>();
        for (var y = 0.8f; y < 4.3f; y += 0.25f)
            for (var x = -0.47f; x < -0.2f; x += 0.04f)
            {
                var p = new Vector3(x, y, 0);
                Near(At(plain, cam0, p), At(shaded, cam, p), $"the lit left half at {p}", 3);
                reds.Add(At(shaded, cam, p).R);
            }
        Assert.True(reds.Max() - reds.Min() > 60, $"the stripes on the lit half: red from {reds.Min()} to {reds.Max()}");

        var litRight = new List<int>();
        for (var y = 0.8f; y < 4.3f; y += 0.25f)
            for (var x = 0.2f; x < 0.47f; x += 0.04f)
            {
                var p = new Vector3(x, y, 0);
                Near(Reference(w, cam, p, Toward), At(shaded, cam, p), $"the shadowed right half at {p}");
                litRight.Add(At(plain, cam0, p).R);
            }
        Assert.True(litRight.Max() > Reference(w, cam, Vector3.Zero, Toward).R + 60, "without the box the right half is lit");
    });

    // ---------------------------------------------------------------- RenderTo with an effect, the main camera with another

    /// <summary>
    /// A hidden helper camera with a colour filter (half brightness, no blue) is drawn into a 128 x 128 texture shown on a
    /// quad in the main camera's view; the main camera glows. Drawn in one frame, first the texture then the main picture:
    /// the texture holds the helper's unfiltered picture filtered (without the glow), and the main picture is the one it
    /// draws when the quad shows a texture given those pixels by hand (the glow added once, the filter not again):
    /// neither effect leaks into the other's picture.
    /// </summary>
    [Fact]
    public void A_filtered_camera_drawn_into_a_texture_shows_unchanged_under_a_glowing_main_camera() => GpuThread.Run(() =>
    {
        const int Size = 128;
        var w = new World { AmbientRgb = Ambient };
        using var _w = w;
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.ClearColor = new Color(20, 30, 60);
        var light = w.CreateLight();
        light.SetRotation(30, 20, 0);
        // what the main camera sees: a white full-bright box that glows, a lit red ball
        var lamp = Box(w, new Vector3(-2.5f, 1, 8), new Vector3(0.6f, 0.6f, 0.6f));
        lamp.Effects = MaterialEffects.FullBright;
        var ball = w.CreateSphere(16);
        ball.SetPosition(-1, -1.5f, 7);
        ball.Color = new Color(220, 40, 40);
        // what the helper sees, far off: a yellow box and a white one before a cyan wall
        var helper = w.CreateCamera();
        helper.Hidden = true;
        helper.SetPosition(100, 0, 0);
        helper.SetViewport(0, 0, Size, Size);
        helper.ClearColor = new Color(0, 200, 200);
        Box(w, new Vector3(99, 0, 5), new Vector3(0.8f, 0.8f, 0.8f)).Color = new Color(240, 220, 30);
        var white = Box(w, new Vector3(101.2f, 0.5f, 6), new Vector3(0.7f, 0.7f, 0.7f));
        white.Effects = MaterialEffects.FullBright;
        // the quad on the main camera's right showing the texture
        var screen = w.CreateModel();
        var s = screen.CreateSurface();
        s.AddVertex(0.5f, 2, 6, 0, 0);
        s.AddVertex(3.5f, 2, 6, 1, 0);
        s.AddVertex(3.5f, -1, 6, 1, 1);
        s.AddVertex(0.5f, -1, 6, 0, 1);
        s.AddTriangle(0, 1, 2);
        s.AddTriangle(0, 2, 3);
        screen.Effects = MaterialEffects.FullBright;
        var drawn = WorldTexture.Create(Size, Size);
        var copy = WorldTexture.Create(Size, Size);
        using var filter = new ColorFilter { Brightness = 0.5f, Tint = new Vector3(1, 1, 0) };
        using var glow = new Glow { Threshold = 0.6f, Strength = 1.5f, Radius = 16 };
        try
        {
            Check();
        }
        finally
        {
            helper.Effects.Clear();
            cam.Effects.Clear();
            drawn.Free();
            copy.Free();
        }

        void Check()
        {
            screen.SetTexture(drawn);

            Color[] IntoTexture(out Color[] main)
            {
                using var rt = RenderTarget.Create(Width, Height, depth: true);
                using var f = fixture.Window.BeginFrame(Color.Black);
                helper.RenderTo(f, drawn);
                f.SetTarget(rt);
                f.Clear(Color.Black);
                w.Render(f);
                main = rt.ReadPixels();
                f.SetTarget(null);
                return drawn.GetPixels();
            }

            var unfiltered = IntoTexture(out _);
            helper.Effects.Add(filter);
            cam.Effects.Add(glow);
            var filtered = IntoTexture(out var glowing);

            // the texture: the helper's picture filtered (the main camera's glow is not in it)
            var changed = 0;
            for (var i = 0; i < unfiltered.Length; i++)
            {
                var u = unfiltered[i];
                var expected = new Color((byte)(u.R / 2), (byte)(u.G / 2), 0);
                Near(expected, filtered[i], $"texel {i % Size},{i / Size}", 2);
                if (!IsNear(u, filtered[i], 4)) changed++;
            }
            Assert.True(changed > Size * Size / 2, $"the filter changed {changed} texels");

            // the main picture: as with a texture holding the filtered pixels (the filter is not in it twice, the glow is)
            copy.SetPixels(0, filtered);
            screen.SetTexture(copy);
            Color[] main;
            using (var rt = RenderTarget.Create(Width, Height, depth: true))
            using (var f = fixture.Window.BeginFrame(Color.Black))
            {
                f.SetTarget(rt);
                f.Clear(Color.Black);
                w.Render(f);
                main = rt.ReadPixels();
                f.SetTarget(null);
            }
            AssertSamePicture(main, glowing, "the main camera's picture with the drawn texture against one with a copy");
            cam.Effects.Clear();
            var plain = Render(w);
            var glowed = Differing(plain, glowing);
            Assert.True(glowed > 500, $"the glow changed {glowed} pixels");
        }
    });

    // ---------------------------------------------------------------- the scene texture in a shadowed scene

    /// <summary>
    /// A "glass" quad showing <see cref="World.SceneTexture"/> tinted, in front of a floor where a box casts its
    /// shadow: inside the glass the picture is the same scene without the glass times the tint, shadow included; outside
    /// it, unchanged. With <see cref="World.Antialias"/> the copy is taken from the multisampled pass, so the same holds
    /// away from the glass's edges.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_scene_texture_surface_shows_the_shadowed_scene_tinted(bool antialias) => GpuThread.Run(() =>
    {
        var (w, cam) = Scene(new Vector3(0, 8, -8), Vector3.Zero);
        using var _w = w;
        w.Antialias = antialias;
        var sun = Sun(w, new Vector3(1, -1.2f, 0.4f));
        Box(w, new Vector3(0, -0.5f, 0), new Vector3(20, 0.5f, 20));
        Box(w, new Vector3(-1, 1.5f, 0), new Vector3(1, 1.5f, 1));
        int x0 = 100, y0 = 60, x1 = 260, y1 = 200;
        var withoutShadows = Rendered(shadows: false);
        var plain = Rendered(shadows: true);
        if (antialias) Assert.True(w.Renderer!.LastRenderAntialiased);
        var inGlass = 0;
        for (var y = y0; y < y1; y++)
            for (var x = x0; x < x1; x++)
                if (!IsNear(withoutShadows[y * Width + x], plain[y * Width + x], 20)) inGlass++;
        Assert.True(inGlass > 500, $"the shadow behind the glass: {inGlass} pixels");

        var tint = new Color(255, 160, 60);
        var glass = Glass(w, cam, 2, x0, y0, x1, y1, tint);
        glass.CastsShadows = false;   // it would shade the floor behind it
        var through = Rendered(shadows: true);
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var inside = x >= x0 && x < x1 && y >= y0 && y < y1;
                var edge = x >= x0 - 1 && x <= x1 && y >= y0 - 1 && y <= y1 && !(x > x0 && x < x1 - 1 && y > y0 && y < y1 - 1);
                if (edge) continue;
                var behind = plain[y * Width + x];
                Near(inside ? Times(behind, tint) : behind, through[y * Width + x], $"at {x},{y}", 3);
            }

        Color[] Rendered(bool shadows)
        {
            sun.Shadows = shadows;
            return Render(w);
        }
    });

    /// <summary>A quad at distance <paramref name="z"/> in front of <paramref name="cam"/> covering exactly the pixels
    /// (x0, y0)..(x1, y1) of the whole target, with texture coordinates equal to its place on the target, showing the
    /// scene texture multiplied by <paramref name="tint"/>; a child of the camera.</summary>
    private static Model Glass(World w, CameraEntity cam, float z, int x0, int y0, int x1, int y1, Color tint)
    {
        float X(int px) => (px / (float)Width - 0.5f) * 2 * z;
        float Y(int py) => (0.5f - py / (float)Height) * 2 * z * Height / Width;
        var m = w.CreateModel(cam);
        var s = m.CreateSurface();
        s.AddVertex(X(x0), Y(y0), z, x0 / (float)Width, y0 / (float)Height);
        s.AddVertex(X(x1), Y(y0), z, x1 / (float)Width, y0 / (float)Height);
        s.AddVertex(X(x1), Y(y1), z, x1 / (float)Width, y1 / (float)Height);
        s.AddVertex(X(x0), Y(y1), z, x0 / (float)Width, y1 / (float)Height);
        s.AddTriangle(0, 1, 2);
        s.AddTriangle(0, 2, 3);
        m.SetTexture(w.SceneTexture);
        m.Color = tint;
        m.Effects = MaterialEffects.FullBright | MaterialEffects.TwoSided;
        return m;
    }

    // ---------------------------------------------------------------- a mirrored camera with a clip plane

    /// <summary>
    /// A camera 2 units above the plane y = 0, looking slightly down, and its mirror image in that plane
    /// (<see cref="Entity.MirrorOf"/>: 2 units below it, looking slightly up), both clipping below the plane
    /// (<see cref="CameraEntity.ClipSurface"/>) as a program drawing a water reflection does, drawn into textures
    /// (<see cref="CameraEntity.RenderTo"/>) in a scene with a shadow-casting sun. The wall behind shows two shadows:
    /// one of a box above the plane and one of a box below it, which neither camera draws. In both pictures the wall
    /// is lit and shadowed as <see cref="ClassicReference"/> says at the places those points project to, and the lower
    /// box is not drawn (it is, in the mirrored camera's picture, when that camera does not clip).
    /// </summary>
    [Fact]
    public void A_mirrored_camera_with_a_clip_plane_shows_the_shadows_in_its_reflection() => GpuThread.Run(() =>
    {
        var w = new World { AmbientRgb = Ambient, Lighting = LightingMode.PerPixel };
        using var _w = w;
        w.SetDefaultViewport(0, 0, Width, Height);
        var level = w.CreatePivot();
        var cam = w.CreateCamera();
        cam.SetPosition(0, 2, 0);
        cam.SetRotation(5, 0, 0);
        cam.Far = 50;
        cam.Hidden = true;
        cam.ClipSurface = level;
        Sun(w, new Vector3(0, 0.3f, 1));                       // upward and away: shadows land higher on the wall
        Box(w, new Vector3(-2, 1.5f, 6), new Vector3(0.7f, 0.7f, 0.7f));
        var lower = Box(w, new Vector3(1.5f, -1.5f, 6), new Vector3(0.7f, 0.7f, 0.7f));   // below the plane: clipped, still casts
        lower.Color = new Color(255, 0, 0);
        Box(w, new Vector3(0, 0, 14), new Vector3(20, 20, 0.5f));   // the wall, front z = 13.5
        var image = w.CreateCamera();
        image.Far = 50;
        image.Hidden = true;
        image.ClipSurface = level;
        Assert.True(image.MirrorOf(cam, level));
        Assert.Equal(-2, image.GetPosition(global: true).Y, 3);
        var plainTexture = WorldTexture.Create(Width, Height, TextureFlags.Color);
        var imageTexture = WorldTexture.Create(Width, Height, TextureFlags.Color);
        try
        {
            Color[] Draw(CameraEntity camera, WorldTexture texture)
            {
                using var f = fixture.Window.BeginFrame(Color.Black);
                camera.RenderTo(f, texture);
                f.Flush();
                return texture.GetPixels();
            }
            var plain = Draw(cam, plainTexture);
            var reflected = Draw(image, imageTexture);
            var face = -Vector3.UnitZ;
            // the upper box's shadow: its centre moves 7.5 along z and 2.25 up; the lower one's reaches above the plane
            foreach (var p in new[] { new Vector3(-2, 3.75f, 13.5f), new Vector3(1.5f, 1.0f, 13.5f) })
            {
                Near(Reference(w, cam, p, face), At(plain, cam, p), $"the wall in shadow at {p}");
                Near(Reference(w, cam, p, face), At(reflected, image, p), $"the reflected wall in shadow at {p}");
            }
            foreach (var p in new[] { new Vector3(-8, 3.75f, 13.5f), new Vector3(4, 1.0f, 13.5f) })   // not behind the upper box from either camera
            {
                Near(Reference(w, cam, p, face, 0), At(plain, cam, p), $"the lit wall at {p}");
                Near(Reference(w, cam, p, face, 0), At(reflected, image, p), $"the reflected lit wall at {p}");
            }
            // the lower box is clipped away in both (behind it, the wall below the plane is too)
            var lowerFront = new Vector3(1.5f, -1.5f, 5.3f);
            Assert.Equal(Color.Black, At(plain, cam, lowerFront));
            Assert.Equal(Color.Black, At(reflected, image, lowerFront));
            image.ClipSurface = null;
            var unclipped = At(Draw(image, imageTexture), image, lowerFront);
            Assert.True(unclipped.R > 40 && unclipped.G < 10, $"the lower box without the clip plane: {unclipped}");
        }
        finally
        {
            plainTexture.Free();
            imageTexture.Free();
        }
    });

    // ---------------------------------------------------------------- a mirror, instances and shadows

    /// <summary>
    /// A Blitz3D mirror (<see cref="World.CreateMirror"/>) at y = 0 under twelve boxes that are instances of one
    /// (<see cref="Entity.CopyInstance"/>), before a wall that their shadows fall on. The reflection below the horizon
    /// shows the wall with the shadows (<see cref="ClassicReference"/>: ambient only in them, ambient and sun between);
    /// the instances are drawn with one draw per surface in the camera's pass and one in its mirror pass, and the
    /// picture is the one plain copies drawn one by one give.
    /// </summary>
    [Fact]
    public void A_mirror_reflects_the_shadows_of_instances() => GpuThread.Run(() =>
    {
        Color[] Picture(bool instances, out World world, out CameraEntity camera)
        {
            var (w, cam) = Scene(new Vector3(0, 2, -6), new Vector3(0, 2, 0));
            w.MirrorScale = 1;
            Sun(w, new Vector3(0.2f, -0.1f, 1));               // over 7.5 along z the shadows move 1.5 right, 0.75 down
            Box(w, new Vector3(0, 5, 14), new Vector3(20, 5, 0.5f));   // the wall, y 0..10, front z = 13.5
            var first = Box(w, new Vector3(-11, 1.5f, 6), new Vector3(0.3f, 0.3f, 0.3f));
            for (var i = 1; i < 12; i++)
                (instances ? first.CopyInstance() : first.Copy()).SetPosition(-11 + 2 * i, 1.5f, 6);
            w.CreateMirror();
            (world, camera) = (w, cam);
            return Render(w);
        }

        var copies = Picture(instances: false, out var w0, out _);
        using (w0)
            Assert.Equal(2 * 13, w0.DrawCallsLastRender);       // the wall and twelve boxes, in each pass
        var picture = Picture(instances: true, out var w, out var cam);
        using var _w = w;
        Assert.Equal(2 * 2, w.DrawCallsLastRender);             // the wall and the boxes in one draw, in each pass
        AssertSamePicture(copies, picture, "instances against plain copies");
        var face = -Vector3.UnitZ;
        for (var i = -2; i <= 2; i++)
        {
            float x = -1 + 2 * i;                              // the boxes' x is odd
            var shadow = new Vector3(x + 1.5f, 0.75f, 13.5f);
            var lit = new Vector3(x + 2.5f, 0.75f, 13.5f);
            // seen in the mirror: where the image of the point, below the plane, projects
            Near(Reference(w, cam, shadow, face), At(picture, cam, shadow with { Y = -shadow.Y }), $"reflected shadow at {shadow}");
            Near(Reference(w, cam, lit, face, 0), At(picture, cam, lit with { Y = -lit.Y }), $"reflected lit wall at {lit}");
        }
    });

    // ---------------------------------------------------------------- a cube map, instances and shadows

    /// <summary>
    /// <see cref="World.RenderCubeMap(Frame, WorldTexture, Vector3, Entity?)"/> over a floor ringed by sixteen boxes
    /// that are instances of one, under a sun that casts: the six faces are those plain copies give, the floor in the
    /// faces is shadowed (the faces differ from the same render without shadows), and the shadow map holds the
    /// instances in one draw per tile (the floor in another).
    /// </summary>
    [Fact]
    public void A_cube_map_shows_the_shadows_of_instances() => GpuThread.Run(() =>
    {
        const int Size = 64;
        Color[][] Faces(bool instances, bool shadows, out int casterDraws, out int tiles)
        {
            var w = new World { AmbientRgb = Ambient, Lighting = LightingMode.PerPixel };
            using var _w = w;
            w.SetDefaultViewport(0, 0, Width, Height);
            w.CreateCamera();
            Sun(w, new Vector3(1, -2, 0.5f)).Shadows = shadows;
            Box(w, new Vector3(0, -0.5f, 0), new Vector3(20, 0.5f, 20));
            var first = Box(w, new Vector3(4, 1, 0), new Vector3(0.4f, 1, 0.4f));
            for (var i = 1; i < 16; i++)
            {
                var a = i * MathF.PI / 8;
                (instances ? first.CopyInstance() : first.Copy()).SetPosition(4 * MathF.Cos(a), 1, 4 * MathF.Sin(a));
            }
            var cube = WorldTexture.Create(Size, Size, TextureFlags.Color | TextureFlags.CubeMap);
            try
            {
                using (var f = fixture.Window.BeginFrame(Color.Black))
                    w.RenderCubeMap(f, cube, new Vector3(0, 3, 0));
                (casterDraws, tiles) = shadows ? (w.Renderer!.ShadowPass!.CasterDraws, w.Renderer.ShadowPass.TilesDrawn) : (0, 0);
                return Enumerable.Range(0, 6).Select(k => cube.GetFacePixels(0, (CubeFace)k)).ToArray();
            }
            finally
            {
                cube.Free();
            }
        }

        var copies = Faces(instances: false, shadows: true, out var copyDraws, out var copyTiles);
        var instanced = Faces(instances: true, shadows: true, out var draws, out var tiles);
        var unshadowed = Faces(instances: true, shadows: false, out _, out _);
        for (var k = 0; k < 6; k++)
            AssertSamePicture(copies[k], instanced[k], $"face {(CubeFace)k}: instances against plain copies", Size, Size);
        var down = (int)CubeFace.Down;
        var shadowedFace = Differing(unshadowed[down], instanced[down], 20);
        Assert.True(shadowedFace > 300, $"the shadows in the down face: {shadowedFace} pixels");
        Assert.True(tiles > 0 && draws <= 2 * tiles, $"{draws} caster draws in {tiles} tiles");
        Assert.True(copyDraws >= copyTiles + 16, $"plain copies: {copyDraws} caster draws in {copyTiles} tiles");
    });
}
