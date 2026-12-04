using System.Numerics;
using Bolt.Scene;
using Plane = Bolt.Scene.Plane;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// Planes on the real GPU: which pixels a plane covers and where its checker texture's white squares fall, against
/// what real Blitz3D drew (confirmed on Blitz3D 1.98, tools/BlitzOracle, 2026-11-26: the same scenes, read back with
/// ReadPixelFast; not pictures, but covered pixels, <see cref="PlaneOracleData"/>), the polygon's engine mesh, and
/// the two plane baselines. Opens a window on screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class PlaneSmokeTests(GpuFixture fixture)
{
    private const int Width = 160, Height = 120;

    private Color[] Render(World w, int width = Width, int height = Height)
    {
        using var rt = RenderTarget.Create(width, height, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        w.Render(f);
        var pixels = new Color[width * height];
        f.ReadPixels(0, 0, width, height, pixels);
        return pixels;
    }

    private static WorldTexture Checker()
    {
        var t = WorldTexture.Create(64, 64, TextureFlags.Color);
        var pixels = new Color[64 * 64];
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
                pixels[y * 64 + x] = (x < 32) == (y < 32) ? Color.White : new Color(0, 0, 0);
        t.SetPixels(0, pixels);
        return t;
    }

    // ---------------------------------------------------------------- against real Blitz3D

    /// <summary>
    /// The Blitz program (one camera, viewport 160x120, clear colour blue; one plane, full bright, with a 64x64 texture
    /// of four 32x32 squares, white top left and bottom right, black otherwise, after ClearTextureFilters; for each
    /// configuration the plane is reset to the origin unturned and unscaled, the camera to (0.3,1,0.2) turned
    /// (25,10,0), range 1..1000, the texture to scale 1 and rotation 0):
    /// <code>
    /// 0 as is                             1 plane at (0.5,0,0.25)          2 plane scaled (2,1,3)
    /// 3 plane turned yaw 30               4 camera level, range 1..50 (*)  5 camera at (0,5,0) pitch 10 (*)
    /// 6 camera at (0,5,0) pitch -10 (*)   7 camera at (0,-1,0) pitch -30 (*: nothing, below)
    /// 8 plane at (0,3,0) rolled 180, camera at the origin pitch -30 (*: seen from below)
    /// 9 camera at (1000.3,1,2000.2)       10 texture scaled 0.5 rotated 30 11 both 9 and 10
    /// 12 camera at the origin pitch 30 (*: nothing, on the plane)   13 as 8, textured
    /// </code>
    /// (*) the pixels covered (not blue); otherwise the pixels of white texels (red above 128).
    /// </summary>
    private static (Plane Plane, bool Covered) Configure(World w, int n)
    {
        var cam = w.CreateCamera();
        cam.SetViewport(0, 0, Width, Height);
        cam.ClearColor = new Color(0, 0, 255);
        cam.SetPosition(0.3f, 1, 0.2f);
        cam.SetRotation(25, 10, 0);
        var p = w.CreatePlane();
        var tex = Checker();
        p.SetTexture(tex);
        p.Effects = MaterialEffects.FullBright;
        var covered = false;
        switch (n)
        {
            case 1: p.SetPosition(0.5f, 0, 0.25f); break;
            case 2: p.SetScale(2, 1, 3); break;
            case 3: p.SetRotation(0, 30, 0); break;
            case 4: cam.SetRotation(0, 0, 0); (cam.Near, cam.Far) = (1, 50); covered = true; break;
            case 5: cam.SetPosition(0, 5, 0); cam.SetRotation(10, 0, 0); covered = true; break;
            case 6: cam.SetPosition(0, 5, 0); cam.SetRotation(-10, 0, 0); covered = true; break;
            case 7: cam.SetPosition(0, -1, 0); cam.SetRotation(-30, 0, 0); covered = true; break;
            case 8 or 13:
                p.SetPosition(0, 3, 0); p.SetRotation(0, 0, 180);
                cam.SetPosition(0, 0, 0); cam.SetRotation(-30, 0, 0);
                covered = n == 8;
                break;
            case 9: cam.SetPosition(1000.3f, 1, 2000.2f); break;
            case 10 or 11:
                if (n == 11) cam.SetPosition(1000.3f, 1, 2000.2f);
                tex.Scale = new Vector2(0.5f, 0.5f);
                tex.RotationDegrees = 30;
                break;
            case 12: cam.SetPosition(0, 0, 0); cam.SetRotation(30, 0, 0); covered = true; break;
        }
        tex.Free();   // the plane keeps its own reference
        return (p, covered);
    }

    private static bool[] Mask(string printed)
    {
        var mask = new bool[Width * Height];
        foreach (var p in printed.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var colon = p.IndexOf(':');
            var row = int.Parse(p[..colon]);
            foreach (var span in p[(colon + 1)..].Split(','))
            {
                var dash = span.IndexOf('-');
                int min = int.Parse(span[..dash]), max = int.Parse(span[(dash + 1)..]);
                for (int x = min; x <= max; x++) mask[row * Width + x] = true;
            }
        }
        return mask;
    }

    /// <summary>Covered: every pixel that is not the clear colour (0,0,255). The plane's own pixels are greys; far away
    /// the checker averages to mid grey, and a driver that rounds that to exactly 128,128,128 (Mesa on Intel) still
    /// covers the pixel.</summary>
    private static bool[] Mask(Color[] pixels, bool covered) =>
        pixels.Select(c => covered ? !(c.R == 0 && c.G == 0 && c.B == 255) : c.R > 128).ToArray();

    /// <summary>The pixels of rows <paramref name="rows"/> one mask has and the other has not, with no neighbour (8
    /// around) in the other: edges may differ by one pixel (Direct3D samples pixels at their corners, OpenGL at their
    /// centres, so our picture sits half a pixel up and left of Blitz3D's; Blitz3D's polygons also leave a one-pixel
    /// crack down the middle column of some views).</summary>
    private static List<string> FurtherThanOnePixel(bool[] a, bool[] b, Range rows, string what)
    {
        var off = new List<string>();
        var (start, length) = rows.GetOffsetAndLength(Height);
        for (int y = start; y < start + length; y++)
            for (int x = 0; x < Width; x++)
            {
                if (!a[y * Width + x] || b[y * Width + x] || Near(b, x, y)) continue;
                off.Add($"({x},{y}) {what}");
            }
        return off;

        static bool Near(bool[] m, int x, int y)
        {
            for (int j = Math.Max(0, y - 1); j <= Math.Min(Height - 1, y + 1); j++)
                for (int i = Math.Max(0, x - 1); i <= Math.Min(Width - 1, x + 1); i++)
                    if (m[j * Width + i]) return true;
            return false;
        }
    }

    /// <summary>The rows compared: all for coverage; for texels, only where they are big enough on screen that a
    /// one-pixel difference cannot flip a whole texel (far away they shrink below a pixel and alias differently on
    /// each renderer): the 50 rows nearest the viewer.</summary>
    private static Range Rows(int n, bool covered) => covered ? .. : n == 13 ? ..50 : 70..110;

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)] [InlineData(6)]
    [InlineData(7)] [InlineData(8)] [InlineData(9)] [InlineData(10)] [InlineData(11)] [InlineData(12)] [InlineData(13)]
    public void A_plane_covers_the_pixels_Blitz3D_covers(int n) => GpuThread.Run(() =>
    {
        using var w = new World();
        w.SetDefaultViewport(0, 0, Width, Height);
        var (_, covered) = Configure(w, n);
        var blitz = Mask(PlaneOracleData.Spans[n]);
        var pixels = Render(w);
        var ours = Mask(pixels, covered);
        var rows = Rows(n, covered);
        var off = FurtherThanOnePixel(ours, blitz, rows, "here, not near Blitz3D's");
        off.AddRange(FurtherThanOnePixel(blitz, ours, rows, "in Blitz3D's, not near ours"));
        Assert.True(off.Count == 0, $"{off.Count} pixels: " + string.Join("; ", off.Take(20)) + "; drawn here in the first rows that differ: "
            + string.Join(" ", off.Select(o => int.Parse(o[(o.IndexOf(',') + 1)..o.IndexOf(')')])).Distinct().Take(8)
                .Select(y => $"row {y}: {pixels[y * Width].R},{pixels[y * Width].G},{pixels[y * Width].B}")));
        var (start, length) = rows.GetOffsetAndLength(Height);
        int Count(bool[] m) => m.Skip(start * Width).Take(length * Width).Count(c => c);
        Assert.InRange(Count(ours), Count(blitz) * 0.97 - 2, Count(blitz) * 1.03 + 2);
    });

    // ---------------------------------------------------------------- the polygon's mesh

    [Fact] public void The_polygon_mesh_is_made_on_draw_rewritten_per_camera_released_and_freed() => GpuThread.Run(() =>
    {
        using var w = new World();
        w.SetDefaultViewport(0, 0, Width, Height);
        // two cameras side by side: one looking down at the plane, one level just above it
        var down = w.CreateCamera();
        down.SetViewport(0, 0, Width / 2, Height);
        down.ClearColor = new Color(0, 0, 255);
        down.SetPosition(0, 5, 0);
        down.SetRotation(90, 0, 0);
        var level = w.CreateCamera();
        level.SetViewport(Width / 2, 0, Width / 2, Height);
        level.ClearColor = new Color(0, 0, 255);
        level.SetPosition(0, 1, 0);
        var p = w.CreatePlane();
        p.Color = new Color(0, 255, 0);
        p.Effects = MaterialEffects.FullBright;
        Assert.False(p.HasMesh);

        var pixels = Render(w);
        Color At(int x, int y) => pixels[y * Width + x];
        Assert.Equal(new Color(0, 255, 0), At(5, 5));           // the down camera sees the plane everywhere
        Assert.Equal(new Color(0, 255, 0), At(Width - 5, 90));   // the level one below its horizon (nearer, the near plane cuts it)
        Assert.Equal(new Color(0, 0, 255), At(Width - 5, 5));            // and sky above it
        Assert.True(p.HasMesh);
        var expected = w.BuildRenderList(1, Width, Height).Cameras.Sum(c => c.Items.Sum(i => ((PlaneView)i.Part!).Indices.Length / 3));
        Assert.Equal(expected, w.TrianglesRendered);

        w.ReleaseGraphics();
        Assert.False(p.HasMesh);
        Assert.Equal(new Color(0, 255, 0), Render(w)[5 * Width + 5]);
        Assert.True(p.HasMesh);
        p.Free();
        Assert.Equal(new Color(0, 0, 255), Render(w)[5 * Width + 5]);
    });

    // ---------------------------------------------------------------- baselines

    /// <summary>A checker-textured ground plane stretched by the entity's scale, to the horizon under a slightly
    /// pitched camera, with linear fog fading it to the grey sky colour in the distance.</summary>
    [Fact] public void A_checker_plane_to_the_horizon_with_fog_looks_as_recorded() => GpuThread.Run(() =>
    {
        const int width = 256, height = 192;
        using var w = new World();
        w.SetDefaultViewport(0, 0, width, height);
        var cam = w.CreateCamera();
        cam.ClearColor = new Color(150, 160, 180);
        cam.SetPosition(0.5f, 2, 0);
        cam.SetRotation(12, 20, 0);
        cam.Fog = FogMode.Linear;
        cam.FogColor = new Color(150, 160, 180);
        (cam.FogNear, cam.FogFar) = (5, 60);
        var p = w.CreatePlane();
        var tex = Checker();
        p.SetTexture(tex);
        tex.Free();
        p.SetScale(2, 1, 2);
        p.Effects = MaterialEffects.FullBright;
        PictureBaseline.Check("plane-checker-fog", Render(w, width, height), width, height);
    });

    /// <summary>Two planes: a lit, textured ground and above it a "cloud" layer rolled over (seen from below), half
    /// transparent and additive, its texture turned 30 degrees by the entity's yaw.</summary>
    [Fact] public void Ground_and_a_flipped_cloud_layer_look_as_recorded() => GpuThread.Run(() =>
    {
        const int width = 256, height = 192;
        using var w = new World();
        w.SetDefaultViewport(0, 0, width, height);
        var cam = w.CreateCamera();
        cam.ClearColor = new Color(30, 60, 140);
        cam.SetPosition(0, 3, 0);
        cam.SetRotation(-5, 0, 0);
        cam.Fog = FogMode.Linear;
        cam.FogColor = new Color(30, 60, 140);
        (cam.FogNear, cam.FogFar) = (10, 150);
        var light = w.CreateLight();
        light.SetRotation(45, 30, 0);

        var ground = w.CreatePlane();
        var grass = WorldTexture.Create(32, 32, TextureFlags.Color);
        var g = new Color[32 * 32];
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
                g[y * 32 + x] = ((x / 4) + (y / 4)) % 2 == 0 ? new Color(70, 140, 60) : new Color(50, 110, 40);
        grass.SetPixels(0, g);
        ground.SetTexture(grass);
        grass.Free();
        ground.SetScale(4, 1, 4);

        var clouds = w.CreatePlane();
        var puff = WorldTexture.Create(32, 32, TextureFlags.Color);
        var c = new Color[32 * 32];
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float d = MathF.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f)) / 16;
                var v = (byte)(230 * Math.Clamp(1 - d, 0, 1));
                c[y * 32 + x] = new Color(v, v, v);
            }
        puff.SetPixels(0, c);
        clouds.SetTexture(puff);
        puff.Free();
        clouds.SetPosition(0, 20, 0);
        clouds.SetRotation(0, 30, 180);
        clouds.SetScale(15, 1, 15);
        clouds.Blend = MaterialBlend.Add;
        clouds.Effects = MaterialEffects.FullBright;
        PictureBaseline.Check("plane-ground-and-clouds", Render(w, width, height), width, height);
    });
}
