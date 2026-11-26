using System.Numerics;
using Bolt.Scene;
using Xunit.Abstractions;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// <see cref="World.Render"/> on the real GPU: scenes built with the world layer, rendered into 64x64
/// targets with depth and read back. Unless a test says otherwise the camera sits at the origin looking along +Z with
/// the default 64x64 viewport, models are full bright (colour = entity colour) and the clear colour is black. Opens a
/// window on screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class WorldRenderSmokeTests(GpuFixture fixture, ITestOutputHelper output)
{
    private const int Size = 64;

    private Window Win => fixture.Window;

    private static void Gpu(Action test) => GpuThread.Run(test);

    private static readonly Color Red = new(255, 0, 0), Green = new(0, 255, 0), Blue = new(0, 0, 255),
        Yellow = new(255, 255, 0);

    private static void Near(Color expected, Color actual, string what = "")
    {
        bool near = Math.Abs(expected.R - actual.R) <= 2 && Math.Abs(expected.G - actual.G) <= 2
            && Math.Abs(expected.B - actual.B) <= 2;
        Assert.True(near, $"Expected {expected} but read {actual}{what}.");
    }

    private static Color At(Color[] pixels, int x, int y) => pixels[y * Size + x];

    private static Color Centre(Color[] pixels) => At(pixels, Size / 2, Size / 2);

    private static (World World, CameraEntity Camera) NewWorld()
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, Size, Size);
        return (w, w.CreateCamera());
    }

    /// <summary>A full-bright cube of half-size <paramref name="size"/> at depth <paramref name="z"/>.</summary>
    private static Model Cube(World w, Color color, float z, float size = 1, int order = 0)
    {
        var m = w.CreateCube();
        m.Color = color;
        m.Effects = MaterialEffects.FullBright;
        m.SetPosition(0, 0, z);
        m.SetScale(size, size, size);
        m.Order = order;
        return m;
    }

    /// <summary>Renders into a fresh 64x64 target with depth (cleared black first), with optional 2D drawing before
    /// and after, and reads every pixel.</summary>
    private Color[] Render(World world, Action<Frame>? before = null, Action<Frame>? after = null,
        RenderTarget? into = null)
    {
        using var own = into == null ? RenderTarget.Create(Size, Size, depth: true) : null;
        var rt = into ?? own!;
        using var f = Win.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        before?.Invoke(f);
        world.Render(f);
        after?.Invoke(f);
        var pixels = new Color[Size * Size];
        f.ReadPixels(0, 0, Size, Size, pixels);
        return pixels;
    }

    [Fact] public void A_lit_cube_in_front_of_the_camera_shows_its_lit_colour_and_the_corner_the_clear_colour() => Gpu(() => {
        var (w, cam) = NewWorld();
        cam.ClearColor = Blue;
        w.AmbientRgb = Vector3.Zero;
        var cube = w.CreateCube();
        cube.Color = new Color(255, 128, 0);
        cube.SetPosition(0, 0, 5);
        w.CreateLight();                                  // directional along +Z: lights the face looking at the camera
        var pixels = Render(w);
        Near(new Color(255, 128, 0), Centre(pixels), " at the centre");
        Near(Blue, At(pixels, 1, 1), " in the corner");
        Assert.Equal(12, w.TrianglesRendered);

        w.AmbientRgb = new Vector3(0.5f, 0.5f, 0.5f);         // light from behind: only ambient
        var back = w.CreateLight();
        back.SetRotation(0, 180, 0);
        w.MaxLights = 0;
        Near(new Color(127, 64, 0), Centre(Render(w)), " with ambient only (MaxLights 0)");
    });

    [Fact] public void Only_the_first_MaxLights_lights_count() => Gpu(() => {
        var (w, _) = NewWorld();
        w.AmbientRgb = Vector3.Zero;
        var cube = w.CreateCube();
        cube.SetPosition(0, 0, 5);
        w.CreateLight().Color = Red;
        w.CreateLight().Color = Green;
        w.MaxLights = 1;
        Near(Red, Centre(Render(w)), " with one light");
        w.MaxLights = 32;
        Near(Yellow, Centre(Render(w)), " with both");
    });

    [Fact] public void Light_colours_beyond_0_to_255_brighten_and_darken() => Gpu(() => {
        var (w, _) = NewWorld();
        w.AmbientRgb = Vector3.Zero;
        var cube = w.CreateCube();
        cube.Color = new Color(100, 60, 20);
        cube.SetPosition(0, 0, 5);
        var bright = w.CreateLight();
        bright.Rgb = new Vector3(500, 500, 500) / 255;   // LightColor 500,500,500
        Near(new Color(196, 118, 39), Centre(Render(w)), " under a light of 500");

        bright.Color = Color.White;
        w.AmbientRgb = new Vector3(0.5f, 0.5f, 0.5f);
        cube.Color = new Color(200, 100, 50);
        var dark = w.CreateLight();
        dark.Rgb = new Vector3(-255, -255, -255) / 255;   // LightColor -255,-255,-255: takes back the white light
        Near(new Color(100, 50, 25), Centre(Render(w)), " with a light of -255 cancelling a white one");
        dark.Rgb = new Vector3(-1000, -1000, -1000) / 255;
        Near(Color.Black, Centre(Render(w)), " with a light of -1000: clamped at black");
    });

    [Fact] public void An_entity_colour_above_255_brightens_the_lit_colour() => Gpu(() => {
        var (w, _) = NewWorld();
        w.AmbientRgb = Vector3.Zero;
        var cube = w.CreateCube();
        cube.Rgb = new Vector3(400, 200, 100) / 255;   // EntityColor 400,200,100
        cube.SetPosition(0, 0, 5);
        w.CreateLight().Color = new Color(128, 128, 128);
        Near(new Color(201, 100, 50), Centre(Render(w)), " (400, 200, 100 under a light of 128)");
    });

    [Fact] public void Two_cameras_side_by_side_clear_their_own_viewports() => Gpu(() => {
        var (w, left) = NewWorld();
        left.SetViewport(0, 0, Size / 2, Size);
        left.ClearColor = Red;
        var right = w.CreateCamera();
        right.SetViewport(Size / 2, 0, Size / 2, Size);
        right.ClearColor = Green;
        Cube(w, Blue, 5);
        var pixels = Render(w);
        Near(Red, At(pixels, 2, 32));
        Near(Green, At(pixels, 61, 32));
        Near(Blue, At(pixels, 16, 32), " (the cube in the middle of the left camera's view)");
        Near(Blue, At(pixels, 48, 32), " (the cube in the middle of the right camera's view)");
    });

    [Fact] public void Clear_colour_off_keeps_2D_drawn_before_and_2D_after_lands_on_top() => Gpu(() => {
        var (w, cam) = NewWorld();
        cam.ClearColorEnabled = false;
        Cube(w, Red, 3);
        var pixels = Render(w,
            before: f => f.DrawRectangle(new Rect(0, 0, Size, Size), Yellow),
            after: f => f.DrawRectangle(new Rect(30, 30, 4, 4), Green));
        Near(Yellow, At(pixels, 1, 1), " (2D before, outside the cube)");
        Near(Red, At(pixels, 20, 20), " (the cube)");
        Near(Green, Centre(pixels), " (2D after, over the cube whatever the depth)");
    });

    [Fact] public void Render_leaves_the_frame_state_as_it_was() => Gpu(() => {
        var (w, _) = NewWorld();
        Cube(w, Red, 5);
        w.Antialias = true;
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = Win.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Viewport = new Rect(4, 4, 20, 20);
        f.Scissor = new Rect(1, 2, 3, 4);
        f.Blend = BlendMode.Additive;
        w.Render(f);
        Assert.Equal(new Rect(4, 4, 20, 20), f.Viewport);
        Assert.Equal(new Rect(1, 2, 3, 4), f.Scissor);
        Assert.Equal(BlendMode.Additive, f.Blend);
        Assert.Same(rt, f.Target);
    });

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void The_callers_scissor_does_not_cut_the_render(bool antialias, bool intoWindow) => Gpu(() => {
        var (w, cam) = NewWorld();
        w.Antialias = antialias;
        cam.ClearColor = Blue;
        Cube(w, Red, 5);
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = Win.BeginFrame(Color.Black);
        if (!intoWindow) f.SetTarget(rt);
        f.Scissor = new Rect(0, 0, 8, 8);                  // a scissor left on by 2D drawing before the render
        w.Render(f);
        Assert.Equal(new Rect(0, 0, 8, 8), f.Scissor);
        f.Scissor = null;
        var pixels = new Color[Size * Size];
        f.ReadPixels(0, 0, Size, Size, pixels);
        Near(Red, Centre(pixels), " (the cube, outside the caller's scissor)");
        Near(Blue, At(pixels, 1, 1), " (the clear)");
    });

    [Theory]
    [InlineData("scale 0", false)]
    [InlineData("position NaN", false)]
    [InlineData("scale 0", true)]
    public void A_camera_without_a_usable_transform_draws_nothing(string how, bool antialias) => Gpu(() => {
        var (w, cam) = NewWorld();
        w.Antialias = antialias;
        cam.ClearColor = Blue;
        Cube(w, Red, 5);
        var other = w.CreateCamera();                      // a good camera drawn before it, on the left half only
        other.SetViewport(0, 0, Size / 2, Size);
        other.Order = 1;
        other.ClearColor = Green;
        if (how == "scale 0") cam.SetScale(0, 0, 0);
        else cam.SetPosition(float.NaN, 0, 0);
        var pixels = Render(w, before: f => f.DrawRectangle(new Rect(0, 0, Size, Size), Yellow));
        Near(Yellow, At(pixels, 48, 32), $" (camera with {how}: neither cleared nor drawn)");
        Near(Red, At(pixels, 16, 32), " (the other camera still draws)");
        Near(Green, At(pixels, 1, 1), " (and clears)");
    });

    [Fact] public void A_tween_below_1_draws_between_the_captured_and_the_current_position() => Gpu(() => {
        var (w, _) = NewWorld();
        var cube = Cube(w, Red, 5, size: 0.5f);
        cube.SetPosition(-2.5f, 0, 5);
        w.Capture();
        cube.SetPosition(2.5f, 0, 5);
        Color[] RenderAt(float tween)
        {
            using var rt = RenderTarget.Create(Size, Size, depth: true);
            using var f = Win.BeginFrame(Color.Black);
            f.SetTarget(rt);
            w.Render(f, tween);
            var pixels = new Color[Size * Size];
            f.ReadPixels(0, 0, Size, Size, pixels);
            return pixels;
        }
        // x = -2.5 at depth 5 lands on pixel 16, x = 2.5 on pixel 48; the cube is about 7 pixels wide
        var start = RenderAt(0);
        Near(Red, At(start, 16, 32), " (tween 0: at the captured place)");
        Near(Color.Black, Centre(start), " (tween 0: not at the centre)");
        var half = RenderAt(0.5f);
        Near(Red, Centre(half), " (tween 0.5: half way, at the centre)");
        Near(Color.Black, At(half, 16, 32), " (tween 0.5: no longer at the captured place)");
        Near(Color.Black, At(half, 48, 32), " (tween 0.5: not yet at the current place)");
        var end = RenderAt(1);
        Near(Red, At(end, 48, 32), " (tween 1: at the current place)");
        Near(Color.Black, Centre(end), " (tween 1: not at the centre)");
    });

    [Fact] public void An_exception_in_the_middle_of_a_render_leaves_the_frame_as_it_was() => Gpu(() => {
        var (w, _) = NewWorld();
        w.Antialias = true;
        var tex = WorldTexture.Create(1, 1);
        Cube(w, Color.White, 5).SetTexture(tex);
        tex.GetFrame()!.Dispose();                          // the engine texture gone under the world: DrawMesh throws
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = Win.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Viewport = new Rect(4, 4, 20, 20);
        f.Scissor = new Rect(1, 2, 3, 4);
        f.Blend = BlendMode.Additive;
        Assert.Throws<ObjectDisposedException>(() => w.Render(f));
        Assert.Same(rt, f.Target);
        Assert.Equal(new Rect(4, 4, 20, 20), f.Viewport);
        Assert.Equal(new Rect(1, 2, 3, 4), f.Scissor);
        Assert.Equal(BlendMode.Additive, f.Blend);
        Assert.All(w.Renderer!.Material.Layers, Assert.Null);
    });

    /// <summary>The pairs of world.cpp's order: which colour wins where two models overlap at the centre.</summary>
    [Theory]
    [InlineData("ordered 1 near, unordered far: unordered drawn after, depth not written by ordered", 1, 3, 0, 10, "B")]
    [InlineData("unordered near, ordered -1 far: drawn last with depth off", 0, 3, -1, 20, "B")]
    [InlineData("ordered 2 then ordered 1: highest first, so 1 is on top", 2, 3, 1, 10, "B")]
    [InlineData("ordered 1 then ordered 2, created the other way round", 1, 10, 2, 3, "A")]
    [InlineData("two unordered: the nearer wins, whatever the creation order", 0, 10, 0, 3, "B")]
    [InlineData("two unordered, near created first", 0, 3, 0, 10, "A")]
    public void Draw_order_decides_the_overlap(string why, int orderA, float zA, int orderB, float zB, string winner) => Gpu(() => {
        var (w, _) = NewWorld();
        Cube(w, Red, zA, size: zA / 5, order: orderA);       // both cover the centre with the same apparent size
        Cube(w, Green, zB, size: zB / 5, order: orderB);
        Near(winner == "A" ? Red : Green, Centre(Render(w)), $" ({why})");
    });

    [Fact] public void Transparent_models_are_drawn_far_to_near() => Gpu(() => {
        var (w, _) = NewWorld();
        var near = Cube(w, Red, 5);                         // created first, so creation order alone would draw it first
        near.Alpha = 0.5f;
        var far = Cube(w, Green, 8, size: 2);
        far.Alpha = 0.5f;
        var c = Centre(Render(w));
        // far first: green half over black, then red half over that = (127, 63, 0); near first would give (63, 127, 0)
        Near(new Color(127, 64, 0), c, " (far green first, then near red)");
    });

    [Fact] public void An_entity_texture_replaces_the_surface_texture_in_its_layer() => Gpu(() => {
        var (w, _) = NewWorld();
        var cube = Cube(w, Color.White, 5);
        var red = WorldTexture.Create(1, 1);
        red.GetFrame()!.SetPixels(0, 0, 1, 1, [Red]);
        var green = WorldTexture.Create(1, 1);
        green.GetFrame()!.SetPixels(0, 0, 1, 1, [Green]);
        var brush = new Brush();
        brush.SetTexture(red);
        cube.Surfaces[0].Paint(brush);
        Near(Red, Centre(Render(w)), " (surface texture)");
        cube.SetTexture(green);
        Near(Green, Centre(Render(w)), " (entity texture over it)");

        // Review Focus 2: the handle freed while the entity still holds the texture: still drawn with it
        green.Free();
        Near(Green, Centre(Render(w)), " (texture handle freed, still on the entity)");
        brush.Free();
        red.Free();
    });

    /// <summary>A quad filling the view at z=5 on a fresh model, full bright with vertex colours.</summary>
    private static (Model Model, Surface Surface) Quad(World w, Color color)
    {
        var m = w.CreateModel();
        m.Effects = MaterialEffects.FullBright | MaterialEffects.VertexColor;
        var s = m.CreateSurface();
        s.AddVertex(-10, 10, 5); s.AddVertex(10, 10, 5); s.AddVertex(10, -10, 5); s.AddVertex(-10, -10, 5);
        s.AddTriangle(0, 1, 2); s.AddTriangle(2, 3, 0);
        for (var i = 0; i < 4; i++) s.SetColor(i, color.R, color.G, color.B);
        return (m, s);
    }

    [Fact] public void A_mesh_edited_after_a_render_shows_the_edit_and_so_does_its_copy() => Gpu(() => {
        var (w, _) = NewWorld();
        var (m, s) = Quad(w, Red);
        Near(Red, Centre(Render(w)));
        for (var i = 0; i < 4; i++) s.SetColor(i, 0, 255, 0);
        Near(Green, Centre(Render(w)), " after VertexColor");
        s.SetCoords(0, -10, 10, 50); s.SetCoords(1, 10, 10, 50); s.SetCoords(2, 10, -10, 50); s.SetCoords(3, -10, -10, 50);
        var copy = m.Copy();                                 // shares the mesh
        m.Hidden = true;
        var pixels = Render(w);
        Near(Green, Centre(pixels), " (the copy)");
        Near(Color.Black, At(pixels, 1, 1), " (the edit moved the quad back, so it no longer fills the view)");
        s.SetCoords(0, -10, 10, 5);
        Assert.NotEqual(Color.Black, At(Render(w), 3, 8));   // the copy follows the edit of the shared mesh
        _ = copy;
    });

    [Fact] public void A_thousand_renders_with_an_edit_each_keep_the_GPU_resource_count() => Gpu(() => {
        var (w, _) = NewWorld();
        var (_, s) = Quad(w, Red);
        var sphere = w.CreateSphere(16);
        sphere.SetPosition(0, 0, 4);
        var sphereSurface = sphere.Surfaces[0];
        w.Antialias = true;
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = Win.BeginFrame(Color.Black);
        f.SetTarget(rt);
        w.Render(f);
        var live = Diagnostics.LiveGraphicsResources;
        for (var frame = 0; frame < 1000; frame++)
        {
            s.SetCoords(0, -10 + frame % 7, 10, 5);
            for (var i = 0; i < sphereSurface.VertexCount; i++)
            {
                var p = sphereSurface.GetCoords(i);
                sphereSurface.SetCoords(i, p.X * 1.0001f, p.Y, p.Z);
            }
            MeshOps.UpdateNormals(sphere);
            var extra = Cube(w, Blue, 3);                    // a model made and freed every frame
            w.Render(f);
            extra.Free();
        }
        Assert.Equal(live, Diagnostics.LiveGraphicsResources);
    });

    [Fact] public void Nothing_to_draw_draws_nothing_and_does_not_throw() => Gpu(() => {
        // Review Focus 1: empty world, a world with only a camera of zero size, a model with no triangles, a
        // surface with vertices and no triangles, a triangle naming a missing vertex, viewports off the target
        var yellow = (Frame f) => f.DrawRectangle(new Rect(0, 0, Size, Size), Yellow);
        var empty = new World();
        Near(Yellow, Centre(Render(empty, yellow)), " (empty world)");
        Assert.Equal(0, empty.TrianglesRendered);

        var (w, cam) = NewWorld();
        cam.SetViewport(0, 0, 0, 0);
        Cube(w, Red, 5);
        Near(Yellow, Centre(Render(w, yellow)), " (zero-size viewport)");

        cam.SetViewport(0, 0, Size, Size);
        cam.ClearColor = Blue;
        var noTriangles = w.CreateModel();
        noTriangles.CreateSurface().AddVertex(0, 0, 5);
        var missing = w.CreateModel().CreateSurface();
        missing.AddVertex(0, 0, 5); missing.AddVertex(1, 0, 5); missing.AddVertex(0, 1, 5);
        missing.AddTriangle(0, 1, 9);
        w.CreateModel();                                     // no surfaces at all
        Near(Red, Centre(Render(w)), " (the cube among empty models)");

        cam.SetViewport(Size / 2, Size / 2, Size, Size);     // partly off the target
        var pixels = Render(w, yellow);
        Near(Yellow, At(pixels, 10, 10), " (outside the partial viewport)");
        Near(Blue, At(pixels, 34, 34), " (inside it, cleared)");
        Near(Red, At(pixels, 62, 62), " (the cube at the centre of the partial view)");
        cam.SetViewport(200, 200, 30, 30);                   // wholly off the target
        Near(Yellow, Centre(Render(w, yellow)), " (viewport off the target)");
        cam.SetViewport(-200, -10, 30, 30);
        w.Antialias = true;
        Near(Yellow, Centre(Render(w, yellow)), " (viewport off the target, antialiased)");
        cam.SetViewport(Size / 2, Size / 2, Size, Size);
        pixels = Render(w, yellow);
        Near(Blue, At(pixels, 34, 34), " (partial viewport, antialiased)");
        Near(Red, At(pixels, 62, 62), " (the cube, antialiased)");
        Near(Yellow, At(pixels, 10, 10), " (outside the partial viewport, antialiased)");
    });

    [Fact] public void A_camera_whose_viewport_was_never_set_fills_the_target() => Gpu(() => {
        var w = new World();                      // no SetDefaultViewport
        var cam = w.CreateCamera();
        cam.ClearColor = Blue;
        Cube(w, Red, 5);
        var pixels = Render(w);
        Near(Red, Centre(pixels));
        Near(Blue, At(pixels, 1, 1));
    });

    [Fact] public void Freeing_a_model_or_texture_between_renders_is_safe() => Gpu(() => {
        var (w, _) = NewWorld();
        var tex = WorldTexture.Create(1, 1);
        tex.GetFrame()!.SetPixels(0, 0, 1, 1, [Green]);
        var a = Cube(w, Color.White, 5);
        a.SetTexture(tex);
        var copy = a.Copy();
        var surface = a.Surfaces[0];
        Near(Green, Centre(Render(w)));
        tex.Free();                                          // the entity brushes still hold it
        Near(Green, Centre(Render(w)));
        a.Free();                                            // the copy keeps the shared mesh
        Assert.NotNull(surface.GpuMesh);
        Near(Green, Centre(Render(w)));
        copy.Free();                                         // the last one: the GPU copy goes
        Assert.Null(surface.GpuMesh);
        Near(Color.Black, Centre(Render(w)));
        Assert.True(tex.IsReleased);
    });

    [Fact] public void Antialiasing_gives_in_between_edge_pixels_and_keeps_what_was_drawn_before() => Gpu(() => {
        int InBetween(Color[] pixels) => pixels.Count(p => p.R is > 8 and < 247);
        var (w, cam) = NewWorld();
        var cube = Cube(w, Color.White, 5, size: 1.5f);
        cube.SetRotation(0, 0, 30);
        var plain = InBetween(Render(w));
        w.Antialias = true;
        var smooth = InBetween(Render(w));
        output.WriteLine($"Edge pixels between black and white: {plain} without antialiasing, {smooth} with.");
        Assert.Equal(0, plain);
        Assert.True(smooth > 10, $"only {smooth} in-between pixels");

        cam.ClearColorEnabled = false;                       // seeded from the target's pixels
        var pixels = Render(w, before: f => f.DrawRectangle(new Rect(0, 0, Size, Size), Blue));
        Near(Blue, At(pixels, 1, 1), " (2D before, kept through the multisampled target)");
        Assert.True(pixels.Count(p => p.R is > 8 and < 247 && p.B > 247) > 10, "edges between blue and white");

        // into the window: a camera that clears is antialiased; one that does not falls back to plain drawing
        using (var f = Win.BeginFrame(Color.Black))
        {
            cam.ClearColorEnabled = true;
            w.Render(f);
            var window = new Color[Size * Size];
            f.ReadPixels(0, 0, Size, Size, window);
            Assert.True(InBetween(window) > 10, "antialiased edges in the window");
            f.DrawRectangle(new Rect(0, 0, Size, Size), Blue);
            cam.ClearColorEnabled = false;
            w.Render(f);
            f.ReadPixels(0, 0, Size, Size, window);
            Near(Blue, window[Size + 1], " (window, clear off: 2D kept)");
        }
        w.ReleaseGraphics();
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_camera_that_keeps_depth_sees_the_depth_of_the_cameras_before_it(bool antialias) => Gpu(() => {
        // Camera 1 (range 1..5) sees only the near red cube; camera 2 (range 5..1000, keeps colour and depth) sees only
        // the huge far green one. In depth-buffer values the red front face (0.625) is nearer than the green (0.988),
        // so with the depth carried over the red stays at the centre and the green shows only around it.
        var (w, first) = NewWorld();
        w.Antialias = antialias;
        first.Far = 5;
        var second = w.CreateCamera();
        second.Near = 5;
        second.ClearColorEnabled = false;
        second.ClearDepthEnabled = false;
        Cube(w, Red, 3);
        Cube(w, Green, 900, size: 600);
        var pixels = Render(w);
        Near(Red, Centre(pixels), " (the near cube of camera 1 hides the far one of camera 2)");
        Near(Green, At(pixels, 2, 2), " (the far cube of camera 2 around it)");
    });

    [Fact] public void Antialiasing_seeds_from_the_target_without_moving_flipping_or_scaling_it() => Gpu(() => {
        // Four 2D quadrants of different colours; a partial viewport that keeps colour, with a small cube in it.
        var (w, cam) = NewWorld();
        w.Antialias = true;
        cam.SetViewport(10, 10, 44, 44);
        cam.ClearColorEnabled = false;
        Cube(w, Color.White, 10);
        const int h = Size / 2;
        var pixels = Render(w, before: f =>
        {
            f.DrawRectangle(new Rect(0, 0, h, h), Red);
            f.DrawRectangle(new Rect(h, 0, h, h), Green);
            f.DrawRectangle(new Rect(0, h, h, h), Blue);
            f.DrawRectangle(new Rect(h, h, h, h), Yellow);
        });
        foreach (var (x, y, c, where) in new[]
        {
            (2, 2, Red, "top left, outside the viewport"), (61, 2, Green, "top right, outside"),
            (2, 61, Blue, "bottom left, outside"), (61, 61, Yellow, "bottom right, outside"),
            (14, 14, Red, "top left, inside the viewport"), (50, 14, Green, "top right, inside"),
            (14, 50, Blue, "bottom left, inside"), (50, 50, Yellow, "bottom right, inside"),
            (h - 1, 14, Red, "last red column"), (h, 14, Green, "first green column"),
            (14, h - 1, Red, "last red row"), (14, h, Blue, "first blue row"),
        })
            Near(c, At(pixels, x, y), $" ({where})");
        Near(Color.White, Centre(pixels), " (the cube)");
    });

    [Fact] public void After_a_render_the_renderer_holds_no_textures() => Gpu(() => {
        var (w, _) = NewWorld();
        var tex = WorldTexture.Create(1, 1);
        Cube(w, Color.White, 5).SetTexture(tex);
        Render(w);
        Assert.All(w.Renderer!.Combined.Textures, Assert.Null);
        Assert.All(w.Renderer.Material.Layers, Assert.Null);
        tex.Free();
    });

    [Fact] public void TrianglesRendered_counts_only_the_triangles_drawn() => Gpu(() => {
        var (w, _) = NewWorld();
        var s = w.CreateModel().CreateSurface();
        s.AddVertex(-1, 1, 5); s.AddVertex(1, 1, 5); s.AddVertex(1, -1, 5);
        s.AddTriangle(0, 1, 2);
        s.AddTriangle(0, 1, 9);                               // names a vertex that does not exist: left out
        Render(w);
        Assert.Equal(1, w.TrianglesRendered);
    });

    [Fact] public void A_surface_above_65535_vertices_draws_triangles_naming_its_last_vertices() => Gpu(() => {
        var (w, _) = NewWorld();
        var m = w.CreateModel();
        m.Effects = MaterialEffects.FullBright;
        m.Color = Red;
        var s = m.CreateSurface();
        for (var i = 0; i < 70000 - 3; i++) s.AddVertex(1000, 1000, -1000);   // behind the camera: never seen
        int a = s.AddVertex(-10, 10, 5), b = s.AddVertex(10, 10, 5), c = s.AddVertex(0, -10, 5);
        s.AddTriangle(a, b, c);   // 69997..69999: cut to 16 bits they would name vertices behind the camera
        Near(Red, Centre(Render(w)), " (a triangle of vertices 69997-69999)");
        Assert.Equal(1, w.TrianglesRendered);
    });

    [Fact] public void Clear_and_Dispose_free_the_GPU_objects_of_a_world() => Gpu(() => {
        var live = Diagnostics.LiveGraphicsResources;
        var (w, _) = NewWorld();
        w.Antialias = true;
        Cube(w, Red, 5);
        w.CreateSphere().SetPosition(1, 0, 6);
        Render(w);
        Assert.True(Diagnostics.LiveGraphicsResources > live);
        w.Clear();
        Assert.Equal(live, Diagnostics.LiveGraphicsResources);

        var (w2, _) = NewWorld();
        w2.Antialias = true;
        Cube(w2, Red, 5);
        Render(w2);
        w2.Dispose();
        Assert.Equal(live, Diagnostics.LiveGraphicsResources);
    });

    [Fact] public void Measure_a_200_model_scene() => Gpu(() => {
        // Not a pass/fail on speed (no speed work this milestone): draw calls and bytes allocated per render.
        var (w, _) = NewWorld();
        w.CreateLight();
        for (var i = 0; i < 200; i++)
        {
            var m = w.CreateCube();
            m.SetPosition((i % 20 - 10) * 0.5f, (i / 20 - 5) * 0.5f, 10 + i % 3);
            m.SetScale(0.2f, 0.2f, 0.2f);
            m.Color = new Color((byte)i, 100, 200);
        }
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = Win.BeginFrame(Color.Black);
        f.SetTarget(rt);
        w.Render(f);
        var calls = f.DrawCalls;
        var bytes = GC.GetAllocatedBytesForCurrentThread();
        const int renders = 20;
        for (var i = 0; i < renders; i++) w.Render(f);
        bytes = (GC.GetAllocatedBytesForCurrentThread() - bytes) / renders;
        calls = (f.DrawCalls - calls) / renders;
        output.WriteLine($"200 cubes: {calls} draw calls and {bytes} bytes allocated per render, {w.TrianglesRendered} triangles.");
        Assert.Equal(200, calls);
        Assert.Equal(2400, w.TrianglesRendered);
    });
}
