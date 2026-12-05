using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Xunit.Abstractions;

namespace Bolt.SmokeTests;

/// <summary>Draws through a real window and reads the pixels back. Opens windows on screen.</summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class RenderingSmokeTests(GpuFixture fixture, ITestOutputHelper output)
{
    private Window w => fixture.Window;

    private static void Near(Color expected, Color actual)
    {
        bool near = Math.Abs(expected.R - actual.R) <= 2 && Math.Abs(expected.G - actual.G) <= 2
            && Math.Abs(expected.B - actual.B) <= 2 && Math.Abs(expected.A - actual.A) <= 2;
        Assert.True(near, $"Expected {expected} but read {actual}.");
    }

    private static void Gpu(Action test) => GpuThread.Run(test);

    [Fact] public void Clear_fills_the_window() => Gpu(() => { using var f = w.BeginFrame(new Color(10, 20, 30)); Near(new Color(10, 20, 30), f.ReadPixel(0, 0)); Near(new Color(10, 20, 30), f.ReadPixel(63, 63)); });

    [Fact] public void Rectangle_edges_are_exact() => Gpu(() => {
        using var f = w.BeginFrame(Color.Black); f.DrawRectangle(new Rect(10, 10, 5, 5), Color.Red);
        Near(Color.Red, f.ReadPixel(10, 10)); Near(Color.Red, f.ReadPixel(14, 14));
        Near(Color.Black, f.ReadPixel(9, 10)); Near(Color.Black, f.ReadPixel(15, 14)); Near(Color.Black, f.ReadPixel(10, 15));
    });

    [Fact] public void Horizontal_line_is_one_pixel_thick_and_includes_both_ends() => Gpu(() => {
        using var f = w.BeginFrame(Color.Black); f.DrawLine(new(10, 20), new(14, 20), Color.White);
        Near(Color.White, f.ReadPixel(10, 20)); Near(Color.White, f.ReadPixel(14, 20));
        Near(Color.Black, f.ReadPixel(9, 20)); Near(Color.Black, f.ReadPixel(15, 20)); Near(Color.Black, f.ReadPixel(12, 19)); Near(Color.Black, f.ReadPixel(12, 21));
    });

    [Fact] public void Slope_one_half_line_lights_exactly_one_pixel_per_column() => Gpu(() => {
        using var f = w.BeginFrame(Color.Black); f.DrawLine(new(4, 10), new(40, 28), Color.White);
        for (var x = 2; x <= 42; x++)
        {
            var lit = 0; for (var y = 6; y <= 32; y++) if (f.ReadPixel(x, y).R > 200) lit++;
            Assert.True(lit == (x is >= 4 and <= 40 ? 1 : 0), $"Column {x} has {lit} lit pixels.");
        }
        Near(Color.White, f.ReadPixel(4, 10)); Near(Color.White, f.ReadPixel(40, 28));
    });

    [Fact] public void Texture_is_upright_and_unfiltered() => Gpu(() => {
        using var t = Texture.Create(2, 2, new[] { Color.Red, Color.Green, Color.Blue, Color.White });
        using var f = w.BeginFrame(Color.Black); f.DrawTexture(t, new Rect(0, 0, 2, 2), new Rect(20, 20, 20, 20));
        Near(Color.Red, f.ReadPixel(21, 21)); Near(Color.Green, f.ReadPixel(38, 21)); Near(Color.Blue, f.ReadPixel(21, 38)); Near(Color.White, f.ReadPixel(38, 38));
        Near(Color.Red, f.ReadPixel(29, 29));                                      // nearest: no blending at the seam
    });

    [Fact] public void Alpha_blending_is_straight_alpha() => Gpu(() => {
        using var f = w.BeginFrame(Color.Black); f.DrawRectangle(new Rect(0, 0, 8, 8), new Color(255, 255, 255, 128));
        Near(new Color(128, 128, 128), f.ReadPixel(4, 4));
    });

    [Fact] public void Render_target_round_trip_is_upright() => Gpu(() => {
        using var rt = RenderTarget.Create(16, 16);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt); f.Clear(Color.Blue); f.DrawRectangle(new Rect(0, 0, 8, 8), Color.Red);
        Near(Color.Red, f.ReadPixel(0, 0)); Near(Color.Blue, f.ReadPixel(15, 15));
        f.SetTarget(null); f.DrawTexture(rt.Texture, new Vector2(40, 40));
        Near(Color.Red, f.ReadPixel(41, 41)); Near(Color.Blue, f.ReadPixel(54, 54));
    });

    [Fact] public void Scissor_clips_in_top_left_coordinates() => Gpu(() => {
        using var f = w.BeginFrame(Color.Black); f.Scissor = new Rect(0, 0, 4, 4); f.DrawRectangle(new Rect(0, 0, 64, 64), Color.Red);
        Near(Color.Red, f.ReadPixel(3, 3)); Near(Color.Black, f.ReadPixel(4, 4)); Near(Color.Black, f.ReadPixel(3, 60));
    });

    [Fact] public void Viewport_maps_the_whole_target_into_its_rectangle() => Gpu(() => {
        using var f = w.BeginFrame(Color.Black);
        int half = f.Width / 2, h = f.Height;   // Windows may make the window wider than asked
        f.Viewport = new Rect(0, 0, half, h); f.DrawRectangle(new Rect(0, 0, f.Width, h), Color.Red);
        Near(Color.Red, f.ReadPixel(0, 0)); Near(Color.Red, f.ReadPixel(half - 1, h - 1)); Near(Color.Red, f.ReadPixel(half - 1, 0));
        Near(Color.Black, f.ReadPixel(half, 0)); Near(Color.Black, f.ReadPixel(f.Width - 1, h - 1));
        f.Viewport = new Rect(f.Width - 16, 0, 16, 16); f.DrawRectangle(new Rect(0, 0, f.Width, h), Color.Green);   // top-left origin
        Near(Color.Green, f.ReadPixel(f.Width - 16, 0)); Near(Color.Green, f.ReadPixel(f.Width - 1, 15)); Near(Color.Black, f.ReadPixel(f.Width - 1, 16));
    });

    [Fact] public void Scissor_and_viewport_combine_as_an_intersection_in_target_pixels() => Gpu(() => {
        using var rt = RenderTarget.Create(64, 64);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt); f.Clear(Color.Black);
        f.Viewport = new Rect(32, 0, 32, 32); f.Scissor = new Rect(0, 0, 40, 64);
        f.DrawRectangle(new Rect(0, 0, 64, 64), Color.Red);
        var px = rt.ReadPixels();
        int red = 0;
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                bool isRed = px[y * 64 + x].R > 200;
                Assert.Equal(x is >= 32 and <= 39 && y is >= 0 and <= 31, isRed);
                if (isRed) red++;
            }
        Assert.Equal(8 * 32, red);
    });

    [Fact] public void Text_puts_ink_on_screen() => Gpu(() => {
        using var f = w.BeginFrame(Color.Black); f.DrawText("H", new Vector2(4, 4), Color.White);
        var lit = 0; for (var y = 4; y < 20; y++) for (var x = 4; x < 16; x++) if (f.ReadPixel(x, y).R > 200) lit++;
        Assert.InRange(lit, 8, 120);
    });

    private const string UniformColourVertex = """
        #version 330 core
        layout(location = 0) in vec3 aPosition;
        void main() { gl_Position = vec4(aPosition, 1.0); }
        """;

    private const string UniformColourFragment = """
        #version 330 core
        uniform vec4 uColor;
        out vec4 fragColor;
        void main() { fragColor = uColor; }
        """;

    /// <summary>A triangle covering the whole target at depth <paramref name="z"/> (normalised device coordinates).</summary>
    private static Geometry FullScreenTriangle(float z) => Geometry.Create<Vector3>(
        new VertexLayout(new VertexElement("aPosition", VertexFormat.Float3)),
        [new(-1, -1, z), new(3, -1, z), new(-1, 3, z)], [0u, 1u, 2u]);

    [Fact] public void Custom_shader_geometry_with_depth_draws_the_nearer_triangle() => Gpu(() => {
        using var shader = Shader.Create(UniformColourVertex, UniformColourFragment);
        using var near = FullScreenTriangle(0.2f);
        using var far = FullScreenTriangle(0.8f);
        using var rt = RenderTarget.Create(16, 16, depth: true);
        var state = new RenderState(BlendMode.None, DepthMode.TestAndWrite);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt); f.Clear(Color.Black);
        shader.Set("uColor", Color.Red); f.Draw(near, shader, state);
        shader.Set("uColor", Color.Green); f.Draw(far, shader, state);
        Near(Color.Red, f.ReadPixel(8, 8));
    });

    [Fact] public void Back_face_culling_keeps_triangles_that_are_clockwise_on_screen() => Gpu(() => {
        using var shader = Shader.Create(UniformColourVertex, UniformColourFragment);
        // Top-left, top-right, bottom-left of the screen: clockwise as seen. The reverse order is anticlockwise.
        using var clockwise = Geometry.Create<Vector3>(new VertexLayout(new VertexElement("aPosition", VertexFormat.Float3)),
            [new(-1, 1, 0), new(1, 1, 0), new(-1, -1, 0)], [0u, 1u, 2u]);
        using var anticlockwise = Geometry.Create<Vector3>(new VertexLayout(new VertexElement("aPosition", VertexFormat.Float3)),
            [new(-1, 1, 0), new(1, 1, 0), new(-1, -1, 0)], [0u, 2u, 1u]);
        var cullBack = new RenderState(BlendMode.None, Cull: CullMode.Back);
        using var f = w.BeginFrame(Color.Black);
        shader.Set("uColor", Color.Red); f.Draw(anticlockwise, shader, cullBack);
        Near(Color.Black, f.ReadPixel(4, 4));
        shader.Set("uColor", Color.Green); f.Draw(clockwise, shader, cullBack);
        Near(Color.Green, f.ReadPixel(4, 4));
    });

    [StructLayout(LayoutKind.Sequential)]
    private struct PositionUv(Vector2 position, Vector2 uv)
    {
        public Vector2 Position = position;
        public Vector2 Uv = uv;
    }

    [Fact] public void Multiple_textures_reach_a_custom_shader() => Gpu(() => {
        using var shader = Shader.Create("""
            #version 330 core
            layout(location = 0) in vec2 aPosition;
            layout(location = 1) in vec2 aUv;
            out vec2 vUv;
            void main() { vUv = aUv; gl_Position = vec4(aPosition, 0.0, 1.0); }
            """, """
            #version 330 core
            in vec2 vUv;
            uniform sampler2D uTexture0;
            uniform sampler2D uTexture1;
            out vec4 fragColor;
            void main() { fragColor = texture(uTexture0, vUv) + texture(uTexture1, vUv); }
            """);
        using var quad = Geometry.Create<PositionUv>(
            new VertexLayout(new VertexElement("aPosition", VertexFormat.Float2), new VertexElement("aUv", VertexFormat.Float2)),
            [new(new(-1, -1), new(0, 1)), new(new(1, -1), new(1, 1)), new(new(1, 1), new(1, 0)), new(new(-1, 1), new(0, 0))],
            [0u, 1u, 2u, 0u, 2u, 3u]);
        using var red = Texture.Create(1, 1, [Color.Red]);
        using var blue = Texture.Create(1, 1, [Color.Blue]);
        using var f = w.BeginFrame(Color.Black);
        f.Draw(quad, shader, new RenderState(BlendMode.None), [red, blue]);
        Near(Color.Magenta, f.ReadPixel(32, 32));
    });

    /// <summary>With no window's context current (a window was just closed) resources are made in the device's own
    /// context. A window must see them whole at once: Apple's driver shows another context a buffer's contents only
    /// after the context that filled it was flushed.</summary>
    [Fact] public void Geometry_made_while_no_window_is_current_draws_in_a_window_straight_away() => Gpu(() => {
        new Window(64, 64, "Closed again", vsync: false).Dispose();   // leaves the device's own context current
        using var shader = Shader.Create("""
            #version 330 core
            layout(location = 0) in vec2 aPosition;
            layout(location = 1) in vec2 aUv;
            void main() { gl_Position = vec4(aPosition + aUv * 0.0, 0.0, 1.0); }
            """, """
            #version 330 core
            out vec4 fragColor;
            void main() { fragColor = vec4(0.0, 1.0, 0.0, 1.0); }
            """);
        using var quad = Geometry.Create<PositionUv>(
            new VertexLayout(new VertexElement("aPosition", VertexFormat.Float2), new VertexElement("aUv", VertexFormat.Float2)),
            [new(new(-1, -1), new(0, 1)), new(new(1, -1), new(1, 1)), new(new(1, 1), new(1, 0)), new(new(-1, 1), new(0, 0))],
            [0u, 1u, 2u, 0u, 2u, 3u]);
        using var f = w.BeginFrame(Color.Black);
        f.Draw(quad, shader, new RenderState(BlendMode.None));
        Near(Color.Green, f.ReadPixel(32, 32));
    });

    [Fact] public void Mipmapped_linear_texture_averages_when_minified() => Gpu(() => {
        using var checker = Texture.Create(2, 2, [Color.Black, Color.White, Color.White, Color.Black]);
        checker.GenerateMipmaps();
        checker.Filter = TextureFilter.Linear;
        using var f = w.BeginFrame(Color.Red);
        f.DrawTexture(checker, new Rect(0, 0, 2, 2), new Rect(10, 10, 1, 1));
        var p = f.ReadPixel(10, 10);
        Assert.InRange(p.R, (byte)100, (byte)155);
        Assert.InRange(p.G, (byte)100, (byte)155);
        Assert.InRange(p.B, (byte)100, (byte)155);
    });

    [Fact] public void A_second_window_after_disposing_the_first_can_use_old_textures() => Gpu(() => {
        var a = new Window(64, 64, "Window A", vsync: false);
        var device = GraphicsDevice.Current;
        using var texture = Texture.Create(1, 1, [Color.Red]);
        a.Dispose();
        using var b = new Window(64, 64, "Window B", vsync: false);
        Assert.Same(device, GraphicsDevice.Current);
        using var f = b.BeginFrame(Color.Black);
        f.DrawTexture(texture, new Rect(0, 0, 1, 1), new Rect(0, 0, 8, 8));
        Near(Color.Red, f.ReadPixel(4, 4));
    });

    /// <summary>Mean seconds per frame over 120 frames, after 10 frames to settle, with vsync off.</summary>
    private double MeanFrameTime(int targetFps)
    {
        var mean = 0.0;
        Gpu(() =>
        {
            w.TargetFps = targetFps;
            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                double start = 0;
                for (var i = 0; i < 130; i++)
                {
                    using (w.BeginFrame(Color.Black)) { }
                    if (i == 9) start = clock.Elapsed.TotalSeconds;
                }
                mean = (clock.Elapsed.TotalSeconds - start) / 120;
            }
            finally { w.TargetFps = 0; }
        });
        output.WriteLine($"TargetFps {targetFps}: mean frame time {mean * 1000:F3} ms (target {1000.0 / targetFps:F3} ms)");
        return mean;
    }

    [Theory]
    [InlineData(60)]
    [InlineData(120)]
    public void Target_fps_holds_the_mean_frame_time_within_ten_percent(int fps)
    {
        double mean = MeanFrameTime(fps), target = 1.0 / fps;
        Assert.InRange(mean, target * 0.9, target * 1.1);
    }

    [Fact] public void Resources_live_on_with_no_window_open_and_reach_a_later_window() => Gpu(() => {
        fixture.CloseWindow();
        try
        {
            var a = new Window(64, 64, "Window A", vsync: false);
            var device = GraphicsDevice.Current;
            using var t1 = Texture.Create(1, 1, [Color.Red]);
            var t3 = Texture.Create(1, 1, [Color.Green]);
            a.Dispose();

            // No window is open: the device's hidden context carries creation and destruction.
            using var t2 = Texture.Create(1, 1, [Color.Blue]);
            t3.Dispose();
            Assert.True(t3.IsDisposed);

            fixture.OpenWindow();   // window B, which the remaining tests share
            Assert.Same(device, GraphicsDevice.Current);
            using var f = w.BeginFrame(Color.Black);
            f.DrawTexture(t1, new Rect(0, 0, 1, 1), new Rect(0, 0, 8, 8));
            f.DrawTexture(t2, new Rect(0, 0, 1, 1), new Rect(8, 0, 8, 8));
            Near(Color.Red, f.ReadPixel(4, 4)); Near(Color.Blue, f.ReadPixel(12, 4));
        }
        finally
        {
            if (!fixture.IsWindowOpen) fixture.OpenWindow();
        }
    });

    [Fact] public void Attribute_check_reports_a_location_that_differs_from_the_layout_index() => Gpu(() => {
        // No layout qualifiers, declared in the opposite order to the vertex layout: the driver picks the locations.
        using var shader = Shader.Create("""
            #version 330 core
            in vec2 aUv;
            in vec2 aPosition;
            out vec2 vUv;
            void main() { vUv = aUv; gl_Position = vec4(aPosition, 0.0, 1.0); }
            """, """
            #version 330 core
            in vec2 vUv;
            out vec4 fragColor;
            void main() { fragColor = vec4(vUv, 0.0, 1.0); }
            """);
        using var quad = Geometry.Create<PositionUv>(
            new VertexLayout(new VertexElement("aPosition", VertexFormat.Float2), new VertexElement("aUv", VertexFormat.Float2)),
            [new(new(-1, -1), new(1, 0)), new(new(3, -1), new(1, 0)), new(new(-1, 3), new(1, 0))], [0u, 1u, 2u]);
        using var f = w.BeginFrame(Color.Black);
        bool was = Diagnostics.Enabled;
        Diagnostics.Enabled = true;
        try
        {
            f.Draw(quad, shader, new RenderState(BlendMode.None));
            f.ReadPixel(0, 0);
            output.WriteLine("Outcome: the driver assigned locations matching the layout, so the draw succeeded.");
        }
        catch (InvalidOperationException e)
        {
            output.WriteLine("Outcome: the draw threw: " + e.Message);
            Assert.True(e.Message.Contains("aUv") || e.Message.Contains("aPosition"), e.Message);
            Assert.Contains("layout(location = ", e.Message);
        }
        finally { Diagnostics.Enabled = was; }
    });

    [Fact] public void Attribute_check_accepts_matching_and_missing_attributes() => Gpu(() => {
        // aUnused is in the layout but not in the shader: that is fine.
        using var shader = Shader.Create(UniformColourVertex, UniformColourFragment);
        using var g = Geometry.Create<PositionUv>(
            new VertexLayout(new VertexElement("aPosition", VertexFormat.Float2), new VertexElement("aUnused", VertexFormat.Float2)),
            [new(new(-1, -1), default), new(new(3, -1), default), new(new(-1, 3), default)], [0u, 1u, 2u]);
        using var f = w.BeginFrame(Color.Black);
        bool was = Diagnostics.Enabled;
        Diagnostics.Enabled = true;
        try
        {
            shader.Set("uColor", Color.Green); f.Draw(g, shader, new RenderState(BlendMode.None));
            Near(Color.Green, f.ReadPixel(4, 4));
        }
        finally { Diagnostics.Enabled = was; }
    });

    [Fact] public void Gl_error_check_names_the_operation_when_diagnostics_are_on() => Gpu(() => {
        bool was = Diagnostics.Enabled;
        Diagnostics.Enabled = true;
        try
        {
            // Wider than any driver's maximum texture size: OpenGL rejects it with INVALID_VALUE. Texture.Create refuses
            // such a size itself (Texture.MaxSize), so this asks the device directly.
            var ex = Assert.Throws<InvalidOperationException>(() => GraphicsDevice.Require().CreateTexture(
                new Bolt.Graphics.Gpu.TextureDesc(1 << 17, 1, TextureFilter.Nearest, TextureWrap.Clamp), default));
            Assert.Contains("creating a texture", ex.Message);
            Assert.Contains("InvalidValue", ex.Message);
        }
        finally { Diagnostics.Enabled = was; }
    });

    [Fact] public void Window_title_after_dispose_throws() => Gpu(() => {
        var win = new Window(64, 64, "Title", vsync: false);
        Assert.Equal("Title", win.Title);
        win.Dispose();
        Assert.Throws<ObjectDisposedException>(() => win.Title);
        Assert.Throws<ObjectDisposedException>(() => win.Title = "x");
    });

    [Fact] public void Bad_shader_reports_the_stage_and_log() => Gpu(() => {
        var ex = Assert.Throws<ShaderException>(() => Shader.Create("#version 330 core\nvoid main(){ nonsense }", "#version 330 core\nvoid main(){}"));
        Assert.Contains("vertex", ex.Message);
    });

    [Fact] public void Minimised_window_discards_draws_and_keeps_running() => Gpu(() => {
        using var win = new Window(64, 64, "Minimised", vsync: false, resizable: true);
        win.Minimize();
        for (var i = 0; i < 3; i++)
        {
            using var f = win.BeginFrame(Color.Black);
            f.DrawRectangle(new Rect(0, 0, 8, 8), Color.Red);
            if (win.MinimisedIsEmpty) Assert.Equal(0, f.Width * f.Height);
        }
        Assert.True(win.IsOpen);
        // Wayland: a minimised window keeps its size and goes on drawing, unseen (and its frames must not wait for ever).
        if (win.MinimisedIsEmpty) Assert.Equal(0, win.Width * win.Height);
    });
}

