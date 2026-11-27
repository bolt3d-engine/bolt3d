using System.Numerics;
using Bolt.Scene;
using Bolt.Scene.Collision;
using Bolt.Scene.Geom;

namespace Bolt.Tests.Scene;

/// <summary>
/// <see cref="Sprite"/> (blitz3d/sprite.cpp, bbblitz3d.cpp <c>bbCreateSprite</c>, <c>bbLoadSprite</c>): defaults, the
/// quad of each view mode in world space, tweening, queues, copies and loading. Sprite commands have no getters, so
/// the corner positions are derived by hand from sprite.cpp <c>render</c> (worked out in each test's comment); what
/// real Blitz3D shows on screen (covered pixels per view mode, the blends of LoadSprite) is compared in
/// Bolt.SmokeTests' SpriteSmokeTests. Confirmed on Blitz3D 1.98 (tools/BlitzOracle, 2026-11-26): EntityClass of a
/// sprite is "Sprite"; LoadSprite of a missing file gives 0; a sprite at alpha 0 still counts its two triangles in
/// TrisRendered; a loaded sprite is the size of a created one whatever the texture size; rendering twice with tween
/// 0.5 after one capture moves the sprite scale on (1 to 3: 2, then 2.5), as sprite.cpp keeps the tweened value.
/// </summary>
[Collection("GraphicsDevice")]
public sealed class SpriteTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("bolt-s1-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    // ---------------------------------------------------------------- helpers

    static (World World, CameraEntity Camera) Scene()
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, 320, 240);
        return (w, w.CreateCamera());
    }

    static readonly Vector3[] Unit = [new(-1, 1, 0), new(1, 1, 0), new(1, -1, 0), new(-1, -1, 0)];

    /// <summary>The items of the first camera.</summary>
    static IReadOnlyList<DrawItem> Items(World w, float tween = 1) => w.BuildRenderList(tween, 320, 240).Cameras[0].Items;

    /// <summary>The world corners (top left, top right, bottom right, bottom left) of the sprite's one draw item.</summary>
    static Vector3[] Corners(World w, Sprite s, float tween = 1)
    {
        var item = Assert.Single(Items(w, tween), i => i.Entity == s);
        return Unit.Select(c => Vector3.Transform(c, item.Transform)).ToArray();
    }

    static void AssertCorners(Vector3[] expected, Vector3[] actual)
    {
        for (var k = 0; k < 4; k++)
            Assert.True(Vector3.Distance(expected[k], actual[k]) < 1e-5f, $"corner {k}: expected {expected[k]}, got {actual[k]}");
    }

    // ---------------------------------------------------------------- defaults

    [Fact]
    public void A_created_sprite_is_full_bright_free_unscaled_and_unhandled()
    {
        var (w, _) = Scene();
        var parent = w.CreatePivot();
        var s = w.CreateSprite(parent);
        Assert.Same(parent, s.Parent);
        Assert.Equal(SpriteViewMode.Free, s.ViewMode);
        Assert.Equal(0, s.Rotation);
        Assert.Equal((1f, 1f), (s.ScaleX, s.ScaleY));
        Assert.Equal((0f, 0f), (s.HandleX, s.HandleY));
        Assert.Equal(MaterialEffects.FullBright, s.Effects);
        Assert.Equal(MaterialBlend.Replace, s.Blend);
        Assert.Null(s.GetBrush().GetTexture(0));
        Assert.Empty(s.Surfaces);
    }

    [Fact]
    public void A_view_mode_outside_one_to_four_is_kept()
    {
        var (w, _) = Scene();
        var s = w.CreateSprite();
        s.ViewMode = (SpriteViewMode)7;
        Assert.Equal(7, (int)s.ViewMode);
    }

    [Fact]
    public void A_sprite_has_no_hit_test_of_its_own()
    {
        // Blitz3D's Sprite does not override Object::collide: polygon collisions and picks never hit it.
        var (w, _) = Scene();
        var s = w.CreateSprite();
        s.SetPosition(0, 0, 5);
        var result = HitResult.None;
        var query = new HitQuery(new BLine(new BVector(0, 0, 0), new BVector(0, 0, 10)), 0.5f, s.WorldTform);
        Assert.False(s.TestHit(query, ref result));
        Assert.Equal(1, result.Time);
    }

    // ---------------------------------------------------------------- the quad of each view mode

    /// <summary>Free (1): <c>t.m = camera.m</c>, so the entity's own rotation and scale are ignored. Camera turned 90
    /// to the left (yaw 90): I = (0,0,1), J = (0,1,0); the sprite at (-5,0,0) in front of it: corners
    /// pos + I*x + J*y.</summary>
    [Fact]
    public void Free_takes_the_camera_axes_and_ignores_the_entity_s_rotation_and_scale()
    {
        var (w, cam) = Scene();
        cam.SetRotation(0, 90, 0);
        var s = w.CreateSprite();
        s.SetPosition(-5, 0, 0);
        s.SetRotation(10, 20, 30);
        s.SetScale(3, 3, 3);
        AssertCorners([new(-5, 1, -1), new(-5, 1, 1), new(-5, -1, 1), new(-5, -1, -1)], Corners(w, s));
    }

    /// <summary>Free with handle (0.5, 0), scale (2, 1) and rotation 90: the local corner (x - 0.5, y, 0) scaled to
    /// (2(x - 0.5), y), rolled by 90 to (-y, 2(x - 0.5)), then through the camera (yaw 90) to (0, 2(x - 0.5), -y):
    /// top left (-1,1) gives (0,-3,-1).</summary>
    [Fact]
    public void Free_applies_handle_then_scale_then_rotation()
    {
        var (w, cam) = Scene();
        cam.SetRotation(0, 90, 0);
        var s = w.CreateSprite();
        s.SetPosition(-5, 0, 0);
        s.HandleX = 0.5f;
        s.ScaleX = 2;
        s.Rotation = 90;
        AssertCorners([new(-5, -3, -1), new(-5, 1, -1), new(-5, 1, 1), new(-5, -3, 1)], Corners(w, s));
    }

    /// <summary>Fixed (2): the entity's own transform. Yaw 180 and scale (2,1,1): I = (-2,0,0), J = (0,1,0), at
    /// (0,0,5).</summary>
    [Fact]
    public void Fixed_takes_the_entity_s_transform()
    {
        var (w, _) = Scene();
        var s = w.CreateSprite();
        s.ViewMode = SpriteViewMode.Fixed;
        s.SetPosition(0, 0, 5);
        s.SetRotation(0, 180, 0);
        s.SetScale(2, 1, 1);
        AssertCorners([new(2, 1, 5), new(-2, 1, 5), new(-2, -1, 5), new(2, -1, 5)], Corners(w, s));
    }

    /// <summary>Upright (3): <c>t.m.k = camera.k; t.m.orthogonalize()</c>. Camera pitched 45 down: K = (0,-r,r) with
    /// r = 0.7071; I = J x K normalised = (1,0,0); J = K x I = (0,r,r). The sprite at (0,-5,5).</summary>
    [Fact]
    public void Upright_takes_the_camera_s_z_axis_and_keeps_the_entity_s_y_axis_in_its_plane()
    {
        var (w, cam) = Scene();
        cam.SetRotation(45, 0, 0);
        var s = w.CreateSprite();
        s.ViewMode = SpriteViewMode.Upright;
        s.SetPosition(0, -5, 5);
        const float r = 0.70710678f;
        AssertCorners([new(-1, -5 + r, 5 + r), new(1, -5 + r, 5 + r), new(1, -5 - r, 5 - r), new(-1, -5 - r, 5 - r)], Corners(w, s));
    }

    /// <summary>Upright 2 (4): <c>yawMatrix(matrixYaw(camera.m)) * t.m</c>. Camera yaw 90, pitch 30: its yaw is 90,
    /// so the unrotated sprite turns to I = (0,0,1), J = (0,1,0) whatever the pitch; rotation 90 then rolls it:
    /// (x, y) to (-y, x).</summary>
    [Fact]
    public void Upright_two_takes_only_the_camera_s_yaw()
    {
        var (w, cam) = Scene();
        cam.SetRotation(30, 90, 0);
        var s = w.CreateSprite();
        s.ViewMode = SpriteViewMode.UprightYaw;
        s.SetPosition(-4.33f, -2.5f, 0);
        AssertCorners([new(-4.33f, -1.5f, -1), new(-4.33f, -1.5f, 1), new(-4.33f, -3.5f, 1), new(-4.33f, -3.5f, -1)], Corners(w, s));
        s.Rotation = 90;
        // local (x, y) rolled to (-y, x), then I*(-y) + J*x = (0, x, -y)
        AssertCorners([new(-4.33f, -3.5f, -1), new(-4.33f, -1.5f, -1), new(-4.33f, -1.5f, 1), new(-4.33f, -3.5f, 1)], Corners(w, s));
    }

    /// <summary>The entity's own scale in view modes 3 and 4 (sprite.cpp <c>render</c>). Upright: the render matrix
    /// diag(2,3,4) gets <c>m.k = camera.k</c> (camera pitched 45: (0,-r,r)), then <c>orthogonalize</c>: k normalised,
    /// i = (j x k) normalised = ((0,3,0) x (0,-r,r)) = (3r,0,0) to (1,0,0), j = k x i = (0,r,r): the scale is gone,
    /// the corners are the unscaled ones. Upright 2: <c>yawMatrix(90) * diag(2,3,4)</c> (camera yaw 90, pitch 30):
    /// i = 2 * (0,0,1), j = 3 * (0,1,0), so a corner (x, y) lands at position + (0, 3y, 2x).</summary>
    [Fact]
    public void Upright_drops_the_entity_scale_and_upright_two_keeps_it()
    {
        var (w, cam) = Scene();
        cam.SetRotation(45, 0, 0);
        var s = w.CreateSprite();
        s.ViewMode = SpriteViewMode.Upright;
        s.SetPosition(0, -5, 5);
        s.SetScale(2, 3, 4);
        const float r = 0.70710678f;
        AssertCorners([new(-1, -5 + r, 5 + r), new(1, -5 + r, 5 + r), new(1, -5 - r, 5 - r), new(-1, -5 - r, 5 - r)], Corners(w, s));

        cam.SetRotation(30, 90, 0);
        s.ViewMode = SpriteViewMode.UprightYaw;
        s.SetPosition(-4.33f, -2.5f, 0);
        AssertCorners([new(-4.33f, 0.5f, -2), new(-4.33f, 0.5f, 2), new(-4.33f, -5.5f, 2), new(-4.33f, -5.5f, -2)], Corners(w, s));
    }

    [Fact]
    public void A_view_mode_outside_one_to_four_draws_as_fixed()
    {
        var (w, _) = Scene();
        var s = w.CreateSprite();
        s.ViewMode = (SpriteViewMode)0;
        s.SetPosition(0, 0, 5);
        s.SetScale(2, 1, 1);
        AssertCorners([new(-2, 1, 5), new(2, 1, 5), new(2, -1, 5), new(-2, -1, 5)], Corners(w, s));
    }

    [Fact]
    public void The_quad_moves_with_the_parent()
    {
        var (w, _) = Scene();
        var parent = w.CreatePivot();
        parent.SetPosition(1, 2, 0);
        var s = w.CreateSprite(parent);
        s.SetPosition(0, 0, 5);
        AssertCorners([new(0, 3, 5), new(2, 3, 5), new(2, 1, 5), new(0, 1, 5)], Corners(w, s));
    }

    [Fact]
    public void The_shared_quad_is_sprite_cpp_s()
    {
        // sprite.cpp: corners (-1,1) (1,1) (1,-1) (-1,-1) with texture coordinates (0,0) (1,0) (1,1) (0,1) in both
        // sets, white, normal 0; triangles 0,1,2 and 0,2,3, or 0,2,1 and 0,3,2 when reflected.
        var v = SpriteQuad.Vertices;
        Assert.Equal(Unit, v.Select(x => x.Position));
        Assert.Equal([new(0, 0), new(1, 0), new(1, 1), new(0, 1)], v.Select(x => x.TexCoord0));
        Assert.Equal(v.Select(x => x.TexCoord0), v.Select(x => x.TexCoord1));
        Assert.All(v, x => Assert.Equal((Vector3.Zero, Color.White), (x.Normal, x.Color)));
        Assert.Equal([0u, 1, 2, 0, 2, 3], SpriteQuad.FrontIndices.ToArray());
        Assert.Equal([0u, 2, 1, 0, 3, 2], SpriteQuad.ReflectedIndices.ToArray());
    }

    [Fact]
    public void A_reflected_pass_draws_the_swapped_winding()
    {
        var (w, cam) = Scene();
        var s = w.CreateSprite();
        s.SetPosition(0, 0, 5);
        Assert.True(s.PrepareRender(1));
        var collector = new RenderCollector(1);
        foreach (var reflected in new[] { false, true })
        {
            var items = new List<DrawItem>();
            collector.BeginCamera(cam, cam.WorldTform, reflected, items);
            collector.Collect(s, DepthMode.TestAndWrite, DepthMode.Test);
            var item = Assert.Single(items);
            Assert.Same(reflected ? SpriteDrawSource.Reflected : SpriteDrawSource.Front, item.Source);
        }
    }

    // ---------------------------------------------------------------- tween

    [Fact]
    public void Tweening_covers_rotation_and_scale_and_keeps_the_tweened_value_as_sprite_cpp()
    {
        var (w, _) = Scene();
        var s = w.CreateSprite();
        s.SetPosition(0, 0, 5);
        w.Capture();
        s.Rotation = 90;
        s.ScaleX = s.ScaleY = 3;
        // tween 0.5: rotation 45, scale 2: top right (2,2) rolled by 45 = (0, 2.8284)
        Assert.Equal(new Vector3(0, 2.828427f, 5), Corners(w, s, 0.5f)[1], new Vec3Tolerance(1e-5f));
        // again with tween 0.5: from the tweened values (r_rot is both): rotation 67.5, scale 2.5
        float c = MathF.Cos(67.5f * BGeom.DegToRad), sn = MathF.Sin(67.5f * BGeom.DegToRad);
        Assert.Equal(new Vector3(2.5f * (c - sn), 2.5f * (sn + c), 5), Corners(w, s, 0.5f)[1], new Vec3Tolerance(1e-5f));
        // tween 1: the current values
        Assert.Equal(new Vector3(-3, 3, 5), Corners(w, s, 1)[1], new Vec3Tolerance(1e-5f));
    }

    /// <summary>The views of a cube-map render (our own; always the current state) go through the same
    /// <c>beginRender</c>: they must not move the captured rotation and scale a later tweened render starts from.</summary>
    [Fact]
    public void A_cube_map_render_between_capture_and_a_tweened_render_does_not_disturb_the_tween()
    {
        var (w, _) = Scene();
        var s = w.CreateSprite();
        s.ViewMode = SpriteViewMode.Fixed;
        s.SetPosition(0, 0, 5);
        w.Capture();
        s.Rotation = 90;
        s.ScaleX = s.ScaleY = 3;
        var cube = WorldTexture.Create(16, 16, TextureFlags.Color | TextureFlags.CubeMap);
        var faces = w.BuildCubeMapList(cube, Vector3.Zero, settings: null, hide: null);
        // the faces show the current state: top right (3,3) rolled by 90 = (-3, 3)
        var item = Assert.Single(faces.Cameras[(int)CubeFace.Forward].Items, i => i.Entity == s);
        Assert.Equal(new Vector3(-3, 3, 5), Vector3.Transform(Unit[1], item.Transform), new Vec3Tolerance(1e-5f));
        // the render after it tweens from the captured values, as without the cube-map render
        Assert.Equal(new Vector3(0, 2.828427f, 5), Corners(w, s, 0.5f)[1], new Vec3Tolerance(1e-5f));
        float c = MathF.Cos(67.5f * BGeom.DegToRad), sn = MathF.Sin(67.5f * BGeom.DegToRad);
        w.BuildCubeMapList(cube, Vector3.Zero, settings: null, hide: null);
        Assert.Equal(new Vector3(2.5f * (c - sn), 2.5f * (sn + c), 5), Corners(w, s, 0.5f)[1], new Vec3Tolerance(1e-5f));
        cube.Free();
    }

    [Fact]
    public void A_sprite_never_captured_draws_its_current_rotation_and_scale_at_any_tween()
    {
        var (w, _) = Scene();
        var s = w.CreateSprite();
        s.SetPosition(0, 0, 5);
        s.ScaleX = 3;
        Assert.Equal(new Vector3(3, 1, 5), Corners(w, s, 0.25f)[1], new Vec3Tolerance(1e-5f));
    }

    // ---------------------------------------------------------------- queues

    [Fact]
    public void A_created_sprite_is_opaque_and_one_item_per_camera()
    {
        var (w, _) = Scene();
        var s = w.CreateSprite();
        s.SetPosition(0, 0, 5);
        var item = Assert.Single(Items(w));
        Assert.Equal((false, DepthMode.TestAndWrite, MaterialBlend.Replace, 1f), (item.Transparent, item.Depth, item.Blend, item.Alpha));
    }

    [Fact]
    public void Blend_and_alpha_queue_a_sprite_as_a_model_and_alpha_zero_still_draws()
    {
        var (w, _) = Scene();
        var added = w.CreateSprite();
        added.SetPosition(0, 0, 5);
        added.Blend = MaterialBlend.Add;
        var faded = w.CreateSprite();
        faded.SetPosition(0, 0, 8);
        faded.Alpha = 0;   // sprite.cpp beginRender returns true whatever the alpha: TrisRendered counts it
        var items = Items(w);
        Assert.Equal([faded, added], items.Select(i => (Sprite)i.Entity));   // far to near
        Assert.All(items, i => Assert.True(i.Transparent));
        Assert.Equal((MaterialBlend.Alpha, 0f), (items[0].Blend, items[0].Alpha));
        Assert.Equal(MaterialBlend.Add, items[1].Blend);
    }

    [Fact]
    public void A_sprite_outside_the_view_or_faded_out_adds_nothing()
    {
        var (w, _) = Scene();
        var behind = w.CreateSprite();
        behind.SetPosition(0, 0, -5);
        var aside = w.CreateSprite();
        aside.SetPosition(50, 0, 5);
        var faded = w.CreateSprite();
        faded.SetPosition(0, 0, 30);
        faded.AutoFade(10, 20);
        var hidden = w.CreateSprite();
        hidden.SetPosition(0, 0, 5);
        hidden.Hidden = true;
        Assert.Empty(Items(w));
        // a sprite whose centre is outside but whose quad reaches in is drawn (the corners are culled, not the centre)
        var wide = w.CreateSprite();
        wide.SetPosition(6, 0, 5);
        wide.ScaleX = 2;
        Assert.Single(Items(w));
    }

    [Fact]
    public void The_draw_source_combines_the_entity_brush_with_the_item_s_alpha()
    {
        var (w, _) = Scene();
        var s = w.CreateSprite();
        s.SetPosition(0, 0, 5);
        s.Color = new Color(255, 0, 0);
        s.Alpha = 0.5f;
        s.Shininess = 0.25f;
        var item = Assert.Single(Items(w));
        var combined = new CombinedBrush();
        item.Source.Combine(item, combined);
        Assert.Equal((new Vector3(1, 0, 0), 0.5f, 0.25f), (combined.Rgb, combined.Alpha, combined.Shininess));
        Assert.Equal((MaterialBlend.Alpha, MaterialEffects.FullBright, 0), (combined.Blend, combined.Effects, combined.LayerCount));
    }

    // ---------------------------------------------------------------- copy

    [Fact]
    public void A_copy_is_a_sprite_with_the_same_settings_and_brush()
    {
        var (w, _) = Scene();
        var s = w.CreateSprite();
        s.ViewMode = SpriteViewMode.Upright;
        s.Rotation = 30;
        (s.ScaleX, s.ScaleY, s.HandleX, s.HandleY) = (2, 3, 0.5f, -0.5f);
        s.Color = new Color(10, 20, 30);
        s.Blend = MaterialBlend.Add;
        s.Hidden = true;
        var copy = s.Copy();
        Assert.IsType<Sprite>(copy);
        Assert.False(copy.Hidden);
        Assert.Equal((SpriteViewMode.Upright, 30f, 2f, 3f, 0.5f, -0.5f),
            (copy.ViewMode, copy.Rotation, copy.ScaleX, copy.ScaleY, copy.HandleX, copy.HandleY));
        Assert.Equal((new Color(10, 20, 30), MaterialBlend.Add, MaterialEffects.FullBright), (copy.Color, copy.Blend, copy.Effects));
        copy.Rotation = 0;
        Assert.Equal(30, s.Rotation);
    }

    [Fact]
    public void A_copy_starts_uncaptured()
    {
        var (w, _) = Scene();
        var s = w.CreateSprite();
        s.SetPosition(0, 0, 5);
        w.Capture();
        s.ScaleX = 3;
        var copy = s.Copy();
        s.Hidden = true;
        Assert.Equal(new Vector3(3, 1, 5), Corners(w, copy, 0)[1], new Vec3Tolerance(1e-5f));
    }

    // ---------------------------------------------------------------- loading

    /// <summary>A 32x16 24-bit BMP of one colour.</summary>
    string Bmp(string name, byte r = 100, byte g = 50, byte b = 25)
    {
        const int width = 32, height = 16;
        var stride = width * 3;
        var data = new byte[54 + stride * height];
        void U32(int at, int v) => BitConverter.TryWriteBytes(data.AsSpan(at, 4), v);
        data[0] = (byte)'B'; data[1] = (byte)'M';
        U32(2, data.Length); U32(10, 54); U32(14, 40); U32(18, width); U32(22, height);
        data[26] = 1; data[28] = 24; U32(34, stride * height);
        for (var i = 54; i < data.Length; i += 3) (data[i], data[i + 1], data[i + 2]) = (b, g, r);
        var path = Path.Combine(_dir, name);
        File.WriteAllBytes(path, data);
        return path;
    }

    [Theory]
    [InlineData(1, MaterialBlend.Add)]
    [InlineData(1 | 8, MaterialBlend.Add)]
    [InlineData(2, MaterialBlend.Alpha)]
    [InlineData(4, MaterialBlend.Replace)]
    [InlineData(2 | 4, MaterialBlend.Replace)]   // masked is tested first
    [InlineData(0, MaterialBlend.Add)]
    public void A_loaded_sprite_is_full_bright_with_its_blend_chosen_from_the_flags(int flags, MaterialBlend blend)
    {
        using var scope = new DeviceScope(out _);
        var (w, _) = Scene();
        var parent = w.CreatePivot();
        var s = w.LoadSprite(Bmp("plain.bmp"), (TextureFlags)flags, parent);
        Assert.NotNull(s);
        Assert.Same(parent, s.Parent);
        Assert.Equal((blend, MaterialEffects.FullBright), (s.Blend, s.Effects));
        var brush = s.GetBrush();
        Assert.NotNull(brush.GetTexture(0));
        Assert.Equal((1f, 1f), (s.ScaleX, s.ScaleY));   // not scaled to the texture's size
        brush.Free();
    }

    [Fact]
    public void A_masked_sprite_is_opaque_and_alpha_tested()
    {
        // bbLoadSprite sets blend 0 (replace) for a masked texture; a masked texture is not transparent
        // (texture.cpp: alpha and not masked), so getBlend keeps replace and sets the alpha test: the opaque queue.
        using var scope = new DeviceScope(out _);
        var (w, _) = Scene();
        var s = w.LoadSprite(Bmp("mask.bmp"), TextureFlags.Masked)!;
        s.SetPosition(0, 0, 5);
        var item = Assert.Single(Items(w));
        Assert.Equal((false, MaterialBlend.Replace), (item.Transparent, item.Blend));
        var combined = new CombinedBrush();
        item.Source.Combine(item, combined);
        Assert.Equal(MaterialEffects.FullBright | Brush.AlphaTestEffect, combined.Effects);
    }

    [Fact]
    public void Loading_uses_the_world_s_filters_and_cache_and_the_sprite_holds_the_only_reference()
    {
        using var scope = new DeviceScope(out _);
        var (w, _) = Scene();
        w.Textures.AddFilter("clamped", TextureFlags.ClampU);
        var path = Bmp("clamped.bmp");
        var a = w.LoadSprite(path)!;
        var b = w.LoadSprite(path)!;
        var ta = a.GetBrush();
        var tb = b.GetBrush();
        Assert.Equal(TextureFlags.Color | TextureFlags.Mipmap | TextureFlags.ClampU, ta.GetTexture(0)!.Flags);
        Assert.Same(ta.GetTexture(0)!.GetFrame(), tb.GetTexture(0)!.GetFrame());   // the cache shares the frames
        Assert.Equal(MaterialBlend.Add, a.Blend);   // the blend is chosen from the flags asked for, not the filtered ones
        ta.Free();
        tb.Free();
        Assert.Equal(1, w.Textures.ActiveCount);
        a.Free();
        b.Free();
        Assert.Equal(0, w.Textures.ActiveCount);
    }

    [Fact]
    public void A_missing_or_unreadable_file_loads_no_sprite()
    {
        using var scope = new DeviceScope(out _);
        var (w, _) = Scene();
        Assert.Null(w.LoadSprite(Path.Combine(_dir, "nothere.bmp")));
        var junk = Path.Combine(_dir, "junk.bmp");
        File.WriteAllBytes(junk, [1, 2, 3]);
        Assert.Null(w.LoadSprite(junk));
        Assert.Null(w.LoadSprite(""));
        Assert.Single(w.Entities);   // only the camera
        Assert.Throws<ArgumentNullException>(() => w.LoadSprite(null!));
    }

    [Fact]
    public void A_sprite_from_a_texture_takes_its_own_reference()
    {
        using var scope = new DeviceScope(out _);
        var (w, _) = Scene();
        var texture = w.Textures.Load(Bmp("given.bmp"), TextureFlags.Color);
        var s = w.CreateSprite(texture, TextureFlags.Alpha);
        texture.Free();
        Assert.Equal(MaterialBlend.Alpha, s.Blend);
        Assert.Equal(1, w.Textures.ActiveCount);
        s.Free();
        Assert.Equal(0, w.Textures.ActiveCount);
    }

    [Fact]
    public void Freed_sprites_and_parents_of_another_world_throw()
    {
        var (w, _) = Scene();
        var other = new World().CreatePivot();
        Assert.Throws<ArgumentException>(() => w.CreateSprite(other));
        Assert.Throws<ArgumentException>(() => w.LoadSprite("x.bmp", parent: other));
        var s = w.CreateSprite();
        s.Free();
        Assert.Throws<ObjectDisposedException>(() => s.Rotation = 1);
        Assert.Throws<ObjectDisposedException>(() => _ = s.ViewMode);
    }

    sealed class Vec3Tolerance(float tolerance) : IEqualityComparer<Vector3>
    {
        public bool Equals(Vector3 a, Vector3 b) => Vector3.Distance(a, b) < tolerance;

        public int GetHashCode(Vector3 v) => 0;
    }
}
