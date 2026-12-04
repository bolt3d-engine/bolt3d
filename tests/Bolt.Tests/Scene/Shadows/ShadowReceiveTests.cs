using System.Numerics;
using Bolt.Graphics.Gpu;
using Bolt.Scene;
using Bolt.Scene.Shadows;

namespace Bolt.Tests.Scene.Shadows;

/// <summary>
/// Receiving shadows (task H3) on the fake device: for which draws the shadow piece is on (the atlas bound, the
/// piece's uniforms sent), the limits the pass and the shader share, and the numbers the piece sends, worked through
/// in C# the way the shader works them.
/// </summary>
[Collection("GraphicsDevice")]
public class ShadowReceiveTests
{
    const int Size = 64;

    static (World World, CameraEntity Camera, LightEntity Light) Scene(LightKind kind = LightKind.Directional)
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
        return (w, cam, light);
    }

    static void Render(FakeGpuDevice fake, World w)
    {
        fake.Calls.Clear();
        fake.DrawCalls.Clear();
        using var tf = new TestFrame(fake, Size, Size);
        w.Render(tf.Frame);
    }

    static List<DrawCall> ColourDraws(FakeGpuDevice fake) => fake.DrawCalls.Where(d => d.State.ColorWrite).ToList();

    [Fact]
    public void Receivers_are_drawn_with_the_atlas_and_everything_else_as_before()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, light) = Scene();
        foreach (var (name, length) in new[] { ("uShadowSlot", 4), ("uShadowParam", 4), ("uShadowRect", 12), ("uShadowRow", 36) })
            fake.UniformArrayLengths[name] = length;      // the fake device knows no program's uniforms by itself
        var a = w.CreateCube();
        a.SetPosition(-3, 1, 0);
        Render(fake, w);
        var atlas = w.Renderer!.ShadowPass!.AtlasTarget!.DepthTexture;
        Assert.True(atlas.Compare);                       // read through sampler2DShadow
        var receiving = Assert.Single(ColourDraws(fake));
        Assert.Equal(atlas.Handle, receiving.ShadowTexture);
        Assert.Contains(fake.Calls, c => c.StartsWith($"SetUniformArray {receiving.Shader.Id} uShadowSlot ", StringComparison.Ordinal));
        Assert.Contains(fake.Calls, c => c.StartsWith($"SetUniformArray {receiving.Shader.Id} uShadowRow ", StringComparison.Ordinal));
        // one light, three cascades: the slot names scene light 0 and tile 0 with the light's softness
        Assert.Equal(new[] { 0f, 0, 1, 1f / 4096 }, fake.Uniforms[(receiving.Shader.Id, "uShadowSlot")][..4]);
        Assert.Equal(-1f, fake.Uniforms[(receiving.Shader.Id, "uShadowSlot")][4]);
        Assert.Equal(3 * 4, fake.Uniforms[(receiving.Shader.Id, "uShadowRect")].Length);
        Assert.Equal(9 * 4, fake.Uniforms[(receiving.Shader.Id, "uShadowRow")].Length);
        // the maps themselves are drawn without the piece: the atlas is the target then
        Assert.All(fake.DrawCalls.Where(d => !d.State.ColorWrite), d =>
        {
            Assert.False(d.ShadowTexture.IsValid);
            Assert.NotEqual(receiving.Shader, d.Shader);
        });

        // not receiving, full bright (no light reaches it anyway) and a sprite: the plain program, no atlas
        var plain = fake.DrawCalls.First(d => !d.State.ColorWrite).Shader;
        a.ReceivesShadows = false;
        Render(fake, w);
        var draw = Assert.Single(ColourDraws(fake));
        Assert.False(draw.ShadowTexture.IsValid);
        Assert.Equal(plain, draw.Shader);
        a.ReceivesShadows = true;
        a.Effects = MaterialEffects.FullBright;
        Render(fake, w);
        Assert.False(Assert.Single(ColourDraws(fake)).ShadowTexture.IsValid);
        a.Effects = default;
        var sprite = w.CreateSprite();
        sprite.SetPosition(3, 1, 0);
        sprite.ReceivesShadows = true;                    // a sprite never receives, whatever its setting
        var plane = w.CreatePlane();
        Render(fake, w);
        var draws = ColourDraws(fake);
        Assert.Equal(3, draws.Count);
        Assert.Equal(2, draws.Count(d => d.ShadowTexture == atlas.Handle));   // the cube and the plane
        Assert.Single(draws, d => !d.ShadowTexture.IsValid);

        // the light's shadows switched off: nothing is drawn with the atlas, and the scene has no set
        light.Shadows = false;
        Render(fake, w);
        Assert.All(fake.DrawCalls, d => Assert.False(d.ShadowTexture.IsValid));
        Assert.Null(w.Renderer.Scene.Shadows);
        Assert.DoesNotContain(fake.Calls, c => c.Contains(" uShadow", StringComparison.Ordinal));
        w.Dispose();
    }

    [Fact]
    public void A_light_whose_maps_could_not_be_made_leaves_the_piece_off()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, light) = Scene(LightKind.Spot);
        light.Range = 1e38f;                              // no usable map: the set has no light
        w.CreateCube().SetPosition(0, 1, 0);
        Render(fake, w);
        Assert.Empty(w.Renderer!.ShadowPass!.Set.Lights);
        Assert.False(Assert.Single(ColourDraws(fake)).ShadowTexture.IsValid);
        Assert.DoesNotContain(fake.Calls, c => c.Contains(" uShadow", StringComparison.Ordinal));
        w.Dispose();
    }

    [Fact]
    public void The_pass_gives_maps_to_at_most_four_lights_and_twelve_tiles_and_warns_once()
    {
        using var scope = new DeviceScope(out var fake);
        Assert.Equal(4, ShadowSet.MaxReceivedLights);
        Assert.Equal(12, ShadowSet.MaxReceivedTiles);
        var (w, _, sun) = Scene();
        w.CreateCube().SetPosition(0, 1, 0);
        var warnings = new List<string>();
        w.Warning += (key, _) => warnings.Add(key);
        var spots = new List<LightEntity>();
        for (var i = 0; i < 5; i++)
        {
            var spot = w.CreateLight(LightKind.Spot);
            spot.SetPosition(0, 5, i * 10);               // nearest the camera first
            spot.Range = 20;
            spot.Shadows = true;
            spot.ShadowSize = 64;
            spots.Add(spot);
        }
        Render(fake, w);
        Render(fake, w);
        var set = w.Renderer!.ShadowPass!.Set;
        var list = w.BuildRenderList(1, Size, Size).Lights;
        // the sun and the three nearest spots; the two farthest light without shadow
        Assert.Equal([sun, spots[0], spots[1], spots[2]], Enumerable.Range(0, set.Lights.Count).Select(i => list[set.Lights[i].LightIndex].Light));
        Assert.Equal(["ShadowLightLimit"], warnings);

        // tiles: two point lights make twelve; a sun (3) and a point (6) leave room for a spot but not for a second point
        foreach (var s in spots) s.Shadows = false;
        sun.Shadows = false;
        var points = new List<LightEntity>();
        for (var i = 0; i < 3; i++)
        {
            var point = w.CreateLight(LightKind.Point);
            point.SetPosition(0, 5, i * 10);
            point.Range = 20;
            point.Shadows = true;
            points.Add(point);
        }
        Render(fake, w);
        Assert.Equal([points[0], points[1]], Enumerable.Range(0, set.Lights.Count).Select(i => list2()[set.Lights[i].LightIndex].Light));
        sun.Shadows = true;
        spots[4].Shadows = true;                          // the farthest of all
        Render(fake, w);
        Assert.Equal([sun, points[0], spots[4]], Enumerable.Range(0, set.Lights.Count).Select(i => list2()[set.Lights[i].LightIndex].Light));
        Assert.Equal(["ShadowLightLimit"], warnings);     // once per world
        w.Dispose();

        IReadOnlyList<LightItem> list2() => w.BuildRenderList(1, Size, Size).Lights;
    }

    // ---- the numbers sent ----

    static ShadowSet HandMadeSet(out Light sun, out Light spot, out Light point)
    {
        var set = new ShadowSet();
        set.Begin(null, 4096);
        sun = new Light { Kind = LightKind.Directional, Direction = Vector3.Normalize(new Vector3(0.3f, -1, 0.2f)) };
        spot = new Light { Kind = LightKind.Spot, Position = new Vector3(120, 30, -70), Direction = Vector3.Normalize(new Vector3(0.2f, -1, 0.4f)), Range = 50, OuterConeDegrees = 80 };
        point = new Light { Kind = LightKind.Point, Position = new Vector3(-40, 12, 300), Range = 1000 };
        var world = Matrix4x4.CreateRotationY(0.7f) * Matrix4x4.CreateTranslation(10, 5, -20);
        var ends = ShadowMaths.CascadeSplits(1, 100, 3);
        var corners = new Vector3[8];
        var a = set.AddLight(7, LightKind.Directional, 2);
        var near = 1f;
        for (var k = 0; k < 3; k++)
        {
            Assert.True(ShadowMaths.FrustumSlice(world, CameraProjection.Perspective, 1, 1, 4, 3, near, ends[k], corners, out var radius));
            a.AddTile(ShadowMaths.DirectionalMatrix(sun.Direction, corners, radius, 1024)!.Value, new Rect(k * 1024, 0, 1024, 1024), ends[k]);
            near = ends[k];
        }
        var b = set.AddLight(2, LightKind.Spot, 0);
        b.AddTile(ShadowMaths.SpotMatrix(spot)!.Value, new Rect(3072, 0, 1024, 1024));
        var c = set.AddLight(31, LightKind.Point, 1);
        var faces = new Matrix4x4[6];
        Assert.True(ShadowMaths.PointMatrices(point, faces));
        for (var f = 0; f < 6; f++) c.AddTile(faces[f], new Rect(f * 512, 1024, 512, 512));
        return set;
    }

    static float Dot(Vector3 p, Vector4 row) => p.X * row.X + p.Y * row.Y + p.Z * row.Z + row.W;

    [Fact]
    public void The_numbers_sent_give_the_shader_each_tiles_atlas_coordinates_and_depth()
    {
        var set = HandMadeSet(out _, out var spot, out var point);
        var u = ClassicShader.ShadowUniforms.Of(set);
        Assert.Equal(3, u.Lights);
        Assert.Equal(10, u.Tiles);
        Assert.Equal(ShadowSet.MaxReceivedLights, u.Slots.Length);
        Assert.Equal(ShadowSet.MaxReceivedTiles, u.Rects.Length);
        Assert.Equal(3 * ShadowSet.MaxReceivedTiles, u.Rows.Length);
        // slots: light index, first tile, softness, one atlas texel; the unused slot names no light
        Assert.Equal(new Vector4(7, 0, 2, 1f / 4096), u.Slots[0]);
        Assert.Equal(new Vector4(2, 3, 0, 1f / 4096), u.Slots[1]);
        Assert.Equal(new Vector4(31, 4, 1, 1f / 4096), u.Slots[2]);
        Assert.Equal(-1, u.Slots[3].X);
        // a directional light: its cascade ends and its kind
        var ends = ShadowMaths.CascadeSplits(1, 100, 3);
        Assert.Equal(new Vector4(ends[0], ends[1], ends[2], 1), u.Params[0]);
        Assert.Equal(3, u.Params[1].W);
        Assert.Equal(2, u.Params[2].W);

        var random = new Random(5);
        for (var t = 0; t < u.Tiles; t++)
        {
            var light = t < 3 ? set.Lights[0] : t == 3 ? set.Lights[1] : set.Lights[2];
            var slot = t < 3 ? 0 : t == 3 ? 1 : 2;
            var tile = light.Tiles[t - (int)u.Slots[slot].Y];
            Assert.Equal(tile.UvBounds, u.Rects[t]);
            Matrix4x4.Invert(tile.WorldToClip, out var back);
            for (var n = 0; n < 50; n++)
            {
                // a point inside the tile's volume
                var clip = new Vector4(random.NextSingle() * 2 - 1, random.NextSingle() * 2 - 1, random.NextSingle() * 1.9f - 0.95f, 1);
                var h = Vector4.Transform(clip, back);
                var p = new Vector3(h.X, h.Y, h.Z) / h.W;
                var expected = Vector4.Transform(new Vector4(p, 1), tile.WorldToAtlas);
                expected /= expected.W;
                var (x, y, z) = (Dot(p, u.Rows[3 * t]), Dot(p, u.Rows[3 * t + 1]), Dot(p, u.Rows[3 * t + 2]));
                float depth;
                if (u.Params[slot].W < 1.5f) depth = z;                       // directional: the third row is the depth
                else
                {
                    Assert.True(z > 0);                                       // the third row is w
                    (x, y) = (x / z, y / z);
                    depth = u.Params[slot].X + u.Params[slot].Y / z;
                }
                Assert.True(MathF.Abs(x - expected.X) < 1e-4f && MathF.Abs(y - expected.Y) < 1e-4f, $"tile {t}: uv {x},{y} for {expected}");
                Assert.True(MathF.Abs(depth - expected.Z) < 1e-4f, $"tile {t}: depth {depth} for {expected.Z}");
            }
        }
        // the world size of a texel at distance 1 from a spot or point light: the tile's width there over its pixels
        Assert.Equal(2 * MathF.Tan(40 * MathF.PI / 180) / 1024, u.Params[1].Z, 1e-6f);
        Assert.Equal(2f / 512, u.Params[2].Z, 1e-6f);
        _ = (spot, point);
    }

    [Fact]
    public void Lights_beyond_the_shaders_limits_and_lights_without_usable_tiles_are_left_out_of_the_numbers()
    {
        var set = new ShadowSet();
        set.Begin(null, 4096);
        var face = ShadowMaths.SpotMatrix(new Light { Kind = LightKind.Spot, Direction = Vector3.UnitZ, Range = 10 })!.Value;
        var rect = new Rect(0, 0, 64, 64);
        set.AddLight(0, LightKind.Spot, 1);                               // no tile at all
        set.AddLight(1, LightKind.Point, 1).AddTile(face, rect);          // a point light needs six
        for (var i = 2; i < 5; i++)
        {
            var point = set.AddLight(i, LightKind.Point, 1);
            for (var f = 0; f < 6; f++) point.AddTile(face, rect);
        }
        for (var i = 5; i < 9; i++) set.AddLight(i, LightKind.Spot, 1).AddTile(face, rect);
        var u = ClassicShader.ShadowUniforms.Of(set);
        // points 2 and 3 (twelve tiles); point 4 and every spot find no tile left
        Assert.Equal(2, u.Lights);
        Assert.Equal(12, u.Tiles);
        Assert.Equal([2f, 3f, -1f, -1f], u.Slots.Select(s => s.X));

        set.Begin(null, 4096);
        for (var i = 0; i < 6; i++) set.AddLight(i, LightKind.Spot, 1).AddTile(face, rect);
        u = ClassicShader.ShadowUniforms.Of(set);
        Assert.Equal(4, u.Lights);                                        // rebuilt for the changed set: the first four
        Assert.Equal([0f, 1f, 2f, 3f], u.Slots.Select(s => s.X));
        Assert.Same(u, ClassicShader.ShadowUniforms.Of(set));             // and kept until the set changes again
        // an orthographic matrix given for a spot light has no perspective to undo: left out rather than divided by 0
        set.Begin(null, 4096);
        set.AddLight(0, LightKind.Spot, 1).AddTile(Matrix4x4.Identity, rect);
        Assert.Equal(0, ClassicShader.ShadowUniforms.Of(set).Lights);
    }

    [Fact]
    public void Preparing_a_receiving_draw_allocates_nothing_once_warm()
    {
        using var scope = new DeviceScope(out var fake);
        var set = HandMadeSet(out var sun, out _, out _);
        using var atlas = RenderTarget.CreateDepthOnly(64, 64);
        // the same set with an atlas
        var filled = new ShadowSet();
        filled.Begin(atlas.DepthTexture, 4096);
        for (var i = 0; i < set.Lights.Count; i++)
        {
            var from = set.Lights[i];
            var to = filled.AddLight(i, from.Kind, from.Softness);
            foreach (var t in from.Tiles) to.AddTile(t.WorldToClip, t.AtlasRect, t.CascadeEnd);
        }
        var scene = new SceneSettings { Shadows = filled };
        scene.Lights.Add(sun);
        var material = new Material();
        var camera = new Camera();
        var shader = ClassicShader.ForCurrentDevice();
        for (var warm = 0; warm < 3; warm++)
        {
            shader.Prepare(material, Matrix4x4.Identity, camera, Matrix4x4.Identity, scene, MeshAnimation.None, default, 0,
                out _, out _, out var bound);
            Assert.Same(atlas.DepthTexture, bound);
            shader.ForgetTextures();
        }
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            shader.Prepare(material, Matrix4x4.Identity, camera, Matrix4x4.Identity, scene, MeshAnimation.None, default, 0,
                out _, out _, out _);
            shader.ForgetTextures();
        }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
