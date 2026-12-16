using System.Numerics;
using Bolt.Scene;
using Bolt.Scene.Shadows;

namespace Bolt.Tests.Scene.Shadows;

/// <summary>
/// Shadow maps on demand (task H4) on the fake device: which render draws which tile, how often, and what is reused
/// within one reuse period (from the first render of a displayed frame until the frame ends or a second
/// <see cref="World.Render"/> begins in it); the budget under absurd numbers.
/// </summary>
[Collection("GraphicsDevice")]
public class ShadowBudgetTests
{
    const int Size = 64;
    const string AtlasSize = "4096x4096";

    /// <summary>A camera at (0, 10, -20) looking at the origin, a light of <paramref name="kind"/> at (0, 30, 0) shining
    /// down that casts shadows, and three cubes on the ground.</summary>
    static (World World, CameraEntity Camera, LightEntity Light) Scene(LightKind kind)
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, Size, Size);
        var cam = w.CreateCamera();
        cam.SetPosition(0, 10, -20);
        cam.PointAt(Vector3.Zero);
        var light = w.CreateLight(kind);
        light.SetPosition(0, 30, 0);
        light.PointAt(new Vector3(0, 0, 0.001f));
        light.Range = 20;
        light.Shadows = true;
        for (var i = 0; i < 3; i++) w.CreateCube().SetPosition(-6 + 6 * i, 1, i * 8);
        return (w, cam, light);
    }

    /// <summary>A second camera on the right half of the target, the first moved to the left half.</summary>
    static CameraEntity SplitScreen(World w, CameraEntity first, Vector3 eye)
    {
        first.SetViewport(0, 0, Size / 2, Size);
        var second = w.CreateCamera();
        second.SetViewport(Size / 2, 0, Size / 2, Size);
        second.SetPosition(eye.X, eye.Y, eye.Z);
        second.PointAt(Vector3.Zero);
        return second;
    }

    static void Clear(FakeGpuDevice fake)
    {
        fake.Calls.Clear();
        fake.DrawCalls.Clear();
    }

    /// <summary>Per atlas viewport ("x,y wxh"), how many depth clears and how many draws went into it.</summary>
    static Dictionary<string, (int Clears, int Draws)> AtlasWork(FakeGpuDevice fake)
    {
        var result = new Dictionary<string, (int, int)>();
        string target = "", viewport = "";
        foreach (var c in fake.Calls)
        {
            if (c.StartsWith("SetTarget ", StringComparison.Ordinal)) (target, viewport) = (c.Split(' ')[2], "");
            else if (c.StartsWith("SetViewport ", StringComparison.Ordinal)) viewport = c["SetViewport ".Length..];
            else if (target == AtlasSize && c == "ClearViewport color=none depth=True")
            {
                var (clears, draws) = result.GetValueOrDefault(viewport);
                result[viewport] = (clears + 1, draws);
            }
            else if (target == AtlasSize && c.StartsWith("Draw ", StringComparison.Ordinal))
            {
                var (clears, draws) = result.GetValueOrDefault(viewport);
                result[viewport] = (clears, draws + 1);
            }
        }
        return result;
    }

    static string ViewportOf(Rect r) => $"{(int)r.X},{(int)r.Y} {(int)r.Width}x{(int)r.Height}";

    static ShadowPass Pass(World w) => w.Renderer!.ShadowPass!;

    // ---- reuse ----

    [Fact]
    public void A_point_lights_six_tiles_are_drawn_once_for_three_cameras()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, light) = Scene(LightKind.Point);
        cam.SetViewport(0, 0, Size / 3, Size);
        foreach (var x in new[] { 1, 2 })
        {
            var other = w.CreateCamera();
            other.SetViewport(x * Size / 3, 0, Size / 3, Size);
            other.SetPosition(x * 10, 10, -20);
            other.PointAt(Vector3.Zero);
        }
        Clear(fake);
        using (var tf = new TestFrame(fake, Size, Size)) w.Render(tf.Frame);
        Assert.Equal(6, w.ShadowMapsRendered);
        var faces = Pass(w).Set.Lights.Single().Tiles.ToArray();
        var work = AtlasWork(fake);
        Assert.Equal(6, work.Count);                          // nothing but the six faces
        foreach (var face in faces)
            Assert.Equal(1, work[ViewportOf(face.AtlasRect)].Clears);   // each cleared once, for the first camera
        // every camera received them
        Assert.All(fake.DrawCalls.Where(d => d.State.ColorWrite), d => Assert.True(d.ShadowTexture.IsValid));

        // the next frame draws them again, once
        Clear(fake);
        using (var tf = new TestFrame(fake, Size, Size)) w.Render(tf.Frame);
        Assert.Equal(6, w.ShadowMapsRendered);
        Assert.Equal(6, AtlasWork(fake).Values.Sum(v => v.Clears));
        w.Dispose();
    }

    [Fact]
    public void Directional_cascades_are_drawn_for_each_camera_fitted_to_it()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, _) = Scene(LightKind.Directional);
        SplitScreen(w, cam, new Vector3(0, 60, -120));        // far away: larger cascades
        Clear(fake);
        using (var tf = new TestFrame(fake, Size, Size)) w.Render(tf.Frame);
        Assert.Equal(6, w.ShadowMapsRendered);                // three cascades, twice
        var work = AtlasWork(fake);
        Assert.Equal(3, work.Count);                          // in the same three places
        Assert.All(work.Values, v => Assert.Equal(2, v.Clears));
        // each camera's set is fitted to it: the second camera's first cascade is not the first camera's
        var passes = w.BuildRenderList(1, Size, Size).Cameras;
        Assert.Equal(2, passes.Count);
        var last = Pass(w).Set.Lights.Single().Tiles[0].WorldToClip;
        cam.SetViewport(0, 0, Size, Size);
        w.Entities.OfType<CameraEntity>().Last().Hidden = true;
        using (var tf = new TestFrame(fake, Size, Size)) w.Render(tf.Frame);
        Assert.NotEqual(last, Pass(w).Set.Lights.Single().Tiles[0].WorldToClip);
        w.Dispose();
    }

    [Fact]
    public void A_render_to_a_texture_before_the_frames_render_draws_the_point_tiles_and_the_render_reuses_them()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, _) = Scene(LightKind.Point);
        var texture = WorldTexture.Create(32, 32);
        Clear(fake);
        using (var tf = new TestFrame(fake, Size, Size))
        {
            cam.RenderTo(tf.Frame, texture);
            Assert.Equal(6, w.ShadowMapsRendered);
            var rects = Pass(w).Set.Lights.Single().Tiles.ToArray().Select(t => t.AtlasRect).ToArray();
            // the texture's draws received the maps
            Assert.Contains(fake.DrawCalls, d => d.State.ColorWrite && d.ShadowTexture.IsValid);
            w.Render(tf.Frame);
            Assert.Equal(6, w.ShadowMapsRendered);            // not drawn again
            Assert.Equal(rects, Pass(w).Set.Lights.Single().Tiles.ToArray().Select(t => t.AtlasRect).ToArray());
            Assert.Equal(6, AtlasWork(fake).Values.Sum(v => v.Clears));
            // after the render: still reused
            cam.RenderTo(tf.Frame, texture);
            Assert.Equal(6, w.ShadowMapsRendered);
            // a second World.Render in the same frame begins a new period: drawn again
            w.Render(tf.Frame);
            Assert.Equal(6, w.ShadowMapsRendered);
            Assert.Equal(12, AtlasWork(fake).Values.Sum(v => v.Clears));
        }
        w.Dispose();
    }

    [Fact]
    public void A_thousand_renders_to_a_texture_in_one_frame_draw_a_point_lights_tiles_once()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, _) = Scene(LightKind.Point);
        var texture = WorldTexture.Create(16, 16);
        using var tf = new TestFrame(fake, Size, Size);
        Clear(fake);
        for (var i = 0; i < 1000; i++) cam.RenderTo(tf.Frame, texture);
        Assert.Equal(6, w.ShadowMapsRendered);
        Assert.Equal(6, AtlasWork(fake).Values.Sum(v => v.Clears));
        w.Dispose();
    }

    [Fact]
    public void A_light_moved_or_changed_within_a_frame_has_its_tiles_drawn_again_in_place()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, light) = Scene(LightKind.Spot);
        var texture = WorldTexture.Create(32, 32);
        using var tf = new TestFrame(fake, Size, Size);
        cam.RenderTo(tf.Frame, texture);
        var rect = Pass(w).Set.Lights.Single().Tiles[0].AtlasRect;
        Assert.Equal(1, w.ShadowMapsRendered);
        light.SetPosition(1, 30, 0);
        w.Render(tf.Frame);
        Assert.Equal(2, w.ShadowMapsRendered);
        Assert.Equal(rect, Pass(w).Set.Lights.Single().Tiles[0].AtlasRect);
        light.Range = 30;
        cam.RenderTo(tf.Frame, texture);
        Assert.Equal(3, w.ShadowMapsRendered);
        // a casting entity moved between renders of the period does not: the map shows it where it was first drawn
        w.Entities.OfType<Model>().First().SetPosition(5, 1, 5);
        cam.RenderTo(tf.Frame, texture);
        Assert.Equal(3, w.ShadowMapsRendered);
        // a new shadow size needs a new place
        light.ShadowSize = 512;
        cam.RenderTo(tf.Frame, texture);
        Assert.Equal(4, w.ShadowMapsRendered);
        Assert.Equal(512, Pass(w).Set.Lights.Single().Tiles[0].AtlasRect.Width);
        w.Dispose();
    }

    [Fact]
    public void A_tile_reused_by_a_later_camera_keeps_its_place_and_a_light_new_to_that_camera_takes_free_room()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, near) = Scene(LightKind.Spot);
        near.SetPosition(0, 30, -20);                         // nearest the first camera
        var second = SplitScreen(w, cam, new Vector3(0, 10, 120));
        second.PointAt(new Vector3(0, 0, 100));
        var far = w.CreateLight(LightKind.Spot);              // nearest the second camera
        far.SetPosition(0, 30, 100);
        far.PointAt(new Vector3(0, 0, 100.001f));
        far.Shadows = true;
        // four shadow lights in a row for the first camera
        var extra = new List<LightEntity>();
        for (var i = 0; i < 3; i++)
        {
            var l = w.CreateLight(LightKind.Spot);
            l.SetPosition(i, 30, -10);
            l.Shadows = true;
            extra.Add(l);
        }
        Clear(fake);
        using (var tf = new TestFrame(fake, Size, Size)) w.Render(tf.Frame);
        // first camera: near and the three extras (four lights); second: far first, then the nearest of the rest
        var list = w.BuildRenderList(1, Size, Size).Lights;
        var set = Pass(w).Set;
        Assert.Same(far, list[set.Lights[0].LightIndex].Light);
        Assert.Equal(5, w.ShadowMapsRendered);                 // five spot tiles, each once
        var work = AtlasWork(fake);
        Assert.Equal(5, work.Count);
        Assert.All(work.Values, v => Assert.Equal(1, v.Clears));
        w.Dispose();
    }

    // ---- other renders ----

    [Fact]
    public void A_cube_map_draws_one_set_of_cascades_shared_by_its_six_faces()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, sun) = Scene(LightKind.Directional);
        var point = w.CreateLight(LightKind.Point);
        point.SetPosition(0, 5, 0);
        point.Range = 10;
        point.Shadows = true;
        var cube = WorldTexture.Create(32, 32, TextureFlags.CubeMap);
        Clear(fake);
        using var tf = new TestFrame(fake, Size, Size);
        w.RenderCubeMap(tf.Frame, cube, new Vector3(0, 2, -5));
        Assert.Equal(3 + 6, w.ShadowMapsRendered);
        var set = Pass(w).Set;
        Assert.Equal(2, set.Lights.Count);
        // the cascades hold every point of their reach around the centre, whatever the face: a point 1.7 x the first
        // cascade's end away along a diagonal is inside the first cascade
        var sunTiles = set.Lights.Single(l => l.Kind == LightKind.Directional).Tiles;
        var end = sunTiles[0].CascadeEnd;
        var corner = new Vector3(0, 2, -5) + Vector3.Normalize(new Vector3(1, 1, 1)) * end * 1.7f;
        var clip = Vector4.Transform(new Vector4(corner, 1), sunTiles[0].WorldToClip);
        Assert.InRange(clip.X, -1, 1);
        Assert.InRange(clip.Y, -1, 1);
        // the faces' receiving draws all had the atlas
        Assert.All(fake.DrawCalls.Where(d => d.State.ColorWrite), d => Assert.True(d.ShadowTexture.IsValid));
        // a second cube map in the same frame: cascades again, the point's faces reused
        w.RenderCubeMap(tf.Frame, cube, new Vector3(0, 2, 5));
        Assert.Equal(3 + 6 + 3, w.ShadowMapsRendered);
        _ = sun;
        w.Dispose();
    }

    [Fact]
    public void Mirror_passes_use_their_cameras_maps()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, _) = Scene(LightKind.Directional);
        using (var tf = new TestFrame(fake, Size, Size)) w.Render(tf.Frame);
        var without = w.ShadowMapsRendered;
        w.CreateMirror();
        Clear(fake);
        using (var tf = new TestFrame(fake, Size, Size)) w.Render(tf.Frame);
        Assert.Equal(without, w.ShadowMapsRendered);
        w.Dispose();
    }

    [Fact]
    public void Each_tile_is_cleared_alone_before_it_is_drawn_and_the_frame_is_left_as_it_was()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, _) = Scene(LightKind.Directional);
        var texture = WorldTexture.Create(32, 32);
        Clear(fake);
        using var tf = new TestFrame(fake, Size, Size);
        var (viewport, scissor) = (new Rect(3, 4, 20, 30), new Rect(1, 2, 10, 12));
        tf.Frame.Viewport = viewport;
        tf.Frame.Scissor = scissor;
        w.Render(tf.Frame);
        cam.RenderTo(tf.Frame, texture);
        Assert.Null(tf.Frame.Target);
        Assert.Equal(viewport, tf.Frame.Viewport);
        Assert.Equal(scissor, tf.Frame.Scissor);
        var tiles = Pass(w).Set.Lights.Single().Tiles.ToArray().Select(t => ViewportOf(t.AtlasRect)).ToHashSet();
        string target = "", current = "";
        var cleared = new HashSet<string>();
        foreach (var c in fake.Calls)
        {
            if (c.StartsWith("SetTarget ", StringComparison.Ordinal)) (target, current) = (c.Split(' ')[2], "");
            else if (c.StartsWith("SetViewport ", StringComparison.Ordinal)) current = c["SetViewport ".Length..];
            if (target != AtlasSize) continue;
            if (c == "ClearViewport color=none depth=True")
            {
                Assert.Contains(current, tiles);                  // never the whole atlas
                cleared.Add(current);
            }
            else if (c.StartsWith("Draw ", StringComparison.Ordinal)) Assert.Contains(current, cleared);
        }
        Assert.Equal(tiles, cleared);
        w.Dispose();
    }

    // ---- the budget ----

    [Fact]
    public void Fifty_shadow_lights_and_two_cameras_give_maps_to_what_fits_with_one_warning_and_bounded_work()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, sun) = Scene(LightKind.Directional);
        SplitScreen(w, cam, new Vector3(30, 10, -20));
        for (var i = 0; i < 50; i++)
        {
            var l = w.CreateLight(i % 2 == 0 ? LightKind.Spot : LightKind.Point);
            l.SetPosition(i, 5, 0);
            l.Shadows = true;
            l.ShadowSize = 100000;                            // clamped to 2048
        }
        var warnings = new List<string>();
        w.Warning += (key, _) => warnings.Add(key);
        for (var frame = 0; frame < 3; frame++)
        {
            Clear(fake);
            using var tf = new TestFrame(fake, Size, Size);
            w.Render(tf.Frame);
            // per frame at most the shader's four lights per camera: two suns' worth of cascades per camera and a few
            // spot or point lights, never more tiles than the atlas holds
            Assert.InRange(w.ShadowMapsRendered, 1, 2 * ShadowSet.MaxReceivedTiles);
            Assert.True(Pass(w).Set.Lights.Count is > 0 and <= ShadowSet.MaxReceivedLights);
        }
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("CreateDepthTextureRenderTarget", StringComparison.Ordinal));
        Assert.Single(fake.Calls.Where(c => c.StartsWith("SetTarget ", StringComparison.Ordinal)).Select(c => c.Split(' ')[2])
            .Where(s => s.Contains('x') && s != $"{Size}x{Size}").Distinct());   // one atlas
        Assert.Equal(warnings.Distinct().Count(), warnings.Count);   // each kind once
        Assert.Contains("ShadowLightLimit", warnings);
        _ = sun;
        w.Dispose();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(100000)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void Any_shadow_size_set_through_the_engine_renders(int size)
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, light) = Scene(LightKind.Directional);
        light.ShadowSize = size;
        var point = w.CreateLight(LightKind.Point);
        point.SetPosition(0, 5, 0);
        point.Shadows = true;
        point.ShadowSize = size;
        using var tf = new TestFrame(fake, Size, Size);
        w.Render(tf.Frame);
        var set = Pass(w).Set;
        Assert.NotEmpty(set.Lights);
        Assert.Equal(set.Lights.Sum(l => l.Tiles.Length), w.ShadowMapsRendered);
        cam.RenderTo(tf.Frame, WorldTexture.Create(8, 8));
        w.Dispose();
    }

    [Fact]
    public void A_render_into_a_one_pixel_texture_with_shadows_draws_its_maps()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, _) = Scene(LightKind.Directional);
        var point = w.CreateLight(LightKind.Point);
        point.SetPosition(0, 5, 0);
        point.Shadows = true;
        using var tf = new TestFrame(fake, Size, Size);
        cam.RenderTo(tf.Frame, WorldTexture.Create(1, 1));
        Assert.Equal(9, w.ShadowMapsRendered);
        w.Dispose();
    }

    // ---- unchanged and allocation-free ----

    [Fact]
    public void Without_a_shadow_light_render_to_and_cube_maps_make_nothing()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, light) = Scene(LightKind.Point);
        light.Shadows = false;
        using var tf = new TestFrame(fake, Size, Size);
        Clear(fake);
        cam.RenderTo(tf.Frame, WorldTexture.Create(32, 32));
        w.RenderCubeMap(tf.Frame, WorldTexture.Create(32, 32, TextureFlags.CubeMap), Vector3.Zero);
        w.Render(tf.Frame);
        Assert.Equal(0, w.ShadowMapsRendered);
        Assert.Null(w.Renderer!.ShadowPass);
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("CreateDepthTextureRenderTarget color=0", StringComparison.Ordinal));
        Assert.All(fake.DrawCalls, d => Assert.False(d.ShadowTexture.IsValid));
        Assert.Null(w.BuildRenderCameraList(cam).Cameras[0].Casters);
        w.Dispose();
    }

    [Fact]
    public void The_caster_lists_are_reused_from_render_to_render()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, _) = Scene(LightKind.Directional);
        var first = w.BuildRenderList(1, Size, Size).Cameras[0].Casters;
        var second = w.BuildRenderList(1, Size, Size).Cameras[0].Casters;
        Assert.NotNull(first);
        Assert.Same(first, second);
        Assert.Equal(3, second!.Count);
        Assert.Same(second, w.BuildRenderCameraList(cam).Cameras[0].Casters);
        w.Dispose();
    }

    [Fact]
    public void A_pass_that_only_reuses_tiles_allocates_nothing_once_warm()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, light) = Scene(LightKind.Point);
        var spot = w.CreateLight(LightKind.Spot);
        spot.SetPosition(0, 20, 0);
        spot.PointAt(new Vector3(0, 0, 0.001f));
        spot.Shadows = true;
        for (var i = 0; i < 10; i++)                          // more than the shader takes: dropped every pass
        {
            var l = w.CreateLight(LightKind.Spot);
            l.SetPosition(i, 40, 0);
            l.Shadows = true;
        }
        using var tf = new TestFrame(fake, Size, Size);
        w.Render(tf.Frame);                                   // makes everything and draws the tiles once
        var list = w.BuildRenderList(1, Size, Size);
        var pass = list.Cameras[0];
        Assert.True(Matrix4x4.Invert(pass.Transform, out var view));
        var camera = new Camera { View = view, Zoom = cam.Zoom, Near = cam.Near, Far = cam.Far, Viewport = cam.Viewport };
        var shadows = Pass(w);
        var window = w.Renderer!.ShadowPeriod;
        for (var warm = 0; warm < 3; warm++)
            Assert.NotNull(shadows.Render(tf.Frame, pass, w.Renderer.Scene.Lights, list.Lights, camera, pass.Transform, window));
        Clear(fake);
        // The runtime allocates once now and then on this thread while it tiers the code up (a few KB, at a different
        // pass each run, mostly when other tests run beside this one). A pass that allocates every time never settles:
        // so batches of passes are measured until 20 in a row allocate nothing, within 400 batches.
        long worst = 0;
        var quiet = 0;
        for (var batch = 0; batch < 400 && quiet < 20; batch++)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 50; i++)
                shadows.Render(tf.Frame, pass, w.Renderer.Scene.Lights, list.Lights, camera, pass.Transform, window);
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            if (allocated == 0) quiet++;
            else (quiet, worst) = (0, allocated);
        }
        Assert.True(quiet >= 20, $"a pass that only reuses tiles still allocates ({worst} bytes in the last batch that did)");
        Assert.Empty(fake.Calls);                             // nothing drawn: every tile reused
        Assert.Equal(4, shadows.Set.Lights.Count);
        _ = light;
        w.Dispose();
    }

    // ---- H4 review fixes ----

    /// <summary>The draws into the atlas's point tiles made by <paramref name="render"/> in the point-light scene, after
    /// <paramref name="setup"/> (given the world and its first cube); then <see cref="World.Render"/> in the same frame,
    /// which must reuse the tiles. A fresh world each time.</summary>
    static int PointCasterDraws(Action<World, Model> setup, Action<World, CameraEntity, Frame> render)
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, _) = Scene(LightKind.Point);
        setup(w, w.Entities.OfType<Model>().First());
        using var tf = new TestFrame(fake, Size, Size);
        Clear(fake);
        render(w, cam, tf.Frame);
        Assert.Equal(6, w.ShadowMapsRendered);
        var draws = AtlasWork(fake).Values.Sum(v => v.Draws);
        w.Render(tf.Frame);
        Assert.Equal(6, w.ShadowMapsRendered);                // reused: what the first render drew is what shows
        w.Dispose();
        return draws;
    }

    [Fact]
    public void A_cube_map_that_hides_a_caster_still_draws_it_into_the_point_tiles_the_render_reuses()
    {
        var cube = (WorldTexture?)null;
        void Plain(World w, Model first) => cube = WorldTexture.Create(32, 32, TextureFlags.CubeMap);
        var all = PointCasterDraws(Plain, (w, _, frame) => w.RenderCubeMap(frame, cube!, new Vector3(0, 2, -5)));
        Assert.True(all >= 3, $"{all} caster draws");
        Model? hidden = null;
        // hidden from the cube map, and showing the cube map: a reflective sphere
        var withHidden = PointCasterDraws((w, first) =>
            {
                Plain(w, first);
                first.SetTexture(cube!);
                hidden = first;
            },
            (w, _, frame) => w.RenderCubeMap(frame, cube!, new Vector3(0, 2, -5), hidden));
        Assert.Equal(all, withHidden);
    }

    [Fact]
    public void A_render_to_a_texture_draws_a_caster_that_shows_that_texture_into_the_point_tiles_the_render_reuses()
    {
        var texture = (WorldTexture?)null;
        void Plain(World w, Model first) => texture = WorldTexture.Create(32, 32);
        var all = PointCasterDraws(Plain, (_, cam, frame) => cam.RenderTo(frame, texture!));
        var withScreen = PointCasterDraws((w, first) =>
            {
                Plain(w, first);
                first.SetTexture(texture!);                   // a TV screen showing the picture
            },
            (_, cam, frame) => cam.RenderTo(frame, texture!));
        Assert.Equal(all, withScreen);
    }

    [Fact]
    public void A_point_light_on_a_turning_parent_is_reused_within_the_period_and_a_spot_light_is_drawn_again()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, point) = Scene(LightKind.Point);
        var pivot = w.CreatePivot();
        pivot.SetPosition(0, 30, 0);                          // where the light is
        point.SetParent(pivot);
        var texture = WorldTexture.Create(16, 16);
        using var tf = new TestFrame(fake, Size, Size);
        cam.RenderTo(tf.Frame, texture);
        Assert.Equal(6, w.ShadowMapsRendered);
        pivot.Turn(0, 30, 10);                                // turns the light about its own place
        cam.RenderTo(tf.Frame, texture);
        Assert.Equal(6, w.ShadowMapsRendered);
        w.Render(tf.Frame);
        Assert.Equal(6, w.ShadowMapsRendered);

        point.Shadows = false;
        var spot = w.CreateLight(LightKind.Spot);
        spot.SetPosition(0, 30, 0);
        spot.PointAt(new Vector3(0, 0, 0.001f));
        spot.SetParent(pivot);
        spot.Shadows = true;
        using var next = new TestFrame(fake, Size, Size);
        cam.RenderTo(next.Frame, texture);
        Assert.Equal(1, w.ShadowMapsRendered);
        pivot.Turn(5, 0, 0);
        cam.RenderTo(next.Frame, texture);
        Assert.Equal(2, w.ShadowMapsRendered);
        w.Dispose();
    }

    [Fact]
    public void Tiles_whose_drawing_failed_are_drawn_again_by_the_next_render_of_the_period()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, _) = Scene(LightKind.Point);
        var texture = WorldTexture.Create(16, 16);
        using var tf = new TestFrame(fake, Size, Size);
        fake.ThrowOnDraw = new InvalidOperationException("lost device");
        Assert.Throws<InvalidOperationException>(() => cam.RenderTo(tf.Frame, texture));
        fake.ThrowOnDraw = null;
        Clear(fake);
        cam.RenderTo(tf.Frame, texture);
        Assert.Equal(6, AtlasWork(fake).Values.Sum(v => v.Clears));
        w.Dispose();
    }

    /// <summary>A short-range point or spot light far from the origin: the depth numbers the receiving shader gets
    /// (<c>depth = c + d / w</c>) are those of its near and far, not worked out from translated matrix elements, whose
    /// rounding at 10000 units is larger than the depth bias.</summary>
    [Theory]
    [InlineData(LightKind.Point)]
    [InlineData(LightKind.Spot)]
    public void The_depth_numbers_of_a_light_far_from_the_origin_are_exact(LightKind kind)
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, light) = Scene(kind);
        foreach (var e in w.Roots.ToList()) e.Translate(10000, 0, 0, global: true);
        light.Range = 2;                                      // near 0.02, far 20
        using var tf = new TestFrame(fake, Size, Size);
        w.Render(tf.Frame);
        Assert.Single(Pass(w).Set.Lights);
        var param = ClassicShader.ShadowUniforms.Of(Pass(w).Set).Params[0];
        double near = 0.02f, far = 20;
        var c = 0.5 * (far + near) / (far - near) + 0.5;
        var d = 0.5 * (-2 * far * near / (far - near));
        Assert.Equal(c, param.X, 1e-6);
        Assert.Equal(d, param.Y, Math.Abs(d) * 1e-5);
        _ = cam;
        w.Dispose();
    }

    /// <summary>A <see cref="World.Warning"/> handler that renders the same world, raised while the shadow pass draws
    /// its tiles (a caster with eight cube-map layers, one more than a surface takes, drawn into a point light's maps)
    /// or while it places lights (a second sun that does not fit in the atlas): the render that warned ends normally,
    /// then the handler's runs.</summary>
    [Theory]
    [InlineData(ClassicShader.CubeLayerLimitKey)]
    [InlineData(ShadowPass.AtlasFullKey)]
    public void A_warning_handler_that_renders_the_world_again_does_not_break_the_render_that_warned(string trigger)
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, light) = Scene(LightKind.Point);
        if (trigger == ClassicShader.CubeLayerLimitKey)
        {
            var cube = WorldTexture.Create(8, 8, TextureFlags.CubeMap);
            var caster = w.Entities.OfType<Model>().First();
            for (var k = 0; k < 8; k++) caster.SetTexture(cube, 0, k);
        }
        else
        {
            light.Shadows = false;
            foreach (var turn in new[] { 30f, 60f })
            {
                var sun = w.CreateLight(LightKind.Directional);
                sun.Turn(turn, 30, 0);
                sun.ShadowSize = 2048;                        // 3 + 3 tiles of 2048: the atlas holds 4
                sun.Shadows = true;
            }
            var point = w.CreateLight(LightKind.Point);
            point.SetPosition(0, 5, 0);
            point.Shadows = true;
        }
        using var tf = new TestFrame(fake, Size, Size);
        var keys = new List<string>();
        var nested = 0;
        w.Warning += (key, _) =>
        {
            keys.Add(key);
            if (key == trigger && nested++ == 0) w.Render(tf.Frame);
        };
        w.Render(tf.Frame);
        Assert.Contains(trigger, keys);
        Assert.Equal(1, nested);
        cam.RenderTo(tf.Frame, WorldTexture.Create(8, 8));    // and the world still renders
        w.Dispose();
    }
}
