using System.Numerics;
using Bolt.Scene;
using Bolt.Scene.Collision;
using Bolt.Scene.Geom;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// Terrain on the real GPU: chunks of 64x64 cells built when first seen and rebuilt when their heights change,
/// culled by the camera's view, lit with Blitz3D's normals when shading is on and with an up normal when off, painted
/// with the entity's brush and texture layers, and agreeing with the terrain's own hit test. Opens a window on screen
/// (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class TerrainSmokeTests(GpuFixture fixture)
{
    private const int Width = 256, Height = 192;

    private static void Gpu(Action test) => GpuThread.Run(test);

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

    private static CameraEntity Camera(World w)
    {
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.ClearColor = new Color(20, 24, 40);
        return cam;
    }

    /// <summary>The pixel <paramref name="cam"/> shows <paramref name="world"/> at.</summary>
    private static Color PixelAt(Color[] pixels, CameraEntity cam, Vector3 world)
    {
        var p = cam.Project(world) ?? throw new InvalidOperationException($"{world} is behind the camera");
        int x = (int)p.X, y = (int)p.Y;
        Assert.InRange(x, 0, Width - 1);
        Assert.InRange(y, 0, Height - 1);
        return pixels[y * Width + x];
    }

    private static int Brightness(Color c) => c.R + c.G + c.B;

    private static void Near(Color expected, Color actual, int tolerance, string what) =>
        Assert.True(Math.Abs(expected.R - actual.R) <= tolerance && Math.Abs(expected.G - actual.G) <= tolerance
            && Math.Abs(expected.B - actual.B) <= tolerance, $"expected {expected}, read {actual} {what}");

    private static WorldTexture Texture(int size, Func<int, int, Color> pixel)
    {
        var t = WorldTexture.Create(size, size);
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = pixel(x, y);
        t.GetFrame()!.SetPixels(0, 0, size, size, pixels);
        return t;
    }

    // ------------------------------------------------------------------ chunks: lazy, culled, rebuilt

    [Fact]
    public void Only_chunks_in_view_are_built_and_drawn() => Gpu(() =>
    {
        // A 2x2-chunk terrain (128 cells) with the camera at its middle, 2 above it. Looking up it sees no chunk; looking
        // along +x the two chunks with x 0..64 are behind it (their boxes end where the camera stands) and add no draw
        // call; looking along -x the other two.
        using var w = new World();
        var cam = Camera(w);
        var t = w.CreateTerrain(128);
        cam.SetPosition(64, 2, 64);

        cam.SetRotation(-90, 0, 0);
        Render(w);
        Assert.Equal(0, w.TrianglesRendered);
        Assert.Equal(0, t.ChunkBuilds);

        cam.SetRotation(0, -90, 0);
        Render(w);
        Assert.Equal(2 * 8192, w.TrianglesRendered);
        Assert.Equal(2, t.ChunkBuilds);
        Assert.True(t.IsChunkBuilt(1, 0) && t.IsChunkBuilt(1, 1) && !t.IsChunkBuilt(0, 0) && !t.IsChunkBuilt(0, 1));

        cam.SetRotation(0, 90, 0);
        Render(w);
        Assert.Equal(2 * 8192, w.TrianglesRendered);
        Assert.Equal(4, t.ChunkBuilds);

        // seen again: nothing rebuilt
        cam.SetRotation(0, -90, 0);
        Render(w);
        Assert.Equal(4, t.ChunkBuilds);
    });

    [Fact]
    public void SetHeight_changes_the_next_picture_and_rebuilds_only_the_chunks_it_touches() => Gpu(() =>
    {
        using var w = new World();
        var cam = Camera(w);
        cam.SetPosition(64, 150, 64);
        cam.SetRotation(90, 0, 0);
        cam.Zoom = 6;   // x and z 39..89 in view, a cell about 5 pixels
        var sun = w.CreateLight();
        sun.SetRotation(45, 90, 0);
        var t = w.CreateTerrain(128);
        t.SetScale(1, 2, 1);
        t.Color = new Color(128, 128, 128);
        t.Shading = true;
        var before = Render(w);
        Assert.Equal(4, t.ChunkBuilds);
        Assert.Equal(4 * 8192, w.TrianglesRendered);

        t.SetHeight(60, 60, 1);
        var after = Render(w);
        Assert.Equal(5, t.ChunkBuilds);
        var slope = new Vector3(60.5f, 1, 60);   // on the new slope facing the light
        Assert.True(Brightness(PixelAt(after, cam, slope)) > Brightness(PixelAt(before, cam, slope)) + 30,
            "the raised point's slope facing the light is brighter");
        Assert.Equal(PixelAt(before, cam, new Vector3(80, 0, 80)), PixelAt(after, cam, new Vector3(80, 0, 80)));

        // beside a chunk border the normal of the border vertex changes too: both chunks (x 64 needs x 65)
        t.SetHeight(65, 30, 1);
        Render(w);
        Assert.Equal(7, t.ChunkBuilds);

        // the corner shared by four chunks
        t.SetHeight(64, 64, 1);
        Render(w);
        Assert.Equal(11, t.ChunkBuilds);

        // grid points at the far edge are those at 0 (the last row and column wrap): x = 0 is drawn by chunk 0 at
        // x 0 and by chunk 1 at x 128
        t.SetHeight(0, 10, 1);
        Render(w);
        Assert.Equal(13, t.ChunkBuilds);

        // shading switched: every chunk again (its normals change)
        t.Shading = false;
        Render(w);
        Assert.Equal(17, t.ChunkBuilds);
    });

    [Fact]
    public void Released_chunks_are_built_again_and_a_freed_terrain_draws_nothing() => Gpu(() =>
    {
        using var w = new World();
        var cam = Camera(w);
        cam.SetPosition(32, 60, 32);
        cam.SetRotation(90, 0, 0);
        var t = w.CreateTerrain(64);
        Render(w);
        Assert.Equal(1, t.ChunkBuilds);
        Assert.Equal(8192, w.TrianglesRendered);

        w.ReleaseGraphics();
        Assert.False(t.IsChunkBuilt(0, 0));
        Render(w);
        Assert.Equal(2, t.ChunkBuilds);
        Assert.Equal(8192, w.TrianglesRendered);

        t.Free();
        Render(w);
        Assert.Equal(0, w.TrianglesRendered);
    });

    // ------------------------------------------------------------------ lighting

    /// <summary>A 2x2-chunk terrain with one raised grid point at the corner the four chunks share (so the hill's
    /// four cells are in four chunks), seen from straight above, lit from the +x side and above: shaded, the slope
    /// facing the light is brighter than the flat ground and the one facing away darker; unshaded, all alike.</summary>
    [Fact]
    public void A_hill_shaded_shows_its_slopes_lit_and_unlit() => Gpu(() =>
    {
        using var w = new World();
        var cam = Camera(w);
        cam.SetPosition(64, 8, 64);
        cam.SetRotation(90, 0, 0);
        cam.Zoom = 2;
        w.Ambient = new Color(40, 40, 40);
        var sun = w.CreateLight();
        sun.SetRotation(45, 90, 0);   // shining down at 45 degrees towards -x
        var t = w.CreateTerrain(128);
        t.SetScale(1, 2, 1);
        t.Color = new Color(160, 160, 160);
        t.SetHeight(64, 64, 1);
        Assert.True(-Entity.TFormVector(Vector3.UnitZ, sun, null).X > 0.5f);   // the light comes from the +x side
        Vector3 On(float x, float z) => new(x, t.TerrainY(x, 0, z), z);
        (Vector3 Lit, Vector3 Away, Vector3 Flat)[] samples =
            [(On(64.5f, 64.2f), On(63.5f, 64.2f), On(66.5f, 64.2f)), (On(64.5f, 63.8f), On(63.5f, 63.8f), On(66.5f, 63.8f))];

        t.Shading = true;
        var pixels = Render(w);
        Assert.Equal(4 * 8192, w.TrianglesRendered);
        foreach (var (lit, away, flat) in samples)
        {
            int l = Brightness(PixelAt(pixels, cam, lit)), a = Brightness(PixelAt(pixels, cam, away)), f = Brightness(PixelAt(pixels, cam, flat));
            Assert.True(l > f + 30, $"lit slope {l} not brighter than the flat ground {f}");
            Assert.True(a < f - 30, $"slope away {a} not darker than the flat ground {f}");
        }

        // unshaded: every normal up, so the slopes are lit as the flat ground (Blitz3D's up_normal)
        t.Shading = false;
        pixels = Render(w);
        foreach (var (lit, away, flat) in samples)
        {
            var f = PixelAt(pixels, cam, flat);
            Assert.True(Brightness(f) > 3 * 40 + 30, "the flat ground is lit");
            Near(f, PixelAt(pixels, cam, lit), 2, "on the slope facing the light");
            Near(f, PixelAt(pixels, cam, away), 2, "on the slope facing away");
        }
    });

    // ------------------------------------------------------------------ brush and texture layers

    [Fact]
    public void The_entity_brush_and_two_texture_layers_apply() => Gpu(() =>
    {
        // Texture coordinates (x, size - z) in both sets. Layer 0: a checker of 32-texel squares scaled 8 (4 cells a
        // square); layer 1, multiplied: red on its left half, green on its right, scaled 16 (the whole terrain). Seen
        // from above, full bright, at cell centres away from every texel edge.
        using var w = new World();
        var cam = Camera(w);
        cam.SetPosition(8, 12, 8);
        cam.SetRotation(90, 0, 0);
        var t = w.CreateTerrain(16);
        var checker = Texture(64, (x, y) => (x / 32 + y / 32) % 2 == 0 ? Color.White : new Color(64, 64, 64));
        checker.Scale = new Vector2(8, 8);
        var halves = Texture(64, (x, _) => x < 32 ? new Color(255, 0, 0) : new Color(0, 255, 0));
        halves.Scale = new Vector2(16, 16);
        halves.Blend = LayerBlend.Multiply;
        t.SetTexture(checker, layer: 0);
        t.SetTexture(halves, layer: 1);
        t.Effects = MaterialEffects.FullBright;
        var pixels = Render(w);
        try
        {
            // cell (x, z): checker square (x / 4, (16 - z) / 4), white when their sum is even; red for x < 8
            Near(new Color(64, 0, 0), PixelAt(pixels, cam, new Vector3(2, 0, 2)), 6, "at (2,2): dark square, red half");
            Near(new Color(255, 0, 0), PixelAt(pixels, cam, new Vector3(6, 0, 2)), 6, "at (6,2): white square, red half");
            Near(new Color(0, 64, 0), PixelAt(pixels, cam, new Vector3(10, 0, 2)), 6, "at (10,2): dark square, green half");
            Near(new Color(0, 255, 0), PixelAt(pixels, cam, new Vector3(14, 0, 2)), 6, "at (14,2): white square, green half");
            Near(new Color(255, 0, 0), PixelAt(pixels, cam, new Vector3(2, 0, 6)), 6, "at (2,6): white square, red half");

            // the entity colour multiplies everything
            t.Color = new Color(128, 128, 128);
            pixels = Render(w);
            Near(new Color(128, 0, 0), PixelAt(pixels, cam, new Vector3(6, 0, 2)), 6, "at (6,2) in half colour");
        }
        finally
        {
            checker.Free();
            halves.Free();
        }
    });

    [Fact]
    public void An_alpha_terrain_is_drawn_blended() => Gpu(() =>
    {
        using var w = new World();
        var cam = Camera(w);
        cam.ClearColor = new Color(0, 0, 200);
        cam.SetPosition(8, 12, 8);
        cam.SetRotation(90, 0, 0);
        var t = w.CreateTerrain(16);
        t.Effects = MaterialEffects.FullBright;
        t.Color = new Color(200, 0, 0);
        t.Alpha = 0.5f;
        var pixels = Render(w);
        Near(new Color(100, 0, 100), PixelAt(pixels, cam, new Vector3(8, 0, 8)), 4, "half red over blue");
    });

    // ------------------------------------------------------------------ picture and collisions agree

    [Fact]
    public void A_pick_through_a_pixel_hits_the_cell_the_pixel_shows() => Gpu(() =>
    {
        // Each cell coloured by its own texel (column x, row 15 - z: R = 16 x + 8, G = 16 (15 - z) + 8), full bright, on
        // hills; the ray from the eye through a pixel centre, hit-tested as LinePick does, must hit the cell the pixel
        // shows (away from cell edges, where filtering blends) at the height TerrainY gives there.
        using var w = new World();
        var cam = Camera(w);
        cam.SetPosition(-2, 9, -2);
        cam.PointAt(new Vector3(9, 0, 9));
        var t = w.CreateTerrain(16);
        for (int z = 0; z < 16; z++)
            for (int x = 0; x < 16; x++)
                t.SetHeight(x, z, (MathF.Sin(x * 0.7f) * MathF.Cos(z * 0.5f) + 1) / 2);
        t.SetScale(1, 3, 1);
        var cells = Texture(16, (x, y) => new Color((byte)(x * 16 + 8), (byte)(y * 16 + 8), 0));
        cells.Scale = new Vector2(16, 16);
        t.SetTexture(cells);
        t.Effects = MaterialEffects.FullBright;
        try
        {
            var pixels = Render(w);
            var fw = 2 * cam.Near / cam.Zoom;
            var fh = fw * Height / Width;
            int compared = 0, hits = 0;
            for (int py = 1; py < Height; py += 3)
                for (int px = 1; px < Width; px += 3)
                {
                    var near = new Vector3(((px + 0.5f) / Width - 0.5f) * fw, (0.5f - (py + 0.5f) / Height) * fh, cam.Near);
                    var o = Entity.TFormPoint(Vector3.Zero, cam, null);
                    var d = Entity.TFormPoint(near * 100, cam, null) - o;
                    var line = new BLine(BVector.FromNumerics(o), BVector.FromNumerics(d));
                    var result = HitResult.None;
                    if (!t.TestHit(new HitQuery(line, 0, t.WorldTform), ref result)) continue;
                    hits++;
                    var at = (line * result.Time).ToNumerics();
                    var (drawn, twist) = DrawnHeight(t, at.X, at.Z);
                    Assert.True(MathF.Abs(at.Y - 3 * drawn) < 1e-3f, $"pick at {at}, the drawn triangle at {3 * drawn}");
                    // TerrainY interpolates the cell's corners bilinearly, the triangles linearly: they differ by at
                    // most a quarter of the cell's twist
                    Assert.True(MathF.Abs(at.Y - t.TerrainY(at.X, 0, at.Z)) <= 3 * twist / 4 + 1e-3f,
                        $"pick at {at}, TerrainY {t.TerrainY(at.X, 0, at.Z)}");
                    float fx = at.X - MathF.Floor(at.X), fz = at.Z - MathF.Floor(at.Z);
                    if (fx < 0.25f || fx > 0.75f || fz < 0.25f || fz > 0.75f) continue;
                    // texel (u, v) = (x, 16 - z) -> column x, row 15 - z; the cells at the terrain's edges blend with
                    // the texels across the wrap (bilinear filtering), so they are left out
                    int cx = (int)MathF.Floor(at.X), cz = (int)MathF.Floor(at.Z);
                    if (cx == 0 || cx == 15 || cz == 0 || cz == 15) continue;
                    var c = pixels[py * Width + px];
                    Assert.True(Math.Abs(c.R - (cx * 16 + 8)) <= 6 && Math.Abs(c.G - ((15 - cz) * 16 + 8)) <= 6,
                        $"pixel ({px},{py}) shows {c}, the pick hit cell ({cx},{cz}) at {at}");
                    compared++;
                }
            Assert.True(hits > 1000, $"only {hits} pixels hit the terrain");
            Assert.True(compared > 200, $"only {compared} pixels compared");
        }
        finally
        {
            cells.Free();
        }
    });

    /// <summary>The height (terrain space) of the drawn triangle over (<paramref name="x"/>, <paramref name="z"/>) by
    /// Blitz3D's diagonal rule (x + z even: cut from (x,z) to (x+1,z+1); odd: from (x+1,z) to (x,z+1)), and the cell's
    /// twist |h00 + h11 - h10 - h01|.</summary>
    private static (float Height, float Twist) DrawnHeight(Terrain t, float x, float z)
    {
        int cx = (int)MathF.Floor(x), cz = (int)MathF.Floor(z);
        float fx = x - cx, fz = z - cz;
        float h00 = t.GetHeight(cx, cz), h10 = t.GetHeight(cx + 1, cz), h01 = t.GetHeight(cx, cz + 1), h11 = t.GetHeight(cx + 1, cz + 1);
        float h;
        if ((cx + cz) % 2 == 0)
            h = fx >= fz ? h00 + (h10 - h00) * fx + (h11 - h10) * fz : h00 + (h01 - h00) * fz + (h11 - h01) * fx;
        else
            h = fx + fz <= 1 ? h00 + (h10 - h00) * fx + (h01 - h00) * fz : h11 + (h01 - h11) * (1 - fx) + (h10 - h11) * (1 - fz);
        return (h, MathF.Abs(h00 + h11 - h10 - h01));
    }

    // ------------------------------------------------------------------ baselines

    public static TheoryData<string> Scenes() => new() { "terrain-shaded", "terrain-unshaded", "terrain-textured" };

    [Theory]
    [MemberData(nameof(Scenes))]
    public void The_terrain_looks_as_recorded(string scene) => Gpu(() =>
    {
        // Rolling hills on a 128-cell terrain (four chunks) under a warm sun; shaded, unshaded, and shaded with a
        // checker scaled over 8 cells and a large green-brown detail layer multiplied over it.
        using var w = new World();
        var cam = Camera(w);
        cam.SetPosition(64, 30, 4);
        cam.PointAt(new Vector3(64, 0, 64));
        cam.ClearColor = new Color(110, 150, 200);
        w.Ambient = new Color(50, 50, 60);
        var sun = w.CreateLight();
        sun.SetRotation(40, 60, 0);
        sun.Color = new Color(255, 230, 200);
        var t = w.CreateTerrain(128);
        for (int z = 0; z < 128; z++)
            for (int x = 0; x < 128; x++)
                t.SetHeight(x, z, (MathF.Sin(x * 0.11f) * MathF.Cos(z * 0.07f) + MathF.Sin((x + z) * 0.05f) + 2) / 4);
        t.SetScale(1, 24, 1);
        t.Shading = scene != "terrain-unshaded";
        var textures = new List<WorldTexture>();
        if (scene == "terrain-textured")
        {
            var checker = Texture(32, (x, y) => (x / 16 + y / 16) % 2 == 0 ? new Color(230, 230, 230) : new Color(150, 150, 150));
            checker.Scale = new Vector2(8, 8);
            var detail = Texture(32, (x, y) => new Color((byte)(120 + x * 4), (byte)(200 - y * 3), 80));
            detail.Scale = new Vector2(128, 128);
            t.SetTexture(checker, layer: 0);
            t.SetTexture(detail, layer: 1);
            textures.Add(checker);
            textures.Add(detail);
        }
        else
        {
            t.Color = new Color(120, 190, 90);
        }
        var pixels = Render(w);
        foreach (var x in textures) x.Free();
        PictureBaseline.Check(scene, pixels, Width, Height);
    });
}
