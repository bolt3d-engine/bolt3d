using System.Numerics;
using Bolt.Scene;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// The engine's own camera effects on the real GPU, measured in pixels: how far a glow spreads from a white dot, how
/// wide a blurred edge's ramp is, the colour filter's arithmetic on known colours, edge smoothing on a stair step, and
/// settings that change nothing, compared exactly. The pictures they work on are drawn by a test effect before them
/// (<see cref="Seed"/>), so every pixel is known. Tiny and odd viewports and a 1x1 texture. Opens a window on screen
/// (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class BuiltInEffectsSmokeTests(GpuFixture fixture)
{
    private const int Width = 640, Height = 480;

    /// <summary>A test effect that replaces the picture by one the test describes, in pixels from the top-left corner
    /// (<c>at</c>).</summary>
    private sealed class Seed : Effect
    {
        private readonly EffectShader _shader;

        public Seed(string rgb) => _shader = CreateShader($$"""
            vec4 effect(vec2 uv)
            {
                vec2 at = floor(topDown(uv) * uPictureSize);
                return vec4({{rgb}}, 1.0);
            }
            """);

        protected override void Apply(EffectPass pass) => pass.Draw(_shader);
    }

    private static Seed Picture(string rgb) => new(rgb);

    /// <summary>A white 4x4 dot whose top-left pixel is (318, 238), on black.</summary>
    private const string Dot = "(at.x >= 318.0 && at.x < 322.0 && at.y >= 238.0 && at.y < 242.0) ? vec3(1.0) : vec3(0.0)";

    /// <summary>Black on the left half, white on the right.</summary>
    private const string Edge = "at.x >= uPictureSize.x * 0.5 ? vec3(1.0) : vec3(0.0)";

    /// <summary>White below an edge that goes down one pixel every eight columns, black above.</summary>
    private const string Stairs = "at.y >= 200.0 + floor(at.x / 8.0) ? vec3(1.0) : vec3(0.0)";

    private static string Flat(int r, int g, int b) => $"vec3({r} / 255.0, {g} / 255.0, {b} / 255.0)";

    /// <summary>A world whose one camera covers the target and has <paramref name="effects"/>, rendered into a new
    /// target; the pixels read back, top row first.</summary>
    private Color[] Render(int width, int height, params Effect[] effects) => Render(width, height, null, effects);

    private Color[] Render(int width, int height, Rect? viewport, params Effect[] effects)
    {
        using var w = new World();
        w.SetDefaultViewport(0, 0, width, height);
        var cam = w.CreateCamera();
        cam.ClearColor = new Color(30, 60, 90);
        if (viewport is { } vp) cam.SetViewport((int)vp.X, (int)vp.Y, (int)vp.Width, (int)vp.Height);
        foreach (var e in effects) cam.Effects.Add(e);
        using var rt = RenderTarget.Create(width, height, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(new Color(70, 70, 70));
        w.Render(f);
        var pixels = new Color[width * height];
        f.ReadPixels(0, 0, width, height, pixels);
        return pixels;
    }

    private static void Near(Color expected, Color actual, string what, int tolerance = 1) =>
        Assert.True(Math.Abs(expected.R - actual.R) <= tolerance && Math.Abs(expected.G - actual.G) <= tolerance &&
                    Math.Abs(expected.B - actual.B) <= tolerance && expected.A == actual.A,
            $"{what}: expected {expected}, read {actual}");

    // ---------------------------------------------------------------- glow

    [Fact]
    public void A_glow_spreads_a_white_dot_to_half_its_radius_and_not_to_three_times_it() => GpuThread.Run(() =>
    {
        using var seed = Picture(Dot);
        using var glow = new Glow();   // radius 8: 8 pixels of this 480-pixel-high picture
        var plain = Render(Width, Height, seed);
        var p = Render(Width, Height, seed, glow);

        Assert.Equal(Color.White, p[240 * Width + 320]);
        // 4 pixels (Radius / 2) beyond the dot's edge on each side: light, grey (all channels alike)
        foreach (var (x, y) in new[] { (325, 240), (314, 240), (320, 233), (320, 246) })
        {
            var c = p[y * Width + x];
            Assert.Equal(Color.Black, plain[y * Width + x]);
            Assert.True(c.R > 5 && c.R == c.G && c.G == c.B, $"at {x},{y}: read {c}");
        }
        // 24 pixels (3 * Radius) beyond it: nothing, nor anywhere farther
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var far = x < 318 - 24 || x > 321 + 24 || y < 238 - 24 || y > 241 + 24;
                if (far) Assert.True(p[y * Width + x] == plain[y * Width + x], $"at {x},{y}: read {p[y * Width + x]}");
            }
    });

    [Theory]
    [InlineData(1.01f, 1f, 8f)]
    [InlineData(1f, 1f, 8f)]
    [InlineData(0.8f, 0f, 8f)]
    [InlineData(0.8f, 1f, 0f)]
    public void A_glow_that_adds_nothing_leaves_the_picture_bit_identical(float threshold, float strength, float radius) => GpuThread.Run(() =>
    {
        using var seed = Picture(Dot);
        using var glow = new Glow { Threshold = threshold, Strength = strength, Radius = radius };
        Assert.Equal(Render(Width, Height, seed), Render(Width, Height, seed, glow));
    });

    [Fact]
    public void A_glow_adds_only_what_is_above_its_threshold() => GpuThread.Run(() =>
    {
        // a grey that is below the threshold everywhere: nothing added
        using var grey = Picture(Flat(180, 180, 180));
        using var glow = new Glow { Threshold = 0.8f, Strength = 3 };
        Assert.Equal(Render(Width, Height, grey), Render(Width, Height, grey, glow));
        // pure red above it (by the brightest channel): red is added, the others stay 0, clamped at 255
        using var red = Picture(Flat(230, 0, 0));
        var p = Render(Width, Height, red, glow);
        Near(new Color(255, 0, 0), p[240 * Width + 320], "red glows");
    });

    // ---------------------------------------------------------------- blur

    /// <summary>How many pixels of the middle row are between 10% and 90% of white.</summary>
    private static int Ramp(Color[] p, int width, int height)
    {
        var count = 0;
        for (var x = 0; x < width; x++)
            if (p[height / 2 * width + x].R is >= 26 and <= 229) count++;
        return count;
    }

    [Theory]
    [InlineData(4f)]
    [InlineData(12f)]
    [InlineData(32f)]
    [InlineData(64f)]
    public void A_blurred_edge_gives_a_ramp_whose_width_follows_the_radius(float radius) => GpuThread.Run(() =>
    {
        using var seed = Picture(Edge);
        using var blur = new Blur { Radius = radius };
        var p = Render(Width, Height, seed, blur);

        var ramp = Ramp(p, Width, Height);
        Assert.InRange(ramp, 0.8f * radius, 1.8f * radius);
        // far from the edge the picture is as it was
        Assert.Equal(Color.Black, p[240 * Width + 2]);
        Assert.Equal(Color.White, p[240 * Width + Width - 3]);
        Assert.Equal(p[100 * Width + 320], p[400 * Width + 320]);   // the same down the whole edge
    });

    [Fact]
    public void A_blur_radius_is_in_pixels_of_a_480_pixel_high_picture() => GpuThread.Run(() =>
    {
        using var seed = Picture(Edge);
        using var blur = new Blur { Radius = 12 };
        var small = Ramp(Render(Width, Height, seed, blur), Width, Height);
        var large = Ramp(Render(2 * Width, 2 * Height, seed, blur), 2 * Width, 2 * Height);
        Assert.InRange(large / (float)small, 1.6f, 2.5f);
    });

    [Fact]
    public void A_blur_of_radius_0_leaves_the_picture_bit_identical() => GpuThread.Run(() =>
    {
        using var seed = Picture(Edge);
        using var blur = new Blur { Radius = 0 };
        Assert.Equal(Render(Width, Height, seed), Render(Width, Height, seed, blur));
    });

    // ---------------------------------------------------------------- colour filter

    [Fact]
    public void The_colour_filters_arithmetic_on_known_colours() => GpuThread.Run(() =>
    {
        using var colour = Picture(Flat(200, 150, 100));
        using var dark = Picture(Flat(40, 40, 40));
        Color At(Seed seed, ColorFilter filter) => Render(Width, Height, seed, filter)[240 * Width + 320];

        using (var tint = new ColorFilter { Tint = new Vector3(1, 0, 0) })
            Near(new Color(200, 0, 0), At(colour, tint), "tint (1,0,0)");
        using (var grey = new ColorFilter { Saturation = 0 })
        {
            var c = At(colour, grey);
            Assert.True(c.R == c.G && c.G == c.B, $"saturation 0: read {c}");
            Near(new Color(159, 159, 159), c, "saturation 0: the luminance (0.299, 0.587, 0.114)");
        }
        using (var bright = new ColorFilter { Brightness = 2 })
            Near(new Color(80, 80, 80), At(dark, bright), "brightness 2");
        using (var contrast = new ColorFilter { Contrast = 0 })
            Near(new Color(128, 128, 128), At(colour, contrast), "contrast 0: all is 0.5", 1);
        // brightness first, then contrast: 0.302 → 0.604 → 0.708 (the other order would give 0.208)
        using var mid = Picture(Flat(77, 77, 77));
        using (var both = new ColorFilter { Brightness = 2, Contrast = 2 })
            Near(new Color(180, 180, 180), At(mid, both), "brightness 2 then contrast 2", 2);
    });

    [Fact]
    public void A_colour_filter_with_its_defaults_leaves_the_picture_bit_identical() => GpuThread.Run(() =>
    {
        using var seed = Picture(Stairs.Replace("vec3(1.0)", Flat(200, 150, 100), StringComparison.Ordinal));
        using var filter = new ColorFilter();
        Assert.Equal(Render(Width, Height, seed), Render(Width, Height, seed, filter));
    });

    // ---------------------------------------------------------------- edge smoothing

    [Fact]
    public void Edge_smoothing_leaves_a_flat_picture_bit_identical() => GpuThread.Run(() =>
    {
        using var seed = Picture(Flat(90, 140, 200));
        using var smoothing = new EdgeSmoothing();
        Assert.Equal(Render(Width, Height, seed), Render(Width, Height, seed, smoothing));
    });

    [Fact]
    public void Edge_smoothing_softens_a_one_pixel_stair_step() => GpuThread.Run(() =>
    {
        using var seed = Picture(Stairs);
        using var smoothing = new EdgeSmoothing();
        var plain = Render(Width, Height, seed);
        var p = Render(Width, Height, seed, smoothing);

        static int Between(Color[] picture) => picture.Count(c => c.R is > 10 and < 245);
        Assert.Equal(0, Between(plain));
        Assert.True(Between(p) > Width / 2, $"only {Between(p)} pixels softened");
        // away from the edge (rows 200..280 hold it) nothing changes
        for (var y = 0; y < Height; y++)
        {
            if (y is >= 195 and <= 285) continue;
            for (var x = 0; x < Width; x++)
                Assert.True(p[y * Width + x] == plain[y * Width + x], $"at {x},{y}: read {p[y * Width + x]}");
        }
    });

    // ---------------------------------------------------------------- tiny and odd pictures

    [Theory]
    [InlineData(10, 10, 1, 1)]
    [InlineData(11, 13, 41, 21)]
    [InlineData(0, 0, 3, 480)]
    public void All_four_on_a_tiny_or_odd_viewport_change_nothing_outside_it(int x, int y, int width, int height) => GpuThread.Run(() =>
    {
        using var seed = Picture(Dot);
        using var glow = new Glow { Threshold = 0 };
        using var blur = new Blur();
        using var filter = new ColorFilter { Saturation = 0.5f };
        using var smoothing = new EdgeSmoothing();
        var vp = new Rect(x, y, width, height);
        var plain = Render(Width, Height, vp);
        var p = Render(Width, Height, vp, seed, glow, blur, filter, smoothing);

        for (var py = 0; py < Height; py++)
            for (var px = 0; px < Width; px++)
            {
                var inside = px >= x && px < x + width && py >= y && py < y + height;
                if (!inside) Assert.True(p[py * Width + px] == plain[py * Width + px], $"at {px},{py}");
            }
    });

    [Fact]
    public void All_four_on_a_camera_rendering_into_a_1x1_texture() => GpuThread.Run(() =>
    {
        using var w = new World();
        w.SetDefaultViewport(0, 0, 64, 64);
        var cam = w.CreateCamera();
        using var seed = Picture(Flat(200, 150, 100));
        using var glow = new Glow { Radius = 10000 };
        using var blur = new Blur { Radius = 64 };
        using var filter = new ColorFilter { Brightness = 0.5f };
        using var smoothing = new EdgeSmoothing();
        foreach (var e in new Effect[] { seed, glow, blur, filter, smoothing }) cam.Effects.Add(e);
        var t = WorldTexture.Create(1, 1);
        using (var f = fixture.Window.BeginFrame(Color.Black))
        {
            cam.RenderTo(f, t);
            // below the glow's threshold; blurred and smoothed alone it stays; halved by the filter
            Near(new Color(100, 75, 50), t.GetPixels()[0], "the one pixel", 2);
            f.Flush();
        }
        t.Free();
    });
}
