using Bolt.Scene;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// <see cref="World.SceneTexture"/> and the renderer's scene picture on the real GPU. A "glass" is a flat quad facing
/// the camera whose texture coordinates are its own place on the target, showing the scene texture: untinted it must be
/// invisible; tinted it shows what is behind it times the tint. Also: two glasses do not see each other, a camera that
/// keeps colour keeps what the camera before it drew, antialiasing changes nothing away from edges, alpha stays as it
/// was, the after-pass hook (which camera effects will use) reads the picture and its depth and writes inside the
/// camera's viewport only, and <see cref="CameraEntity.RenderTo"/> and cube-map renders draw glasses too. Opens a window
/// on screen (the shared one of the "Gpu" collection, 64x64).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class ScenePictureSmokeTests(GpuFixture fixture)
{
    /// <summary>A camera effect that draws nothing: its camera's passes go through the scene picture and the
    /// after-pass hook.</summary>
    private sealed class NoEffect : Effect
    {
        protected override void Apply(EffectPass pass)
        {
        }
    }

    private const int Width = 160, Height = 120;
    private static readonly Color Sky = new(30, 60, 90), Red = new(255, 0, 0), Green = new(0, 255, 0), White = new(255, 255, 255);

    private const string Invert = """
        uniform sampler2D uTexture0;
        in vec2 vUv;
        out vec4 fragColor;
        void main() { vec4 c = texture(uTexture0, vUv); fragColor = vec4(1.0 - c.rgb, c.a); }
        """;

    private const string Identity = """
        uniform sampler2D uTexture0;
        in vec2 vUv;
        out vec4 fragColor;
        void main() { fragColor = texture(uTexture0, vUv); }
        """;

    private const string ShowDepth = """
        uniform sampler2D uTexture1;
        in vec2 vUv;
        out vec4 fragColor;
        void main() { fragColor = vec4(vec3(texture(uTexture1, vUv).r), 1.0); }
        """;

    private static Shader Effect(string fragment) => Shader.Create(ShaderPrelude.FullScreenVertex, ShaderPrelude.Fragment + fragment);

    private static bool IsNear(Color a, Color b, int tolerance) =>
        Math.Abs(a.R - b.R) <= tolerance && Math.Abs(a.G - b.G) <= tolerance && Math.Abs(a.B - b.B) <= tolerance &&
        Math.Abs(a.A - b.A) <= tolerance;

    private static void Near(Color expected, Color actual, string what, int tolerance = 2) =>
        Assert.True(IsNear(expected, actual, tolerance), $"{what}: expected {expected}, read {actual}");

    /// <summary>How many pixels of two pictures differ by more than <paramref name="tolerance"/> in a channel, alpha
    /// included.</summary>
    private static int Differing(Color[] a, Color[] b, int tolerance = 2)
    {
        Assert.Equal(a.Length, b.Length);
        var n = 0;
        for (var i = 0; i < a.Length; i++)
            if (!IsNear(a[i], b[i], tolerance)) n++;
        return n;
    }

    private static Color Times(Color c, Color tint) =>
        new((byte)(c.R * tint.R / 255), (byte)(c.G * tint.G / 255), (byte)(c.B * tint.B / 255), c.A);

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
    /// and sees a red box on the left and a green one on the right, both reaching the middle of the picture.</summary>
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

    /// <summary>A quad at distance <paramref name="z"/> in front of <paramref name="cam"/> (which looks along +Z from
    /// where it is, zoom 1) covering exactly the pixels (x0, y0)..(x1, y1) of a target <paramref name="width"/> x
    /// <paramref name="height"/>, with texture coordinates equal to its place on that target, showing the scene texture
    /// multiplied by <paramref name="tint"/>.</summary>
    private static Model Glass(World w, CameraEntity cam, int width, int height, float z, int x0, int y0, int x1, int y1, Color tint)
    {
        var vp = cam.Viewport;
        var at = cam.GetPosition(global: true);
        float X(int px) => at.X + ((px - vp.X) / vp.Width - 0.5f) * 2 * z;
        float Y(int py) => at.Y + (0.5f - (py - vp.Y) / vp.Height) * 2 * z * vp.Height / vp.Width;
        var m = w.CreateModel();
        var s = m.CreateSurface();
        s.AddVertex(X(x0), Y(y0), at.Z + z, x0 / (float)width, y0 / (float)height);
        s.AddVertex(X(x1), Y(y0), at.Z + z, x1 / (float)width, y0 / (float)height);
        s.AddVertex(X(x1), Y(y1), at.Z + z, x1 / (float)width, y1 / (float)height);
        s.AddVertex(X(x0), Y(y1), at.Z + z, x0 / (float)width, y1 / (float)height);
        s.AddTriangle(0, 1, 2);
        s.AddTriangle(0, 2, 3);
        m.SetTexture(w.SceneTexture);
        m.Color = tint;
        m.Effects = MaterialEffects.FullBright | MaterialEffects.TwoSided;
        return m;
    }

    /// <summary>The world rendered into a new target (or the window) cleared to opaque grey first; the pixels read back.</summary>
    private Color[] Render(World w, bool intoWindow = false, int width = Width, int height = Height)
    {
        using var rt = intoWindow ? null : RenderTarget.Create(width, height, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        if (rt is not null) f.SetTarget(rt);
        f.Clear(new Color(70, 70, 70));
        w.Render(f);
        Assert.Same(rt, f.Target);
        var pixels = new Color[width * height];
        f.ReadPixels(0, 0, width, height, pixels);
        return pixels;
    }

    /// <summary>The size of the window's drawing area (Windows makes a titled window wider than the 64 pixels asked for).</summary>
    private (int Width, int Height) WindowSize()
    {
        using var f = fixture.Window.BeginFrame(Color.Black);
        return (f.Width, f.Height);
    }

    // ---------------------------------------------------------------- the scene texture on a surface

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_glass_with_its_screen_position_as_coordinates_is_invisible_and_a_tinted_one_tints_what_is_behind(bool intoWindow) =>
        GpuThread.Run(() =>
    {
        var (width, height) = intoWindow ? (64, 64) : (Width, Height);
        var (w, cam) = Scene(width, height);
        using var _w = w;
        var plain = Render(w, intoWindow, width, height);
        Assert.Null(w.Renderer!.ScenePicture);
        var triangles = w.TrianglesRendered;
        int x0 = width / 4, y0 = height / 4, x1 = width * 3 / 4, y1 = height * 3 / 4;
        // the boxes reach into the glass: the picture behind it is not one colour
        Assert.True(IsNear(Red, plain[height / 2 * width + x0 + 4], 2) && IsNear(Green, plain[height / 2 * width + x1 - 4], 2) &&
            IsNear(Sky, plain[(y0 + 2) * width + width / 2], 2), "the scene is not as the test expects");

        // the window is larger than the 64x64 the camera draws into: the coordinates are places on the whole target
        var (targetWidth, targetHeight) = intoWindow ? WindowSize() : (width, height);
        var glass = Glass(w, cam, targetWidth, targetHeight, 3, x0, y0, x1, y1, White);
        var through = Render(w, intoWindow, width, height);

        Assert.Equal(triangles + 2, w.TrianglesRendered);
        Assert.NotNull(w.Renderer.ScenePicture);
        Assert.Equal(0, Differing(plain, through));
        Assert.Equal((targetWidth, targetHeight), (w.SceneTexture.Width, w.SceneTexture.Height));

        var tint = new Color(255, 128, 0);
        glass.Color = tint;
        var tinted = Render(w, intoWindow, width, height);
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var inside = x >= x0 && x < x1 && y >= y0 && y < y1;
                var behind = plain[y * width + x];
                Near(inside ? Times(behind, tint) : behind, tinted[y * width + x], $"at {x},{y}", 3);
            }
    });

    [Fact]
    public void Two_overlapping_glasses_do_not_show_each_other() => GpuThread.Run(() =>
    {
        var (w, cam) = Scene();
        using var _w = w;
        cam.ClearColor = new Color(200, 200, 200);
        // the near one is made first: the order is by distance, far to near
        Glass(w, cam, Width, Height, 3, 60, 20, 140, 100, new Color(255, 0, 0));
        Glass(w, cam, Width, Height, 4, 20, 20, 100, 100, new Color(0, 255, 0));

        var pixels = Render(w);

        Near(new Color(0, 200, 0), pixels[25 * Width + 30], "the far glass alone");
        Near(new Color(200, 0, 0), pixels[25 * Width + 130], "the near glass alone");
        // had the near glass seen the far one it would be black here; had the far one been drawn last, green
        Near(new Color(200, 0, 0), pixels[25 * Width + 80], "where they overlap");
        Near(new Color(200, 200, 200), pixels[5 * Width + 5], "beside them");
    });

    [Fact]
    public void A_glass_is_hidden_by_what_is_in_front_of_it_and_hides_what_is_drawn_later_behind_it() => GpuThread.Run(() =>
    {
        var (w, cam) = Scene();
        using var _w = w;
        Glass(w, cam, Width, Height, 12, 0, 0, Width, Height, new Color(0, 0, 255));   // behind the boxes at z = 8
        var pixels = Render(w);
        Near(Red, pixels[60 * Width + 40], "the red box in front of the glass");
        Near(Times(Sky, new Color(0, 0, 255)), pixels[5 * Width + 5], "the glass over the sky");
    });

    [Fact]
    public void A_camera_that_keeps_colour_keeps_the_picture_of_the_camera_before_it() => GpuThread.Run(() =>
    {
        var (w, first) = Scene();
        using var _w = w;
        first.Order = 1;
        var alone = Render(w);

        var second = w.CreateCamera();   // far to the side: it sees its own glass only
        second.SetPosition(1000, 0, 0);
        second.SetViewport(80, 0, 80, Height);
        second.ClearColorEnabled = false;
        var tint = new Color(255, 255, 0);
        Glass(w, second, Width, Height, 3, 90, 40, 150, 80, tint);

        var pixels = Render(w);

        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var inside = x >= 90 && x < 150 && y >= 40 && y < 80;
                var behind = alone[y * Width + x];
                Near(inside ? Times(behind, tint) : behind, pixels[y * Width + x], $"at {x},{y}", 3);
            }
        Near(Times(Green, tint), pixels[60 * Width + 110], "the green box through the glass");
    });

    [Fact]
    public void With_antialiasing_the_picture_is_the_same_away_from_edges() => GpuThread.Run(() =>
    {
        var (w, cam) = Scene();
        using var _w = w;
        var tint = new Color(255, 128, 0);
        Glass(w, cam, Width, Height, 3, 40, 30, 120, 90, tint);
        var plain = Render(w);
        w.Antialias = true;
        var smooth = Render(w);
        Assert.True(w.Renderer!.LastRenderAntialiased);

        // most of the picture is flat colour: only the pixels on the boxes' and the glass's edges may differ
        Assert.InRange(Differing(plain, smooth, 3), 0, Width * Height / 20);
        foreach (var (x, y) in new[] { (5, 5), (50, 60), (110, 60), (80, 35), (150, 110), (20, 60), (140, 60) })
            Near(plain[y * Width + x], smooth[y * Width + x], $"at {x},{y}", 3);
        Near(Times(Red, tint), smooth[60 * Width + 50], "the red box through the glass");
    });

    [Fact]
    public void RenderTo_and_a_cube_map_render_draw_glasses_too() => GpuThread.Run(() =>
    {
        Once();   // shader programs are made once and kept
        var live = Diagnostics.LiveGraphicsResources;
        Once();
        Assert.Equal(live, Diagnostics.LiveGraphicsResources);

        void Once()
        {
            var (w, cam) = Scene(64, 64);
            var tint = new Color(255, 128, 0);
            Glass(w, cam, 64, 64, 3, 16, 16, 48, 48, tint);
            var t = WorldTexture.Create(64, 64);
            var cube = WorldTexture.Create(32, 32, TextureFlags.Color | TextureFlags.CubeMap);
            using (var f = fixture.Window.BeginFrame(Color.Black))
            {
                cam.RenderTo(f, t);
                var p = t.GetPixels();
                Near(Times(Sky, tint), p[20 * 64 + 32], "the glass in the texture");
                Near(Sky, p[4 * 64 + 4], "beside the glass");
                Assert.NotEmpty(w.Renderer!.TextureScenePictures);

                w.RenderCubeMap(f, cube, new System.Numerics.Vector3(0, 0, 0), cam);   // cleared as the camera clears
                // the forward face sees the glass in its middle (a cube face has a 90 degree view, as zoom 1)
                var face = cube.GetFacePixels(0, CubeFace.Forward);
                Near(Times(Sky, tint), face[16 * 32 + 16], "the glass in the forward face", 6);

                // and the after-pass hook runs there, on a picture of the texture, with its depth
                using var invert = Effect(Invert);
                w.Renderer.AddAfterPass((frame, picture, _) => picture.Draw(frame, invert));
                cam.Effects.Add(new NoEffect());
                cam.RenderTo(f, t);
                p = t.GetPixels();
                Near(new Color((byte)(255 - Sky.R), (byte)(255 - Sky.G), (byte)(255 - Sky.B)), p[4 * 64 + 4], "beside the glass, inverted");
                var glass = Times(Sky, tint);
                Near(new Color((byte)(255 - glass.R), (byte)(255 - glass.G), (byte)(255 - glass.B)), p[20 * 64 + 32], "the glass, inverted");

                // but not in the faces of a cube map, though the camera gives its settings
                w.RenderCubeMap(f, cube, new System.Numerics.Vector3(0, 0, 0), cam);
                face = cube.GetFacePixels(0, CubeFace.Forward);
                Near(glass, face[16 * 32 + 16], "the glass in the forward face, not inverted", 6);
                Near(Sky, face[2 * 32 + 2], "the forward face's corner, not inverted", 6);
                f.Flush();
            }
            w.Dispose();
            t.Free();
            cube.Free();
        }
    });

    // ---------------------------------------------------------------- the after-pass hook

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void The_after_pass_hook_changes_the_picture_inside_the_cameras_viewport_only(bool antialias, bool intoWindow) =>
        GpuThread.Run(() =>
    {
        var (width, height) = intoWindow ? (64, 64) : (Width, Height);
        var (w, cam) = Scene(width, height);
        using var _w = w;
        w.Antialias = antialias;
        var vp = new Rect(width / 4, height / 4, width / 2, height / 2);
        cam.SetViewport((int)vp.X, (int)vp.Y, (int)vp.Width, (int)vp.Height);
        var veil = Box(w, Green, 0, 0, 3, 0.5f);   // multiplied in at alpha 0.5: the target's alpha halves there
        veil.Blend = MaterialBlend.Multiply;
        veil.Alpha = 0.5f;
        var plain = Render(w, intoWindow, width, height);
        if (!intoWindow) Assert.InRange(plain[height / 2 * width + width / 2].A, 100, 155);   // the window may have no alpha

        using var invert = Effect(Invert);
        var runs = 0;
        w.EnsureRenderer().AddAfterPass((frame, picture, camera) =>
        {
            Assert.Same(cam, camera);
            Assert.Equal(vp, picture.Visible);
            picture.Draw(frame, invert);
            runs++;
        });
        Assert.Equal(0, Differing(plain, Render(w, intoWindow, width, height)));   // the camera has no effects
        Assert.Equal(0, runs);

        cam.Effects.Add(new NoEffect());
        var pixels = Render(w, intoWindow, width, height);

        Assert.Equal(1, runs);
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var was = plain[y * width + x];
                var inside = x >= vp.X && x < vp.X + vp.Width && y >= vp.Y && y < vp.Y + vp.Height;
                var expected = inside ? new Color((byte)(255 - was.R), (byte)(255 - was.G), (byte)(255 - was.B), was.A) : was;
                Near(expected, pixels[y * width + x], $"at {x},{y}", 3);
            }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_identity_pass_leaves_colour_and_alpha_as_they_were_also_with_a_glass(bool antialias) => GpuThread.Run(() =>
    {
        var (w, cam) = Scene();
        using var _w = w;
        w.Antialias = antialias;
        Glass(w, cam, Width, Height, 3, 40, 30, 120, 90, new Color(255, 128, 0));
        var veil = Box(w, Green, -1.6f, 1.1f, 2, 0.3f);   // half over the glass's corner, half beside it
        veil.Blend = MaterialBlend.Multiply;
        veil.Alpha = 0.5f;
        var plain = Render(w);
        Assert.Contains(plain, p => p.A is > 100 and < 155);

        using var identity = Effect(Identity);
        w.EnsureRenderer().AddAfterPass((frame, picture, _) =>
        {
            picture.Draw(frame, identity);
            picture.Draw(frame, identity);   // twice: back in the first colour texture
            picture.Draw(frame, identity);   // and once more: written back from the second
        });
        cam.Effects.Add(new NoEffect());

        Assert.Equal(0, Differing(plain, Render(w), antialias ? 3 : 0));
    });

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void The_pictures_depth_is_the_cameras(bool antialias, bool intoWindow) => GpuThread.Run(() =>
    {
        var (width, height) = intoWindow ? (64, 64) : (Width, Height);
        var (w, cam) = Scene(width, height);
        using var _w = w;
        w.Antialias = antialias;
        Box(w, White, 0, 0, 3, 0.5f);   // a small box in the middle, nearer than the others
        using var depth = Effect(ShowDepth);
        w.EnsureRenderer().AddAfterPass((frame, picture, _) => picture.Draw(frame, depth));
        cam.Effects.Add(new NoEffect());

        var pixels = Render(w, intoWindow, width, height);

        var sky = pixels[2 * width + 2];
        var near = pixels[height / 2 * width + width / 2];
        var far = pixels[height / 2 * width + width * 5 / 16];
        Assert.Equal(255, sky.R);                       // nothing drawn: the far plane
        Assert.InRange(near.R, 100, 250);               // depth is not linear: 2.5 units of 1..1000 is about 0.6
        Assert.InRange(far.R, near.R + 1, 254);         // the red box at 6.5 units
        Assert.Equal((near.R, near.R), (near.G, near.B));
    });

    /// <summary>Depth is read on a second and a third pass too: it lives in a target of its own, so no pass samples the
    /// depth of the target it draws into, whichever side of the swap that is.</summary>
    [Theory]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(2, true)]
    public void Depth_reads_the_same_on_every_pass(int pass, bool antialias) => GpuThread.Run(() =>
    {
        var (w, cam) = Scene();
        using var _w = w;
        w.Antialias = antialias;
        Box(w, White, 0, 0, 3, 0.5f);
        using var depth = Effect(ShowDepth);
        using var identity = Effect(Identity);
        var passes = 1;
        w.EnsureRenderer().AddAfterPass((frame, picture, _) =>
        {
            for (var k = 1; k < passes; k++) picture.Draw(frame, identity);
            picture.Draw(frame, depth);
        });
        cam.Effects.Add(new NoEffect());
        var first = Render(w);
        passes = pass;
        var later = Render(w);
        Assert.Equal(0, Differing(first, later, 0));
        Assert.Equal(255, later[2 * Width + 2].R);
        Assert.InRange(later[Height / 2 * Width + Width / 2].R, 100, 250);
    });

    private const string LookLeft = """
        uniform sampler2D uTexture0;
        in vec2 vUv;
        out vec4 fragColor;
        void main() { fragColor = texture(uTexture0, vUv - vec2(0.125, 0.0)); }
        """;

    /// <summary>A pass shades the camera's visible rectangle only, while its coordinates address the whole picture: a
    /// shader that looks 20 pixels to the left reads, near the viewport's left edge, what the target holds outside the
    /// viewport (here the grey the test cleared to), on the first pass and on the second, whichever side of the swap
    /// it reads; nothing outside the viewport changes. With <c>whole</c> the first pass shifts the outside too, so the
    /// second reads the shifted picture there.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void A_pass_shades_the_viewport_and_reads_the_target_beyond_its_edge(bool antialias, bool whole) => GpuThread.Run(() =>
    {
        var w = new World();
        using var _w = w;
        w.Antialias = antialias;
        var cam = w.CreateCamera();
        cam.SetViewport(40, 30, 80, 60);
        cam.ClearColor = Sky;
        var grey = new Color(70, 70, 70);
        using var look = Effect(LookLeft);
        var passes = 1;
        w.EnsureRenderer().AddAfterPass((frame, picture, _) =>
        {
            for (var k = 0; k < passes; k++) picture.Draw(frame, look, whole: whole);
        });
        cam.Effects.Add(new NoEffect());

        var once = Render(w);
        Near(grey, once[60 * Width + 45], "one pass: from 20 pixels left, outside the viewport");
        Near(Sky, once[60 * Width + 70], "one pass: from inside the viewport");
        Near(grey, once[60 * Width + 30], "left of the viewport, untouched");
        Near(grey, once[10 * Width + 80], "above the viewport, untouched");

        passes = 2;
        var twice = Render(w);
        // by area the outside is still the target's on the second pass: grey reaches 40 pixels in;
        // with whole passes the outside moved too (the edge pixels repeat), so it reaches as far
        Near(grey, twice[60 * Width + 45], "two passes: 5 pixels in");
        Near(grey, twice[60 * Width + 75], "two passes: 35 pixels in");
        Near(Sky, twice[60 * Width + 85], "two passes: 45 pixels in");
        Near(grey, twice[60 * Width + 30], "left of the viewport, untouched");
        Near(grey, twice[60 * Width + 125], "right of the viewport, untouched");
    });
}
