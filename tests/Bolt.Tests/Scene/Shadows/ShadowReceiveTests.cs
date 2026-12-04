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
        foreach (var (name, length) in new[] { ("uShadowSlot", 4), ("uShadowParam", 4), ("uShadowRect", 12), ("uShadowRow", 18) })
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

    [Fact]
    public void The_pass_gives_maps_to_at_most_two_directional_lights_worth_of_directional_and_spot_tiles()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, sun) = Scene();
        w.CreateCube().SetPosition(0, 1, 0);
        var warnings = new List<string>();
        w.Warning += (key, _) => warnings.Add(key);
        var sun2 = w.CreateLight(LightKind.Directional);
        sun2.Shadows = true;
        var sun3 = w.CreateLight(LightKind.Directional);
        sun3.Shadows = true;
        var spot = w.CreateLight(LightKind.Spot);
        spot.SetPosition(0, 5, 0);
        spot.Shadows = true;
        var point = w.CreateLight(LightKind.Point);
        point.SetPosition(0, 5, 30);                      // farther than the spot, still served
        point.Shadows = true;
        Render(fake, w);
        var set = w.Renderer!.ShadowPass!.Set;
        var list = w.BuildRenderList(1, Size, Size).Lights;
        // two suns take the six directional and spot tiles; the third sun and the spot light without shadow
        Assert.Equal([sun, sun2, point], Enumerable.Range(0, set.Lights.Count).Select(i => list[set.Lights[i].LightIndex].Light));
        Assert.Equal(3, ClassicShader.ShadowUniforms.Of(set).Lights);
        Assert.Equal(["ShadowLightLimit"], warnings);
        w.Dispose();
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

    /// <summary>The shader's point-light lookup (<c>shadowVisibility</c> and <c>shadowFace</c> in
    /// ClassicShader.Shadows.cs) ported line for line: the face of the dominant axis of p - light, the face's light-space
    /// coordinates, then the atlas coordinates from the tile's rectangle and the depth from w. Returns the face (0..5 in
    /// the order +X, -X, +Y, -Y, +Z, -Z), u, v and the depth.</summary>
    static (int Face, float U, float V, float Depth) PointLookup(ClassicShader.ShadowUniforms u, int slotIndex, Vector3 lightPos, Vector3 p)
    {
        var slot = u.Slots[slotIndex];
        var param = u.Params[slotIndex];
        var v = p - lightPos;
        var m = Vector3.Abs(v);
        var face = m.X >= m.Y && m.X >= m.Z ? (v.X > 0 ? 0 : 1) : (m.Y >= m.Z ? (v.Y > 0 ? 2 : 3) : (v.Z > 0 ? 4 : 5));
        var a = face switch
        {
            0 => new Vector3(-v.Z, v.Y, v.X),
            1 => new Vector3(v.Z, v.Y, -v.X),
            2 => new Vector3(-v.X, v.Z, v.Y),
            3 => new Vector3(v.X, v.Z, -v.Y),
            4 => v,
            _ => new Vector3(-v.X, v.Y, -v.Z),
        };
        var rect = u.Rects[(int)(slot.Y + 0.5f) + face];
        var centre = new Vector2(rect.X + rect.Z, rect.Y + rect.W) * 0.5f;
        var half = new Vector2(rect.Z - rect.X, rect.W - rect.Y) * 0.5f + new Vector2(0.5f * slot.W);
        var uv = centre + half * new Vector2(a.X, a.Y) / a.Z;
        return (face, uv.X, uv.Y, param.X + param.Y / a.Z);
    }

    /// <summary>The atlas coordinates and depth of p in a tile, from the face's matrix <paramref name="m"/> of
    /// <see cref="ShadowMaths.PointMatrices"/> for the same light placed at the origin, applied to p - light in double
    /// (a face's matrix differs from the origin's only by the translation), and the tile's rectangle as
    /// <see cref="ShadowLight.AddTile"/> maps it. With a light far from the origin, the float matrix of the light's own
    /// place (and so <see cref="ShadowTile.WorldToAtlas"/>) loses about a thousandth of the uv and depth near the light;
    /// the shader's arithmetic (from p - light) does not.</summary>
    static Vector3 FaceToAtlas(Vector3 p, Vector3 light, in Matrix4x4 m, in ShadowTile tile, double size)
    {
        double qx = (double)p.X - light.X, qy = (double)p.Y - light.Y, qz = (double)p.Z - light.Z;
        double x = qx * m.M11 + qy * m.M21 + qz * m.M31 + m.M41;
        double y = qx * m.M12 + qy * m.M22 + qz * m.M32 + m.M42;
        double z = qx * m.M13 + qy * m.M23 + qz * m.M33 + m.M43;
        double w = qx * m.M14 + qy * m.M24 + qz * m.M34 + m.M44;
        var r = tile.AtlasRect;
        double u = (r.X + r.Width / 2.0) / size + x / w * r.Width / (2 * size);
        double v = (size - r.Y - r.Height / 2.0) / size + y / w * r.Height / (2 * size);
        return new Vector3((float)u, (float)v, (float)(0.5 * z / w + 0.5));
    }

    [Theory]
    [InlineData(0, 0, 0, 1000, 512)]
    [InlineData(-40, 12, 300, 1000, 512)]
    [InlineData(2500, -800, 1200, 20, 64)]
    [InlineData(0.25f, 3, -7, 0.5f, 1024)]
    public void The_shaders_point_light_faces_agree_with_PointMatrices_on_every_face(float x, float y, float z, float range, int tileSize)
    {
        var point = new Light { Kind = LightKind.Point, Position = new Vector3(x, y, z), Range = range };
        var faces = new Matrix4x4[6];
        Assert.True(ShadowMaths.PointMatrices(point, faces));
        var atOrigin = new Matrix4x4[6];
        Assert.True(ShadowMaths.PointMatrices(new Light { Kind = LightKind.Point, Range = range }, atOrigin));
        // the depth the shader reads is c + d / w, with c and d taken off face 0's float matrix (H3's Perspective):
        // its translation, about |light| x 1, carries a rounding of half a float step into d
        var dError = 0.5f * MathF.BitIncrement(MathF.Abs(faces[0].M43)) - 0.5f * MathF.Abs(faces[0].M43);
        var set = new ShadowSet();
        set.Begin(null, 4096);
        set.AddLight(0, LightKind.Spot, 0).AddTile(ShadowMaths.SpotMatrix(new Light { Direction = Vector3.UnitZ, Range = 10 })!.Value,
            new Rect(0, 0, 64, 64));                                 // a light before it: the faces do not start at tile 0
        var light = set.AddLight(5, LightKind.Point, 1);
        // scattered over the atlas, not in face order
        int[] order = [3, 0, 5, 1, 4, 2];
        for (var f = 0; f < 6; f++)
            light.AddTile(faces[f], new Rect(tileSize * (1 + order[f] % 3), tileSize * (order[f] / 3 + 1), tileSize, tileSize));
        var u = ClassicShader.ShadowUniforms.Of(set);
        Assert.Equal(2, u.Lights);
        Assert.Equal(1, u.MatrixTiles);                              // the spot's; the faces have none

        var random = new Random(11);
        var near = MathF.Min(range * ShadowMaths.NearPerRange, ShadowMaths.MaxNear);
        var far = range * ShadowMaths.FarPerRange;
        for (var f = 0; f < 6; f++)
        {
            var tile = light.Tiles[f];
            for (var n = 0; n < 200; n++)
            {
                // a direction inside face f (its axis dominant), at a distance within the map's reach
                var across = new Vector2(random.NextSingle() * 1.98f - 0.99f, random.NextSingle() * 1.98f - 0.99f);
                var axis = f switch { 0 => Vector3.UnitX, 1 => -Vector3.UnitX, 2 => Vector3.UnitY, 3 => -Vector3.UnitY, 4 => Vector3.UnitZ, _ => -Vector3.UnitZ };
                var side1 = MathF.Abs(axis.X) > 0 ? Vector3.UnitY : Vector3.UnitX;
                var side2 = Vector3.Cross(axis, side1);
                var dir = axis + across.X * side1 + across.Y * side2;
                var distance = near * 1.1f + random.NextSingle() * (far - near) * 0.9f;
                var p = point.Position + dir * distance;
                var expected = FaceToAtlas(p, point.Position, atOrigin[f], tile, 4096);
                var (face, su, sv, depth) = PointLookup(u, 1, point.Position, p);
                Assert.Equal(f, face);
                Assert.True(MathF.Abs(su - expected.X) < 2e-5f && MathF.Abs(sv - expected.Y) < 2e-5f,
                    $"face {f}: uv {su},{sv} for {expected.X},{expected.Y}");
                var w = Vector3.Dot(p - point.Position, axis);
                Assert.True(MathF.Abs(depth - expected.Z) < 1e-4f + 2 * dError / w, $"face {f}: depth {depth} for {expected.Z}");
            }
        }
    }

    [Fact]
    public void Directional_and_spot_tiles_together_are_limited_to_six_the_faces_of_point_lights_are_not()
    {
        Assert.Equal(6, ShadowSet.MaxReceivedMatrixTiles);
        var spotFace = ShadowMaths.SpotMatrix(new Light { Kind = LightKind.Spot, Direction = Vector3.UnitZ, Range = 10 })!.Value;
        var sunFace = Matrix4x4.CreateOrthographic(2, 2, -1, 1);
        var rect = new Rect(0, 0, 64, 64);
        var set = new ShadowSet();
        set.Begin(null, 4096);
        for (var i = 0; i < 3; i++)
        {
            var sun = set.AddLight(i, LightKind.Directional, 1);
            for (var k = 0; k < 3; k++) sun.AddTile(sunFace, rect, 10 * (k + 1));
        }
        set.AddLight(3, LightKind.Spot, 1).AddTile(spotFace, rect);
        var u = ClassicShader.ShadowUniforms.Of(set);
        Assert.Equal([0f, 1f, -1f, -1f], u.Slots.Select(s => s.X));     // two suns fill the six; the third and the spot wait
        Assert.Equal(6, u.MatrixTiles);

        // a sun, a spot and a point: matrix tiles first in the arrays (rows at 3 x tile), the faces after them
        set.Begin(null, 4096);
        var a = set.AddLight(0, LightKind.Point, 1);
        for (var f = 0; f < 6; f++) a.AddTile(spotFace, new Rect(64 * f, 64, 64, 64));
        var b = set.AddLight(1, LightKind.Directional, 1);
        for (var k = 0; k < 3; k++) b.AddTile(sunFace, rect, 10 * (k + 1));
        set.AddLight(2, LightKind.Spot, 1).AddTile(spotFace, rect);
        u = ClassicShader.ShadowUniforms.Of(set);
        Assert.Equal(3, u.Lights);
        Assert.Equal(10, u.Tiles);
        Assert.Equal(4, u.MatrixTiles);
        Assert.Equal(new Vector4(0, 4, 1, 1f / 4096), u.Slots[0]);       // the point light's faces: tiles 4 to 9
        Assert.Equal(new Vector4(1, 0, 1, 1f / 4096), u.Slots[1]);
        Assert.Equal(new Vector4(2, 3, 1, 1f / 4096), u.Slots[2]);
        Assert.Equal(a.Tiles[0].UvBounds, u.Rects[4]);
        Assert.Equal(a.Tiles[5].UvBounds, u.Rects[9]);
    }

    [Fact]
    public void The_numbers_sent_give_the_shader_each_tiles_atlas_coordinates_and_depth()
    {
        var set = HandMadeSet(out _, out var spot, out var point);
        var u = ClassicShader.ShadowUniforms.Of(set);
        Assert.Equal(3, u.Lights);
        Assert.Equal(10, u.Tiles);
        Assert.Equal(ShadowSet.MaxReceivedLights, u.Slots.Length);
        Assert.Equal(ShadowSet.MaxReceivedTiles, u.Rects.Length);
        Assert.Equal(3 * ShadowSet.MaxReceivedMatrixTiles, u.Rows.Length);   // no rows for a point light's faces
        Assert.Equal(4, u.MatrixTiles);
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
                float x, y, z, depth;
                if (u.Params[slot].W is > 1.5f and < 2.5f)
                {
                    // a point light's face: worked out from the light's position, as the shader does
                    (var f, x, y, depth) = PointLookup(u, slot, point.Position, p);
                    if (f != t - (int)u.Slots[slot].Y) continue;          // on another face's side of an edge
                }
                else if (u.Params[slot].W < 1.5f)
                {
                    (x, y, z) = (Dot(p, u.Rows[3 * t]), Dot(p, u.Rows[3 * t + 1]), Dot(p, u.Rows[3 * t + 2]));
                    depth = z;                                                // directional: the third row is the depth
                }
                else
                {
                    (x, y, z) = (Dot(p, u.Rows[3 * t]), Dot(p, u.Rows[3 * t + 1]), Dot(p, u.Rows[3 * t + 2]));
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
        using var atlas = RenderTarget.CreateDepthOnly(4096, 4096);
        atlas.DepthTexture.Compare = true;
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
