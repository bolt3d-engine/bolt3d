using Bolt.Scene;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// Where instances (task P4) meet the surfaces track (S1-S4), on the real GPU: an instance group shares one entity
/// brush, so a sway set through any member sways all of them, each by the phase of its own world position (the
/// Instanced piece supplies the per-instance matrix before the Surfaces piece reads it); and normal-mapped,
/// screen-placed and distortion layers draw on an instanced group as on plain copies.
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class InstanceSurfacesSmokeTests(GpuFixture fixture)
{
    private const int Width = 320, Height = 240;
    private static readonly Color Sky = new(20, 30, 60);

    private static WorldTexture Flat(Color c, int size = 8)
    {
        var t = WorldTexture.Create(size, size, TextureFlags.Color);
        t.SetPixels(0, Enumerable.Repeat(c, size * size).ToArray());
        return t;
    }

    private static WorldTexture Quarters()
    {
        var t = WorldTexture.Create(16, 16, TextureFlags.Color);
        var p = new Color[256];
        for (var i = 0; i < 256; i++)
        {
            int x = i % 16, y = i / 16;
            p[i] = (x < 8, y < 8) switch
            {
                (true, true) => new Color(220, 40, 40),
                (false, true) => new Color(40, 200, 60),
                (true, false) => new Color(50, 60, 220),
                _ => new Color(240, 240, 240),
            };
        }
        t.SetPixels(0, p);
        return t;
    }

    /// <summary>A world with a camera looking at three members of one original, as instances or copies, placed at
    /// different x and z (so their sway phases differ). <paramref name="dress"/> textures the original before the
    /// members are made; <paramref name="after"/> runs on the members afterwards.</summary>
    private static World Scene(bool instances, Action<World, Model> dress, Action<List<Model>> after)
    {
        var w = new World { Lighting = LightingMode.PerPixel, Ambient = new Color(40, 40, 40) };
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.ClearColor = Sky;
        cam.SetPosition(0, 1.5f, -6);
        var lamp = w.CreateLight(LightKind.Point);
        lamp.SetPosition(0.5f, 2, -2);
        lamp.Range = 8;
        var original = w.CreateCube();
        dress(w, original);
        var members = new List<Model> { original };
        for (var i = 1; i < 3; i++) members.Add(instances ? original.CopyInstance() : original.Copy());
        (float X, float Z)[] places = [(-2.2f, 0.4f), (0, -0.3f), (2.1f, 1.1f)];
        for (var i = 0; i < 3; i++)
        {
            members[i].SetPosition(places[i].X, 0, places[i].Z);
            members[i].SetScale(0.3f, 1.4f, 0.3f);
        }
        after(members);
        return w;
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

    private static int Differ(Color[] a, Color[] b, int tolerance) =>
        a.Zip(b).Count(p => Math.Abs(p.First.R - p.Second.R) > tolerance || Math.Abs(p.First.G - p.Second.G) > tolerance
            || Math.Abs(p.First.B - p.Second.B) > tolerance);

    /// <summary>A sway set through the third instance sways all three, each by its own place: the picture equals three
    /// plain copies each given the same sway, at time 1.3, drawn in one call; and the three moved differently (the
    /// members' moved tops are not the unswayed picture shifted by one amount).</summary>
    [Fact]
    public void A_sway_set_through_one_instance_sways_every_member_by_its_own_place() => GpuThread.Run(() =>
    {
        static void Plain(World w, Model m) => m.Color = new Color(80, 200, 90);
        using var still = Scene(instances: true, Plain, _ => { });
        using var copies = Scene(instances: false, Plain, ms => { foreach (var m in ms) m.Sway = (0.35f, 1.5f); });
        using var instanced = Scene(instances: true, Plain, ms => ms[2].Sway = (0.35f, 1.5f));
        foreach (var w in new[] { still, copies, instanced }) w.Time = 1.3f;

        var unmoved = Render(still);
        var expected = Render(copies);
        var actual = Render(instanced);
        Assert.Equal(1, instanced.DrawCallsLastRender);
        Assert.Equal(3, copies.DrawCallsLastRender);
        Assert.True(Differ(unmoved, expected, 8) > 300, "the copies sway");
        Assert.True(Differ(expected, actual, 2) == 0, $"instances against copies: {Differ(expected, actual, 2)} pixels differ");

        // Each member moved by its own phase: the horizontal shift of each member's top row differs.
        int[] tops = MovesOfTops(unmoved, actual);
        Assert.True(tops.Distinct().Count() == 3, $"the three tops moved by {string.Join(", ", tops)} pixels");
    });

    /// <summary>How far each of the three members' topmost covered row moved right, in pixels (left third, middle, right).</summary>
    private static int[] MovesOfTops(Color[] before, Color[] after)
    {
        var moves = new int[3];
        for (var part = 0; part < 3; part++)
        {
            int x0 = part * Width / 3, x1 = (part + 1) * Width / 3;
            int Row(Color[] p)
            {
                for (var y = 0; y < Height; y++)
                    for (var x = x0; x < x1; x++)
                        if (p[y * Width + x] != Sky) return y;
                return -1;
            }
            int Centre(Color[] p, int y)
            {
                int sum = 0, n = 0;
                for (var x = x0; x < x1; x++)
                    if (p[y * Width + x] != Sky) { sum += x; n++; }
                return n == 0 ? 0 : sum / n;
            }
            int y = Math.Max(Row(before), Row(after)) + 2;
            moves[part] = Centre(after, y) - Centre(before, y);
        }
        return moves;
    }

    /// <summary>A normal map, a screen-placed colour layer and a distortion layer on an instanced group draw as on plain
    /// copies, in one call.</summary>
    [Fact]
    public void Normal_mapped_screen_placed_and_distorted_layers_draw_on_instances_as_on_copies() => GpuThread.Run(() =>
    {
        var textures = new List<WorldTexture>();
        void Dress(World w, Model m)
        {
            var picture = Quarters();
            picture.CoordSource = TextureCoordSource.Screen;
            var bumps = Flat(new Color(240, 128, 180));
            bumps.Role = TextureRole.NormalMap;
            var ripple = Flat(new Color(200, 70, 128));
            ripple.Role = TextureRole.Distortion;
            ripple.Distortion = 0.05f;
            m.SetTexture(picture, 0, 0);
            m.SetTexture(bumps, 0, 1);
            m.SetTexture(ripple, 0, 2);
            textures.AddRange([picture, bumps, ripple]);
        }
        using var copies = Scene(instances: false, Dress, _ => { });
        using var instanced = Scene(instances: true, Dress, _ => { });
        using var plain = Scene(instances: true, (_, _) => { }, _ => { });
        var expected = Render(copies);
        var actual = Render(instanced);
        Assert.Equal(1, instanced.DrawCallsLastRender);
        Assert.True(Differ(Render(plain), expected, 8) > 1000, "the layers change the picture");
        Assert.True(Differ(expected, actual, 2) == 0, $"instances against copies: {Differ(expected, actual, 2)} pixels differ");
        foreach (var t in textures) t.Free();
    });
}
