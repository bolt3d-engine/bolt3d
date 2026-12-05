using System.Numerics;
using Bolt.Scene;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// Receiving shadows (task H3) on the real GPU: worlds rendered into a target and read back at the pixels world points
/// project to. A pixel in shadow must be what <see cref="ClassicReference"/> gives without the shadowed light, a pixel
/// outside what it gives with every light. Opens a window on screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class ShadowReceiveSmokeTests(GpuFixture fixture)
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

    /// <summary>A world with ambient 0.2 and a camera at <paramref name="eye"/> looking at <paramref name="target"/>.</summary>
    private static (World World, CameraEntity Camera) Scene(Vector3 eye, Vector3 target)
    {
        var w = new World { AmbientRgb = Ambient };
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.SetPosition(eye.X, eye.Y, eye.Z);
        cam.PointAt(target);
        return (w, cam);
    }

    /// <summary>A directional light shining along <paramref name="direction"/>.</summary>
    private static LightEntity Sun(World w, Vector3 direction, float brightness = 0.6f, bool shadows = true)
    {
        var light = w.CreateLight();
        var from = -Vector3.Normalize(direction) * 50;
        light.SetPosition(from.X, from.Y, from.Z);
        light.PointAt(new Vector3(0, 0, direction.X == 0 && direction.Z == 0 ? 0.001f : 0));
        light.Rgb = new Vector3(brightness);
        light.Shadows = shadows;
        return light;
    }

    /// <summary>A slab whose top is the plane y = 0, 2 * <paramref name="half"/> on a side: a floor that also casts.</summary>
    private static Model Floor(World w, float half = 20)
    {
        var floor = w.CreateCube();
        floor.SetScale(half, 0.5f, half);
        floor.SetPosition(0, -0.5f, 0);
        return floor;
    }

    private static Model Box(World w, Vector3 centre, float half = 1)
    {
        var cube = w.CreateCube();
        cube.SetScale(half, half, half);
        cube.SetPosition(centre.X, centre.Y, centre.Z);
        return cube;
    }

    /// <summary>The pixel a world point projects to.</summary>
    private static (int X, int Y) PixelOf(CameraEntity cam, Vector3 point)
    {
        var p = cam.Project(point) ?? throw new InvalidOperationException($"{point} is not in front of the camera");
        Assert.InRange(p.X, 0, Width - 1);
        Assert.InRange(p.Y, 0, Height - 1);
        return ((int)p.X, (int)p.Y);
    }

    private static Color At(Color[] pixels, CameraEntity cam, Vector3 point)
    {
        var (x, y) = PixelOf(cam, point);
        return pixels[y * Width + x];
    }

    /// <summary>What <see cref="ClassicReference"/> gives a white (or <paramref name="rgb"/>) surface point with the
    /// world's ambient and the given ones of the lights of the last render (by index in tree order).</summary>
    private static Color Reference(World w, CameraEntity cam, Vector3 point, Vector3 normal, int[] lights, Vector3? rgb = null)
    {
        var drawn = w.Renderer!.Scene;
        var scene = new SceneSettings { AmbientRgb = drawn.AmbientRgb };
        foreach (var i in lights) scene.Lights.Add(drawn.Lights[i]);
        return ClassicReference.Shade(point, normal, Color.White, Matrix4x4.Identity, new Material { Rgb = rgb ?? Vector3.One },
            scene, cam.WorldMatrix.Translation);
    }

    private static void Near(Color expected, Color actual, string what, int tolerance = 2)
    {
        bool near = Math.Abs(expected.R - actual.R) <= tolerance && Math.Abs(expected.G - actual.G) <= tolerance &&
            Math.Abs(expected.B - actual.B) <= tolerance;
        Assert.True(near, $"{what}: expected {expected}, read {actual}");
    }

    private static readonly Vector3 Up = Vector3.UnitY;

    // ---------------------------------------------------------------- directional

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]    // the world lit per pixel anyway
    [InlineData(false, true)]    // a flat-shaded floor: the shadow still follows the pixel, not the triangle
    public void A_floor_pixel_in_a_cubes_shadow_has_only_the_ambient_light_and_one_outside_has_all(bool perPixel, bool flat) =>
        GpuThread.Run(() =>
    {
        var (w, cam) = Scene(new Vector3(0, 9, -12), new Vector3(1, 0, 0));
        using var _w = w;
        if (perPixel) w.Lighting = LightingMode.PerPixel;
        Sun(w, new Vector3(1, -1, 0));
        var floor = Floor(w);
        if (flat) floor.Effects = MaterialEffects.FlatShaded;
        Box(w, new Vector3(0, 2, 0));   // y 1..3, floating: its shadow on the floor is x 0..4, z -1..1
        var p = Render(w);
        Assert.Single(w.Renderer!.ShadowPass!.Set.Lights);
        foreach (var inside in new[] { new Vector3(2, 0, 0), new Vector3(0.5f, 0, -0.6f), new Vector3(3.5f, 0, 0.6f) })
            Near(Reference(w, cam, inside, Up, []), At(p, cam, inside), $"in the shadow at {inside}");
        foreach (var outside in new[] { new Vector3(-3, 0, 0), new Vector3(2, 0, -2.5f), new Vector3(5.5f, 0, 0), new Vector3(0, 0, -3) })
            Near(Reference(w, cam, outside, Up, [0]), At(p, cam, outside), $"outside the shadow at {outside}");
        Assert.NotEqual(Reference(w, cam, Vector3.Zero, Up, []), Reference(w, cam, Vector3.Zero, Up, [0]));
        // the top of the cube faces the light and is lit; nothing shadows it
        Near(Reference(w, cam, new Vector3(0, 3, 0), Up, [0]), At(p, cam, new Vector3(0, 3, 0)), "the top of the cube");
    });

    [Fact]
    public void A_second_light_without_shadows_still_lights_the_shadowed_pixel() => GpuThread.Run(() =>
    {
        var (w, cam) = Scene(new Vector3(0, 9, -12), new Vector3(1, 0, 0));
        using var _w = w;
        Sun(w, new Vector3(1, -1, 0));
        var second = Sun(w, new Vector3(-0.5f, -1, 0.5f), shadows: false);
        second.Rgb = new Vector3(0.1f, 0.2f, 0.5f);
        Floor(w);
        Box(w, new Vector3(0, 2, 0));
        var p = Render(w);
        var inside = new Vector3(2, 0, 0);
        var outside = new Vector3(-3, 0, -2);
        Near(Reference(w, cam, inside, Up, [1]), At(p, cam, inside), "in the first light's shadow: the second light alone");
        Near(Reference(w, cam, outside, Up, [0, 1]), At(p, cam, outside), "outside: both lights");
        // where the cube blocks the second light (it shines towards -x, +z: over x -2.5..0.5, z -0.5..2.5 on the
        // floor), nothing is darkened: it casts no shadow
        var behind = new Vector3(-1.5f, 0, 1.5f);
        Near(Reference(w, cam, behind, Up, [0, 1]), At(p, cam, behind), "behind the cube from the second light");
    });

    [Fact]
    public void A_surface_that_does_not_receive_is_lit_fully_and_a_sprite_never_receives() => GpuThread.Run(() =>
    {
        var (w, cam) = Scene(new Vector3(0, 9, -12), new Vector3(1, 0, 0));
        using var _w = w;
        var sun = Sun(w, new Vector3(1, -1, 0));
        var floor = Floor(w);
        Box(w, new Vector3(0, 2, 0));
        var inside = new Vector3(2, 0, 0);
        var received = At(Render(w), cam, inside);
        Near(Reference(w, cam, inside, Up, []), received, "receiving");
        floor.ReceivesShadows = false;
        var p = Render(w);
        Near(Reference(w, cam, inside, Up, [0]), At(p, cam, inside), "not receiving: lit as if nothing were in the way");
        // the same picture as without shadows at all, when nothing receives
        foreach (var e in w.Entities) e.ReceivesShadows = false;
        var none = Render(w);
        sun.Shadows = false;
        Assert.Equal(Render(w), none);

        // a sprite lying in the shadow keeps its light (sprites are lit by ambient and lights as other surfaces are)
        sun.Shadows = true;
        foreach (var e in w.Entities) e.ReceivesShadows = true;
        var sprite = w.CreateSprite();
        sprite.SetPosition(2, 0.3f, 0);
        sprite.SetScale(0.6f, 0.6f, 1);
        var with = At(Render(w), cam, new Vector3(2, 0.3f, 0));
        sun.Shadows = false;
        Near(At(Render(w), cam, new Vector3(2, 0.3f, 0)), with, "the sprite in the shadow", tolerance: 0);
    });

    [Fact]
    public void Each_cascade_shadows_at_its_own_distance_and_the_shadow_fades_out_over_the_last_tenth() => GpuThread.Run(() =>
    {
        var (w, cam) = Scene(new Vector3(4, 3, -2), new Vector3(0, 0, 30));
        using var _w = w;
        var sun = Sun(w, new Vector3(0, -1, 0));
        sun.ShadowDistance = 100;
        Floor(w, half: 400);
        var bar = w.CreateCube();           // a long bar above the floor: its shadow is the strip x -1.5..1.5
        bar.SetScale(1.5f, 0.2f, 100);
        bar.SetPosition(0, 2, 98);
        var p = Render(w);
        var tiles = w.Renderer!.ShadowPass!.Set.Lights[0].Tiles.ToArray();
        Assert.Equal(3, tiles.Length);
        Matrix4x4.Invert(cam.WorldMatrix, out var view);
        Vector3 AtDepth(float depth)        // the point of the strip's centre line at that view depth
        {
            float lo = 0, hi = 300;
            for (var k = 0; k < 40; k++)
            {
                var mid = (lo + hi) / 2;
                if (Vector3.Transform(new Vector3(0, 0, mid), view).Z < depth) lo = mid; else hi = mid;
            }
            return new Vector3(0, 0, lo);
        }
        var dark = Reference(w, cam, Vector3.Zero, Up, []);
        var lit = Reference(w, cam, Vector3.Zero, Up, [0]);
        float end0 = tiles[0].CascadeEnd, end1 = tiles[1].CascadeEnd;
        Assert.Equal(100, tiles[2].CascadeEnd);
        // well inside each cascade and in each blend between two: full shadow
        foreach (var depth in new[] { 5f, end0 * 0.8f, end0 * 0.95f, end0 * 1.02f, 20, end1 * 0.95f, end1 * 1.02f, 60 })
            Near(dark, At(p, cam, AtDepth(depth)), $"the strip at view depth {depth}");
        // beside the strip the floor is lit at every distance
        foreach (var depth in new[] { 5f, end0 * 0.95f, 20, end1 * 0.95f, 60, 120 })
            Near(lit, At(p, cam, AtDepth(depth) + new Vector3(5, 0, 0)), $"beside the strip at view depth {depth}");

        // the end of the shadow distance, seen from higher up so that a pixel is a fraction of a unit of depth: full
        // shadow up to nine tenths of it, fading over the last tenth, none beyond
        sun.ShadowDistance = 30;
        cam.SetPosition(16, 12, -2);            // from the side: the bar does not hide its shadow
        cam.PointAt(new Vector3(0, 0, 14));
        Matrix4x4.Invert(cam.WorldMatrix, out view);
        p = Render(w);
        Assert.Equal(30, w.Renderer!.ShadowPass!.Set.Lights[0].Tiles[2].CascadeEnd);
        foreach (var depth in new[] { 16f, 22, 26.5f })
            Near(dark, At(p, cam, AtDepth(depth)), $"the strip at view depth {depth} of 30");
        var half = At(p, cam, AtDepth(28.5f));
        Assert.True(half.R >= dark.R + (lit.R - dark.R) * 0.3f && half.R <= dark.R + (lit.R - dark.R) * 0.7f,
            $"half way through the fade: {half.R} between {dark.R} and {lit.R}");
        Assert.True(At(p, cam, AtDepth(27.6f)).R < half.R && half.R < At(p, cam, AtDepth(29.4f)).R, "the fade grows with the distance");
        Near(lit, At(p, cam, AtDepth(30.5f)), "just beyond the shadow distance");
        Near(lit, At(p, cam, AtDepth(40)), "far beyond the shadow distance");
    });

    // ---------------------------------------------------------------- spot and point

    [Fact]
    public void A_spot_light_casts_away_from_itself() => GpuThread.Run(() =>
    {
        var (w, cam) = Scene(new Vector3(0, 9, -10), new Vector3(0, 0, 0));
        using var _w = w;
        var spot = w.CreateLight(LightKind.Spot);
        spot.SetPosition(0, 6, 0);
        spot.PointAt(new Vector3(0, 0, 0.001f));
        spot.SetConeAngles(60, 100);
        spot.Range = 3;                       // 0.5 of its colour at the floor below it
        spot.Shadows = true;
        Floor(w);
        Box(w, new Vector3(1.5f, 2, 0), half: 0.5f);   // off the axis towards +x: its shadow lies further out, around x 2.25
        var p = Render(w);
        Assert.Equal(LightKind.Spot, Assert.Single(w.Renderer!.ShadowPass!.Set.Lights).Kind);
        foreach (var inside in new[] { new Vector3(2.25f, 0, 0), new Vector3(2.6f, 0, 0.5f), new Vector3(2.0f, 0, -0.5f) })
            Near(Reference(w, cam, inside, Up, []), At(p, cam, inside), $"in the shadow at {inside}");
        foreach (var outside in new[] { new Vector3(-2.25f, 0, 0), new Vector3(0, 0, 2.25f), new Vector3(0, 0, -2.25f), new Vector3(0.5f, 0, 0), new Vector3(4, 0, 0) })
            Near(Reference(w, cam, outside, Up, [0]), At(p, cam, outside), $"outside the shadow at {outside}");
        Assert.True(Reference(w, cam, new Vector3(4, 0, 0), Up, [0]).R > Reference(w, cam, new Vector3(4, 0, 0), Up, []).R + 20);
    });

    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(-1, 0, 0)]
    [InlineData(0, 1, 0)]
    [InlineData(0, -1, 0)]
    [InlineData(0, 0, 1)]
    [InlineData(0, 0, -1)]
    public void A_point_light_casts_in_every_direction(int ax, int ay, int az) => GpuThread.Run(() =>
    {
        // the light in the middle; towards the axis a small cube at 2, off the axis by 0.6 along one of the two other
        // axes, and a wall at 5 facing the light: the cube's shadow on the wall is off the axis the same way, 2.45
        // times as far
        var centre = new Vector3(3, 20, -4);
        var axis = new Vector3(ax, ay, az);
        var side = ax != 0 ? Vector3.UnitY : Vector3.UnitX;
        var other = Vector3.Cross(axis, side);
        foreach (var off in new[] { side, -side, other, -other })
        {
            var eye = centre + axis * 0.5f - off * 2.2f;          // on the far side of the axis from the cube
            var (w, cam) = Scene(eye, centre + axis * 4.9f);
            using var _w = w;
            var point = w.CreateLight(LightKind.Point);
            point.SetPosition(centre.X, centre.Y, centre.Z);
            point.Range = 4;
            point.Shadows = true;
            var wall = w.CreateCube();
            var scale = new Vector3(6) - new Vector3(MathF.Abs(ax), MathF.Abs(ay), MathF.Abs(az)) * 5.9f;
            wall.SetScale(scale.X, scale.Y, scale.Z);
            var at = centre + axis * 5;
            wall.SetPosition(at.X, at.Y, at.Z);
            Box(w, centre + axis * 2 + off * 0.6f, half: 0.4f);
            var p = Render(w);
            var shadow = Assert.Single(w.Renderer!.ShadowPass!.Set.Lights);
            Assert.Equal(6, shadow.Tiles.Length);
            var surface = centre + axis * 4.9f;
            var inside = surface + off * (0.6f * 4.9f / 2);
            Near(Reference(w, cam, inside, -axis, []), At(p, cam, inside), $"axis {axis}, cube off by {off}: in the shadow at {inside}");
            foreach (var d in new[] { -off, Vector3.Cross(axis, off), -Vector3.Cross(axis, off) })
            {
                var outside = surface + d * (0.6f * 4.9f / 2);
                Near(Reference(w, cam, outside, -axis, [0]), At(p, cam, outside), $"axis {axis}, cube off by {off}: lit at {outside}");
            }
        }
    });

    // ---------------------------------------------------------------- filtering and bias

    /// <summary>How many pixels along a row, from x0 to x1, are neither fully lit nor fully shadowed.</summary>
    private static int EdgeWidth(Color[] p, int y, int x0, int x1, Color dark, Color lit)
    {
        var n = 0;
        for (var x = x0; x <= x1; x++)
        {
            var c = p[y * Width + x];
            if (c.R > dark.R + 3 && c.R < lit.R - 3) n++;
        }
        return n;
    }

    [Fact]
    public void A_larger_softness_gives_a_wider_edge() => GpuThread.Run(() =>
    {
        var (w, cam) = Scene(new Vector3(6.5f, 8, -8), new Vector3(6.5f, 0, 0));
        using var _w = w;
        var sun = Sun(w, new Vector3(1, -1, 0));
        sun.ShadowSize = 256;                // coarse, so that a texel is about a pixel
        sun.ShadowDistance = 40;
        Floor(w);
        Box(w, new Vector3(0, 3, 0), half: 2);   // y 1..5: its shadow is x -1..7, the far edge the line x = 7
        Render(w);                           // the reference reads the lights of the last render
        var dark = Reference(w, cam, new Vector3(4, 0, 0), Up, []);
        var (x0, y) = PixelOf(cam, new Vector3(4, 0, 0));
        var (x1, _) = PixelOf(cam, new Vector3(9.5f, 0, 0));
        var widths = new List<int>();
        foreach (var softness in new[] { 0f, 1f, 2f, 4f })
        {
            sun.ShadowSoftness = softness;
            var p = Render(w);
            var lit = Reference(w, cam, new Vector3(9.5f, 0, 0), Up, [0]);
            Near(dark, p[y * Width + x0], $"softness {softness}: inside");
            Near(lit, p[y * Width + x1], $"softness {softness}: outside");
            widths.Add(EdgeWidth(p, y, x0, x1, dark, lit));
        }
        Assert.True(widths[0] <= 3, $"softness 0 is a hard edge: {string.Join(", ", widths)}");
        Assert.True(widths[1] > widths[0] && widths[2] > widths[1] && widths[3] > widths[2] + 1,
            $"the edge grows with the softness: {string.Join(", ", widths)}");
    });

    [Fact]
    public void Filter_taps_at_a_tiles_edge_do_not_read_the_neighbouring_tile() => GpuThread.Run(() =>
    {
        var (w, cam) = Scene(new Vector3(0, 9, -10), new Vector3(2, 0, 0));
        using var _w = w;
        var a = w.CreateLight(LightKind.Spot);       // over the floor, nearest the camera: the first tile
        a.SetPosition(0, 6, 0);
        a.PointAt(new Vector3(0, 0, 0.001f));
        a.SetConeAngles(80, 90);
        a.Range = 3;
        var b = w.CreateLight(LightKind.Spot);       // far away, its whole map filled by a slab just below it
        b.SetPosition(100, 6, 0);
        b.PointAt(new Vector3(100, 0, 0.001f));
        b.Range = 1;
        foreach (var light in new[] { a, b })
        {
            light.Shadows = true;
            light.ShadowSize = 64;
            light.ShadowSoftness = 4;                // taps a sixteenth of the tile apart
        }
        var slab = w.CreateCube();
        slab.SetScale(2, 0.05f, 2);
        slab.SetPosition(100, 5.75f, 0);
        Floor(w);
        var p = Render(w);
        var set = w.Renderer!.ShadowPass!.Set;
        Assert.Equal(2, set.Lights.Count);
        var (mine, next) = (set.Lights[0].Tiles[0].AtlasRect, set.Lights[1].Tiles[0].AtlasRect);
        Assert.Equal(0, set.Lights[0].LightIndex);
        Assert.True(next.X == mine.Right && next.Y == mine.Y, $"the tiles lie side by side: {mine}, {next}");
        // the first light's map runs along +x to its tile's right edge: floor points near that edge have taps beyond it
        foreach (var x in new[] { 4.3f, 4.5f, 4.7f })
        {
            var point = new Vector3(x, 0, 0);
            Near(Reference(w, cam, point, Up, [0, 1]), At(p, cam, point), $"near the tile's edge at {point}");
        }
    });

    [Theory]
    [InlineData(0f, 1024)]
    [InlineData(1f, 1024)]    // the defaults
    [InlineData(4f, 1024)]
    [InlineData(1f, 128)]
    public void A_floor_lit_at_80_degrees_from_its_normal_has_no_shadowed_pixel(float softness, int size) => GpuThread.Run(() =>
    {
        // the floor casts too: every pixel of it compares against its own depth in the map
        foreach (var direction in new[] { new Vector3(MathF.Sin(80 * MathF.PI / 180), -MathF.Cos(80 * MathF.PI / 180), 0),
                     Vector3.Normalize(new Vector3(0.69f, -0.1736f, 0.69f)), new Vector3(0, -1, 0) })
        {
            var (w, cam) = Scene(new Vector3(0, 5, -10), new Vector3(0, 0, 8));
            using var _w = w;
            var sun = Sun(w, direction, brightness: 0.9f);
            sun.ShadowSoftness = softness;
            sun.ShadowSize = size;
            Floor(w, half: 300);
            var p = Render(w);
            Assert.Single(w.Renderer!.ShadowPass!.Set.Lights);
            var lit = Reference(w, cam, Vector3.Zero, Up, [0]);
            Assert.True(lit.R > Reference(w, cam, Vector3.Zero, Up, []).R + 20);
            var wrong = 0;
            var worst = lit;
            for (var y = Height / 2; y < Height; y++)       // the lower half of the picture is all floor
                for (var x = 0; x < Width; x++)
                {
                    var c = p[y * Width + x];
                    if (Math.Abs(c.R - lit.R) <= 2) continue;
                    wrong++;
                    if (c.R < worst.R) worst = c;
                }
            Assert.True(wrong == 0, $"light {direction}: {wrong} floor pixels are not fully lit ({lit}); the darkest is {worst}");
        }
    });

    [Fact]
    public void A_point_and_a_spot_light_leave_no_shadowed_pixel_on_an_empty_floor() => GpuThread.Run(() =>
    {
        foreach (var kind in new[] { LightKind.Point, LightKind.Spot })
        {
            var (w, cam) = Scene(new Vector3(0, 5, -10), new Vector3(0, 0, 4));
            using var _w = w;
            var light = w.CreateLight(kind);
            light.SetPosition(-6, 1.5f, 0);      // low over the floor: grazing light far from it
            if (kind == LightKind.Spot)
            {
                light.PointAt(new Vector3(10, 0, 4));
                light.SetConeAngles(170, 175);
            }
            light.Range = 6;
            light.Shadows = true;
            Floor(w, half: 300);
            var p = Render(w);
            Assert.Single(w.Renderer!.ShadowPass!.Set.Lights);
            var wrong = 0;
            var text = "";
            for (var y = Height / 2 + 8; y < Height; y += 3)
                for (var x = 2; x < Width; x += 3)
                {
                    // the floor point this pixel shows: the ray from the eye through the pixel, down to y = 0
                    var eye = cam.WorldMatrix.Translation;
                    var dir = Vector3.TransformNormal(new Vector3((x + 0.5f - Width / 2f) / (Width / 2f),
                        -(y + 0.5f - Height / 2f) / (Width / 2f), 1), cam.WorldMatrix);
                    var point = eye + dir * (-eye.Y / dir.Y);
                    var lit = Reference(w, cam, point, Up, [0]);
                    var c = p[y * Width + x];
                    if (Math.Abs(c.R - lit.R) <= 3) continue;
                    wrong++;
                    if (text.Length == 0) text = $"at {point} (pixel {x},{y}) expected {lit}, read {c}";
                }
            Assert.True(wrong == 0, $"{kind}: {wrong} floor pixels are not fully lit: {text}");
        }
    });

    [Fact]
    public void There_is_no_gap_wider_than_two_pixels_between_a_cube_and_its_shadow() => GpuThread.Run(() =>
    {
        var (w, cam) = Scene(new Vector3(2, 7, -9), new Vector3(0, 0, -1));
        using var _w = w;
        Sun(w, new Vector3(-0.6f, -1, -0.8f));   // towards the camera and to the left: the shadow lies in front of the cube
        Floor(w);
        var cube = Box(w, new Vector3(0, 1, 0)); // standing on the floor
        cube.Color = new Color(255, 0, 0);
        var p = Render(w);
        var dark = Reference(w, cam, Vector3.Zero, Up, []);
        var lit = Reference(w, cam, Vector3.Zero, Up, [0]);
        bool IsCube(Color c) => c.R > c.G + 20;
        bool IsDark(Color c) => !IsCube(c) && Math.Abs(c.R - dark.R) <= 2;
        // down the picture from the cube's front face (it faces away from the light), at three places along its base:
        // after the last cube pixel the floor must be in shadow within two pixels, and stay so for a while
        foreach (var baseX in new[] { -0.7f, -0.2f, 0.3f })
        {
            var (x, y) = PixelOf(cam, new Vector3(baseX, 0.3f, -1));
            Assert.True(IsCube(p[y * Width + x]), $"the cube's front face is at pixel {x},{y}");
            while (IsCube(p[y * Width + x])) y++;
            var gap = 0;
            while (!IsDark(p[(y + gap) * Width + x]) && gap < 20) gap++;
            Assert.True(gap <= 2, $"base x {baseX}: {gap} pixels between the cube and its shadow (column {x} from row {y}: " +
                $"{string.Join(" ", Enumerable.Range(0, 6).Select(k => p[(y + k) * Width + x].R))}; shadow {dark.R}, lit {lit.R})");
            for (var k = gap; k < gap + 4; k++)
                Assert.True(IsDark(p[(y + k) * Width + x]), $"base x {baseX}: the shadow holds below the cube (row {y + k})");
        }
        // and along the picture to the left of the cube's left face, at floor level
        {
            var (x, y) = PixelOf(cam, new Vector3(-1, 0.02f, -0.5f));
            while (IsCube(p[y * Width + x])) x--;
            var gap = 0;
            while (!IsDark(p[y * Width + x - gap]) && gap < 20) gap++;
            Assert.True(gap <= 2, $"{gap} pixels between the cube's left face and its shadow");
        }
    });
}
