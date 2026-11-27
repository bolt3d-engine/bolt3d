using System.Numerics;
using Bolt.Scene;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// Mirrors on the real GPU: where the reflection lands against what real Blitz3D drew (confirmed on Blitz3D 1.98,
/// tools/BlitzOracle, 2026-11-27, ReadPixel runs of one column or row of a 320x240 picture; not pictures: within one
/// pixel for the half-pixel offset of Direct3D, at <see cref="World.MirrorScale"/> 1), what the mirror pass draws
/// (planes back-facing in it, two mirrors, a camera that keeps colour, a tilted mirror, lighting, sprites), the
/// order clear, reflection, scene (also antialiased), the reflection's resolution, the mirror target's life, and a
/// baseline. Opens a window on screen (the shared one of the "Gpu" collection).
/// </summary>
/// <remarks>
/// The Blitz program behind the oracle numbers: <c>Graphics3D 320,240,0,2</c>; camera at (0,1,-4), clear colour
/// (0,0,64); a red full-bright cube (CreateCube) at (0,2,6); <c>CreateMirror()</c> at the origin. Then, one at a
/// time: a plane with a 2x2 green/black checker texture, alpha 0.5, full bright (A); instead a yellow full-bright
/// plane at y = -3 and no cube (B), then with FX 1+16 (two-sided); a second mirror at y = 0.5 (C); the camera not
/// clearing colour over a green buffer (D); the mirror rolled 30 (E); the cube lit (FX 0) by a light turned (90,0,0)
/// (F).
/// </remarks>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class MirrorSmokeTests(GpuFixture fixture)
{
    private const int Width = 320, Height = 240;
    private static readonly Color Clear = new(0, 0, 64);
    private static readonly Color Red = new(255, 0, 0);

    private Color[] Render(World w, int width = Width, int height = Height, Color? background = null)
    {
        using var rt = RenderTarget.Create(width, height, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(background ?? Color.Black);
        w.Render(f);
        var pixels = new Color[width * height];
        f.ReadPixels(0, 0, width, height, pixels);
        return pixels;
    }

    private static Color At(Color[] p, int x, int y, int width = Width) => p[y * width + x];

    private static void Near(Color expected, Color actual, string what, int tolerance = 2)
    {
        bool near = Math.Abs(expected.R - actual.R) <= tolerance && Math.Abs(expected.G - actual.G) <= tolerance &&
            Math.Abs(expected.B - actual.B) <= tolerance;
        Assert.True(near, $"{what}: expected {expected}, read {actual}");
    }

    /// <summary>The runs of red (R above 128, G below 128) along a column or row, as (first, last).</summary>
    private static List<(int First, int Last)> RedRuns(Color[] p, int fixedAt, bool column)
    {
        var runs = new List<(int, int)>();
        int n = column ? Height : Width, start = -1;
        for (int i = 0; i <= n; i++)
        {
            var red = i < n && (column ? At(p, fixedAt, i) : At(p, i, fixedAt)) is { R: > 128, G: < 128 };
            if (red && start < 0) start = i;
            if (!red && start >= 0) { runs.Add((start, i - 1)); start = -1; }
        }
        return runs;
    }

    /// <summary>The runs are Blitz3D's, each end within one pixel.</summary>
    private static void AssertRuns((int First, int Last)[] blitz, List<(int First, int Last)> ours, string what, int slack = 1)
    {
        var text = string.Join(" ", ours);
        Assert.True(blitz.Length == ours.Count, $"{what}: Blitz3D {string.Join(" ", blitz)}, ours {text}");
        for (int k = 0; k < blitz.Length; k++)
            Assert.True(Math.Abs(blitz[k].First - ours[k].First) <= slack && Math.Abs(blitz[k].Last - ours[k].Last) <= slack,
                $"{what}: Blitz3D {string.Join(" ", blitz)}, ours {text}");
    }

    private static (World World, CameraEntity Camera, Model Cube, Mirror Mirror) Scene(float mirrorScale = 1)
    {
        var w = new World { MirrorScale = mirrorScale };
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.ClearColor = Clear;
        cam.SetPosition(0, 1, -4);
        var cube = w.CreateCube();
        cube.Color = Red;
        cube.Effects = MaterialEffects.FullBright;
        cube.SetPosition(0, 2, 6);
        return (w, cam, cube, w.CreateMirror());
    }

    private static Bolt.Scene.Plane CheckerPlane(World w)
    {
        var tex = WorldTexture.Create(2, 2, TextureFlags.Color);
        tex.SetPixels(0, [new Color(0, 255, 0), new Color(0, 0, 0), new Color(0, 0, 0), new Color(0, 255, 0)]);
        var p = w.CreatePlane();
        p.SetTexture(tex);
        tex.Free();
        p.Alpha = 0.5f;
        p.Effects = MaterialEffects.FullBright;
        return p;
    }

    // ---------------------------------------------------------------- against real Blitz3D

    [Fact] public void The_reflection_lands_where_Blitz3D_puts_it() => GpuThread.Run(() =>
    {
        var (w, _, _, mirror) = Scene();
        using var _w = w;
        var p = Render(w);
        // Blitz3D: column 160 red 85-119 (the cube) and 150-191 (its reflection); row 170 red 143-177
        AssertRuns([(85, 119), (150, 191)], RedRuns(p, 160, column: true), "column 160");
        AssertRuns([(143, 177)], RedRuns(p, 170, column: false), "row 170");
        Assert.Equal(24, w.TrianglesRendered);   // Blitz3D: 24 (12 + 12 reflected)
        mirror.Hidden = true;
        p = Render(w);
        AssertRuns([(85, 119)], RedRuns(p, 160, column: true), "column 160 without the mirror");
        Assert.Equal(12, w.TrianglesRendered);
    });

    /// <summary>The half-transparent plane at the mirror is drawn in the camera's pass over the reflection (Blitz3D:
    /// 7F4000-ish over the reflected cube, 004020-ish elsewhere below the horizon), and it is not in the reflected pass
    /// (seen from below there): 26 triangles.</summary>
    [Fact] public void A_half_transparent_floor_at_the_mirror_shows_the_reflection_through_it() => GpuThread.Run(() =>
    {
        var (w, _, _, _) = Scene();
        using var _w = w;
        CheckerPlane(w);
        var p = Render(w);
        Assert.Equal(26, w.TrianglesRendered);   // Blitz3D: 26
        foreach (var y in new[] { 155, 170, 185 })
            Assert.InRange(At(p, 160, y).R, 126, 129);            // Blitz3D: 7F
        foreach (var y in new[] { 125, 140, 200, 230 })
            Assert.Equal((0, 32), (At(p, 160, y).R, At(p, 160, y).B));   // Blitz3D: 00..20, the clear colour halved
        Near(Red, At(p, 160, 100), "the cube itself");
    });

    /// <summary>Blitz3D's reflected pass flips culling and a plane's polygon is built from the view's corners, so a
    /// plane is back-facing in a mirror: a plane below the mirror (above the reflected eye, so drawn and counted: 4
    /// triangles) does not show in the reflection, the upper half of the view; two-sided (FX 16) it does.</summary>
    [Fact] public void A_plane_below_the_mirror_is_back_facing_in_the_reflection() => GpuThread.Run(() =>
    {
        var (w, _, cube, _) = Scene();
        using var _w = w;
        cube.Hidden = true;
        var plane = w.CreatePlane();
        plane.Color = new Color(255, 255, 0);
        plane.Effects = MaterialEffects.FullBright;
        plane.SetPosition(0, -3, 0);
        var p = Render(w);
        Assert.Equal(4, w.TrianglesRendered);   // Blitz3D: 4
        Near(Clear, At(p, 160, 60), "upper half: no reflected plane");    // Blitz3D: 0-120 000040
        Near(new Color(255, 255, 0), At(p, 160, 200), "the plane itself");
        plane.Effects = MaterialEffects.FullBright | MaterialEffects.TwoSided;
        p = Render(w);
        Near(new Color(255, 255, 0), At(p, 160, 60), "upper half: the two-sided plane reflected");   // Blitz3D: 0-119 FFFF00
        Near(new Color(255, 255, 0), At(p, 160, 5), "top row");
    });

    /// <summary>Two mirrors draw into one picture with shared depth, as Blitz3D's two passes into one viewport: the
    /// reflections through y = 0 and y = 0.5 together cover rows 135-191 of column 160 (Blitz3D).</summary>
    [Fact] public void Two_mirrors_draw_both_reflections() => GpuThread.Run(() =>
    {
        var (w, _, _, _) = Scene();
        using var _w = w;
        w.CreateMirror().SetPosition(0, 0.5f, 0);
        var p = Render(w);
        AssertRuns([(85, 119), (135, 191)], RedRuns(p, 160, column: true), "column 160");
        Assert.Equal(36, w.TrianglesRendered);   // Blitz3D: 36
    });

    /// <summary>A camera that keeps colour: the reflection is drawn over what the viewport held (green), which stays
    /// where the reflection drew nothing (Blitz3D: 008000 there, the reflected cube red at 150-191).</summary>
    [Fact] public void A_camera_that_keeps_colour_gets_the_reflection_over_the_old_picture() => GpuThread.Run(() =>
    {
        var (w, cam, _, _) = Scene();
        using var _w = w;
        cam.ClearColorEnabled = false;
        var green = new Color(0, 128, 0);
        var p = Render(w, background: green);
        AssertRuns([(85, 119), (150, 191)], RedRuns(p, 160, column: true), "column 160");
        Near(green, At(p, 160, 40), "kept above");
        Near(green, At(p, 160, 130), "kept between");
        Near(green, At(p, 160, 220), "kept below");
    });

    /// <summary>A camera that keeps colour composites its reflection by the target's alpha: an opaque reflected cube
    /// whose vertex colours carry alpha 0.5 (FX 2 without FX 32: the alpha is not used, the cube is drawn opaque, as on
    /// Blitz3D) must show as solid red there, not half over the old picture.</summary>
    [Fact] public void An_opaque_reflection_with_vertex_alpha_covers_the_old_picture() => GpuThread.Run(() =>
    {
        var (w, cam, cube, _) = Scene();
        using var _w = w;
        cam.ClearColorEnabled = false;
        cube.Effects = MaterialEffects.FullBright | MaterialEffects.VertexColor;
        foreach (var s in cube.Surfaces)
            for (var v = 0; v < s.VertexCount; v++)
                s.SetColor(v, 255, 0, 0, 0.5f);
        var green = new Color(0, 128, 0);
        var p = Render(w, background: green);
        Near(Red, At(p, 160, 100), "the cube itself");
        Near(Red, At(p, 160, 170), "its reflection");
    });

    /// <summary>The mirror rolled 30 degrees (Blitz3D: row 170 red at columns 181-202, row 190 none; column 160 only
    /// the cube itself).</summary>
    [Fact] public void A_tilted_mirror_reflects_where_Blitz3D_does() => GpuThread.Run(() =>
    {
        var (w, _, _, mirror) = Scene();
        using var _w = w;
        mirror.SetRotation(0, 0, 30);
        var p = Render(w);
        AssertRuns([(181, 202)], RedRuns(p, 170, column: false), "row 170");
        AssertRuns([], RedRuns(p, 190, column: false), "row 190");
        AssertRuns([(85, 119)], RedRuns(p, 160, column: true), "column 160");
    });

    /// <summary>Lights are the world's in the reflected pass too: the lit cube's face toward the camera is ambient
    /// only (light shining down), in the reflection as well (Blitz3D: 7F0000 at 85-119 and 150-191).</summary>
    [Fact] public void The_reflection_is_lit_by_the_same_lights() => GpuThread.Run(() =>
    {
        var (w, _, cube, _) = Scene();
        using var _w = w;
        cube.Effects = MaterialEffects.None;
        w.CreateLight().SetRotation(90, 0, 0);
        var p = Render(w);
        Near(new Color(127, 0, 0), At(p, 160, 100), "the cube");
        Near(new Color(127, 0, 0), At(p, 160, 170), "its reflection");
        Near(Clear, At(p, 160, 135), "between");
    });

    // ---------------------------------------------------------------- our own

    /// <summary>A sprite (its quad's winding swapped in the reflected pass) shows in the mirror.</summary>
    [Fact] public void A_sprite_shows_in_the_mirror() => GpuThread.Run(() =>
    {
        var (w, _, cube, _) = Scene();
        using var _w = w;
        cube.Hidden = true;
        var s = w.CreateSprite();
        s.Color = Red;
        s.SetPosition(0, 2, 6);
        var p = Render(w);
        Near(Red, At(p, 160, 100), "the sprite");
        Near(Red, At(p, 160, 165), "its reflection");
    });

    /// <summary>The reflection is upside down (a green cube on top of the red one is below it in the reflection), at
    /// half resolution by default (the mirror target is 160x120 and the reflection's edges are soft: linear
    /// filtering), and at scale 1 pixel-sharp (every pixel of the reflected cube's row is exactly red or exactly the
    /// clear colour).</summary>
    [Fact] public void The_reflection_is_upside_down_and_half_resolution_by_default() => GpuThread.Run(() =>
    {
        var (w, _, cube, _) = Scene(mirrorScale: 0.5f);
        using var _w = w;
        var top = w.CreateCube(cube);
        top.SetPosition(0, 1.5f, 0);
        top.SetScale(0.5f, 0.5f, 0.5f);
        top.Color = new Color(0, 255, 0);
        top.Effects = MaterialEffects.FullBright;
        var p = Render(w);
        Assert.Equal((160, 120), (w.Renderer!.MirrorTarget!.Width, w.Renderer.MirrorTarget.Height));
        Assert.Equal(TextureFilter.Linear, w.Renderer.MirrorTarget.Texture.Filter);
        int FirstRow(Func<Color, bool> test, int from, int to)
        {
            for (int y = from; y < to; y++) if (test(At(p, 160, y))) return y;
            return -1;
        }
        bool IsGreen(Color c) => c is { G: > 128, R: < 128 };
        bool IsRed(Color c) => c is { R: > 128, G: < 128 };
        Assert.True(FirstRow(IsGreen, 0, 120) < FirstRow(IsRed, 0, 120), "green above red in the scene");
        Assert.True(FirstRow(IsRed, 121, 240) < FirstRow(IsGreen, 121, 240), "red above green in the reflection");
        Assert.True(FirstRow(IsRed, 121, 240) > 0 && FirstRow(IsGreen, 121, 240) > 0, "both reflected");
        var softA = Row170().Count(c => c != Red && c != Clear);
        Assert.True(softA >= 2, $"{softA} blended pixels on the reflection's edges at scale 0.5");

        w.MirrorScale = 1;
        p = Render(w);
        Assert.Equal((320, 240), (w.Renderer.MirrorTarget!.Width, w.Renderer.MirrorTarget.Height));
        Assert.Equal(TextureFilter.Nearest, w.Renderer.MirrorTarget.Texture.Filter);
        Assert.All(Row170(), c => Assert.True(c == Red || c == Clear, $"{c} is neither red nor the clear colour"));

        IEnumerable<Color> Row170() => Enumerable.Range(0, Width).Select(x => At(p, x, 170) with { A = 255 });
    });

    /// <summary>One mirror target for every camera, sized to the largest scaled viewport; each camera's reflection in
    /// its own viewport.</summary>
    [Fact] public void Two_cameras_share_the_mirror_target() => GpuThread.Run(() =>
    {
        var (w, left, _, _) = Scene(mirrorScale: 0.5f);
        using var _w = w;
        left.SetViewport(0, 0, 160, 240);
        var right = w.CreateCamera();
        right.SetViewport(160, 0, 160, 240);
        right.ClearColor = Clear;
        right.SetPosition(0, 1, -4);
        var p = Render(w);
        Assert.Equal((80, 120), (w.Renderer!.MirrorTarget!.Width, w.Renderer.MirrorTarget.Height));
        // reflected cube rows 138-156 of a 160x240 viewport (front face 9 away: 120 + 80 * y / z)
        foreach (var x in new[] { 80, 240 })
        {
            Near(Red, At(p, x, 147), $"reflection in the viewport at {x}");
            Near(Red, At(p, x, 110), $"cube in the viewport at {x}");
            Near(Clear, At(p, x, 60), $"clear in the viewport at {x}");
        }
    });

    /// <summary>A smaller camera after a larger one uses the corner of the shared mirror target: the larger camera's
    /// reflection (its red clear colour) beyond that corner must not bleed into the smaller one's right and bottom
    /// edges through linear filtering.</summary>
    [Fact] public void A_smaller_camera_s_reflection_does_not_bleed_from_the_rest_of_the_target() => GpuThread.Run(() =>
    {
        var (w, big, cube, _) = Scene(mirrorScale: 0.5f);
        using var _w = w;
        cube.Hidden = true;
        big.ClearColor = Red;
        var blue = new Color(0, 0, 255);
        var small = w.CreateCamera();
        small.SetViewport(160, 0, 160, 120);
        small.ClearColor = blue;
        small.SetPosition(0, 1, -4);
        var p = Render(w);
        Assert.Equal((160, 120), (w.Renderer!.MirrorTarget!.Width, w.Renderer.MirrorTarget.Height));
        for (var y = 0; y < 120; y++) Near(blue, At(p, 319, y), $"right edge at row {y}");
        for (var x = 160; x < 320; x++) Near(blue, At(p, x, 119), $"bottom edge at column {x}");
        Near(Red, At(p, 100, 200), "the larger camera");
    });

    /// <summary>The order clear, reflection, scene holds when antialiased: the half-transparent floor is over the
    /// reflection as without antialiasing.</summary>
    [Fact] public void Antialiased_the_reflection_is_still_the_background() => GpuThread.Run(() =>
    {
        var (w, _, _, _) = Scene();
        using var _w = w;
        CheckerPlane(w);
        w.Antialias = true;
        var p = Render(w);
        // A device without multisampling draws plainly: then there is nothing to check here (xUnit 2 cannot skip).
        if (w.Renderer!.MultisamplingUnavailable) return;
        Assert.True(w.Renderer.LastRenderAntialiased, "the render was not multisampled");
        foreach (var y in new[] { 155, 170, 185 })
            Assert.InRange(At(p, 160, y).R, 126, 129);
        Assert.Equal((0, 32), (At(p, 160, 140).R, At(p, 160, 140).B));
        Near(Red, At(p, 160, 100), "the cube itself");
        Near(Clear, At(p, 160, 40), "the sky");
    });

    /// <summary>Review Focus 2: the mirror target is freed with the last mirror, between renders, and rendering goes
    /// on without it; <see cref="World.ReleaseGraphics"/> and <see cref="World.Dispose"/> free it too.</summary>
    [Fact] public void Freeing_the_last_mirror_frees_its_target() => GpuThread.Run(() =>
    {
        var (w, _, _, mirror) = Scene();
        using var _w = w;
        var copy = mirror.Copy();
        Render(w);
        var target = w.Renderer!.MirrorTarget!;
        mirror.Free();
        Assert.Same(target, w.Renderer.MirrorTarget);   // the copy still reflects
        Assert.False(target.IsDisposed);
        copy.Free();
        Assert.True(target.IsDisposed);
        Assert.Null(w.Renderer.MirrorTarget);
        var p = Render(w);
        AssertRuns([(85, 119)], RedRuns(p, 160, column: true), "no reflection");
        Assert.Null(w.Renderer.MirrorTarget);

        var again = w.CreateMirror();
        Render(w);
        target = w.Renderer.MirrorTarget!;
        w.ReleaseGraphics();
        Assert.True(target.IsDisposed);
        p = Render(w);
        AssertRuns([(85, 119), (150, 191)], RedRuns(p, 160, column: true), "reflection after ReleaseGraphics");
        target = w.Renderer.MirrorTarget!;
        w.Dispose();
        Assert.True(target.IsDisposed);
        _ = again;
    });

    /// <summary>The mesh layer's <see cref="Bolt.Camera.Mirrored"/>: clockwise triangles are culled and
    /// counter-clockwise ones drawn.</summary>
    [Fact] public void A_mirrored_camera_culls_the_other_side() => GpuThread.Run(() =>
    {
        Vertex3D V(float x, float y) => new() { Position = new Vector3(x, y, 5), Normal = new Vector3(0, 0, -1), Color = Color.White };
        // top left, top right, bottom right of a view 10 wide at z = 5: clockwise on screen
        using var clockwise = Mesh.Create([V(-5, 5), V(5, 5), V(5, -5)], [0u, 1u, 2u]);
        using var counter = Mesh.Create([V(-5, 5), V(5, 5), V(5, -5)], [0u, 2u, 1u]);
        var material = new Material { Effects = MaterialEffects.FullBright };
        var scene = new SceneSettings();
        Color Draw(Mesh mesh, bool mirrored)
        {
            using var rt = RenderTarget.Create(32, 32, depth: true);
            using var f = fixture.Window.BeginFrame(Color.Black);
            f.SetTarget(rt);
            f.Clear(Color.Black);
            f.DrawMesh(mesh, material, Matrix4x4.Identity, new Camera { Mirrored = mirrored }, scene);
            var px = new Color[32 * 32];
            f.ReadPixels(0, 0, 32, 32, px);
            return px[10 * 32 + 20];   // inside the triangle's upper right half
        }
        Near(Color.White, Draw(clockwise, false), "clockwise, plain");
        Near(Color.Black, Draw(counter, false), "counter-clockwise, plain");
        Near(Color.Black, Draw(clockwise, true), "clockwise, mirrored");
        Near(Color.White, Draw(counter, true), "counter-clockwise, mirrored");
    });

    /// <summary>A terrain (chunks chosen and built per camera view) shows in the mirror: a flat two-sided red terrain
    /// at y = 2, x -2..2, z 4..8, is seen from below by the camera (rows 100-107 of column 160, by projection) and
    /// again in the reflection, below the horizon (rows 160-180), with its triangles counted in both passes.</summary>
    [Fact] public void A_terrain_shows_in_the_mirror() => GpuThread.Run(() =>
    {
        var (w, _, cube, mirror) = Scene();
        using var _w = w;
        cube.Hidden = true;
        var t = w.CreateTerrain(4);
        t.Color = Red;
        t.Effects = MaterialEffects.FullBright | MaterialEffects.TwoSided;
        t.SetPosition(-2, 2, 4);
        var p = Render(w);
        Near(Red, At(p, 160, 104), "the terrain");
        Near(Red, At(p, 160, 170), "its reflection");
        Near(Clear, At(p, 160, 130), "between the two");
        var both = w.TrianglesRendered;
        mirror.Hidden = true;
        p = Render(w);
        Near(Red, At(p, 160, 104), "the terrain without the mirror");
        Near(Clear, At(p, 160, 170), "no reflection without the mirror");
        Assert.True(w.TrianglesRendered > 0);
        Assert.Equal(2 * w.TrianglesRendered, both);
    });

    /// <summary>A scissor the caller left on the frame (it clips 2D drawing only) cuts neither the reflected pass nor
    /// the picture of it drawn into the viewport, and is back afterwards.</summary>
    [Fact] public void The_callers_scissor_does_not_cut_the_reflection() => GpuThread.Run(() =>
    {
        var (w, _, _, _) = Scene();
        using var _w = w;
        using var rt = RenderTarget.Create(Width, Height, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        f.Scissor = new Rect(0, 0, 8, 8);
        w.Render(f);
        Assert.Equal(new Rect(0, 0, 8, 8), f.Scissor);
        f.Scissor = null;
        var p = new Color[Width * Height];
        f.ReadPixels(0, 0, Width, Height, p);
        AssertRuns([(85, 119), (150, 191)], RedRuns(p, 160, column: true), "column 160");
    });

    // ---------------------------------------------------------------- baseline

    /// <summary>A shiny red sphere above a mirror floor under a half-transparent checker plane, lit from above at an
    /// angle: the reflection (at the default half resolution) shows the sphere upside down through the floor.</summary>
    [Fact] public void A_sphere_over_a_mirror_floor_looks_as_recorded() => GpuThread.Run(() =>
    {
        const int width = 256, height = 192;
        using var w = new World();
        w.SetDefaultViewport(0, 0, width, height);
        var cam = w.CreateCamera();
        cam.ClearColor = new Color(20, 30, 60);
        cam.SetPosition(0, 3, -6);
        cam.SetRotation(20, 0, 0);
        w.CreateLight().SetRotation(45, 30, 0);
        var sphere = w.CreateSphere(16);
        sphere.Color = Red;
        sphere.Shininess = 1;
        sphere.SetPosition(0, 1.5f, 0);
        var floor = CheckerPlane(w);
        floor.SetScale(0.5f, 1, 0.5f);
        w.CreateMirror();
        PictureBaseline.Check("mirror-sphere-floor", Render(w, width, height), width, height);
    });
}
