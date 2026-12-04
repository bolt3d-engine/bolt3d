using System.Numerics;
using Bolt.Graphics.Gpu;
using Bolt.Scene;

namespace Bolt.Tests.Scene;

/// <summary>
/// <see cref="CameraEntity.RenderTo"/> on the fake device: what is drawn (the camera's own pass, hidden or not, without
/// what shows the target frame and without mirrors), into which target (one per texture frame, over the frame's engine
/// texture, with a depth texture shared by every frame of that size), what is restored afterwards, and the refusals.
/// </summary>
[Collection("GraphicsDevice")]
public sealed class RenderCameraTests
{
    /// <summary>A world with a 64x64 default viewport, a camera at the origin looking along +Z, and a cube at z = 5.</summary>
    static (World World, CameraEntity Camera, Model Cube) Scene()
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, 64, 64);
        var cam = w.CreateCamera();
        var cube = w.CreateCube();
        cube.SetPosition(0, 0, 5);
        return (w, cam, cube);
    }

    static int[] TexturesOf(DrawCall d)
    {
        var ids = new int[d.TextureCount];
        for (var i = 0; i < d.TextureCount; i++) ids[i] = d.Textures[i].Id;
        return ids;
    }

    // ---------------------------------------------------------------- the list

    [Fact]
    public void The_list_of_a_hidden_camera_has_its_items_seen_from_where_it_is()
    {
        var (w, cam, cube) = Scene();
        cam.SetPosition(1, 2, -3);
        cam.Hidden = true;
        var other = w.CreateCamera();   // the world's other cameras are not drawn
        var light = w.CreateLight();

        var list = w.BuildRenderCameraList(cam);

        var pass = Assert.Single(list.Cameras);
        Assert.Same(cam, pass.Camera);
        Assert.Equal(new Vector3(1, 2, -3), pass.Transform.Translation);
        Assert.Contains(pass.Items, i => i.Entity == cube);
        Assert.Same(light, Assert.Single(list.Lights).Light);
        Assert.Empty(list.PrePasses);
        Assert.True(cam.Hidden);
        _ = other;
    }

    [Fact]
    public void A_camera_that_cannot_draw_has_an_empty_list()
    {
        var (w, cam, _) = Scene();
        cam.Projection = CameraProjection.None;
        Assert.True(w.BuildRenderCameraList(cam).IsEmpty);
        cam.Projection = CameraProjection.Perspective;
        cam.SetViewport(0, 0, 0, 10);
        Assert.True(w.BuildRenderCameraList(cam).IsEmpty);
    }

    // ---------------------------------------------------------------- drawing

    [Fact]
    public void RenderTo_draws_into_the_frame_through_a_kept_target_and_restores_the_frame()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam, _) = Scene();
        cam.Hidden = true;   // a hidden camera draws all the same
        var t = WorldTexture.Create(32, 16);
        var engine = t.GetFrame()!;
        var back = RenderTarget.Create(64, 64, depth: true);
        tf.Frame.SetTarget(back);
        tf.Frame.Viewport = new Rect(1, 2, 30, 40);
        tf.Frame.Scissor = new Rect(3, 4, 5, 6);
        tf.Frame.Blend = BlendMode.Additive;
        w.Render(tf.Frame);   // the hidden camera: nothing drawn
        Assert.Equal(0, w.TrianglesRendered);
        fake.Calls.Clear();
        var before = fake.DrawCalls.Count;

        cam.RenderTo(tf.Frame, t);

        var depth = fake.Calls.Single(c => c.StartsWith("CreateTexture 32x16") && c.EndsWith("Depth24"));
        Assert.Single(fake.Calls, c => c.StartsWith($"CreateDepthTextureRenderTarget color={engine.Handle.Id} depth="));
        Assert.NotEmpty(fake.DrawCalls.Skip(before));
        Assert.Contains(fake.Calls, c => c.StartsWith("ClearViewport color=0,0,0,255"));
        Assert.Same(back, tf.Frame.Target);
        Assert.Equal(new Rect(1, 2, 30, 40), tf.Frame.Viewport);
        Assert.Equal(new Rect(3, 4, 5, 6), tf.Frame.Scissor);
        Assert.Equal(BlendMode.Additive, tf.Frame.Blend);
        Assert.Equal(0, w.TrianglesRendered);
        Assert.True(cam.Hidden);
        _ = depth;

        // again, and a thousand times: the target and the depth are kept
        fake.Calls.Clear();
        for (var k = 0; k < 1000; k++) cam.RenderTo(tf.Frame, t);
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("Create") || c.StartsWith("Destroy"));
        Assert.Equal(1, w.Renderer!.SharedDepthTextureCount);
        tf.Frame.SetTarget(null);
        back.Dispose();
        w.Dispose();
        t.Free();
    }

    [Fact]
    public void Frames_of_one_size_share_one_depth_texture_freed_with_the_last_of_them()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam, _) = Scene();
        var a = WorldTexture.Create(16, 16, frames: 2);
        var b = WorldTexture.Create(16, 16);
        var c = WorldTexture.Create(8, 8);
        fake.Calls.Clear();

        cam.RenderTo(tf.Frame, a);
        cam.RenderTo(tf.Frame, a, 1);
        cam.RenderTo(tf.Frame, b);
        cam.RenderTo(tf.Frame, c);

        var targets = fake.Calls.Where(x => x.StartsWith("CreateDepthTextureRenderTarget")).ToList();
        Assert.Equal(4, targets.Count);
        var depths = targets.Select(x => x[(x.IndexOf("depth=", StringComparison.Ordinal) + 6)..]).ToList();
        Assert.Equal(depths[0], depths[1]);
        Assert.Equal(depths[0], depths[2]);
        Assert.NotEqual(depths[0], depths[3]);
        Assert.Equal(2, fake.Calls.Count(x => x.EndsWith("Depth24")));

        fake.Calls.Clear();
        a.Free();   // its two targets go; b still uses the 16x16 depth
        Assert.Equal(2, fake.Calls.Count(x => x.StartsWith("DestroyRenderTarget")));
        Assert.DoesNotContain($"DestroyTexture {depths[0]}", fake.Calls);
        b.Free();
        Assert.Contains($"DestroyTexture {depths[0]}", fake.Calls);
        Assert.DoesNotContain($"DestroyTexture {depths[3]}", fake.Calls);
        c.Free();
        Assert.Contains($"DestroyTexture {depths[3]}", fake.Calls);

        // a new texture of a freed size gets a new depth texture
        fake.Calls.Clear();
        var d = WorldTexture.Create(16, 16);
        cam.RenderTo(tf.Frame, d);
        Assert.Single(fake.Calls, x => x.StartsWith("CreateTexture 16x16") && x.EndsWith("Depth24"));
        d.Free();
        w.Dispose();
    }

    [Fact]
    public void What_shows_the_target_frame_is_not_drawn_into_it_but_other_frames_are()
    {
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["uLayerInfo"] = 8;
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam, cube) = Scene();
        var t = WorldTexture.Create(16, 16, frames: 2);
        cube.SetTexture(t);   // frame 0
        var target0 = t.GetFrame(0)!.Handle.Id;
        var target1 = t.GetFrame(1)!.Handle.Id;

        var before = fake.DrawCalls.Count;
        cam.RenderTo(tf.Frame, t);
        Assert.DoesNotContain(fake.DrawCalls.Skip(before), d => TexturesOf(d).Contains(target0));

        before = fake.DrawCalls.Count;
        cam.RenderTo(tf.Frame, t, 1);   // the cube shows frame 0: drawn into frame 1
        Assert.Contains(fake.DrawCalls.Skip(before), d => TexturesOf(d).Contains(target0));
        Assert.DoesNotContain(fake.DrawCalls.Skip(before), d => TexturesOf(d).Contains(target1));
        w.Dispose();
        t.Free();
    }

    [Fact]
    public void Mirrors_are_not_drawn()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam, _) = Scene();
        var mirror = w.CreateMirror();
        mirror.SetPosition(0, -1, 0);
        var t = WorldTexture.Create(16, 16);
        w.Render(tf.Frame);   // the world's render draws the reflection (and makes the mirror target)
        var before = fake.DrawCalls.Count;
        cam.RenderTo(tf.Frame, t);
        var withMirror = fake.DrawCalls.Count - before;
        mirror.Free();
        before = fake.DrawCalls.Count;
        cam.RenderTo(tf.Frame, t);
        Assert.Equal(fake.DrawCalls.Count - before, withMirror);
        w.Dispose();
        t.Free();
    }

    [Fact]
    public void A_camera_following_the_display_draws_into_the_whole_texture_and_keeps_its_viewport()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var w = new World();   // no default viewport: the camera follows the target
        var cam = w.CreateCamera();
        w.CreateCube().SetPosition(0, 0, 5);
        w.Render(tf.Frame);
        Assert.Equal(new Rect(0, 0, 64, 64), cam.Viewport);
        var t = WorldTexture.Create(16, 8);
        fake.Calls.Clear();

        cam.RenderTo(tf.Frame, t);

        Assert.Contains("SetViewport 0,0 16x8", fake.Calls);
        Assert.Equal(new Rect(0, 0, 64, 64), cam.Viewport);
        Assert.True(cam.FollowsTarget);
        w.Dispose();
        t.Free();
    }

    [Fact]
    public void A_viewport_larger_than_the_texture_is_clipped_to_it()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam, _) = Scene();
        cam.SetViewport(-5, 4, 640, 480);
        var t = WorldTexture.Create(16, 8);
        fake.Calls.Clear();
        cam.RenderTo(tf.Frame, t);
        Assert.Contains("SetViewport 0,4 16x4", fake.Calls);
        Assert.Equal(new Rect(-5, 4, 640, 480), cam.Viewport);

        cam.SetViewport(100, 100, 10, 10);   // wholly outside: nothing drawn or cleared
        var before = fake.DrawCalls.Count;
        fake.Calls.Clear();
        cam.RenderTo(tf.Frame, t);
        Assert.Equal(before, fake.DrawCalls.Count);
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("ClearViewport color=0"));
        w.Dispose();
        t.Free();
    }

    [Fact]
    public void RenderTo_restores_the_frame_and_the_viewport_when_a_draw_throws()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var w = new World();
        var cam = w.CreateCamera();
        w.CreateCube().SetPosition(0, 0, 5);
        w.Render(tf.Frame);
        var t = WorldTexture.Create(16, 16);
        tf.Frame.Viewport = new Rect(1, 2, 30, 40);
        fake.ThrowOnDraw = new InvalidOperationException("device lost");

        Assert.Throws<InvalidOperationException>(() => cam.RenderTo(tf.Frame, t));

        Assert.Null(tf.Frame.Target);
        Assert.Equal(new Rect(1, 2, 30, 40), tf.Frame.Viewport);
        Assert.Equal(new Rect(0, 0, 64, 64), cam.Viewport);
        fake.ThrowOnDraw = null;
        cam.RenderTo(tf.Frame, t);   // and it works again
        w.Dispose();
        t.Free();
    }

    [Fact]
    public void A_texture_without_an_alpha_channel_is_made_opaque_after_the_render()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam, _) = Scene();
        var plain = WorldTexture.Create(16, 16);
        var alpha = WorldTexture.Create(16, 16, TextureFlags.Color | TextureFlags.Alpha);

        fake.Calls.Clear();
        cam.RenderTo(tf.Frame, plain);
        tf.Frame.Flush();
        Assert.Contains(fake.Calls, c => c.StartsWith("Draw ") && c.Contains("blend=Additive"));

        fake.Calls.Clear();
        cam.RenderTo(tf.Frame, alpha);
        tf.Frame.Flush();
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("Draw ") && c.Contains("blend=Additive"));
        w.Dispose();
        plain.Free();
        alpha.Free();
    }

    // ---------------------------------------------------------------- refusals

    [Fact]
    public void RenderTo_checks_its_arguments()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam, _) = Scene();
        var t = WorldTexture.Create(8, 8, frames: 2);
        Assert.Throws<ArgumentNullException>(() => cam.RenderTo(null!, t));
        Assert.Throws<ArgumentNullException>(() => cam.RenderTo(tf.Frame, null!));
        var cube = WorldTexture.Create(8, 8, TextureFlags.Color | TextureFlags.CubeMap);
        Assert.Throws<ArgumentException>(() => cam.RenderTo(tf.Frame, cube));
        Assert.Throws<ArgumentOutOfRangeException>(() => cam.RenderTo(tf.Frame, t, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => cam.RenderTo(tf.Frame, t, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => cam.RenderTo(tf.Frame, WorldTexture.CreateEmpty()));
        var gone = WorldTexture.Create(8, 8);
        gone.Free();
        Assert.Throws<ObjectDisposedException>(() => cam.RenderTo(tf.Frame, gone));
        var freed = w.CreateCamera();
        freed.Free();
        Assert.Throws<ObjectDisposedException>(() => freed.RenderTo(tf.Frame, t));
        cam.RenderTo(tf.Frame, t, 1);
        w.Dispose();
        t.Free();
        cube.Free();
    }

    [Fact]
    public void A_texture_made_without_a_device_cannot_be_drawn_into()
    {
        var t = WorldTexture.Create(8, 8);   // headless
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam, _) = Scene();
        Assert.Throws<InvalidOperationException>(() => cam.RenderTo(tf.Frame, t));
        w.Dispose();
    }
}
