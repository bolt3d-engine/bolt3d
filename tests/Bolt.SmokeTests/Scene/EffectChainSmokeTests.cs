using Bolt.Scene;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// Camera effects on the real GPU, with test effects only (the engine's own come later): two effects in attach order,
/// a disabled one, a camera with a small viewport, the picture's alpha, <c>sceneDepth</c> for both projections, the
/// rule that nothing outside the camera's rectangle is read (two cameras side by side), scratch targets, the time and
/// positions in the picture. Opens a window on screen (the shared one of the "Gpu" collection, 64x64).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class EffectChainSmokeTests(GpuFixture fixture)
{
    private const int Width = 160, Height = 120;
    private static readonly Color Sky = new(30, 60, 90), Red = new(255, 0, 0), Green = new(0, 255, 0), Blue = new(0, 0, 255);

    private const string AddRed = "vec4 effect(vec2 uv) { vec4 c = picture(uv); return vec4(c.r + 100.0 / 255.0, c.g, c.b, c.a); }";
    private const string SwapRedAndBlue = "vec4 effect(vec2 uv) { return picture(uv).bgra; }";
    private const string Copy = "vec4 effect(vec2 uv) { return picture(uv); }";

    /// <summary>The mean of the picture up to 24 pixels to either side and 12 above and below: a blur that reaches far.</summary>
    private const string WideBlur = """
        vec4 effect(vec2 uv)
        {
            vec4 sum = vec4(0.0);
            for (int y = -2; y <= 2; y++)
                for (int x = -8; x <= 8; x++)
                    sum += picture(uv + vec2(float(x) * 3.0, float(y) * 6.0) / uPictureSize);
            return sum / 85.0;
        }
        """;

    /// <summary>The same reach over a scratch target given as <c>uTexture2</c>.</summary>
    private const string WideBlurOfScratch = """
        vec4 effect(vec2 uv)
        {
            vec2 texel = scratchTexel(uTexture2);
            vec4 sum = vec4(0.0);
            for (int y = -2; y <= 2; y++)
                for (int x = -8; x <= 8; x++)
                    sum += scratch(uTexture2, uv + vec2(float(x), float(y)) * texel);
            return sum / 85.0;
        }
        """;

    private const string CopyOfScratch = "vec4 effect(vec2 uv) { return scratch(uTexture2, uv); }";

    /// <summary>An effect of one pass.</summary>
    private sealed class OnePass : Effect
    {
        public OnePass(string body) => Shader = CreateShader(body);

        public EffectShader Shader { get; }

        public int Runs { get; private set; }

        public Action<EffectPass, EffectShader>? Before { get; set; }

        protected override void Apply(EffectPass pass)
        {
            Runs++;
            Before?.Invoke(pass, Shader);
            pass.Draw(Shader);
        }
    }

    /// <summary>The picture into a scratch target (<paramref name="first"/>), that one into a second
    /// (<paramref name="second"/>), and the second into the picture (<paramref name="last"/>).</summary>
    private sealed class ThroughScratch : Effect
    {
        private readonly EffectShader _first, _second, _last;
        private readonly int _divisor;

        public ThroughScratch(int divisor, string first, string second, string last)
        {
            _divisor = divisor;
            (_first, _second, _last) = (CreateShader(first), CreateShader(second), CreateShader(last));
        }

        protected override void Apply(EffectPass pass)
        {
            RenderTarget a = pass.Scratch(_divisor), b = pass.Scratch(_divisor, 1);
            pass.DrawInto(a, _first);
            pass.DrawInto(b, _second, a.Texture);
            pass.Draw(_last, b.Texture);
        }
    }

    private static bool IsNear(Color a, Color b, int tolerance) =>
        Math.Abs(a.R - b.R) <= tolerance && Math.Abs(a.G - b.G) <= tolerance && Math.Abs(a.B - b.B) <= tolerance &&
        Math.Abs(a.A - b.A) <= tolerance;

    private static void Near(Color expected, Color actual, string what, int tolerance = 2) =>
        Assert.True(IsNear(expected, actual, tolerance), $"{what}: expected {expected}, read {actual}");

    private static Model Box(World w, Color color, float x, float y, float z, float scale)
    {
        var m = w.CreateCube();
        m.Color = color;
        m.Effects = MaterialEffects.FullBright;
        m.SetPosition(x, y, z);
        m.SetScale(scale, scale, scale);
        return m;
    }

    /// <summary>A world whose camera, at the origin with the whole target as its viewport, clears to <see cref="Sky"/>
    /// and sees a red box on the upper left and a green one on the lower right, both reaching the middle.</summary>
    private static (World World, CameraEntity Camera) Scene(int width = Width, int height = Height)
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, width, height);
        var cam = w.CreateCamera();
        cam.ClearColor = Sky;
        Box(w, Red, -2.5f, 0.5f, 8, 1.5f);
        Box(w, Green, 2.5f, -0.5f, 8, 1.5f);
        return (w, cam);
    }

    /// <summary>The world rendered into a new target cleared to opaque grey first; the pixels read back.</summary>
    private Color[] Render(World w, int width = Width, int height = Height)
    {
        using var rt = RenderTarget.Create(width, height, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(new Color(70, 70, 70));
        w.Render(f);
        Assert.Same(rt, f.Target);
        var pixels = new Color[width * height];
        f.ReadPixels(0, 0, width, height, pixels);
        return pixels;
    }

    // ---------------------------------------------------------------- order, enabling

    [Fact]
    public void Two_effects_run_in_attach_order_and_a_disabled_one_is_skipped() => GpuThread.Run(() =>
    {
        var (w, cam) = Scene();
        using var _w = w;
        var plain = Render(w);
        var sky = plain[5 * Width + 5];
        Near(Sky, sky, "the sky");
        using var addRed = new OnePass(AddRed);
        using var swap = new OnePass(SwapRedAndBlue);

        cam.Effects.Add(addRed);
        cam.Effects.Add(swap);
        var p = Render(w);
        Near(new Color(90, 60, 130), p[5 * Width + 5], "red added, then red and blue swapped");
        Near(new Color(0, 0, 255), p[50 * Width + 50], "the red box: red stays full, then becomes blue");
        Assert.Equal((1, 1), (addRed.Runs, swap.Runs));

        cam.Effects.Clear();
        cam.Effects.Add(swap);
        cam.Effects.Add(addRed);
        p = Render(w);
        Near(new Color(190, 60, 30), p[5 * Width + 5], "red and blue swapped, then red added");

        swap.Enabled = false;
        p = Render(w);
        Near(new Color(130, 60, 90), p[5 * Width + 5], "red added only");
        Assert.Equal((3, 2), (addRed.Runs, swap.Runs));

        addRed.Enabled = false;
        Assert.Equal(plain, Render(w));   // no enabled effect: the picture of a camera without effects
        Assert.Equal((3, 2), (addRed.Runs, swap.Runs));

        // the programs go with the effects, the picture with the world
        addRed.Dispose();
        swap.Dispose();
        Assert.Empty(cam.Effects);
    });

    [Fact]
    public void Disposing_effects_and_the_world_leaves_no_GPU_object() => GpuThread.Run(() =>
    {
        Once();   // the mesh layer's programs are made once and kept
        var live = Diagnostics.LiveGraphicsResources;
        Once();
        Assert.Equal(live, Diagnostics.LiveGraphicsResources);

        void Once()
        {
            var (w, cam) = Scene();
            var e = new ThroughScratch(2, Copy, CopyOfScratch, CopyOfScratch);
            var one = new OnePass(AddRed);
            cam.Effects.Add(e);
            cam.Effects.Add(one);
            Render(w);
            one.Dispose();
            w.Dispose();
            e.Dispose();
        }
    });

    // ---------------------------------------------------------------- the viewport and alpha

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_small_viewport_cameras_effect_leaves_the_rest_untouched_and_keeps_alpha(bool antialias) => GpuThread.Run(() =>
    {
        var (w, cam) = Scene();
        using var _w = w;
        w.Antialias = antialias;
        var vp = new Rect(Width / 4, Height / 4, Width / 2, Height / 2);
        cam.SetViewport((int)vp.X, (int)vp.Y, (int)vp.Width, (int)vp.Height);
        var veil = Box(w, Green, 0, 0, 3, 0.5f);   // multiplied in at alpha 0.5: the target's alpha halves there
        veil.Blend = MaterialBlend.Multiply;
        veil.Alpha = 0.5f;
        var plain = Render(w);
        Assert.InRange(plain[Height / 2 * Width + Width / 2].A, 100, 155);

        // the effect's own alpha (0) is not what is kept
        using var invert = new OnePass("vec4 effect(vec2 uv) { return vec4(1.0 - picture(uv).rgb, 0.0); }");
        cam.Effects.Add(invert);
        var pixels = Render(w);

        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var was = plain[y * Width + x];
                var inside = x >= vp.X && x < vp.X + vp.Width && y >= vp.Y && y < vp.Y + vp.Height;
                var expected = inside ? new Color((byte)(255 - was.R), (byte)(255 - was.G), (byte)(255 - was.B), was.A) : was;
                Near(expected, pixels[y * Width + x], $"at {x},{y}", 3);
            }

        // unless the effect's shader says so
        invert.Shader.KeepAlpha = false;
        pixels = Render(w);
        Assert.Equal(0, pixels[Height / 2 * Width + Width / 2].A);
        Assert.Equal(0, pixels[((int)vp.Y + 2) * Width + (int)vp.X + 2].A);
        Assert.Equal(plain[2 * Width + 2], pixels[2 * Width + 2]);
    });

    // ---------------------------------------------------------------- depth

    [Theory]
    [InlineData(CameraProjection.Perspective, false)]
    [InlineData(CameraProjection.Orthographic, false)]
    [InlineData(CameraProjection.Perspective, true)]
    [InlineData(CameraProjection.Perspective, false, 2f)]
    [InlineData(CameraProjection.Orthographic, false, 2f)]
    public void SceneDepth_is_the_distance_in_world_units(CameraProjection projection, bool antialias, float scale = 1) => GpuThread.Run(() =>
    {
        var w = new World();
        using var _w = w;
        w.SetDefaultViewport(0, 0, Width, Height);
        w.Antialias = antialias;
        var cam = w.CreateCamera();
        cam.Projection = projection;
        cam.Near = 0.5f;
        cam.Far = 300;
        cam.SetPosition(3, 2, 1);
        cam.SetScale(scale, scale, scale);   // a scaled camera's distances are in its scaled units: still 10 world units
        // a wall whose near face is 10 units in front of the camera, over the left half of the picture; nothing beyond
        Box(w, Red, 3 - 40, 2, 1 + 10 + 40, 40);
        // whole units in red, the rest in green; the far distance clamps
        using var show = new OnePass("vec4 effect(vec2 uv) { float z = sceneDepth(uv); return vec4(floor(z) / 255.0, fract(z), 0.0, 1.0); }");
        cam.Effects.Add(show);

        var p = Render(w);

        foreach (var (x, y) in new[] { (10, 10), (40, 60), (70, 110) })
        {
            var c = p[y * Width + x];
            Assert.InRange(c.R + c.G / 255f, 9.9f, 10.1f);
        }
        Assert.Equal(255, p[60 * Width + 120].R);   // 300: nothing there
        show.Dispose();
        using var far = new OnePass("vec4 effect(vec2 uv) { return vec4(vec3(sceneDepth(uv) / 600.0), 1.0); }");
        cam.Effects.Add(far);
        p = Render(w);
        Assert.InRange(p[60 * Width + 120].R, 126 * scale, 129 * scale);   // the far distance (scaled) where nothing was drawn
    });

    // ---------------------------------------------------------------- nothing outside the camera's rectangle is read

    [Theory]
    [InlineData("picture", false)]
    [InlineData("picture", true)]
    [InlineData("scratch", false)]
    [InlineData("scratch", true)]
    [InlineData("depth", false)]
    public void An_effect_reads_nothing_outside_its_cameras_rectangle(string through, bool antialias) => GpuThread.Run(() =>
    {
        // two cameras side by side: the right one (drawn first) all green with a wall close by, the left one all blue
        // with nothing in it; the left one's effect reaches 24 pixels to either side
        var w = new World();
        using var _w = w;
        w.Antialias = antialias;
        w.SetDefaultViewport(Width / 2, 0, Width / 2, Height);
        var right = w.CreateCamera();
        right.ClearColor = Green;
        Box(w, Green, 0, 0, 5, 2);   // 3 units away there
        w.SetDefaultViewport(0, 10, Width / 2, Height - 20);
        var left = w.CreateCamera();
        left.ClearColor = Blue;
        left.SetRotation(0, 180, 0);   // looks away from the wall
        Effect blur = through switch
        {
            "picture" => new OnePass(WideBlur),
            "scratch" => new ThroughScratch(4, WideBlur, WideBlurOfScratch, WideBlurOfScratch),
            // the nearest depth within reach, as grey
            _ => new OnePass("""
                vec4 effect(vec2 uv)
                {
                    float z = 1000.0;
                    for (int x = -8; x <= 8; x++) z = min(z, sceneDepth(uv + vec2(float(x) * 3.0, 0.0) / uPictureSize));
                    return vec4(vec3(z / 1000.0), 1.0);
                }
                """),
        };
        using var _b = blur;
        left.Effects.Add(blur);

        var p = Render(w);

        var expected = through == "depth" ? new Color(255, 255, 255) : Blue;
        for (var y = 10; y < Height - 10; y++)
            for (var x = 0; x < Width / 2; x++)
                Assert.True(p[y * Width + x] == expected, $"at {x},{y}: read {p[y * Width + x]}");
        // and writes nothing outside it
        Assert.Equal(new Color(70, 70, 70), p[5 * Width + 20]);
        Assert.Equal(new Color(70, 70, 70), p[(Height - 5) * Width + 20]);
        Assert.Equal(Green, p[60 * Width + Width / 2]);
        Assert.Equal(Green, p[60 * Width + Width - 1]);
    });

    // ---------------------------------------------------------------- scratch targets

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(4, false)]
    [InlineData(8, false)]
    [InlineData(2, true)]
    public void A_picture_taken_through_scratch_targets_comes_back_in_place(int divisor, bool shifted) => GpuThread.Run(() =>
    {
        var (w, cam) = Scene();
        using var _w = w;
        if (shifted) cam.SetViewport(30, 10, 120, 100);   // not at the origin, not the picture's shape
        var plain = Render(w);
        using var e = new ThroughScratch(divisor, Copy, CopyOfScratch, CopyOfScratch);
        cam.Effects.Add(e);

        var p = Render(w);

        // away from the boxes' edges (by more than a scratch pixel) the picture is as it was, alpha too
        var vp = cam.Viewport;
        var checkedPixels = 0;
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                if (!Flat(plain, x, y, divisor + 1, vp)) continue;
                Near(plain[y * Width + x], p[y * Width + x], $"at {x},{y}", 1);
                checkedPixels++;
            }
        Assert.True(checkedPixels > Width * Height / 2, $"only {checkedPixels} pixels were checked");
        if (divisor == 1) Assert.Equal(plain, p);

        // whether every pixel within reach, inside the viewport, has the colour of this one (all outside it are checked)
        static bool Flat(Color[] picture, int x, int y, int reach, Rect vp)
        {
            bool Inside(int px, int py) => px >= vp.X && px < vp.X + vp.Width && py >= vp.Y && py < vp.Y + vp.Height;
            if (!Inside(x, y)) return true;
            for (var dy = -reach; dy <= reach; dy++)
                for (var dx = -reach; dx <= reach; dx++)
                    if (Inside(x + dx, y + dy) && picture[(y + dy) * Width + x + dx] != picture[y * Width + x]) return false;
            return true;
        }
    });

    // ---------------------------------------------------------------- time, places, the camera's rectangle

    [Fact]
    public void Time_is_the_worlds_and_topDown_gives_the_place_in_the_picture() => GpuThread.Run(() =>
    {
        var (w, cam) = Scene();
        using var _w = w;
        cam.SetViewport(20, 30, 100, 60);
        w.Time = 0.5f;
        // time as blue; red above row 40 of the picture and green left of column 50, counted from the top-left corner;
        // the same in a scratch pass
        const string body = """
            vec4 effect(vec2 uv)
            {
                vec2 at = topDown(uv) * uPictureSize;
                return vec4(at.y < 40.0 ? 1.0 : 0.0, at.x < 50.0 ? 1.0 : 0.0, uTime, 1.0);
            }
            """;
        using var direct = new OnePass(body);
        cam.Effects.Add(direct);
        Check(Render(w), "in a picture pass");

        cam.Effects.Clear();
        using var scratch = new ThroughScratch(1, body, CopyOfScratch, CopyOfScratch);
        cam.Effects.Add(scratch);
        Check(Render(w), "in a scratch pass");

        void Check(Color[] p, string what)
        {
            Near(new Color(255, 255, 128), p[35 * Width + 30], $"{what}, above and left");
            Near(new Color(255, 0, 128), p[39 * Width + 110], $"{what}, above and right");
            Near(new Color(0, 255, 128), p[40 * Width + 49], $"{what}, below and left");
            Near(new Color(0, 0, 128), p[85 * Width + 50], $"{what}, below and right");
            Assert.Equal(new Color(70, 70, 70), p[29 * Width + 30]);
        }
    });

    [Fact]
    public void Project_gives_where_a_point_is_drawn_by_a_tweened_camera() => GpuThread.Run(() =>
    {
        var w = new World();
        using var _w = w;
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        cam.ClearColor = new Color(0, 0, 0);
        cam.SetViewport(20, 10, 120, 100);
        var spot = new System.Numerics.Vector3(1, 0.5f, 10);
        Box(w, new Color(255, 255, 255), spot.X, spot.Y, spot.Z, 0.15f);
        w.Capture();
        cam.SetPosition(2, 1, 0);
        cam.SetRotation(0, -20, 0);   // the tweened camera is half way, at (1, 0.5, 0) turned 10 degrees
        System.Numerics.Vector2 uv = default;
        bool inFront = false, behindInFront = true, bottomUp = false;
        using var where = new OnePass(Copy)
        {
            Before = (pass, _) =>
            {
                uv = pass.Project(spot, out inFront);
                pass.Project(new System.Numerics.Vector3(1, 0.5f, -10), out behindInFront);
                bottomUp = pass.Picture.IsBottomUp;
            },
        };
        cam.Effects.Add(where);

        using var rt = RenderTarget.Create(Width, Height, depth: true);
        var p = new Color[Width * Height];
        using (var f = fixture.Window.BeginFrame(Color.Black))
        {
            f.SetTarget(rt);
            w.Render(f, tween: 0.5f);
            f.ReadPixels(0, 0, Width, Height, p);
        }

        Assert.True(inFront);
        Assert.False(behindInFront);
        // the middle of the bright pixels, from the target's top-left corner
        double sx = 0, sy = 0;
        var n = 0;
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
                if (p[y * Width + x].R > 128) (sx, sy, n) = (sx + x + 0.5, sy + y + 0.5, n + 1);
        Assert.True(n > 0, "the cube is in the picture");
        var expectedX = uv.X * Width;
        var expectedY = (bottomUp ? 1 - uv.Y : uv.Y) * Height;
        Assert.InRange(sx / n, expectedX - 1, expectedX + 1);
        Assert.InRange(sy / n, expectedY - 1, expectedY + 1);
        Assert.True(Math.Abs(sx / n - Width / 2.0) > 3, "the point is not in the middle by chance");
    });

    [Fact]
    public void Effects_run_when_a_camera_is_rendered_into_a_texture() => GpuThread.Run(() =>
    {
        var (w, cam) = Scene(64, 64);
        using var _w = w;
        using var swap = new OnePass(SwapRedAndBlue);
        cam.Effects.Add(swap);
        var t = WorldTexture.Create(64, 64);
        using (var f = fixture.Window.BeginFrame(Color.Black))
        {
            cam.RenderTo(f, t);
            Near(new Color(Sky.B, Sky.G, Sky.R), t.GetPixels()[4 * 64 + 4], "the sky in the texture, red and blue swapped");
            f.Flush();
        }
        t.Free();
    });
}
