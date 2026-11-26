using System.Numerics;

namespace Bolt.SmokeTests;

/// <summary>
/// The classic shader's texture layers, alpha test, sphere maps, fog and wireframe, drawn into a 64x64 render target and
/// compared with <see cref="ClassicReference"/> within 2 per channel. Textures are tiny, nearest-filtered and repeating,
/// so the expected texel is exact. The camera sits at the origin looking along +Z; a quad facing it fills the view, so
/// texture coordinates are a linear function of the pixel (see <see cref="UvAt"/>). Opens a window on screen (the shared
/// one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class TexturingSmokeTests(GpuFixture fixture)
{
    private const int Size = 64;
    private const float S = 2, Z = 2;   // the quad's half-size and distance

    private Window w => fixture.Window;

    private static void Gpu(Action test) => GpuThread.Run(test);

    private static void Near(Color expected, Color actual, string what = "")
    {
        bool near = Math.Abs(expected.R - actual.R) <= 2 && Math.Abs(expected.G - actual.G) <= 2
            && Math.Abs(expected.B - actual.B) <= 2 && Math.Abs(expected.A - actual.A) <= 2;
        Assert.True(near, $"Expected {expected} but read {actual}{what}.");
    }

    private static void NearRgb(Color expected, Color actual, string what = "") =>
        Near(expected with { A = 255 }, actual with { A = 255 }, what);

    private static readonly Vector3 Toward = new(0, 0, -1);

    // Four texels of different colour and alpha: top-left, top-right, bottom-left, bottom-right.
    private static readonly Color[] Four =
        [new(200, 100, 50, 128), new(30, 220, 140, 255), new(250, 250, 10, 64), new(90, 40, 180, 200)];
    private static readonly Color[] Other =
        [new(20, 60, 100, 50), new(120, 10, 30, 230), new(70, 70, 70, 100), new(10, 200, 90, 160)];

    // One pixel in each quarter of the view; with the plain mapping they show texels 0, 1, 2 and 3 of a 2x2 texture.
    private static readonly (int X, int Y)[] Quarters = [(16, 16), (48, 16), (16, 48), (48, 48)];

    /// <summary>
    /// A square of half-size <paramref name="s"/> at <paramref name="z"/> facing the camera, clockwise. Coordinate set 0
    /// runs from (0,0) at the top-left to (1,1) at the bottom-right; set 1 is the same turned half a turn.
    /// </summary>
    private static Mesh Quad(float s = S, float z = Z)
    {
        Vertex3D V(float x, float y, float u, float v) => new()
        {
            Position = new Vector3(x, y, z), Normal = Toward, Color = Color.White,
            TexCoord0 = new Vector2(u, v), TexCoord1 = new Vector2(1 - u, 1 - v),
        };
        return Mesh.Create([V(-s, s, 0, 0), V(s, s, 1, 0), V(s, -s, 1, 1), V(-s, -s, 0, 1)], [0u, 1u, 2u, 2u, 3u, 0u]);
    }

    /// <summary>The view shows the middle 80% of the square.</summary>
    private static Camera CameraFilling(float s = S, float z = Z) => new() { Zoom = 1.25f * z / s, Near = 0.05f, Far = 100 };

    /// <summary>Texture coordinates (both sets) under the centre of pixel (x, y) for <see cref="Quad"/> seen by <see cref="CameraFilling"/>.</summary>
    private static (Vector2 Uv0, Vector2 Uv1) UvAt(int x, int y)
    {
        float ndcX = (x + 0.5f) / Size * 2 - 1, ndcY = 1 - (y + 0.5f) / Size * 2;
        var uv = new Vector2(0.5f + 0.4f * ndcX, 0.5f - 0.4f * ndcY);
        return (uv, Vector2.One - uv);
    }

    private sealed record Image(Texture Texture, Color[] Pixels, int Width, int Height);

    private static Image Make(int width, int height, Color[] pixels)
    {
        var t = Texture.Create(width, height, pixels);
        t.Filter = TextureFilter.Nearest;
        t.Wrap = TextureWrap.Repeat;
        return new Image(t, pixels, width, height);
    }

    /// <summary>A lit grey surface: material 200 under ambient 60 and a light of 150 straight on (0.646 in every channel).</summary>
    private static (Material Material, SceneSettings Scene) LitGrey()
    {
        var scene = new SceneSettings { Ambient = new Color(60, 60, 60) };
        scene.Lights.Add(new Light { Kind = LightKind.Directional, Color = new Color(150, 150, 150), Direction = Vector3.UnitZ });
        return (new Material { Color = new Color(200, 200, 200) }, scene);
    }

    /// <summary>
    /// The reference for pixel (x, y) of <see cref="Quad"/>: the lit colour (the same at every vertex here), then each layer
    /// in use in order, then specular and fog.
    /// </summary>
    private static Color Expected(Material m, SceneSettings scene, Image[] images, int x, int y, Camera? fog = null, float z = Z,
        float s = S)
    {
        var (rgba, spec) = ClassicReference.Start(new Vector3(s, s, z), Toward, Color.White, Matrix4x4.Identity, m, scene, Vector3.Zero);
        var (uv0, uv1) = UvAt(x, y);
        foreach (var layer in m.Layers)
        {
            if (layer == null || layer.Blend == LayerBlend.None) continue;
            var image = images.Single(i => i.Texture == layer.Texture);
            var (u, v) = ClassicReference.Coordinates(layer, uv0, uv1, Toward);
            rgba = ClassicReference.Layer(rgba, layer.Blend, layer.HasAlpha || layer.Masked,ClassicReference.Texel(image.Pixels, image.Width, image.Height, u, v));
        }
        return ClassicReference.Finish(rgba, spec, fog, z);
    }

    private Color[] RenderAll(Mesh mesh, Material material, SceneSettings scene, Camera camera, Color? background = null,
        Matrix4x4? world = null)
    {
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(background ?? Color.Black);
        f.DrawMesh(mesh, material, world ?? Matrix4x4.Identity, camera, scene);
        var pixels = new Color[Size * Size];
        f.ReadPixels(0, 0, Size, Size, pixels);
        return pixels;
    }

    private static Color At(Color[] pixels, int x, int y) => pixels[y * Size + x];

    [Theory]
    [InlineData(LayerBlend.Alpha)]
    [InlineData(LayerBlend.Multiply)]
    [InlineData(LayerBlend.Add)]
    [InlineData(LayerBlend.Dot3)]
    [InlineData(LayerBlend.Multiply2x)]
    public void One_layer_of_each_blend_over_a_lit_grey_quad(LayerBlend blend) => Gpu(() => {
        using var quad = Quad();
        var image = Make(2, 2, Four);
        using var texture = image.Texture;
        var (m, scene) = LitGrey();
        m.Layers[0] = new TextureLayer { Texture = texture, Blend = blend };
        Assert.Equal(MaterialBlend.Replace, m.EffectiveBlend);
        var pixels = RenderAll(quad, m, scene, CameraFilling());
        foreach (var (x, y) in Quarters)
            Near(Expected(m, scene, [image], x, y), At(pixels, x, y), $" for {blend} at ({x},{y})");
        if (blend == LayerBlend.Multiply)
            Near(new Color(129, 65, 32, 255), Expected(m, scene, [image], 16, 16), " (reference: 0.646 * texel 0)");
    });

    [Fact] public void Two_layers_combine_in_order_and_alpha_multiplies_only_for_a_layer_with_alpha() => Gpu(() => {
        using var quad = Quad();
        var a = Make(2, 2, Four);
        var b = Make(2, 2, Other);
        using var ta = a.Texture;
        using var tb = b.Texture;
        var (m, scene) = LitGrey();
        m.Layers[0] = new TextureLayer { Texture = ta, Blend = LayerBlend.Multiply };   // no alpha: alpha stays 1
        m.Layers[1] = new TextureLayer { Texture = tb, Blend = LayerBlend.Add, HasAlpha = true };
        Assert.Equal(MaterialBlend.Replace, m.EffectiveBlend);   // two layers in use: no blending, alpha is written
        var pixels = RenderAll(quad, m, scene, CameraFilling());
        foreach (var (x, y) in Quarters)
            Near(Expected(m, scene, [a, b], x, y), At(pixels, x, y), $" at ({x},{y})");
        Assert.Equal(Other[0].A, Expected(m, scene, [a, b], 16, 16).A);
    });

    [Fact] public void A_layer_with_blend_None_between_two_others_is_skipped() => Gpu(() => {
        using var quad = Quad();
        var a = Make(2, 2, Four);
        var b = Make(2, 2, Other);
        var c = Make(1, 1, [new Color(40, 30, 20, 99)]);
        using var ta = a.Texture;
        using var tb = b.Texture;
        using var tc = c.Texture;
        var (m, scene) = LitGrey();
        m.Layers[0] = new TextureLayer { Texture = ta, Blend = LayerBlend.Multiply };
        m.Layers[1] = new TextureLayer { Texture = tb, Blend = LayerBlend.None, HasAlpha = true };
        m.Layers[2] = new TextureLayer { Texture = tc, Blend = LayerBlend.Add };
        var pixels = RenderAll(quad, m, scene, CameraFilling());
        foreach (var (x, y) in Quarters)
        {
            var expected = Expected(m, scene, [a, b, c], x, y);
            Assert.Equal(255, expected.A);
            Near(expected, At(pixels, x, y), $" at ({x},{y})");
        }
    });

    [Fact] public void Scale_offset_and_rotation_move_the_texture_as_Blitz3D_does() => Gpu(() => {
        using var quad = Quad();
        var image = Make(2, 2, Four);
        using var texture = image.Texture;
        var m = new Material { Effects = MaterialEffects.FullBright };
        var scene = new SceneSettings();
        var layer = new TextureLayer { Texture = texture, Scale = new Vector2(2, 2), Offset = new Vector2(0.5f, 0.5f), RotationDegrees = 90 };
        m.Layers[0] = layer;
        var pixels = RenderAll(quad, m, scene, CameraFilling());

        // The centre of the quad, (0.5, 0.5), maps to (-0.75, -0.25): the bottom-left texel.
        var (cu, cv) = ClassicReference.Coordinates(layer, new Vector2(0.5f, 0.5f), default, Toward);
        Assert.Equal(-0.75, cu, 6);
        Assert.Equal(-0.25, cv, 6);
        Near(Four[2] with { A = 255 }, At(pixels, 32, 32), " at the centre (bottom-left texel)");

        int checkedPixels = 0;
        for (int y = 4; y < Size; y += 9)
        {
            for (int x = 4; x < Size; x += 9)
            {
                var (u, v) = ClassicReference.Coordinates(layer, UvAt(x, y).Uv0, default, Toward);
                if (NearTexelEdge(u * 2) || NearTexelEdge(v * 2)) continue;
                NearRgb(Expected(m, scene, [image], x, y), At(pixels, x, y), $" at ({x},{y})");
                checkedPixels++;
            }
        }
        Assert.True(checkedPixels >= 20, $"only {checkedPixels} pixels were away from texel edges");
    });

    /// <summary>True when a coordinate in texels is within a tenth of a texel of an edge.</summary>
    private static bool NearTexelEdge(double t) => Math.Abs(t - Math.Round(t)) < 0.1;

    [Fact] public void The_second_coordinate_set_is_used_when_asked_for() => Gpu(() => {
        using var quad = Quad();
        var image = Make(2, 2, Four);
        using var texture = image.Texture;
        var m = new Material { Effects = MaterialEffects.FullBright };
        var scene = new SceneSettings();
        m.Layers[0] = new TextureLayer { Texture = texture, CoordSet = 1 };
        var pixels = RenderAll(quad, m, scene, CameraFilling());
        Near(Four[3] with { A = 255 }, At(pixels, 16, 16), " (set 1 is turned half a turn: top-left shows bottom-right)");
        foreach (var (x, y) in Quarters)
            Near(Expected(m, scene, [image], x, y), At(pixels, x, y), $" at ({x},{y})");
    });

    [Theory]
    [InlineData(1f, false, true)]
    [InlineData(0.5f, false, true)]
    [InlineData(1f, true, true)]
    [InlineData(1f, false, false)]   // masked implies alpha (Blitz3D texture.cpp): transparent texels are cut all the same
    public void A_masked_layer_0_keeps_pixels_whose_alpha_is_above_128_times_the_alpha(float alpha, bool vertexAlpha, bool hasAlpha) => Gpu(() => {
        using var quad = Quad();
        // Alphas 0, 100, 200 and 255.
        Color[] texels = [new(255, 0, 0, 0), new(0, 255, 0, 100), new(0, 0, 255, 200), new(255, 255, 0, 255)];
        var image = Make(2, 2, texels);
        using var texture = image.Texture;
        var m = new Material
        {
            Alpha = alpha, Effects = MaterialEffects.FullBright | (vertexAlpha ? MaterialEffects.VertexAlpha : 0),
        };
        m.Layers[0] = new TextureLayer { Texture = texture, Masked = true, HasAlpha = hasAlpha };
        var scene = new SceneSettings();
        var bg = new Color(10, 120, 60);
        var pixels = RenderAll(quad, m, scene, CameraFilling(), bg);

        bool[] kept = new bool[4];
        for (int i = 0; i < 4; i++)
        {
            var (x, y) = Quarters[i];
            var src = Expected(m, scene, [image], x, y);
            kept[i] = ClassicReference.PassesAlphaTest(m, src.A / 255.0);
            Color expected = bg;
            if (kept[i])
            {
                // Replace when nothing needs blending, otherwise alpha blending over the background.
                double a = m.EffectiveBlend == MaterialBlend.Replace ? 1 : src.A / 255.0;
                expected = new Color(ClassicReference.Byte((src.R * a + bg.R * (1 - a)) / 255), ClassicReference.Byte((src.G * a + bg.G * (1 - a)) / 255),
                    ClassicReference.Byte((src.B * a + bg.B * (1 - a)) / 255));
            }
            NearRgb(expected, At(pixels, x, y), $" for texel alpha {texels[i].A} ({(kept[i] ? "kept" : "cut")})");
        }
        // Alpha 1 or 0.5: texel alpha above 128 survives (the reference scales with the alpha). Vertex alpha: above 0.
        Assert.Equal(vertexAlpha ? new[] { false, true, true, true } : [false, false, true, true], kept);
    });

    /// <summary>
    /// Where the alpha comes from, as real Blitz3D 1.98 draws it (oracle pixel probe, 2026-11-26): a quad with red vertex
    /// colours of alpha 0.5 (stored 127), material colour green, over blue, full bright and lit by full ambient.
    /// Blitz3D printed: FX 3 alpha 1 = 255 0 0; FX 35 alpha 1 = 127 0 128; FX 33 alpha 1 = 0 255 0; FX 3, 35 alpha .5 =
    /// 127 0 128; FX 33 alpha .5 = 0 128 127; lit FX 2, 34 alpha .5 = 127 0 128; lit FX 32 alpha .5 = 0 128 127; FX 3, 35
    /// and lit FX 2, 34 with alpha .25 = 127 0 128 (vertex alpha .5) and 255 0 0 (vertex alpha 1). So with vertex colour
    /// the alpha is the vertex's alone (the material alpha only makes the surface blended), without it the material's
    /// alone, and vertex alpha (FX 32) only forces blending.
    /// </summary>
    [Theory]
    [InlineData(MaterialEffects.VertexColor, 1f, 127, true, 255, 0, 0)]
    [InlineData(MaterialEffects.VertexColor | MaterialEffects.VertexAlpha, 1f, 127, true, 127, 0, 128)]
    [InlineData(MaterialEffects.VertexAlpha, 1f, 127, true, 0, 255, 0)]
    [InlineData(MaterialEffects.VertexColor, 0.5f, 127, true, 127, 0, 128)]
    [InlineData(MaterialEffects.VertexColor | MaterialEffects.VertexAlpha, 0.5f, 127, true, 127, 0, 128)]
    [InlineData(MaterialEffects.VertexAlpha, 0.5f, 127, true, 0, 128, 127)]
    [InlineData(MaterialEffects.VertexColor, 0.5f, 127, false, 127, 0, 128)]
    [InlineData(MaterialEffects.VertexColor | MaterialEffects.VertexAlpha, 0.5f, 127, false, 127, 0, 128)]
    [InlineData(MaterialEffects.VertexAlpha, 0.5f, 127, false, 0, 128, 127)]
    [InlineData(MaterialEffects.VertexColor, 0.25f, 127, true, 127, 0, 128)]
    [InlineData(MaterialEffects.VertexColor | MaterialEffects.VertexAlpha, 0.25f, 127, true, 127, 0, 128)]
    [InlineData(MaterialEffects.VertexColor, 0.25f, 127, false, 127, 0, 128)]
    [InlineData(MaterialEffects.VertexColor | MaterialEffects.VertexAlpha, 0.25f, 127, false, 127, 0, 128)]
    [InlineData(MaterialEffects.VertexColor, 0.25f, 255, true, 255, 0, 0)]
    [InlineData(MaterialEffects.VertexColor | MaterialEffects.VertexAlpha, 0.25f, 255, true, 255, 0, 0)]
    [InlineData(MaterialEffects.VertexColor, 0.25f, 255, false, 255, 0, 0)]
    public void Vertex_alpha_is_read_only_with_vertex_colour_and_then_alone(MaterialEffects effects, float alpha,
        int vertexAlpha, bool fullBright, int r, int g, int b) => Gpu(() => {
        Vertex3D V(float x, float y) => new()
        {
            Position = new Vector3(x, y, Z), Normal = Toward, Color = new Color(255, 0, 0, (byte)vertexAlpha),
        };
        using var quad = Mesh.Create([V(-S, S), V(S, S), V(S, -S), V(-S, -S)], [0u, 1u, 2u, 2u, 3u, 0u]);
        var m = new Material
        {
            Rgb = new Vector3(0, 1, 0), Alpha = alpha,
            Effects = effects | (fullBright ? MaterialEffects.FullBright : MaterialEffects.None),
        };
        var scene = new SceneSettings { AmbientRgb = Vector3.One };
        var pixels = RenderAll(quad, m, scene, CameraFilling(), new Color(0, 0, 255));
        NearRgb(new Color((byte)r, (byte)g, (byte)b), At(pixels, Size / 2, Size / 2), " (Blitz3D 1.98's pixel)");
        var reference = ClassicReference.Shade(Vector3.Zero, Toward, new Color(255, 0, 0, (byte)vertexAlpha), Matrix4x4.Identity, m,
            scene, Vector3.Zero);
        var expectedAlpha = (effects & MaterialEffects.VertexColor) != 0 ? vertexAlpha : ClassicReference.Byte(alpha);
        Assert.Equal(expectedAlpha, reference.A);
    });

    [Theory]
    [InlineData(0f, 100f)]
    [InlineData(-1f, 100f)]
    [InlineData(1f, 1f)]
    public void A_camera_with_near_at_or_below_0_or_far_equal_to_near_draws_nothing(float near, float far) => Gpu(() => {
        using var quad = Quad();
        var camera = CameraFilling();
        camera.Near = near;
        camera.Far = far;
        var pixels = RenderAll(quad, new Material { Effects = MaterialEffects.FullBright }, new SceneSettings(), camera,
            new Color(0, 0, 255));
        Assert.All(pixels, p => NearRgb(new Color(0, 0, 255), p, $" (near {near}, far {far})"));
    });

    [Fact] public void A_sphere_map_takes_its_coordinates_from_the_camera_space_normal() => Gpu(() => {
        using var sphere = LightingSmokeTests.Sphere(radius: 1.5f, z: 3, segments: 16, rings: 12);
        // 3x3 texels, all different, so the middle of the view shows exactly the centre texel.
        var texels = Enumerable.Range(0, 9).Select(i => new Color((byte)(i * 25 + 20), (byte)(240 - i * 20), (byte)(i % 3 * 100 + 30))).ToArray();
        var image = Make(3, 3, texels);
        using var texture = image.Texture;
        var m = new Material { Effects = MaterialEffects.FullBright };
        m.Layers[0] = new TextureLayer { Texture = texture, SphereMap = true, Scale = new Vector2(7, 3), Offset = new Vector2(0.3f, 0) };
        var camera = new Camera { Zoom = 1, Near = 0.05f, Far = 100 };
        var pixels = RenderAll(sphere, m, new SceneSettings(), camera);
        Near(texels[4], At(pixels, 32, 32), " at the centre (normal toward the camera: centre texel)");
        Near(texels[5], At(pixels, 46, 32), " right of centre (normal to the right: right column)");
        Near(texels[1], At(pixels, 32, 17), " above the centre (normal up: top row)");

        // Turning the camera turns the camera-space normals: half a turn about Z swaps right and left, top and bottom.
        camera.View = Matrix4x4.CreateRotationZ(MathF.PI);
        pixels = RenderAll(sphere, m, new SceneSettings(), camera);
        Near(texels[4], At(pixels, 32, 32), " at the centre, camera turned");
        Near(texels[5], At(pixels, 46, 32), " right of centre, camera turned (still the right column: the picture turns too)");
    });

    [Fact] public void Specular_is_added_after_the_layers() => Gpu(() => {
        // A small, distant square near the light's mirror direction: a strong white highlight on a dark texture.
        const float s = 0.2f, z = 4;
        using var quad = Quad(s, z);
        var image = Make(1, 1, [new Color(40, 40, 40)]);
        using var texture = image.Texture;
        var m = new Material { Color = new Color(100, 100, 100), Shininess = 0.5f };
        m.Layers[0] = new TextureLayer { Texture = texture };
        var scene = new SceneSettings { Ambient = Color.Black };
        scene.Lights.Add(new Light { Kind = LightKind.Directional, Color = new Color(100, 100, 100), Direction = Vector3.UnitZ });
        var expected = Expected(m, scene, [image], 32, 32, null, z, s);
        Assert.True(expected.R > 100, $"the reference should show the highlight undimmed by the texture, got {expected}");
        Near(expected, RenderAll(quad, m, scene, CameraFilling(s, z))[32 * Size + 32]);
    });

    [Theory]
    [InlineData(2f, false, "near")]
    [InlineData(4f, false, "middle")]
    [InlineData(6f, false, "far")]
    [InlineData(7f, false, "beyond far")]
    [InlineData(4f, true, "middle, NoFog")]
    public void Linear_fog_by_view_depth_after_texturing_and_specular(float z, bool noFog, string where) => Gpu(() => {
        using var quad = Quad(z, z);   // fills the same view at every distance
        var image = Make(2, 2, Four);
        using var texture = image.Texture;
        var (m, scene) = LitGrey();
        m.Shininess = 0.2f;
        m.Effects = noFog ? MaterialEffects.NoFog : 0;
        m.Layers[0] = new TextureLayer { Texture = texture };
        var camera = CameraFilling(z, z);
        camera.Fog = FogMode.Linear;
        camera.FogNear = 2;
        camera.FogFar = 6;
        camera.FogColor = new Color(0, 100, 200);
        var pixels = RenderAll(quad, m, scene, camera);
        foreach (var (x, y) in Quarters)
        {
            var expected = Expected(m, scene, [image], x, y, noFog ? null : camera, z, s: z);
            Near(expected, At(pixels, x, y), $" {where} at ({x},{y})");
        }
        if (where is "far" or "beyond far") Near(new Color(0, 100, 200), At(pixels, 16, 16), " (all fog)");
        if (where == "middle")
        {
            var clear = Expected(m, scene, [image], 16, 16, null, z, s: z);
            Near(new Color((byte)((clear.R + 1) / 2), (byte)((clear.G + 101) / 2), (byte)((clear.B + 201) / 2)),
                Expected(m, scene, [image], 16, 16, camera, z, s: z), " (reference: half the colour, half the fog)");
        }
    });

    [Fact] public void Fog_is_evaluated_per_pixel() => Gpu(() => {
        // A floor from depth 2 to 10 with vertices only at its ends: per-vertex fog would be 1 and 0 there and
        // interpolate to 0.5 at depth 6, where the fog is in fact complete.
        Vertex3D V(float x, float z) => new() { Position = new Vector3(x, -1, z), Normal = Vector3.UnitY, Color = Color.White };
        using var floor = Mesh.Create([V(-20, 2), V(20, 2), V(20, 10), V(-20, 10)], [0u, 1u, 2u, 2u, 3u, 0u]);
        var m = new Material { Effects = MaterialEffects.FullBright | MaterialEffects.TwoSided };
        var camera = new Camera { Zoom = 1, Near = 0.05f, Far = 100, Fog = FogMode.Linear, FogNear = 2, FogFar = 6, FogColor = Color.Black };
        var pixels = RenderAll(floor, m, new SceneSettings(), camera, new Color(255, 0, 0));
        foreach (int y in new[] { 36, 38, 40, 44, 46 })   // the floor covers rows 35.2 (depth 10) to 47.5 (depth 2)
        {
            float ndcY = 1 - (y + 0.5f) / Size * 2;
            double depth = 1 / -ndcY;   // the floor at y = -1 seen through this row (zoom 1, square view)
            var expected = ClassicReference.Finish([1, 1, 1, 1], 0, camera, depth);
            NearRgb(expected, At(pixels, 32, y), $" at row {y} (depth {depth:F2})");
        }
    });

    [Fact] public void Layers_read_a_render_targets_texture_the_right_way_up() => Gpu(() => {
        using var quad = Quad();
        using var source = RenderTarget.Create(8, 8);
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(source);
        f.Clear(Color.Blue);
        f.DrawRectangle(new Rect(0, 0, 8, 4), Color.Red);   // top half red
        f.SetTarget(rt);
        f.Clear(Color.Black);
        var m = new Material { Effects = MaterialEffects.FullBright };
        m.Layers[0] = new TextureLayer { Texture = source.Texture };
        f.DrawMesh(quad, m, Matrix4x4.Identity, CameraFilling(), new SceneSettings());
        var pixels = new Color[Size * Size];
        f.ReadPixels(0, 0, Size, Size, pixels);
        Near(Color.Red, At(pixels, 32, 12), " (top)");
        Near(Color.Blue, At(pixels, 32, 52), " (bottom)");
    });

    // ---- Wireframe ----

    /// <summary>
    /// A cube from (-1,-1,3) to (1,1,5), four vertices per face, clockwise from outside. Seen from the origin only the
    /// front face (z = 3, pixels 21.3 to 42.7) faces the camera; its diagonal runs from top-left to bottom-right. The
    /// back face's edges fall inside it (pixels 25.6 to 38.4).
    /// </summary>
    private static Mesh Cube()
    {
        Vector3[][] faces =
        [
            [new(-1, 1, 3), new(1, 1, 3), new(1, -1, 3), new(-1, -1, 3)],     // front
            [new(1, 1, 5), new(-1, 1, 5), new(-1, -1, 5), new(1, -1, 5)],     // back
            [new(-1, 1, 5), new(-1, 1, 3), new(-1, -1, 3), new(-1, -1, 5)],   // left
            [new(1, 1, 3), new(1, 1, 5), new(1, -1, 5), new(1, -1, 3)],       // right
            [new(-1, 1, 5), new(1, 1, 5), new(1, 1, 3), new(-1, 1, 3)],       // top
            [new(1, -1, 5), new(-1, -1, 5), new(-1, -1, 3), new(1, -1, 3)],   // bottom
        ];
        var vertices = new List<Vertex3D>();
        var indices = new List<uint>();
        foreach (var face in faces)
        {
            uint b = (uint)vertices.Count;
            vertices.AddRange(face.Select(p => new Vertex3D { Position = p, Normal = Toward, Color = Color.White }));
            indices.AddRange([b, b + 1, b + 2, b + 2, b + 3, b]);
        }
        return Mesh.Create(vertices.ToArray(), indices.ToArray());
    }

    /// <summary>Pixels well inside the front face: at least 3 pixels from its edges and from its diagonal.</summary>
    private static IEnumerable<(int X, int Y)> InsideFrontFace()
    {
        for (int y = 25; y <= 39; y++)
            for (int x = 25; x <= 39; x++)
                if (Math.Abs(x - y) >= 5) yield return (x, y);
    }

    [Fact] public void Wireframe_draws_only_the_edges_of_front_facing_triangles() => Gpu(() => {
        using var cube = Cube();
        var red = new Color(220, 30, 40);
        var m = new Material { Color = red, Effects = MaterialEffects.FullBright };
        var scene = new SceneSettings { Wireframe = true };
        var camera = new Camera { Zoom = 1, Near = 0.05f, Far = 100 };
        var pixels = RenderAll(cube, m, scene, camera);

        Near(red, At(pixels, 21, 36), " on the front face's left edge");
        Near(red, At(pixels, 36, 21), " on the front face's top edge");
        Near(red, At(pixels, 42, 30), " on the front face's right edge");
        Near(Color.Black, At(pixels, 32, 28), " in the middle of a front triangle");
        Near(Color.Black, At(pixels, 10, 10), " outside the cube");
        var backEdges = InsideFrontFace().Where(p => At(pixels, p.X, p.Y) != Color.Black).ToList();
        Assert.True(backEdges.Count == 0, $"edges of back-facing triangles were drawn at {string.Join(" ", backEdges.Take(5))}");

        // One pixel wide: across the left edge only column 21 is coloured.
        Near(Color.Black, At(pixels, 20, 36), " left of the left edge");
        Near(Color.Black, At(pixels, 23, 36), " two pixels inside the left edge");

        m.Effects |= MaterialEffects.TwoSided;
        pixels = RenderAll(cube, m, scene, camera);
        var drawn = InsideFrontFace().Where(p => At(pixels, p.X, p.Y) != Color.Black).ToList();
        Assert.True(drawn.Count > 20, $"with TwoSided the back face's edges should show, found {drawn.Count} pixels");
        Assert.All(drawn, p => Near(red, At(pixels, p.X, p.Y), $" at {p}"));
        Near(Color.Black, At(pixels, 32, 28), " inside a front triangle and a back one, TwoSided");
    });

    [Fact] public void Wireframe_follows_Mesh_Update_and_textures_the_edges() => Gpu(() => {
        using var quad = Quad();
        var image = Make(2, 2, Four);
        using var texture = image.Texture;
        var m = new Material { Effects = MaterialEffects.FullBright };
        m.Layers[0] = new TextureLayer { Texture = texture };
        var scene = new SceneSettings { Wireframe = true };
        var camera = CameraFilling();
        var pixels = RenderAll(quad, m, scene, camera);
        // The diagonal from top-left to bottom-right is an edge; the quad's outer edges are outside the view.
        Near(Four[3] with { A = 255 }, At(pixels, 44, 44), " on the diagonal (bottom-right texel)");
        Near(Color.Black, At(pixels, 48, 16), " inside a triangle");

        // Move the quad left by a quarter of the view: the diagonal moves with it, and the right edge comes into view
        // (at x = 1.2 of a visible 1.6: pixel 56, so the last pixel inside is 55).
        Vertex3D V(float x, float y, float u, float v) => new()
        {
            Position = new Vector3(x - 0.8f, y, Z), Normal = Toward, Color = Color.White, TexCoord0 = new Vector2(u, v),
        };
        quad.Update([V(-S, S, 0, 0), V(S, S, 1, 0), V(S, -S, 1, 1), V(-S, -S, 0, 1)], [0u, 1u, 2u, 2u, 3u, 0u]);
        pixels = RenderAll(quad, m, scene, camera);
        var row = Enumerable.Range(0, Size).Where(x => At(pixels, x, 32) != Color.Black).ToList();
        var diagonal = row.Where(x => x < 40).ToList();
        Assert.True(diagonal.Count is >= 1 and <= 3 && diagonal.All(x => x is >= 14 and <= 18) && row.Except(diagonal).SequenceEqual([55]),
            $"row 32 should cross the diagonal near x = 16 and the right edge at 55, found {string.Join(",", row)}");
    });
}
