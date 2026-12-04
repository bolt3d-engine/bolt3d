using Bolt.Graphics.Gpu;
using Bolt.Scene;

namespace Bolt.Tests.Scene;

/// <summary>
/// <see cref="World.SceneTexture"/> and the renderer's <see cref="ScenePicture"/> without a GPU: the texture's own rules
/// (owned by the world, no pixels to read or set, not a render target), where the render list puts what shows it, and on
/// the fake device which camera passes make a scene picture, what is copied and drawn in which order, and the after-pass
/// hook camera effects will use.
/// </summary>
[Collection("GraphicsDevice")]
public sealed class ScenePictureTests
{
    /// <summary>A world with a 64x64 default viewport and a camera at the origin looking along +Z.</summary>
    static (World World, CameraEntity Camera) Scene()
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, 64, 64);
        return (w, w.CreateCamera());
    }

    static Model Cube(World w, string name, float z)
    {
        var m = w.CreateCube();
        m.Name = name;
        m.SetPosition(0, 0, z);
        return m;
    }

    static string[] Names(IReadOnlyList<DrawItem> items) => items.Select(i => i.Entity.Name).ToArray();

    static int[] TexturesOf(DrawCall d)
    {
        var ids = new int[d.TextureCount];
        for (var i = 0; i < d.TextureCount; i++) ids[i] = d.Textures[i].Id;
        return ids;
    }

    // ---------------------------------------------------------------- the texture

    [Fact]
    public void The_scene_texture_is_one_texture_owned_by_the_world()
    {
        var (w, _) = Scene();
        var t = w.SceneTexture;
        Assert.Same(t, w.SceneTexture);
        Assert.True(t.IsSceneTexture);
        Assert.False(t.IsCube);
        Assert.Equal(1, t.FrameCount);
        Assert.Equal((1, 1), (t.Width, t.Height));
        Assert.False(t.HasAlphaChannel);
        Assert.Null(t.GetFrame());
        Assert.False(WorldTexture.Create(4, 4).IsSceneTexture);
        Assert.NotSame(t, new World().SceneTexture);
    }

    [Fact]
    public void Freeing_the_scene_texture_is_ignored_and_it_stays_usable()
    {
        var (w, _) = Scene();
        var t = w.SceneTexture;
        t.Free();
        t.Free();
        Assert.False(t.IsFreed);
        Assert.False(t.IsReleased);
        var cube = Cube(w, "c", 5);
        cube.SetTexture(t);   // still usable
        Assert.Single(w.BuildRenderList(1, 64, 64).Cameras[0].SceneItems);

        // a shared handle is a handle like any other
        var shared = t.Share();
        Assert.True(shared.IsSceneTexture);
        shared.Free();
        Assert.True(shared.IsFreed);
        Assert.False(t.IsReleased);

        // the world cleared: the texture is still the world's
        w.Clear();
        Assert.Same(t, w.SceneTexture);
        Assert.False(t.IsReleased);
    }

    [Fact]
    public void The_scene_textures_pixels_cannot_be_read_or_set()
    {
        using var scope = new DeviceScope(out _);
        var (w, _) = Scene();
        var t = w.SceneTexture;
        Assert.Throws<InvalidOperationException>(() => t.GetPixels());
        Assert.Throws<InvalidOperationException>(() => t.SetPixels(0, new Color[1]));
        Assert.Throws<InvalidOperationException>(() => t.Share().GetPixels());
    }

    [Fact]
    public void A_camera_cannot_be_rendered_into_the_scene_texture()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        Cube(w, "c", 5);
        fake.Calls.Clear();
        var e = Assert.Throws<ArgumentException>(() => cam.RenderTo(tf.Frame, w.SceneTexture));
        Assert.Equal("texture", e.ParamName);
        Assert.Throws<ArgumentException>(() => cam.RenderTo(tf.Frame, w.SceneTexture.Share()));
        Assert.Empty(fake.Calls);
        w.Dispose();
    }

    // ---------------------------------------------------------------- the list

    [Fact]
    public void What_shows_the_scene_texture_goes_to_a_last_group_far_to_near()
    {
        var (w, cam) = Scene();
        var scene = w.SceneTexture;
        Cube(w, "plain", 10);
        var near = Cube(w, "near", 5);
        near.SetTexture(scene);
        var glass = Cube(w, "glass", 8);
        glass.Alpha = 0.5f;
        var far = Cube(w, "far", 20);
        far.SetTexture(scene, 0, 3);   // in any layer
        far.Alpha = 0.5f;
        var middle = Cube(w, "middle", 12);
        var brush = new Brush();
        brush.SetTexture(scene);
        middle.Surfaces[0].Paint(brush);   // on the surface's brush rather than the entity's
        var ordered = Cube(w, "ordered", 15);
        ordered.Order = -1;
        ordered.SetTexture(scene);
        var twin = Cube(w, "twin", 12);     // as far as "middle": creation order decides
        twin.SetTexture(scene);

        var pass = w.BuildRenderList(1, 64, 64).Cameras[0];

        Assert.Equal(["plain", "glass"], Names(pass.Items));
        Assert.Equal(["far", "ordered", "middle", "twin", "near"], Names(pass.SceneItems));
        // each keeps the depth mode its queue gave it
        Assert.Equal([DepthMode.Test, DepthMode.None, DepthMode.TestAndWrite, DepthMode.TestAndWrite, DepthMode.TestAndWrite],
            pass.SceneItems.Select(i => i.Depth));
        Assert.True(cam.NeedsScenePicture(pass));
    }

    [Fact]
    public void A_frame_the_scene_texture_does_not_have_shows_nothing_of_it()
    {
        var (w, cam) = Scene();
        var cube = Cube(w, "c", 5);
        cube.SetTexture(w.SceneTexture, frame: 1);
        var pass = w.BuildRenderList(1, 64, 64).Cameras[0];
        Assert.Equal(["c"], Names(pass.Items));
        Assert.Empty(pass.SceneItems);
        Assert.False(cam.NeedsScenePicture(pass));
    }

    [Fact]
    public void Without_the_scene_texture_the_list_is_as_before()
    {
        var (w, cam) = Scene();
        Cube(w, "a", 5);
        Cube(w, "b", 8).Alpha = 0.5f;
        var before = Names(w.BuildRenderList(1, 64, 64).Cameras[0].Items);
        _ = w.SceneTexture;   // made, shown by nothing
        var pass = w.BuildRenderList(1, 64, 64).Cameras[0];
        Assert.Equal(before, Names(pass.Items));
        Assert.Empty(pass.SceneItems);
        Assert.False(cam.NeedsScenePicture(pass));
    }

    [Fact]
    public void The_passes_of_RenderTo_and_of_a_cube_map_have_the_group_and_mirror_passes_have_it_too()
    {
        var (w, cam) = Scene();
        Cube(w, "plain", 10);
        Cube(w, "water", 5).SetTexture(w.SceneTexture);
        Assert.Equal(["water"], Names(w.BuildRenderCameraList(cam).Cameras[0].SceneItems));
        Assert.Equal(["plain"], Names(w.BuildRenderCameraList(cam).Cameras[0].Items));
        w.CreateMirror();
        var pre = Assert.Single(w.BuildRenderList(1, 64, 64).PrePasses);
        Assert.DoesNotContain("water", Names(pre.Pass.Items));   // the renderer draws a pre-pass's Items only
    }

    // ---------------------------------------------------------------- the renderer (fake device)

    [Fact]
    public void A_render_without_effects_or_scene_surfaces_makes_no_scene_picture_and_draws_as_before()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, _) = Scene();
        Cube(w, "a", 5);
        Cube(w, "b", 8).Alpha = 0.5f;
        w.Render(tf.Frame);   // meshes and shaders are made
        fake.Calls.Clear();
        w.Render(tf.Frame);
        var before = fake.Calls.ToList();

        _ = w.SceneTexture;   // made, shown by nothing
        w.EnsureRenderer().AddAfterPass((_, _, _) => Assert.Fail("no camera has effects"));
        fake.Calls.Clear();
        w.Render(tf.Frame);

        Assert.Equal(before, fake.Calls);
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("Create") || c.StartsWith("Blit"));
        Assert.Null(w.Renderer!.ScenePicture);
        w.Dispose();
    }

    [Fact]
    public void A_scene_surface_is_drawn_last_from_one_copy_of_the_target_made_once()
    {
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["uLayerInfo"] = 8;
        using var tf = new TestFrame(fake, 64, 64);
        var (w, _) = Scene();
        var back = RenderTarget.Create(64, 64, depth: true);
        tf.Frame.SetTarget(back);
        var water = Cube(w, "water", 5);      // made first, drawn last
        water.SetTexture(w.SceneTexture);
        var water2 = Cube(w, "water2", 6);
        water2.SetTexture(w.SceneTexture);
        Cube(w, "plain", 10);
        fake.Calls.Clear();
        var drawsBefore = fake.DrawCalls.Count;

        w.Render(tf.Frame);

        var picture = w.Renderer!.ScenePicture!;
        Assert.Equal((64, 64), (picture.Width, picture.Height));
        var color = picture.Color.Handle.Id;
        // two colour textures and a depth texture, linear and clamped
        Assert.Equal(3, fake.Calls.Count(c => c.StartsWith("CreateTexture 64x64")));
        Assert.Single(fake.Calls, c => c.StartsWith("CreateDepthTextureRenderTarget color=" + color));
        // one colour copy of the whole target, no depth copy, nothing written back
        var blit = Assert.Single(fake.Calls, c => c.StartsWith("Blit"));
        Assert.StartsWith($"BlitColor {back.Handle.Id} h=64 0,0 64x64 -> ", blit);
        // the plain cube before the copy, both scene cubes after it, sampling the copy, into the frame's own target
        var draws = fake.DrawCalls.Skip(drawsBefore).ToList();
        Assert.Equal(3, draws.Count);
        Assert.DoesNotContain(color, TexturesOf(draws[0]));
        Assert.Contains(color, TexturesOf(draws[1]));
        Assert.Contains(color, TexturesOf(draws[2]));
        var calls = fake.Calls.ToList();
        var firstDraw = calls.FindIndex(c => c.StartsWith("Draw "));
        Assert.True(firstDraw < calls.IndexOf(blit) && calls.IndexOf(blit) < calls.FindIndex(firstDraw + 1, c => c.StartsWith("Draw ")));
        Assert.DoesNotContain(calls.Skip(firstDraw), c => c.StartsWith("SetTarget"));
        Assert.Same(back, tf.Frame.Target);
        Assert.Equal(36, w.TrianglesRendered);
        // nothing of the picture is held afterwards; the texture has the target's size
        Assert.Null(w.SceneTexture.GetFrame());
        Assert.Equal((64, 64), (w.SceneTexture.Width, w.SceneTexture.Height));

        // again: nothing is made
        fake.Calls.Clear();
        w.Render(tf.Frame);
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("Create") || c.StartsWith("Destroy"));
        Assert.Same(picture, w.Renderer.ScenePicture);

        // released with the renderer's other GPU objects, made again when needed
        fake.Calls.Clear();
        w.ReleaseGraphics();
        Assert.True(picture.IsDisposed);
        Assert.Null(w.Renderer.ScenePicture);
        Assert.Equal(2, fake.Calls.Count(c => c.StartsWith("DestroyRenderTarget")));
        w.Render(tf.Frame);
        Assert.NotNull(w.Renderer.ScenePicture);

        tf.Frame.SetTarget(null);
        back.Dispose();
        w.Dispose();
        Assert.Null(w.Renderer.ScenePicture);
    }

    [Fact]
    public void The_scene_picture_is_remade_when_the_target_changes_size()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        cam.SetViewport(0, 0, 32, 32);
        Cube(w, "water", 5).SetTexture(w.SceneTexture);
        w.Render(tf.Frame);
        var first = w.Renderer!.ScenePicture!;
        var small = RenderTarget.Create(32, 48, depth: true);
        tf.Frame.SetTarget(small);
        w.Render(tf.Frame);
        Assert.True(first.IsDisposed);
        Assert.Equal((32, 48), (w.Renderer.ScenePicture!.Width, w.Renderer.ScenePicture.Height));
        tf.Frame.SetTarget(null);
        small.Dispose();
        w.Dispose();
    }

    [Fact]
    public void The_after_pass_hook_runs_for_a_camera_with_effects_between_the_copy_in_and_the_write_back()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        cam.SetViewport(8, 4, 40, 20);
        var plain = w.CreateCamera();   // a second camera without effects: the hook does not run for it
        plain.SetViewport(0, 32, 64, 32);
        Cube(w, "c", 5);
        var back = RenderTarget.Create(64, 64, depth: true);
        tf.Frame.SetTarget(back);
        tf.Frame.Scissor = new Rect(1, 2, 3, 4);
        var renderer = w.EnsureRenderer();
        var seen = new List<string>();
        renderer.AddAfterPass((frame, picture, camera) =>
        {
            Assert.Same(cam, camera);
            Assert.Same(tf.Frame, frame);
            Assert.Same(back, frame.Target);
            Assert.Equal(new Rect(8, 4, 40, 20), picture.Visible);
            seen.Add("first");
            fake.Calls.Add("first callback");
            frame.Scissor = null;
            frame.Blend = BlendMode.Additive;
        });
        renderer.AddAfterPass((_, _, _) => seen.Add("second"));
        Assert.Equal(2, renderer.AfterPass.Count);

        w.Render(tf.Frame);   // no camera has effects yet
        Assert.Empty(seen);
        Assert.Null(renderer.ScenePicture);

        cam.EffectsForRender = [new object()];
        fake.Calls.Clear();
        w.Render(tf.Frame);

        Assert.Equal(["first", "second"], seen);
        var picture = renderer.ScenePicture!;
        var calls = fake.Calls.ToList();
        var copyIn = calls.FindIndex(c => c.StartsWith($"BlitColor {back.Handle.Id} h=64 0,0 64x64 -> "));
        var depthIn = calls.FindIndex(c => c.StartsWith($"BlitDepth {back.Handle.Id} -> "));
        var callback = calls.IndexOf("first callback");
        var writeBack = calls.FindIndex(c => c.StartsWith("BlitColor") && c.Contains($"8,4 40x20 -> {back.Handle.Id} h=64 8,4 40x20"));
        Assert.True(copyIn >= 0 && depthIn > copyIn && callback > depthIn && writeBack > callback, string.Join("\n", calls));
        Assert.True(calls.FindIndex(c => c.StartsWith("Draw ")) < copyIn, "the camera's items are drawn before the copy");
        Assert.Equal(2, calls.Count(c => c.StartsWith("BlitColor")));
        Assert.Same(back, tf.Frame.Target);
        Assert.Equal(new Rect(1, 2, 3, 4), tf.Frame.Scissor);
        _ = picture;

        tf.Frame.SetTarget(null);
        back.Dispose();
        w.Dispose();
    }

    [Fact]
    public void A_callback_that_throws_leaves_the_frame_and_the_scene_texture_as_they_were()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        Cube(w, "water", 5).SetTexture(w.SceneTexture);
        cam.EffectsForRender = [new object()];
        var back = RenderTarget.Create(64, 64, depth: true);
        tf.Frame.SetTarget(back);
        w.EnsureRenderer().AddAfterPass((frame, picture, _) =>
        {
            frame.SetTarget(picture.Next);
            throw new InvalidOperationException("an effect failed");
        });

        Assert.Throws<InvalidOperationException>(() => w.Render(tf.Frame));

        Assert.Same(back, tf.Frame.Target);
        Assert.Null(w.SceneTexture.GetFrame());
        tf.Frame.SetTarget(null);
        back.Dispose();
        w.Dispose();
    }

    [Fact]
    public void RenderTo_and_a_cube_map_draw_scene_surfaces_through_a_picture_of_their_own()
    {
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["uLayerInfo"] = 8;
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        Cube(w, "water", 5).SetTexture(w.SceneTexture);
        w.Render(tf.Frame);
        var display = w.Renderer!.ScenePicture!;
        var t = WorldTexture.Create(32, 16);
        var before = fake.DrawCalls.Count;

        cam.RenderTo(tf.Frame, t);

        var own = w.Renderer.TextureScenePicture!;
        Assert.Equal((32, 16), (own.Width, own.Height));
        Assert.False(display.IsDisposed);   // the display's picture is kept beside it
        Assert.Contains(fake.DrawCalls.Skip(before), d => TexturesOf(d).Contains(own.Color.Handle.Id));
        Assert.Null(w.SceneTexture.GetFrame());

        var cube = WorldTexture.Create(16, 16, TextureFlags.Color | TextureFlags.CubeMap);
        before = fake.DrawCalls.Count;
        w.RenderCubeMap(tf.Frame, cube, new System.Numerics.Vector3(0, 0, 0));
        Assert.True(own.IsDisposed);        // another size
        Assert.Equal((16, 16), (w.Renderer.TextureScenePicture!.Width, w.Renderer.TextureScenePicture.Height));
        Assert.NotEmpty(fake.DrawCalls.Skip(before));
        Assert.Same(display, w.Renderer.ScenePicture);

        w.Dispose();
        Assert.True(display.IsDisposed);
        Assert.Null(w.Renderer.TextureScenePicture);
        t.Free();
        cube.Free();
    }
}
