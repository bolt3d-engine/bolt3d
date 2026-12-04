using System.Numerics;
using Bolt.Graphics.Gpu;
using Bolt.Scene;
using Bolt.Scene.Shadows;

namespace Bolt.Tests.Scene.Shadows;

/// <summary>
/// The caster pass (task H2) on the fake device: which lights get maps, which entities are drawn into them, depth only,
/// into which tile of the atlas, and that a world without a shadow-casting light renders exactly as before.
/// </summary>
[Collection("GraphicsDevice")]
public class ShadowPassTests
{
    const int Size = 64;

    /// <summary>A camera at (0, 10, -20) looking at the origin, a directional light shining straight down that casts
    /// shadows, and the given number of cubes on the ground in front of the camera.</summary>
    static (World World, CameraEntity Camera, LightEntity Light) Scene(int cubes = 3, LightKind kind = LightKind.Directional)
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, Size, Size);
        var cam = w.CreateCamera();
        cam.SetPosition(0, 10, -20);
        cam.PointAt(Vector3.Zero);
        var light = w.CreateLight(kind);
        light.SetPosition(0, 30, 0);
        light.PointAt(new Vector3(0, 0, 0.001f));
        light.Shadows = true;
        for (var i = 0; i < cubes; i++) w.CreateCube().SetPosition(-6 + 6 * i, 1, i * 8);
        return (w, cam, light);
    }

    /// <summary>Every draw call with the size of the target and the viewport it went into ("x,y wxh").</summary>
    static List<(string Target, string Viewport, DrawCall Call)> Draws(FakeGpuDevice fake)
    {
        var result = new List<(string, string, DrawCall)>();
        string target = "", viewport = "";
        var d = 0;
        foreach (var c in fake.Calls)
        {
            if (c.StartsWith("SetTarget ", StringComparison.Ordinal)) (target, viewport) = (c.Split(' ')[2], "");
            else if (c.StartsWith("SetViewport ", StringComparison.Ordinal)) viewport = c["SetViewport ".Length..];
            else if (c.StartsWith("Draw ", StringComparison.Ordinal)) result.Add((target, viewport, fake.DrawCalls[d++]));
        }
        return result;
    }

    static List<(string Target, string Viewport, DrawCall Call)> DepthDraws(FakeGpuDevice fake) =>
        Draws(fake).Where(d => !d.Call.State.ColorWrite).ToList();

    static string ViewportOf(Rect r) => $"{(int)r.X},{(int)r.Y} {(int)r.Width}x{(int)r.Height}";

    static void Render(FakeGpuDevice fake, World w)
    {
        fake.Calls.Clear();
        fake.DrawCalls.Clear();
        using var tf = new TestFrame(fake, Size, Size);
        w.Render(tf.Frame);
    }

    static ShadowPass Pass(World w) => w.Renderer!.ShadowPass!;

    // ---- what is drawn where ----

    [Fact]
    public void A_shadow_light_draws_its_casters_depth_only_into_the_atlas_tile_of_each_cascade()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, _) = Scene();
        Render(fake, w);

        Assert.Contains(fake.Calls, c => c.StartsWith("CreateDepthTextureRenderTarget color=0", StringComparison.Ordinal));
        var set = Pass(w).Set;
        var light = Assert.Single(set.Lights);
        Assert.Equal(LightKind.Directional, light.Kind);
        Assert.Equal(3, light.Tiles.Length);
        var depth = DepthDraws(fake);
        Assert.NotEmpty(depth);
        foreach (var (target, viewport, call) in depth)
        {
            Assert.Equal("4096x4096", target);   // into the atlas only
            Assert.Contains(light.Tiles.ToArray(), t => ViewportOf(t.AtlasRect) == viewport);
            Assert.Equal(DepthMode.TestAndWrite, call.State.Depth);
            Assert.Equal(CullMode.Back, call.State.Cull);
            Assert.Equal(ShadowPass.CasterOffset, call.State.Offset);
            Assert.Null(call.State.Scissor);
            Assert.False(call.ShadowTexture.IsValid);   // the atlas is not read while it is the target
        }
        foreach (var tile in light.Tiles)
            Assert.Contains(depth, d => d.Viewport == ViewportOf(tile.AtlasRect));   // every cascade got its casters
        // the colour pass is unchanged: three cubes, into the frame's own target, colour written
        var colour = Draws(fake).Where(d => d.Call.State.ColorWrite).ToList();
        Assert.Equal(3, colour.Count);
        Assert.All(colour, d => Assert.NotEqual("4096x4096", d.Target));
        Assert.Equal(depth.Count, Pass(w).CasterDraws);
        w.Dispose();
    }

    [Fact]
    public void Sprites_planes_and_hidden_entities_cast_nothing()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, _) = Scene();
        Render(fake, w);
        var casters = DepthDraws(fake).Count;

        var sprite = w.CreateSprite();
        sprite.SetPosition(0, 2, 0);
        var plane = w.CreatePlane();
        plane.SetPosition(0, -1, 0);
        var hidden = w.CreateCube();
        hidden.SetPosition(2, 1, 2);
        hidden.Hidden = true;
        w.CreateMirror();
        var pass = Assert.Single(w.BuildRenderList(1, Size, Size).Cameras);
        Assert.Contains(pass.Items, i => i.Entity == sprite);   // the sprite and the plane are drawn
        Assert.Contains(pass.Items, i => i.Entity == plane);
        Assert.DoesNotContain(pass.Casters!, c => c.Item.Entity == sprite || c.Item.Entity == plane || c.Item.Entity == hidden);
        Render(fake, w);
        Assert.Equal(casters, DepthDraws(fake).Count);          // but cast nothing
        w.Dispose();
    }

    [Fact]
    public void Which_entities_cast_follows_their_own_settings()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, _) = Scene(cubes: 0);
        var cube = w.CreateCube();
        cube.SetPosition(0, 1, 0);
        int Casts()
        {
            Render(fake, w);
            return DepthDraws(fake).Count;
        }

        var one = Casts();
        Assert.True(one > 0);
        cube.CastsShadows = false;
        Assert.Equal(0, Casts());
        cube.CastsShadows = true;
        cube.Alpha = 0.5f;                    // blended, but the program said it casts
        Assert.Equal(one, Casts());
        var glass = w.CreateCube();           // blended and never told: no shadow
        glass.SetPosition(0, 1, 0);
        glass.Alpha = 0.5f;
        Assert.Equal(one, Casts());
        glass.Free();

        cube.Order = 1;                       // ordered (a sky, say): never
        Assert.Equal(0, Casts());
        cube.Order = 0;

        var parent = w.CreatePivot();         // not inherited: a child of a non-caster casts
        parent.CastsShadows = false;
        var child = w.CreateCube(parent);
        child.SetPosition(0, 1, 0);
        Assert.Equal(2 * one, Casts());

        var sprite = w.CreateSprite();        // a sprite casts only when the program says so
        sprite.SetPosition(0, 2, 0);
        Assert.Equal(2 * one, Casts());
        sprite.CastsShadows = true;
        Assert.True(Casts() > 2 * one);
        w.Dispose();
    }

    [Fact]
    public void A_spot_light_has_one_tile_and_a_point_light_six_of_half_the_size()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, spot) = Scene(cubes: 0, kind: LightKind.Spot);
        spot.SetPosition(0, 10, 0);
        spot.PointAt(new Vector3(0, 0, 0.001f));
        spot.Range = 50;                      // the map starts at range / 100: the cube is well beyond
        w.CreateCube().SetPosition(0, 1, 0);
        w.CreateCube().SetPosition(40, 1, 0);   // in the camera's view (wide) but outside the spot's cone: culled
        Render(fake, w);
        var tile = Assert.Single(Assert.Single(Pass(w).Set.Lights).Tiles.ToArray());
        Assert.Equal(1024, tile.AtlasRect.Width);
        Assert.All(DepthDraws(fake), d => Assert.Equal(ViewportOf(tile.AtlasRect), d.Viewport));
        Assert.Single(DepthDraws(fake));

        spot.Shadows = false;
        var point = w.CreateLight(LightKind.Point);
        point.SetPosition(0, 1, 0);
        point.Range = 50;
        point.Shadows = true;
        for (var a = 0; a < 6; a++)   // a cube on each side of the point light
        {
            var c = w.CreateCube();
            var axis = (a / 2) switch { 0 => Vector3.UnitX, 1 => Vector3.UnitY, _ => Vector3.UnitZ } * (a % 2 == 0 ? 5 : -5);
            c.SetPosition(axis.X, 1 + axis.Y, axis.Z);
        }
        Render(fake, w);
        var shadow = Assert.Single(Pass(w).Set.Lights);
        Assert.Equal(LightKind.Point, shadow.Kind);
        Assert.Equal(1, shadow.LightIndex);
        Assert.Equal(6, shadow.Tiles.Length);
        Assert.All(shadow.Tiles.ToArray(), t => Assert.Equal(512, t.AtlasRect.Width));
        foreach (var t in shadow.Tiles)
            Assert.Contains(DepthDraws(fake), d => d.Viewport == ViewportOf(t.AtlasRect));   // every face sees its cube
        w.Dispose();
    }

    [Fact]
    public void A_caster_two_units_from_a_point_light_of_the_default_range_is_in_its_map()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, point) = Scene(cubes: 0, kind: LightKind.Point);
        Assert.Equal(1000, point.Range);      // Blitz's default: the map starts 1 unit from the light, not 10
        point.SetPosition(0, 4, 0);
        var cube = w.CreateCube();
        cube.SetScale(0.5f, 0.5f, 0.5f);
        cube.SetPosition(0, 2, 0);            // its top is 1.5 below the light, its centre 2
        Render(fake, w);
        var shadow = Assert.Single(Pass(w).Set.Lights);
        var down = shadow.Tiles[3];           // the face looking along -Y
        Assert.Single(DepthDraws(fake), d => d.Viewport == ViewportOf(down.AtlasRect));
        var centre = Vector4.Transform(new Vector4(0, 2, 0, 1), down.WorldToClip);
        Assert.InRange(centre.Z / centre.W, -1f, 1f);
        var top = Vector4.Transform(new Vector4(0, 2.5f, 0, 1), down.WorldToClip);
        Assert.InRange(top.Z / top.W, -1f, 1f);
        w.Dispose();
    }

    [Fact]
    public void A_sprite_set_to_cast_is_drawn_into_the_maps_two_sided()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, _) = Scene(cubes: 1);
        var sprite = w.CreateSprite();
        sprite.SetPosition(0, 2, 0);
        sprite.CastsShadows = true;
        Render(fake, w);
        var depth = DepthDraws(fake);
        // the cube's caster draws keep the surface's culling; the sprite's quad casts whichever way it faces the light
        Assert.Contains(depth, d => d.Call.State.Cull == CullMode.Back);
        Assert.Contains(depth, d => d.Call.State.Cull == CullMode.None);
        // in the colour pass the sprite is culled as before
        Assert.All(Draws(fake).Where(d => d.Call.State.ColorWrite), d => Assert.Equal(CullMode.Back, d.Call.State.Cull));
        w.Dispose();
    }

    [Fact]
    public void A_caster_outside_the_view_but_between_the_light_and_the_view_is_in_the_map()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, _) = Scene(cubes: 0);
        var floor = w.CreateCube();
        floor.SetScale(20, 0.1f, 20);
        Render(fake, w);
        var without = DepthDraws(fake).Count;

        var tower = w.CreateCube();           // high above the camera's view, right over the floor it looks at
        tower.SetPosition(0, 40, 0);
        Assert.DoesNotContain(Assert.Single(w.BuildRenderList(1, Size, Size).Cameras).Items, i => i.Entity == tower);
        Render(fake, w);
        Assert.True(DepthDraws(fake).Count > without, "the tower is drawn into the cascades it shadows");
        var tiles = Assert.Single(Pass(w).Set.Lights).Tiles.ToArray();
        Assert.Contains(tiles, t =>
        {
            var c = Vector4.Transform(new Vector4(0, 40, 0, 1), t.WorldToClip);
            return MathF.Abs(c.X) <= c.W && MathF.Abs(c.Y) <= c.W && MathF.Abs(c.Z) <= c.W;   // within the map's depth
        });
        w.Dispose();
    }

    [Fact]
    public void A_caster_with_a_box_that_is_not_finite_does_not_cost_the_others_their_reach()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, light) = Scene(cubes: 0);
        light.ShadowDistance = 30;              // small cascades: only the caster box makes them reach up to the tower
        var floor = w.CreateCube();
        floor.SetScale(20, 0.1f, 20);
        w.CreateCube().SetPosition(0, 80, 0);   // above the view, between the light and it
        bool TowerIsInAMap()
        {
            Render(fake, w);
            return Assert.Single(Pass(w).Set.Lights).Tiles.ToArray().Any(t =>
            {
                var c = Vector4.Transform(new Vector4(0, 80, 0, 1), t.WorldToClip);
                return MathF.Abs(c.X) <= c.W && MathF.Abs(c.Y) <= c.W && MathF.Abs(c.Z) <= c.W;
            });
        }
        Assert.True(TowerIsInAMap());
        var lost = w.CreateCube();
        lost.SetScale(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
        var box = Assert.Single(w.BuildRenderList(1, Size, Size).Cameras[0].Casters!, c => c.Item.Entity == lost);
        Assert.False(float.IsFinite(box.Min.X) && float.IsFinite(box.Max.X), $"{box.Min}..{box.Max}");
        Assert.True(TowerIsInAMap(), "a caster without a finite box is left out of the bound, the others keep it");
        w.Dispose();
    }

    [Fact]
    public void A_terrain_and_an_md2_model_cast()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, _) = Scene(cubes: 0);
        Render(fake, w);
        Assert.Empty(DepthDraws(fake));

        var terrain = w.CreateTerrain(16);
        for (var z = 0; z <= 16; z++)
            for (var x = 0; x <= 16; x++)
                terrain.SetHeight(x, z, (x + z) % 3 / 3f);
        terrain.SetPosition(-8, 0, -8);
        var onlyTerrain = w.BuildRenderList(1, Size, Size).Cameras[0].Casters!;
        Assert.NotEmpty(onlyTerrain);
        Assert.All(onlyTerrain, c =>
        {
            Assert.Same(terrain, c.Item.Entity);
            Assert.True(c.Min.X >= -8.01f && c.Max.X <= 8.01f && c.Min.Y >= -0.01f && c.Max.Y <= 1.01f, $"box {c.Min}..{c.Max}");
        });
        Render(fake, w);
        var terrainDraws = DepthDraws(fake).Count;
        Assert.True(terrainDraws > 0);
        terrain.CastsShadows = false;
        Render(fake, w);
        Assert.Empty(DepthDraws(fake));
        terrain.CastsShadows = true;

        var dir = Directory.CreateTempSubdirectory("bolt-shadow-md2-").FullName;
        try
        {
            var path = Path.Combine(dir, "t.md2");
            File.WriteAllBytes(path, new Bolt.Tests.Scene.Loading.Md2Builder().Build());
            var md2 = w.LoadMd2(path)!;
            md2.SetPosition(0, 3, 0);
            Assert.Contains(w.BuildRenderList(1, Size, Size).Cameras[0].Casters!, c => c.Item.Entity == md2);
            Render(fake, w);
            Assert.True(DepthDraws(fake).Count > terrainDraws, "the MD2 model is drawn into the maps too");
        }
        finally
        {
            w.Dispose();
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Every_pass_clears_the_whole_atlas_and_leaves_the_frames_target_viewport_and_scissor_as_they_were()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, _) = Scene();
        Render(fake, w);                      // makes the renderer, its scene lights and the pass
        var list = w.BuildRenderList(1, Size, Size);
        var pass = list.Cameras[0];
        Assert.True(Matrix4x4.Invert(pass.Transform, out var view));
        var camera = new Camera { View = view, Zoom = cam.Zoom, Near = cam.Near, Far = cam.Far, Viewport = cam.Viewport };
        fake.Calls.Clear();
        fake.DrawCalls.Clear();
        using var tf = new TestFrame(fake, Size, Size);
        var (viewport, scissor) = (new Rect(3, 4, 20, 30), new Rect(1, 2, 10, 12));
        tf.Frame.Viewport = viewport;
        tf.Frame.Scissor = scissor;
        for (var round = 0; round < 2; round++)
        {
            Assert.NotNull(Pass(w).Render(tf.Frame, pass, w.Renderer!.Scene.Lights, list.Lights, camera, pass.Transform));
            Assert.Null(tf.Frame.Target);
            Assert.Equal(viewport, tf.Frame.Viewport);
            Assert.Equal(scissor, tf.Frame.Scissor);
        }
        // per pass: the atlas made the target, its whole depth cleared before the first draw into it
        var calls = fake.Calls;
        var passes = 0;
        for (var i = 0; i < calls.Count; i++)
        {
            if (!calls[i].EndsWith(" 4096x4096", StringComparison.Ordinal) || !calls[i].StartsWith("SetTarget ", StringComparison.Ordinal)) continue;
            passes++;
            var clear = calls.IndexOf("ClearViewport color=none depth=True", i);
            var draw = calls.FindIndex(i, c => c.StartsWith("Draw ", StringComparison.Ordinal));
            var viewportSet = calls.FindIndex(i + 1, c => c.StartsWith("SetViewport ", StringComparison.Ordinal));
            Assert.True(clear > i && clear < draw, "the depth clear comes before the pass's first draw");
            Assert.True(viewportSet < 0 || viewportSet > clear || calls[viewportSet] == "SetViewport 0,0 4096x4096",
                "the clear covers the whole atlas, not a tile");
        }
        Assert.Equal(2, passes);
        w.Dispose();
    }

    // ---- the set handed to the camera pass ----

    [Fact]
    public void The_set_is_filled_and_handed_to_the_camera_pass()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, light) = Scene();
        w.CreateLight(LightKind.Point);       // an unshadowed light first: the shadow light is scene light 1
        light.ShadowSoftness = 2.5f;
        light.ShadowDistance = 60;
        // put the shadow light after the plain one in tree order
        var plain = w.CreateLight();
        light.Parent = plain;
        Render(fake, w);

        var set = w.Renderer!.Scene.Shadows;
        Assert.Same(Pass(w).Set, set);
        Assert.Same(Pass(w).AtlasTarget!.DepthTexture, set!.Atlas);
        Assert.Equal(ShadowAtlas.LargeSize, set.AtlasSize);
        var shadow = Assert.Single(set.Lights);
        Assert.Same(light, w.BuildRenderList(1, Size, Size).Lights[shadow.LightIndex].Light);
        Assert.Equal(2.5f, shadow.Softness);
        var ends = ShadowMaths.CascadeSplits(cam.Near, 60, 3);
        Assert.Equal(ends, shadow.Tiles.ToArray().Select(t => t.CascadeEnd).ToArray());
        w.Dispose();
    }

    [Fact]
    public void A_device_with_smaller_textures_gets_a_2048_atlas()
    {
        using var scope = new DeviceScope(out var fake);
        fake.MaxTextureSize = 2048;
        var (w, _, _) = Scene();
        Render(fake, w);
        Assert.Equal(2048, Pass(w).AtlasTarget!.Width);
        Assert.Equal(2048, Pass(w).Set.AtlasSize);
        Assert.All(DepthDraws(fake), d => Assert.Equal("2048x2048", d.Target));
        w.Dispose();
    }

    [Fact]
    public void Lights_are_served_directional_first_then_nearest_and_a_light_without_room_warns_once()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, sun) = Scene();
        sun.ShadowSize = 2048;                // three 2048 tiles of the four a 4096 atlas holds
        var far = w.CreateLight(LightKind.Spot);
        var near = w.CreateLight(LightKind.Spot);
        var middle = w.CreateLight(LightKind.Spot);
        foreach (var (l, z) in new[] { (far, 80f), (near, -15f), (middle, 30f) })
        {
            l.SetPosition(0, 5, z);
            l.Shadows = true;
            l.ShadowSize = 2048;
        }
        sun.Parent = middle;                  // the sun last in tree order: still served first
        var warnings = new List<string>();
        w.Warning += (key, _) => warnings.Add(key);

        Render(fake, w);
        Render(fake, w);
        var lights = Pass(w).Set.Lights;
        Assert.Equal(2, lights.Count);
        Assert.Equal(LightKind.Directional, lights[0].Kind);
        var list = w.BuildRenderList(1, Size, Size).Lights;
        Assert.Same(near, list[lights[1].LightIndex].Light);   // nearest the camera at (0, 10, -20)
        // two lights got no room, over two renders: one warning for the world, under one key (keys must not grow with
        // the lights a program creates and frees)
        Assert.Equal(["ShadowAtlasFull"], warnings);
        w.Dispose();
    }

    [Fact]
    public void Fifty_shadow_lights_get_maps_while_room_lasts_without_exception()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, sun) = Scene();
        sun.Shadows = false;
        for (var i = 0; i < 50; i++)
        {
            var l = w.CreateLight(i % 2 == 0 ? LightKind.Spot : LightKind.Point);
            l.SetPosition(i, 5, 0);
            l.Shadows = true;
            l.ShadowSize = 100000;            // clamped to 2048
        }
        var warnings = 0;
        w.Warning += (key, _) => warnings += key == "ShadowAtlasFull" ? 1 : 0;
        Render(fake, w);
        Assert.Equal(32, w.Renderer!.Scene.Lights.Count);            // the first 32 visible lights light the world
        Assert.True(Pass(w).Set.Lights.Count is > 0 and < 32);
        Assert.Equal(1, warnings);                                   // the lights without room: one warning for the world
        Render(fake, w);
        Assert.Equal(1, warnings);
        w.Dispose();
    }

    [Fact]
    public void A_light_with_a_huge_range_draws_without_shadow_and_without_exception()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, sun) = Scene();
        sun.Shadows = false;
        var spot = w.CreateLight(LightKind.Spot);
        spot.SetPosition(0, 10, 0);
        spot.Shadows = true;
        spot.Range = 1e38f;                   // ten times it is not a float
        var point = w.CreateLight(LightKind.Point);
        point.SetPosition(3.4e38f, 3.4e38f, 3.4e38f);
        point.Range = 1e38f;
        point.Shadows = true;
        Render(fake, w);
        Assert.Empty(Pass(w).Set.Lights);
        Assert.Empty(DepthDraws(fake));
        Assert.Equal(3, Draws(fake).Count(d => d.Call.State.ColorWrite));
        w.Dispose();
    }

    // ---- unchanged programs ----

    [Fact]
    public void Without_a_shadow_casting_light_there_is_no_atlas_no_extra_draw_and_no_extra_program()
    {
        // the same scene on two fresh devices: never touched, and switched on then off again; the calls are the same
        List<string> RenderOnce(Action<World, LightEntity> setUp, out FakeGpuDevice used)
        {
            using var scope = new DeviceScope(out var fake);
            var (w, _, light) = Scene();
            light.Shadows = false;
            setUp(w, light);
            Render(fake, w);
            var calls = fake.Calls.ToList();
            var draws = fake.DrawCalls.ToList();
            Render(fake, w);                  // the second render: everything made before is reused
            calls.AddRange(fake.Calls);
            fake.Calls.Clear();
            fake.Calls.AddRange(calls);
            fake.DrawCalls.InsertRange(0, draws);
            Assert.DoesNotContain(fake.Calls, c => c.StartsWith("CreateDepthTextureRenderTarget", StringComparison.Ordinal));
            Assert.All(fake.DrawCalls, c => Assert.True(c.State.ColorWrite));
            Assert.All(fake.DrawCalls, c => Assert.Equal(default, c.State.Offset));
            Assert.Null(w.Renderer!.ShadowPass);
            Assert.Null(w.Renderer.Scene.Shadows);
            Assert.Null(Assert.Single(w.BuildRenderList(1, Size, Size).Cameras).Casters);   // nothing collected either
            w.Dispose();
            used = fake;
            return fake.Calls.ToList();
        }

        var plain = RenderOnce((_, _) => { }, out _);
        Assert.Equal(plain, RenderOnce((_, l) => { l.Shadows = true; l.Shadows = false; }, out _));
        Assert.Equal(plain, RenderOnce((_, l) => { l.ShadowSize = 64; l.ShadowSoftness = 0; l.ShadowDistance = 5; }, out _));
        // entity settings alone change nothing either
        Assert.Equal(plain, RenderOnce((w, _) => { foreach (var e in w.Entities) { e.CastsShadows = false; e.ReceivesShadows = false; } }, out _));

        // a hidden shadow light casts nothing, nor one beyond the lights in use
        RenderOnce((w, l) => { l.Shadows = true; l.Hidden = true; w.CreateLight(); }, out _);
        RenderOnce((w, l) => { l.Shadows = true; w.MaxLights = 0; }, out _);
    }

    [Fact]
    public void Releasing_the_graphics_frees_the_atlas_and_the_next_render_makes_it_again()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, _) = Scene();
        Render(fake, w);
        var atlas = Pass(w).AtlasTarget!;
        Render(fake, w);
        Assert.Same(atlas, Pass(w).AtlasTarget);   // kept from render to render
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("CreateDepthTextureRenderTarget", StringComparison.Ordinal));
        w.ReleaseGraphics();
        Assert.True(atlas.IsDisposed);
        Assert.Null(Pass(w).AtlasTarget);
        Assert.Null(w.Renderer!.Scene.Shadows);
        Render(fake, w);
        Assert.NotNull(Pass(w).AtlasTarget);
        w.Dispose();
        Assert.Null(Pass(w).AtlasTarget);
    }

    [Fact]
    public void RenderCamera_and_cube_maps_make_no_maps_yet()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, cam, _) = Scene();
        using var tf = new TestFrame(fake, Size, Size);
        var texture = WorldTexture.Create(32, 32);
        fake.Calls.Clear();
        fake.DrawCalls.Clear();
        cam.RenderTo(tf.Frame, texture);
        Assert.Empty(DepthDraws(fake));
        Assert.True(w.Renderer?.ShadowPass is null);
        w.Dispose();
    }

    // ---- settings ----

    [Fact]
    public void Light_shadow_settings_default_and_clamp()
    {
        var w = new World();
        var l = w.CreateLight();
        Assert.False(l.Shadows);
        Assert.Equal(1024, l.ShadowSize);
        Assert.Equal(1f, l.ShadowSoftness);
        Assert.Equal(100f, l.ShadowDistance);
        foreach (var (given, kept) in new[] { (0, 64), (3, 64), (100, 128), (95, 64), (96, 128), (1500, 1024), (1536, 2048), (100000, 2048), (-5, 64) })
        {
            l.ShadowSize = given;
            Assert.Equal(kept, l.ShadowSize);
        }
        l.ShadowSoftness = 0;
        Assert.Equal(0f, l.ShadowSoftness);
        Assert.Throws<ArgumentOutOfRangeException>(() => l.ShadowSoftness = -0.1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => l.ShadowSoftness = float.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => l.ShadowDistance = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => l.ShadowDistance = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => l.ShadowDistance = float.NaN);
        Assert.Equal(0f, l.ShadowSoftness);
        Assert.Equal(100f, l.ShadowDistance);
        l.CastsShadows = false;               // the entity's own flags are different ones and mean nothing for a light
        l.ReceivesShadows = false;
        Assert.False(l.Shadows);
        l.Shadows = true;
        Assert.False(l.CastsShadows);
        Assert.False(((Entity)l).CastsShadows);   // one flag, whatever the reference's type
        l.CastsShadows = true;
        l.Shadows = false;
        Assert.True(l.CastsShadows);
    }

    [Fact]
    public void Entity_shadow_settings_default_are_not_inherited_and_are_copied()
    {
        var w = new World();
        var parent = w.CreateCube();
        var child = w.CreateCube(parent);
        Assert.True(parent.CastsShadows);
        Assert.True(parent.ReceivesShadows);
        Assert.False(parent.CastsShadowsSet);
        parent.CastsShadows = false;
        parent.ReceivesShadows = false;
        Assert.True(parent.CastsShadowsSet);
        Assert.True(child.CastsShadows);
        Assert.True(child.ReceivesShadows);
        Assert.False(child.CastsShadowsSet);

        var copy = parent.Copy();
        Assert.False(copy.CastsShadows);
        Assert.False(copy.ReceivesShadows);
        Assert.True(copy.CastsShadowsSet);
        Assert.True(copy.Children[0].CastsShadows);
        Assert.False(copy.Children[0].CastsShadowsSet);
    }
}
