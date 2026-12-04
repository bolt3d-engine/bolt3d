using System.Numerics;

namespace Bolt.SmokeTests;

/// <summary>
/// Texture roles on the GPU: normal maps and specular maps (<see cref="TextureRole"/>), drawn into a 64x64 render target
/// and compared with <see cref="ClassicReference"/> within 2 per channel, evaluated at the point under each pixel with
/// the normal the map should give. That normal is worked out here from the mesh: the texel decoded as
/// <c>(c - 128) / 127</c> per channel in the frame (direction of growing U, up as the picture is seen, the surface normal) the quad's
/// texture coordinates make in world space. The camera sits at the origin looking along +Z. Opens a window on screen
/// (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class NormalMapSmokeTests(GpuFixture fixture)
{
    private const int Size = 64;

    private Window w => fixture.Window;

    private static void Gpu(Action test) => GpuThread.Run(test);

    private static void Near(Color expected, Color actual, string what = "")
    {
        bool near = Math.Abs(expected.R - actual.R) <= 2 && Math.Abs(expected.G - actual.G) <= 2
            && Math.Abs(expected.B - actual.B) <= 2;
        Assert.True(near, $"Expected {expected} but read {actual}{what}.");
    }

    private static readonly Vector3 Toward = new(0, 0, -1);
    private static readonly uint[] QuadIndices = [0u, 1u, 2u, 2u, 3u, 0u];

    /// <summary>A texel that tilts the normal 45 degrees towards +X of the texture (the way U grows).</summary>
    private static readonly Color TiltRight = new(218, 128, 218);

    /// <summary>A texel that tilts the normal 45 degrees towards +Y of the texture (up as the picture is seen).</summary>
    private static readonly Color TiltUp = new(128, 218, 218);

    /// <summary>The flat normal map texel: the normal as it is.</summary>
    private static readonly Color Flat = new(128, 128, 255);

    /// <summary>
    /// A square of half-size 1 in the object's plane z = 0 facing -Z, clockwise as the camera sees it unmoved: top-left,
    /// top-right, bottom-right, bottom-left. U grows to the right (to the left when <paramref name="mirrorU"/>), V grows
    /// downwards, so the top of the picture is at the top of the square.
    /// </summary>
    private static Vertex3D[] Square(bool mirrorU = false)
    {
        Vertex3D V(float x, float y, float u, float v) => new()
        {
            Position = new Vector3(x, y, 0), Normal = Toward, Color = Color.White,
            TexCoord0 = new Vector2(mirrorU ? 1 - u : u, v),
        };
        return [V(-1, 1, 0, 0), V(1, 1, 1, 0), V(1, -1, 1, 1), V(-1, -1, 0, 1)];
    }

    private static Camera Cam() => new() { Zoom = 1.6f, Near = 0.05f, Far = 100 };

    private static Texture Uniform(Color color)
    {
        var t = Texture.Create(4, 4, Enumerable.Repeat(color, 16).ToArray());
        t.Wrap = TextureWrap.Repeat;
        return t;
    }

    private static Material WithNormalMap(Texture normalMap, Material? like = null)
    {
        var m = like ?? new Material { Color = new Color(220, 200, 180) };
        m.Layers[0] = new TextureLayer { Texture = normalMap, Role = TextureRole.NormalMap };
        return m;
    }

    private Color[] RenderAll(Mesh mesh, Material material, SceneSettings scene, Matrix4x4 world, Matrix4x4[]? bones = null)
    {
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        f.DrawMesh(mesh, material, world, Cam(), scene, bones: bones);
        var pixels = new Color[Size * Size];
        f.ReadPixels(0, 0, Size, Size, pixels);
        return pixels;
    }

    /// <summary>The texel as the shader decodes it: 128 is 0, 255 is 1, 1 is -1.</summary>
    private static Vector3 Decode(Color texel)
    {
        static float D(byte c) => Math.Clamp((c - 128f) / 127f, -1, 1);
        return new(D(texel.R), D(texel.G), D(texel.B));
    }

    /// <summary>The normal a uniform normal map gives the square under <paramref name="world"/>: the texel in the world
    /// frame of growing U, up in the picture (-V) and the surface normal.</summary>
    private static Vector3 BentNormal(Color texel, Matrix4x4 world, bool mirrorU)
    {
        Assert.True(Matrix4x4.Invert(world, out var inverse));
        var n = Vector3.Normalize(Vector3.TransformNormal(Toward, Matrix4x4.Transpose(inverse)));
        var tangent = Vector3.TransformNormal(mirrorU ? -Vector3.UnitX : Vector3.UnitX, world);
        var up = Vector3.TransformNormal(Vector3.UnitY, world);
        tangent = Vector3.Normalize(tangent - Vector3.Dot(tangent, n) * n);
        up = Vector3.Normalize(up - Vector3.Dot(up, n) * n);
        var d = Decode(texel);
        return Vector3.Normalize(tangent * d.X + up * d.Y + n * d.Z);
    }

    /// <summary>Pixels showing three object points of the square, each with the world point exactly under the pixel's centre.</summary>
    private static IEnumerable<(int X, int Y, Vector3 World)> Samples(Matrix4x4 world)
    {
        var viewProj = Cam().View * Cam().GetProjection(Size, Size);
        Assert.True(Matrix4x4.Invert(viewProj, out var inverseViewProj));
        Assert.True(Matrix4x4.Invert(world, out var inverseWorld));
        foreach (var target in new[] { new Vector2(0.37f, -0.21f), new Vector2(-0.52f, 0.44f), new Vector2(0.18f, 0.61f) })
        {
            var clip = Vector4.Transform(Vector3.Transform(new Vector3(target, 0), world), viewProj);
            int x = (int)((clip.X / clip.W + 1) / 2 * Size), y = (int)((1 - clip.Y / clip.W) / 2 * Size);
            float ndcX = (x + 0.5f) / Size * 2 - 1, ndcY = 1 - (y + 0.5f) / Size * 2;
            Vector3 Unproject(float z)
            {
                var h = Vector4.Transform(new Vector4(ndcX, ndcY, z, 1), inverseViewProj);
                return Vector3.Transform(new Vector3(h.X, h.Y, h.Z) / h.W, inverseWorld);
            }
            Vector3 a = Unproject(-1), b = Unproject(1);
            var p = a + (b - a) * (a.Z / (a.Z - b.Z));   // where the ray meets the plane z = 0
            yield return (x, y, Vector3.Transform(p, world));
        }
    }

    private static SceneSettings Scene(Light light, LightingMode mode = LightingMode.PerVertex)
    {
        var scene = new SceneSettings { Ambient = new Color(40, 40, 40), Lighting = mode };
        scene.Lights.Add(light);
        return scene;
    }

    private static readonly Light FromTheRight = new()
    {
        Kind = LightKind.Directional, Color = new Color(200, 200, 200), Direction = Vector3.Normalize(new Vector3(-1, -0.3f, 0.6f)),
    };

    private static readonly Light PointLight = new()
    {
        Kind = LightKind.Point, Color = new Color(110, 105, 100), Range = 2.5f, Position = new Vector3(-0.6f, 0.9f, 1.8f),
    };

    private static readonly Matrix4x4 Plain = Matrix4x4.CreateTranslation(0, 0, 3);

    /// <summary>Stretched, tipped back, turned about the view axis and moved: the texture's frame turns with it.</summary>
    private static readonly Matrix4x4 Turned = Matrix4x4.CreateScale(1.4f, 0.8f, 1) * Matrix4x4.CreateRotationZ(35 * MathF.PI / 180)
        * Matrix4x4.CreateRotationY(25 * MathF.PI / 180) * Matrix4x4.CreateRotationX(-15 * MathF.PI / 180)
        * Matrix4x4.CreateTranslation(0.2f, -0.1f, 3);

    /// <summary>Scaled by -1.3 along X (and moved): the entity is mirrored, so U grows towards -X in the world.</summary>
    private static readonly Matrix4x4 NegativelyScaled = Matrix4x4.CreateScale(-1.3f, 0.9f, 1) * Matrix4x4.CreateRotationZ(20 * MathF.PI / 180)
        * Matrix4x4.CreateTranslation(-0.1f, 0.1f, 3);

    [Theory]
    [InlineData("plain", false, false)]
    [InlineData("plain", false, true)]
    [InlineData("turned", false, false)]
    [InlineData("turned", false, true)]
    [InlineData("plain", true, false)]
    [InlineData("turned", true, true)]
    [InlineData("negative", false, false)]
    [InlineData("negative", true, true)]
    public void A_normal_map_that_tilts_every_normal_45_degrees_lights_the_square_as_the_tilted_normal_would(
        string placing, bool mirrorU, bool pointLight) => Gpu(() =>
    {
        var world = placing switch { "turned" => Turned, "negative" => NegativelyScaled, _ => Plain };
        bool turned = placing != "plain";
        using var mesh = Mesh.Create(Square(mirrorU), QuadIndices);
        using var map = Uniform(TiltRight);
        // A negatively scaled entity turns its triangles' winding over: drawn two-sided so it is not culled.
        var m = WithNormalMap(map, new Material
        {
            Color = new Color(220, 200, 180), Shininess = pointLight ? 0.2f : 0,
            Effects = placing == "negative" ? MaterialEffects.TwoSided : 0,
        });
        var scene = Scene(pointLight ? PointLight : FromTheRight);   // per vertex: a normal map is lit per pixel anyway
        var bent = BentNormal(TiltRight, world, mirrorU);
        var pixels = RenderAll(mesh, m, scene, world);
        foreach (var (x, y, p) in Samples(world))
        {
            var expected = ClassicReference.Shade(p, bent, Color.White, Matrix4x4.Identity, m, scene, Vector3.Zero);
            Near(expected, pixels[y * Size + x], $" at ({x},{y}), turned {turned}, mirrored {mirrorU}, point light {pointLight}");
            var unbent = ClassicReference.Shade(p, BentNormal(Flat, world, mirrorU), Color.White, Matrix4x4.Identity, m, scene, Vector3.Zero);
            Assert.True(Math.Abs(unbent.R - expected.R) + Math.Abs(unbent.G - expected.G) + Math.Abs(unbent.B - expected.B) > 30,
                $"The tilt should matter here: {unbent} against {expected}.");
        }
    });

    [Fact]
    public void Up_in_the_normal_map_is_up_as_the_picture_is_seen_for_a_texture_stored_top_down_or_bottom_up() => Gpu(() =>
    {
        using var mesh = Mesh.Create(Square(), QuadIndices);
        var light = new Light { Kind = LightKind.Directional, Color = new Color(200, 200, 200), Direction = Vector3.Normalize(new Vector3(0, -1, 0.5f)) };
        var scene = Scene(light);
        var bent = BentNormal(TiltUp, Plain, mirrorU: false);
        Assert.True(bent.Y > 0.6f, $"Up in the picture is +Y on the unmoved square: {bent}.");

        using var topDown = Uniform(TiltUp);
        using var bottomUp = Uniform(TiltUp);
        using var target = RenderTarget.CreateOver(bottomUp, RenderTargetDepth.None);   // stores it bottom-up, same picture
        Assert.False(topDown.IsBottomUp);
        Assert.True(bottomUp.IsBottomUp);
        foreach (var map in new[] { topDown, bottomUp })
        {
            var m = WithNormalMap(map);
            var pixels = RenderAll(mesh, m, scene, Plain);
            foreach (var (x, y, p) in Samples(Plain))
                Near(ClassicReference.Shade(p, bent, Color.White, Matrix4x4.Identity, m, scene, Vector3.Zero), pixels[y * Size + x],
                    $" at ({x},{y}), bottom-up {map.IsBottomUp}");
        }
    });

    [Fact]
    public void A_normal_map_stored_bottom_up_bends_the_top_of_the_picture_at_the_top_of_the_surface() => Gpu(() =>
    {
        // Top row tilts up, bottom row tilts down: the halves of the square must not swap whatever the row order.
        var tiltDown = new Color(128, 38, 218);
        using var mesh = Mesh.Create(Square(), QuadIndices);
        var light = new Light { Kind = LightKind.Directional, Color = new Color(200, 200, 200), Direction = Vector3.Normalize(new Vector3(0, -1, 0.5f)) };
        var scene = Scene(light);
        using var topDown = Texture.Create(1, 2, [TiltUp, tiltDown]);
        using var bottomUp = Texture.Create(1, 2, [TiltUp, tiltDown]);
        using var target = RenderTarget.CreateOver(bottomUp, RenderTargetDepth.None);
        Assert.True(bottomUp.IsBottomUp);
        foreach (var map in new[] { topDown, bottomUp })
        {
            map.Filter = TextureFilter.Nearest;
            var m = WithNormalMap(map);
            var pixels = RenderAll(mesh, m, scene, Plain);
            foreach (var (x, y, p) in Samples(Plain))
            {
                bool top = p.Y > 0;   // V < 0.5 on the square: the picture's top row
                var expected = ClassicReference.Shade(p, BentNormal(top ? TiltUp : tiltDown, Plain, false), Color.White,
                    Matrix4x4.Identity, m, scene, Vector3.Zero);
                Near(expected, pixels[y * Size + x], $" at ({x},{y}) on the {(top ? "top" : "bottom")} half, bottom-up {map.IsBottomUp}");
            }
            var upper = pixels[16 * Size + 32];
            var lower = pixels[48 * Size + 32];
            Assert.True(upper.R > lower.R + 30, $"The top half faces the light: {upper} against {lower}, bottom-up {map.IsBottomUp}.");
        }
    });

    [Fact]
    public void A_transparent_colour_layer_beside_a_normal_map_still_blends() => Gpu(() =>
    {
        using var mesh = Mesh.Create(Square(), QuadIndices);
        using var half = Uniform(new Color(200, 0, 0, 128));
        using var flat = Uniform(Flat);
        var m = new Material { Color = Color.White, Effects = MaterialEffects.FullBright };
        m.Layers[0] = new TextureLayer { Texture = half, HasAlpha = true };
        m.Layers[1] = new TextureLayer { Texture = flat, Role = TextureRole.NormalMap };
        Assert.Equal(MaterialBlend.Alpha, m.EffectiveBlend);
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(new Color(0, 0, 200));
        f.DrawMesh(mesh, m, Plain, Cam(), new SceneSettings());
        var pixels = new Color[Size * Size];
        f.ReadPixels(0, 0, Size, Size, pixels);
        var middle = pixels[32 * Size + 32];
        Assert.True(Math.Abs(middle.R - 100) <= 2 && middle.G <= 2 && Math.Abs(middle.B - 100) <= 2,
            $"Half the red over the blue background: read {middle}.");
    });

    [Theory]
    [InlineData(LayerBlend.Alpha)]
    [InlineData(LayerBlend.Dot3)]
    [InlineData(LayerBlend.Multiply2x)]
    public void A_role_layer_adds_no_colour_whatever_its_blend(LayerBlend blend) => Gpu(() =>
    {
        using var mesh = Mesh.Create(Square(), QuadIndices);
        using var picture = Texture.Create(2, 2, [new Color(200, 100, 50), new Color(30, 220, 140), new Color(250, 250, 10), new Color(90, 40, 180)]);
        picture.Filter = TextureFilter.Nearest;
        using var flat = Uniform(Flat);
        using var white = Uniform(Color.White);
        var scene = Scene(FromTheRight, LightingMode.PerPixel);
        var colour = new Material { Color = new Color(200, 200, 200), Shininess = 0.4f };
        colour.Layers[0] = new TextureLayer { Texture = picture };
        var expected = RenderAll(mesh, colour, scene, Plain);
        foreach (var (role, map) in new[] { (TextureRole.NormalMap, flat), (TextureRole.SpecularMap, white) })
        {
            var both = new Material { Color = colour.Color, Shininess = colour.Shininess };
            both.Layers[0] = new TextureLayer { Texture = picture };
            both.Layers[1] = new TextureLayer { Texture = map, Role = role, Blend = blend };
            var actual = RenderAll(mesh, both, scene, Plain);
            for (int i = 0; i < expected.Length; i++)
                Near(expected[i], actual[i], $" at ({i % Size},{i / Size}), {role} with blend {blend}");
        }
    });

    [Fact]
    public void A_flat_normal_map_changes_nothing_against_lighting_per_pixel() => Gpu(() =>
    {
        using var mesh = Mesh.Create(Square(), QuadIndices);
        using var map = Uniform(Flat);
        var scene = Scene(PointLight, LightingMode.PerPixel);
        // 128 decodes to exactly 0, so the flat texel is the normal itself: even sharp highlights match to within one
        // step of 255 (the bent normal is normalised once more).
        foreach (float shininess in new[] { 0.3f, 0.8f })
        {
            var plain = new Material { Color = new Color(220, 200, 180), Shininess = shininess };
            var mapped = WithNormalMap(map, new Material { Color = new Color(220, 200, 180), Shininess = shininess });
            foreach (var world in new[] { Plain, Turned })
            {
                var expected = RenderAll(mesh, plain, scene, world);
                var actual = RenderAll(mesh, mapped, scene, world);
                Assert.True(expected.Count(c => c != Color.Black) > 1000, "The square should cover much of the target.");
                for (int i = 0; i < expected.Length; i++)
                {
                    var (e, a) = (expected[i], actual[i]);
                    Assert.True(Math.Abs(e.R - a.R) <= 1 && Math.Abs(e.G - a.G) <= 1 && Math.Abs(e.B - a.B) <= 1,
                        $"Expected {e} but read {a} at ({i % Size},{i / Size}), shininess {shininess}.");
                }
            }
        }
    });

    [Fact]
    public void A_specular_map_half_black_half_white_gives_a_highlight_on_the_white_half_only() => Gpu(() =>
    {
        using var mesh = Mesh.Create(Square(), QuadIndices);
        using var map = Texture.Create(2, 1, [Color.Black, Color.White]);
        map.Filter = TextureFilter.Nearest;
        var m = new Material { Color = new Color(150, 150, 150), Shininess = 0.5f };
        m.Layers[0] = new TextureLayer { Texture = map, Role = TextureRole.SpecularMap };
        var scene = Scene(new Light { Kind = LightKind.Directional, Color = new Color(120, 120, 120), Direction = Vector3.UnitZ });
        var pixels = RenderAll(mesh, m, scene, Plain);
        var dull = new Material { Color = m.Color };
        foreach (var (x, y, p) in Samples(Plain).Append((20, 32, Point(20, 32))).Append((44, 32, Point(44, 32))))
        {
            bool white = p.X > 0;   // U grows to the right: the right half shows the white texel
            var expected = ClassicReference.Shade(p, Toward, Color.White, Matrix4x4.Identity, white ? m : dull, scene, Vector3.Zero);
            Near(expected, pixels[y * Size + x], $" at ({x},{y}) on the {(white ? "white" : "black")} half");
        }
        var left = pixels[32 * Size + 20];
        var right = pixels[32 * Size + 44];
        Assert.True(right.R > left.R + 40, $"The white half should shine: {right} against {left}.");

        static Vector3 Point(int x, int y)
        {
            var camera = Cam();
            float ndcX = (x + 0.5f) / Size * 2 - 1, ndcY = 1 - (y + 0.5f) / Size * 2;
            return new Vector3(ndcX * 3 / camera.Zoom, ndcY * 3 / camera.Zoom, 3);
        }
    });

    [Fact]
    public void A_skinned_mesh_with_a_normal_map_is_bent_as_the_same_mesh_placed_by_its_world_matrix() => Gpu(() =>
    {
        var square = Square();
        var all = new BoneWeights { B0 = 0, W0 = 1 };
        using var skinned = Mesh.CreateSkinned(square, [all, all, all, all], QuadIndices);
        using var plain = Mesh.Create(square, QuadIndices);
        using var map = Uniform(TiltRight);
        var m = WithNormalMap(map);
        var scene = Scene(FromTheRight);
        var bone = Matrix4x4.CreateRotationZ(50 * MathF.PI / 180) * Matrix4x4.CreateRotationY(20 * MathF.PI / 180);
        var expected = RenderAll(plain, m, scene, bone * Plain);
        var actual = RenderAll(skinned, m, scene, Plain, [bone]);
        Assert.True(expected.Count(c => c != Color.Black) > 1000, "The square should cover much of the target.");
        int differing = 0;
        for (int i = 0; i < expected.Length; i++)
        {
            var (e, a) = (expected[i], actual[i]);
            if (Math.Abs(e.R - a.R) > 2 || Math.Abs(e.G - a.G) > 2 || Math.Abs(e.B - a.B) > 2) differing++;
        }
        Assert.True(differing <= 8, $"{differing} pixels differ (edges may differ by a pixel)");
        foreach (var (x, y, p) in Samples(bone * Plain))
            Near(ClassicReference.Shade(p, BentNormal(TiltRight, bone * Plain, false), Color.White, Matrix4x4.Identity, m, scene, Vector3.Zero),
                actual[y * Size + x], $" skinned at ({x},{y})");
    });

    [Fact]
    public void The_dot3_blend_of_a_colour_layer_gives_its_old_pixels_beside_a_role_layer() => Gpu(() =>
    {
        // DOT3 is a colour blend (the old bump mapping): a flat normal map beside it must leave its pixels as they are
        // with the same lighting per pixel, and the normal map itself adds no colour.
        Vertex3D V(float x, float y, float u, float v) => new()
            { Position = new Vector3(x, y, 0), Normal = Toward, Color = Color.White, TexCoord0 = new Vector2(u, v) };
        using var mesh = Mesh.Create([V(-1, 1, 0, 0), V(1, 1, 1, 0), V(1, -1, 1, 1), V(-1, -1, 0, 1)], QuadIndices);
        using var bumps = Texture.Create(2, 2, [new Color(200, 100, 50), new Color(30, 220, 140), new Color(250, 250, 10), new Color(90, 40, 180)]);
        bumps.Filter = TextureFilter.Nearest;
        using var flat = Uniform(Flat);
        var scene = Scene(FromTheRight, LightingMode.PerPixel);
        var dot3 = new Material { Color = new Color(200, 200, 200) };
        dot3.Layers[0] = new TextureLayer { Texture = bumps, Blend = LayerBlend.Dot3 };
        var old = RenderAll(mesh, dot3, scene, Plain);
        Assert.True(old.Distinct().Count() >= 3, "DOT3 of four texels gives several colours.");

        foreach (var at in new[] { 0, 1 })
        {
            var both = new Material { Color = new Color(200, 200, 200) };
            both.Layers[at] = new TextureLayer { Texture = bumps, Blend = LayerBlend.Dot3 };
            both.Layers[1 - at] = new TextureLayer { Texture = flat, Role = TextureRole.NormalMap, Blend = LayerBlend.Add };
            var pixels = RenderAll(mesh, both, scene, Plain);
            for (int i = 0; i < old.Length; i++)
                Near(old[i], pixels[i], $" at ({i % Size},{i / Size}) with the normal map in layer {1 - at}");
        }
    });
}