/// <summary>
/// One dedicated thread for every window and GL call in the process. xUnit may run tests on different pool threads,
/// but a window's events and its OpenGL context belong to the thread that created it, and the graphics device lives
/// until process exit, so all GPU work is marshalled here.
/// </summary>
internal static class GpuThread
{
    private static readonly BlockingCollection<Action> Work = new();
    private static readonly Action<Action> Post = Work.Add;

    static GpuThread()
    {
        // tools/SmokeRunner hands over the process's main thread (macOS allows windows only there): post to it instead.
        if (AppContext.GetData("Bolt.Tests.MainThread") is Action<Action> post) { Post = post; return; }
        var thread = new Thread(() =>
        {
            foreach (var action in Work.GetConsumingEnumerable()) action();
        })
        { IsBackground = true, Name = "Bolt GPU" };
        thread.Start();
    }

    /// <summary>Runs the action on the GPU thread, waits for it, and rethrows its exception here (assertions included).</summary>
    public static void Run(Action action)
    {
        ExceptionDispatchInfo? error = null;
        using var done = new ManualResetEventSlim();
        Post(() =>
        {
            try { action(); }
            catch (Exception e) { error = ExceptionDispatchInfo.Capture(e); }
            finally { done.Set(); }
        });
        done.Wait();
        error?.Throw();
    }
}

/// <summary>
/// One shared 64x64 window (Windows may make it wider). Vsync is off so nothing waits on the display. A test that needs
/// no window open closes it and opens it again; both must be called on the GPU thread.
/// </summary>
public sealed class GpuFixture : IDisposable
{
    public GpuFixture() => GpuThread.Run(OpenWindow);

    public Window Window { get; private set; } = null!;

    public bool IsWindowOpen { get; private set; }

    public void CloseWindow()
    {
        Window.Dispose();
        IsWindowOpen = false;
    }

    public void OpenWindow()
    {
        Window = new Window(64, 64, "Bolt smoke tests", vsync: false);
        IsWindowOpen = true;
    }

    public void Dispose() => GpuThread.Run(() => Window.Dispose());
}

[CollectionDefinition("Gpu", DisableParallelization = true)]
public sealed class GpuCollection : ICollectionFixture<GpuFixture>;
