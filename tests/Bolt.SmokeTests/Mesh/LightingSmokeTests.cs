using System.Numerics;

namespace Bolt.SmokeTests;

/// <summary>
/// <see cref="Frame.DrawMesh"/> and the classic shader's lighting, drawn into a 64x64 render target and compared with
/// <see cref="ClassicReference"/> within 2 per channel. The camera sits at the origin looking along +Z (identity view);
/// a quad in a plane of constant Z faces it. With per-vertex lighting the reference is evaluated at a corner: the
/// tests place lights so all four corners get the same colour, which is then the colour of every pixel. Opens a window
/// on screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class LightingSmokeTests(GpuFixture fixture)
{
    private const int Size = 64;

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

    private static readonly Vector3 Toward = new(0, 0, -1);   // a normal facing the camera

    private static Vertex3D V(float x, float y, float z, Vector3 normal, Color? color = null) =>
        new() { Position = new Vector3(x, y, z), Normal = normal, Color = color ?? Color.White };

    /// <summary>
    /// A square with half-size <paramref name="s"/> in the plane at <paramref name="z"/>: vertices top-left, top-right,
    /// bottom-right, bottom-left; triangles (0,1,2) and (2,3,0), clockwise as the camera sees them unless
    /// <paramref name="backFacing"/>.
    /// </summary>
    private static Mesh Quad(float s, float z, Vector3? normal = null, Color? color = null, bool backFacing = false,
        Vector3[]? normals = null)
    {
        Vector3 N(int i) => normals?[i] ?? normal ?? Toward;
        Vertex3D[] v = [V(-s, s, z, N(0), color), V(s, s, z, N(1), color), V(s, -s, z, N(2), color), V(-s, -s, z, N(3), color)];
        return Mesh.Create(v, backFacing ? [0u, 2u, 1u, 2u, 0u, 3u] : [0u, 1u, 2u, 2u, 3u, 0u]);
    }

    /// <summary>A camera at the origin whose view is filled by a square of half-size <paramref name="s"/> at <paramref name="z"/>.</summary>
    private static Camera CameraFilling(float s, float z) => new() { Zoom = 1.25f * z / s, Near = 0.05f, Far = 100 };

    private static Color Corner(float s, float z, Material m, SceneSettings scene, Vector3? normal = null, Color? color = null) =>
        ClassicReference.Shade(new Vector3(s, s, z), normal ?? Toward, color ?? Color.White, Matrix4x4.Identity, m, scene, Vector3.Zero);

    /// <summary>Draws the mesh into a fresh 64x64 target cleared to <paramref name="background"/> and reads one pixel.</summary>
    private Color Render(Mesh mesh, Material material, SceneSettings scene, Camera camera, Color? background = null,
        int x = Size / 2, int y = Size / 2, Matrix4x4? world = null)
    {
        Color[] pixels = RenderAll(mesh, material, scene, camera, background, world);
        return pixels[y * Size + x];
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

    private static SceneSettings Scene(Color ambient, params Light[] lights)
    {
        var scene = new SceneSettings { Ambient = ambient };
        scene.Lights.AddRange(lights);
        return scene;
    }

    private static Light Directional(Color color, Vector3? direction = null) =>
        new() { Kind = LightKind.Directional, Color = color, Direction = direction ?? Vector3.UnitZ };

    [Fact] public void Ambient_only_lights_the_material_colour() => Gpu(() => {
        using var quad = Quad(2, 2);
        var m = new Material { Color = new Color(200, 150, 100) };
        var scene = Scene(new Color(100, 60, 30));
        var expected = Corner(2, 2, m, scene);
        Near(expected, Render(quad, m, scene, CameraFilling(2, 2)));
        Near(new Color(78, 35, 12), expected, " (reference sanity: 200*100/255, 150*60/255, 100*30/255)");
    });

    [Theory]
    [InlineData(0)]
    [InlineData(45)]
    [InlineData(90)]
    public void A_directional_light_follows_the_cosine_of_its_angle(int degrees) => Gpu(() => {
        using var quad = Quad(2, 2);
        float a = degrees * MathF.PI / 180;
        var m = new Material { Color = new Color(255, 128, 64) };
        var scene = Scene(new Color(20, 20, 20), Directional(new Color(200, 200, 200), new Vector3(MathF.Sin(a), 0, MathF.Cos(a))));
        Near(Corner(2, 2, m, scene), Render(quad, m, scene, CameraFilling(2, 2)), $" at {degrees} degrees");
    });

    [Theory]
    [InlineData(0.5f)]
    [InlineData(1f)]
    [InlineData(4f)]
    public void A_point_light_falls_off_as_range_over_distance(float ranges) => Gpu(() => {
        // Small square far away, so the corners are nearly as far from the light as the plane.
        const float s = 0.5f, z = 4, range = 2;
        using var quad = Quad(s, z);
        var m = new Material();
        var light = new Light { Kind = LightKind.Point, Color = new Color(60, 60, 60), Range = range, Position = new Vector3(0, 0, z - ranges * range) };
        var scene = Scene(Color.Black, light);
        var expected = Corner(s, z, m, scene);
        Near(expected, Render(quad, m, scene, CameraFilling(s, z)), $" at {ranges} ranges");
    });

    [Theory]
    [InlineData(130f, 170f, "inside the inner cone")]
    [InlineData(60f, 170f, "between the cones")]
    [InlineData(20f, 90f, "outside the outer cone")]
    public void A_spot_light_is_full_inside_the_inner_cone_and_falls_off_to_the_outer(float inner, float outer, string where) => Gpu(() => {
        // The corners are 54.7 degrees off the spot's axis and sqrt(12) from it.
        using var quad = Quad(2, 2);
        var m = new Material();
        var spot = new Light
        {
            Kind = LightKind.Spot, Color = new Color(150, 150, 150), Range = MathF.Sqrt(12),
            Direction = Vector3.UnitZ, InnerConeDegrees = inner, OuterConeDegrees = outer,
        };
        var scene = Scene(new Color(30, 30, 30), spot);
        var expected = Corner(2, 2, m, scene);
        Near(expected, Render(quad, m, scene, CameraFilling(2, 2)), $" {where}");
        if (where.StartsWith("outside")) Near(new Color(30, 30, 30), expected, " (reference: ambient only)");
        if (where.StartsWith("between")) Assert.InRange(expected.R, 31, 179);
    });

    [Fact] public void Only_the_first_MaxLights_lights_are_used() => Gpu(() => {
        using var quad = Quad(2, 2);
        var m = new Material();
        var nine = Enumerable.Range(0, 9).Select(_ => Directional(new Color(20, 20, 20))).ToArray();
        var scene = Scene(Color.Black, nine);
        scene.MaxLights = 8;
        var eight = Corner(2, 2, m, scene);
        Near(new Color(160, 160, 160), eight, " (reference: 8 lights of 20)");
        Near(eight, Render(quad, m, scene, CameraFilling(2, 2)), " with MaxLights 8");
        scene.MaxLights = 32;
        Near(new Color(180, 180, 180), Render(quad, m, scene, CameraFilling(2, 2)), " with MaxLights 32");
    });

    [Fact] public void Thirty_two_lights_all_count() => Gpu(() => {
        using var quad = Quad(2, 2);
        var m = new Material();
        var scene = Scene(Color.Black, Enumerable.Range(0, 32).Select(_ => Directional(new Color(7, 7, 7))).ToArray());
        var expected = Corner(2, 2, m, scene);
        Near(new Color(224, 224, 224), expected, " (reference: 32 lights of 7)");
        Near(expected, Render(quad, m, scene, CameraFilling(2, 2)));
        scene.MaxLights = 100;   // more than 32 is the same as 32
        scene.Lights.Add(Directional(new Color(7, 7, 7)));
        Near(expected, Render(quad, m, scene, CameraFilling(2, 2)), " with a 33rd light");
    });

    [Fact] public void A_light_brighter_than_full_scales_the_diffuse_term() => Gpu(() => {
        using var quad = Quad(2, 2);
        var m = new Material { Color = new Color(100, 60, 20) };
        var scene = Scene(Color.Black, new Light { Kind = LightKind.Directional, Rgb = new Vector3(2, 2, 2), Direction = Vector3.UnitZ });
        var expected = Corner(2, 2, m, scene);
        Near(new Color(200, 120, 40), expected, " (reference: twice the material colour)");
        Near(expected, Render(quad, m, scene, CameraFilling(2, 2)));
    });

    [Theory]
    [InlineData(-0.5f, 140)]   // 200/255 * (0.2 + 1 - 0.5)
    [InlineData(-3f, 0)]       // the sum goes below zero: the lit colour is clamped at 0
    public void A_negative_light_darkens_what_another_light_lit(float dark, int expectedChannel) => Gpu(() => {
        using var quad = Quad(2, 2);
        var m = new Material { Color = new Color(200, 200, 200) };
        var scene = Scene(new Color(51, 51, 51),
            Directional(Color.White),
            new Light { Kind = LightKind.Directional, Rgb = new Vector3(dark), Direction = Vector3.UnitZ });
        var expected = Corner(2, 2, m, scene);
        Near(new Color((byte)expectedChannel, (byte)expectedChannel, (byte)expectedChannel), expected, " (reference)");
        Near(expected, Render(quad, m, scene, CameraFilling(2, 2)), $" with a light of {dark}");
    });

    [Fact] public void A_material_brighter_than_full_is_kept_until_the_final_clamp() => Gpu(() => {
        using var quad = Quad(2, 2);
        var m = new Material { Rgb = new Vector3(2, 1, 0.5f) };
        var scene = Scene(new Color(0, 0, 0), new Light { Kind = LightKind.Directional, Rgb = new Vector3(0.5f), Direction = Vector3.UnitZ });
        var expected = Corner(2, 2, m, scene);
        Near(new Color(255, 128, 64), expected, " (reference: 2, 1, 0.5 times 0.5)");
        Near(expected, Render(quad, m, scene, CameraFilling(2, 2)));
        Assert.Equal(new Color(255, 255, 128), m.Color);   // read as 8 bits, clamped
    });

    [Fact] public void Colour_and_Rgb_are_two_views_of_one_value() {
        var light = new Light { Color = new Color(51, 102, 255) };
        Assert.Equal(new Vector3(0.2f, 0.4f, 1), light.Rgb);
        light.Rgb = new Vector3(-1, 0.5f, 3);
        Assert.Equal(new Color(0, 128, 255), light.Color);
        var scene = new SceneSettings();
        Assert.Equal(new Color(127, 127, 127), scene.Ambient);
        scene.AmbientRgb = new Vector3(1.5f, -0.2f, 0.25f);
        Assert.Equal(new Color(255, 0, 64), scene.Ambient);
        var m = new Material();
        Assert.Equal(Vector3.One, m.Rgb);
        m.Color = new Color(0, 0, 0, 10);
        Assert.Equal(Vector3.Zero, m.Rgb);
        Assert.Equal(Color.Black, m.Color);   // alpha is not part of the colour; Alpha is
    }

    [Fact] public void FullBright_shows_the_material_colour_whatever_the_lights() => Gpu(() => {
        using var quad = Quad(2, 2);
        var m = new Material { Color = new Color(200, 100, 50), Effects = MaterialEffects.FullBright };
        var scene = Scene(new Color(10, 10, 10), Directional(Color.White), Directional(Color.White, new Vector3(1, 0, 0)));
        Near(new Color(200, 100, 50), Corner(2, 2, m, scene), " (reference)");
        Near(new Color(200, 100, 50), Render(quad, m, scene, CameraFilling(2, 2)));
    });

    [Fact] public void VertexColor_replaces_the_material_colour() => Gpu(() => {
        var vertexColour = new Color(50, 200, 100);
        using var quad = Quad(2, 2, color: vertexColour);
        var m = new Material { Color = new Color(255, 0, 0), Effects = MaterialEffects.VertexColor };
        var scene = Scene(new Color(40, 40, 40), Directional(new Color(180, 180, 180)));
        var expected = Corner(2, 2, m, scene, color: vertexColour);
        Near(expected, Render(quad, m, scene, CameraFilling(2, 2)));
        m.Effects = MaterialEffects.None;
        Near(Corner(2, 2, m, scene), Render(quad, m, scene, CameraFilling(2, 2)), " without the flag");
    });

    [Fact] public void FlatShaded_uses_each_triangles_first_vertex() => Gpu(() => {
        // Four different normals; triangle (0,1,2) covers the top-right half, (2,3,0) the bottom-left half.
        Vector3[] normals =
        [
            Vector3.Normalize(new(0.2f, 0, -1)), Vector3.Normalize(new(-0.9f, 0.3f, -1)),
            Vector3.Normalize(new(0.5f, -0.8f, -1)), Vector3.Normalize(new(1, 1, -0.4f)),
        ];
        using var quad = Quad(2, 2, normals: normals);
        var m = new Material { Effects = MaterialEffects.FlatShaded };
        var scene = Scene(new Color(20, 20, 20), Directional(new Color(200, 200, 200), Vector3.Normalize(new(0.3f, -0.2f, 1))));
        var pixels = RenderAll(quad, m, scene, CameraFilling(2, 2));
        Color Ref(int i, float x, float y) => ClassicReference.Shade(new Vector3(x, y, 2), normals[i], Color.White, Matrix4x4.Identity, m, scene, Vector3.Zero);
        Near(Ref(0, -2, 2), pixels[16 * Size + 48], " in triangle (0,1,2)");
        Near(Ref(2, 2, -2), pixels[48 * Size + 16], " in triangle (2,3,0)");
        Assert.Equal(pixels[10 * Size + 40], pixels[20 * Size + 56]);
    });

    [Fact] public void FlatShaded_makes_neighbouring_pixels_of_a_sphere_face_equal() => Gpu(() => {
        using var sphere = Sphere(radius: 1.5f, z: 3, segments: 8, rings: 5);
        var scene = Scene(new Color(30, 30, 30), Directional(new Color(220, 220, 220), Vector3.Normalize(new(1, -1, 1))));
        var camera = new Camera { Zoom = 1, Near = 0.05f, Far = 100 };
        var flat = RenderAll(sphere, new Material { Effects = MaterialEffects.FlatShaded }, scene, camera);
        Assert.Equal(flat[32 * Size + 32], flat[32 * Size + 33]);
        Assert.Equal(flat[32 * Size + 32], flat[31 * Size + 32]);
        var smooth = RenderAll(sphere, new Material(), scene, camera);
        Assert.NotEqual(smooth[32 * Size + 29], smooth[32 * Size + 35]);   // the smooth sphere does vary there
    });

    [Fact] public void A_back_face_is_drawn_only_when_TwoSided() => Gpu(() => {
        using var quad = Quad(2, 2, backFacing: true);
        var m = new Material { Color = new Color(100, 200, 50) };
        var scene = Scene(new Color(128, 128, 128));
        var bg = new Color(10, 20, 30);
        Near(bg, Render(quad, m, scene, CameraFilling(2, 2), bg), " (culled)");
        m.Effects = MaterialEffects.TwoSided;
        Near(Corner(2, 2, m, scene), Render(quad, m, scene, CameraFilling(2, 2), bg), " (two-sided)");
    });

    [Theory]
    [InlineData(0f)]
    [InlineData(0.5f)]
    public void Specular_is_added_when_shininess_is_above_zero(float shininess) => Gpu(() => {
        // A small, distant square: every corner is close to the mirror direction of the light.
        const float s = 0.2f, z = 4;
        using var quad = Quad(s, z);
        var m = new Material { Color = new Color(100, 100, 100), Shininess = shininess };
        var scene = Scene(Color.Black, Directional(new Color(100, 100, 100)));
        var expected = Corner(s, z, m, scene);
        Near(expected, Render(quad, m, scene, CameraFilling(s, z)), $" at shininess {shininess}");
        if (shininess > 0) Assert.True(expected.R > 150, $"the reference should show a highlight, got {expected}");
        else Near(new Color(39, 39, 39), expected, " (reference: no specular)");
    });

    [Fact] public void Specular_is_white_and_added_on_top_of_a_coloured_surface() => Gpu(() => {
        const float s = 0.2f, z = 4;
        using var quad = Quad(s, z);
        var m = new Material { Color = new Color(0, 0, 255), Shininess = 0.3f };
        var scene = Scene(Color.Black, Directional(new Color(255, 0, 0)));   // a red light lights nothing on blue
        var expected = Corner(s, z, m, scene);
        Assert.True(expected.R > 50 && expected.R == expected.G, $"the reference should show a white highlight, got {expected}");
        Near(expected, Render(quad, m, scene, CameraFilling(s, z)));
    });

    [Fact] public void Alpha_one_half_blends_over_a_red_background() => Gpu(() => {
        using var quad = Quad(2, 2);
        var m = new Material { Color = new Color(0, 0, 255), Alpha = 0.5f, Effects = MaterialEffects.FullBright };
        var src = Corner(2, 2, m, Scene(Color.Black));
        Assert.Equal(128, src.A);
        var expected = new Color(ClassicReference.Byte(0.5 + 0.5 * src.R / 255.0), ClassicReference.Byte(0.5 * src.G / 255.0),
            ClassicReference.Byte(0.5 * src.B / 255.0));
        NearRgb(expected, Render(quad, m, Scene(Color.Black), CameraFilling(2, 2), Color.Red));
    });

    [Theory]
    [InlineData(MaterialBlend.Replace)]
    [InlineData(MaterialBlend.Alpha)]
    [InlineData(MaterialBlend.Multiply)]
    [InlineData(MaterialBlend.Add)]
    public void Each_material_blend_combines_with_the_background(MaterialBlend blend) => Gpu(() => {
        using var quad = Quad(2, 2);
        var bg = new Color(200, 100, 50);
        var m = new Material
        {
            Color = new Color(128, 255, 64), Blend = blend, Effects = MaterialEffects.FullBright,
            Alpha = blend == MaterialBlend.Replace ? 1 : 0.5f,
        };
        Assert.Equal(blend, m.EffectiveBlend);
        double[] s = [128 / 255.0, 1, 64 / 255.0], d = [200 / 255.0, 100 / 255.0, 50 / 255.0];
        double a = m.Alpha;
        Func<int, double> mix = blend switch
        {
            MaterialBlend.Replace => i => s[i],
            MaterialBlend.Alpha => i => s[i] * a + d[i] * (1 - a),
            MaterialBlend.Multiply => i => s[i] * d[i],
            _ => i => s[i] * a + d[i],
        };
        var expected = new Color(ClassicReference.Byte(mix(0)), ClassicReference.Byte(mix(1)), ClassicReference.Byte(mix(2)));
        NearRgb(expected, Render(quad, m, Scene(Color.Black), CameraFilling(2, 2), bg), $" for {blend}");
    });

    [Fact] public void Per_pixel_lighting_brightens_the_centre_under_a_close_point_light() => Gpu(() => {
        const float s = 2, z = 2;
        using var quad = Quad(s, z);
        var m = new Material { Color = new Color(128, 128, 128) };
        var light = new Light { Kind = LightKind.Point, Color = new Color(200, 200, 200), Range = 0.5f, Position = new Vector3(0, 0, 1.5f) };
        var scene = Scene(Color.Black, light);
        var camera = CameraFilling(s, z);

        var perVertex = RenderAll(quad, m, scene, camera);
        var corner = Corner(s, z, m, scene);
        Near(corner, perVertex[32 * Size + 32], " per vertex, centre");
        Near(perVertex[32 * Size + 32], perVertex[2 * Size + 2], " per vertex, centre against a corner pixel");

        scene.Lighting = LightingMode.PerPixel;
        var perPixel = RenderAll(quad, m, scene, camera);
        var centre = ClassicReference.Shade(PointUnderPixel(32, 32, z, camera), Toward, Color.White, Matrix4x4.Identity, m, scene, Vector3.Zero);
        Near(centre, perPixel[32 * Size + 32], " per pixel, centre");
        Assert.True(perPixel[32 * Size + 32].R > perPixel[2 * Size + 2].R + 40,
            $"per pixel: centre {perPixel[32 * Size + 32]} should be much brighter than corner {perPixel[2 * Size + 2]}");
    });

    [Fact] public void Per_pixel_lighting_matches_the_reference_for_a_spot_light() => Gpu(() => {
        const float s = 2, z = 2;
        using var quad = Quad(s, z);
        var m = new Material { Color = new Color(255, 200, 100), Shininess = 0.4f };
        var spot = new Light
        {
            Kind = LightKind.Spot, Color = new Color(150, 120, 90), Range = 2, Position = new Vector3(0.3f, 0, 0),
            Direction = Vector3.UnitZ, InnerConeDegrees = 5, OuterConeDegrees = 60,
        };
        var scene = Scene(new Color(30, 30, 30), spot);
        scene.Lighting = LightingMode.PerPixel;
        var camera = CameraFilling(s, z);
        var pixels = RenderAll(quad, m, scene, camera);
        foreach (var (x, y) in new[] { (32, 32), (40, 32), (20, 44) })
        {
            var expected = ClassicReference.Shade(PointUnderPixel(x, y, z, camera), Toward, Color.White, Matrix4x4.Identity, m, scene, Vector3.Zero);
            Near(expected, pixels[y * Size + x], $" per pixel at ({x},{y})");
        }
    });

    [Fact] public void Normals_are_normalised_after_the_world_transform() => Gpu(() => {
        // Scaled by 3: the normal must stay of length 1, so the light is the same as without the scale.
        using var quad = Quad(2f / 3, 2f / 3);
        var world = Matrix4x4.CreateScale(3);
        var m = new Material();
        var scene = Scene(Color.Black, Directional(new Color(100, 100, 100), Vector3.Normalize(new(0.5f, 0, 1))));
        var expected = ClassicReference.Shade(new Vector3(2f / 3, 2f / 3, 2f / 3), Toward, Color.White, world, m, scene, Vector3.Zero);
        Near(new Color(89, 89, 89), expected, " (reference: 100 * cos 26.6 degrees)");
        Near(expected, Render(quad, m, scene, CameraFilling(2, 2), world: world));
    });

    [Fact] public void Depth_None_draws_over_nearer_geometry() => Gpu(() => {
        using var near = Quad(2, 2);
        using var far = Quad(4, 4);
        var red = new Material { Color = Color.Red, Effects = MaterialEffects.FullBright };
        var green = new Material { Color = Color.Green, Effects = MaterialEffects.FullBright };
        var scene = Scene(Color.Black);
        var camera = CameraFilling(2, 2);
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        Span<Color> px = stackalloc Color[1];
        f.DrawMesh(near, red, Matrix4x4.Identity, camera, scene);
        f.DrawMesh(far, green, Matrix4x4.Identity, camera, scene);   // depth tested: hidden
        f.ReadPixels(32, 32, 1, 1, px);
        Near(Color.Red, px[0], " (far quad, depth tested)");
        f.DrawMesh(far, green, Matrix4x4.Identity, camera, scene, DepthMode.None);
        f.ReadPixels(32, 32, 1, 1, px);
        Near(Color.Green, px[0], " (far quad, no depth)");
    });

    [Fact] public void DrawMesh_flushes_pending_2D_and_counts_as_one_draw_call() => Gpu(() => {
        using var quad = Quad(2, 2);
        var green = new Material { Color = Color.Green, Effects = MaterialEffects.FullBright };
        var scene = Scene(Color.Black);
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        int before = f.DrawCalls;
        f.DrawRectangle(new Rect(0, 0, Size, Size), Color.Red);   // pending 2D: must be drawn first, under the mesh
        f.DrawMesh(quad, green, Matrix4x4.Identity, CameraFilling(2, 2), scene);
        Assert.Equal(before + 2, f.DrawCalls);   // the flushed 2D batch and the mesh
        f.DrawMesh(quad, green, Matrix4x4.Identity, CameraFilling(2, 2), scene);
        Assert.Equal(before + 3, f.DrawCalls);
        Span<Color> px = stackalloc Color[1];
        f.ReadPixels(32, 32, 1, 1, px);
        Near(Color.Green, px[0]);
    });

    [Fact] public void DrawMesh_draws_into_the_camera_viewport_and_restores_the_frame_viewport() => Gpu(() => {
        using var quad = Quad(2, 2);
        var green = new Material { Color = Color.Green, Effects = MaterialEffects.FullBright };
        var scene = Scene(Color.Black);
        var camera = CameraFilling(2, 2);
        camera.Viewport = new Rect(0, 0, 32, 32);
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        f.DrawMesh(quad, green, Matrix4x4.Identity, camera, scene);
        Assert.Null(f.Viewport);
        var pixels = new Color[Size * Size];
        f.ReadPixels(0, 0, Size, Size, pixels);
        Near(Color.Green, pixels[16 * Size + 16], " inside the viewport");
        Near(Color.Black, pixels[48 * Size + 48], " outside the viewport");

        camera.Viewport = new Rect(10, 10, 0, 20);   // no area: nothing drawn, nothing thrown
        int calls = f.DrawCalls;
        f.DrawMesh(quad, new Material { Color = Color.Blue, Effects = MaterialEffects.FullBright }, Matrix4x4.Identity, camera, scene);
        Assert.Equal(calls, f.DrawCalls);
    });

    [Theory]
    [InlineData(LightingMode.PerVertex)]
    [InlineData(LightingMode.PerPixel)]
    public void A_scaled_rotated_mesh_seen_by_a_moved_and_turned_camera_matches_the_reference(LightingMode mode) => Gpu(() => {
        // Non-uniform scale then a turn: the inverse and the inverse transpose of the world give different normals.
        var world = Matrix4x4.CreateScale(1, 3, 1) * Matrix4x4.CreateRotationY(30 * MathF.PI / 180)
            * Matrix4x4.CreateTranslation(0.3f, -0.2f, 4);
        var cameraPosition = new Vector3(0.5f, 0.3f, -1);
        var cameraWorld = Matrix4x4.CreateRotationX(8 * MathF.PI / 180) * Matrix4x4.CreateRotationY(-12 * MathF.PI / 180)
            * Matrix4x4.CreateTranslation(cameraPosition);
        Assert.True(Matrix4x4.Invert(cameraWorld, out var view));
        var camera = new Camera { View = view, Zoom = 1, Near = 0.1f, Far = 100 };

        // A square of half-size 1 at object z = 0, one normal (not along an axis) shared by its four vertices.
        var normal = Vector3.Normalize(new Vector3(0.3f, 0.4f, -1));
        Vector3[] corners = [new(-1, 1, 0), new(1, 1, 0), new(1, -1, 0), new(-1, -1, 0)];
        using var quad = Mesh.Create(corners.Select(c => V(c.X, c.Y, c.Z, normal)).ToArray(), [0u, 1u, 2u, 2u, 3u, 0u]);
        var m = new Material { Color = new Color(220, 180, 140), Shininess = 0.6f };
        var light = new Light { Kind = LightKind.Point, Color = new Color(200, 190, 180), Range = 3, Position = new Vector3(-0.8f, 1.2f, 2.5f) };
        var scene = Scene(new Color(25, 30, 35), light);
        scene.Lighting = mode;

        var pixels = RenderAll(quad, m, scene, camera, world: world);
        var viewProj = view * camera.GetProjection(Size, Size);
        Assert.True(Matrix4x4.Invert(viewProj, out var inverseViewProj));
        Assert.True(Matrix4x4.Invert(world, out var inverseWorld));
        Color Shade(Vector3 p) => ClassicReference.Shade(p, normal, Color.White, world, m, scene, cameraPosition);

        foreach (var target in new[] { new Vector2(0.37f, -0.21f), new Vector2(-0.52f, 0.44f), new Vector2(0.18f, 0.71f) })
        {
            // The pixel showing that object point, then the object point exactly under that pixel's centre.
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

            Color expected;
            if (mode == LightingMode.PerPixel)
            {
                expected = Shade(p);
            }
            else
            {
                // Per vertex: the vertex colours interpolated across the triangle the point lies in (perspective-correct
                // interpolation is linear in object space). Triangle (0,1,2) is the half with x + y > 0.
                int[] tri = p.X + p.Y > 0 ? [0, 1, 2] : [2, 3, 0];
                Vector3 p0 = corners[tri[0]], p1 = corners[tri[1]], p2 = corners[tri[2]];
                float area = Cross2(p1 - p0, p2 - p0);
                float w1 = Cross2(p - p0, p2 - p0) / area, w2 = Cross2(p1 - p0, p - p0) / area, w0 = 1 - w1 - w2;
                Color c0 = Shade(p0), c1 = Shade(p1), c2 = Shade(p2);
                byte Mix(Func<Color, byte> ch) => ClassicReference.Byte((w0 * ch(c0) + w1 * ch(c1) + w2 * ch(c2)) / 255.0);
                expected = new Color(Mix(c => c.R), Mix(c => c.G), Mix(c => c.B), 255);
            }
            Near(expected, pixels[y * Size + x], $" {mode} at pixel ({x},{y}), object point {p}");
        }

        static float Cross2(Vector3 u, Vector3 v) => u.X * v.Y - u.Y * v.X;
    });

    [Fact] public void A_point_light_exactly_at_a_vertex_gives_it_nothing_and_ambient_stays() => Gpu(() => {
        // Only vertex 0 faces the light; the others face away. With the light exactly at vertex 0 every vertex is ambient.
        const float s = 2, z = 2;
        using var quad = Quad(s, z, normals: [Toward, -Toward, -Toward, -Toward]);
        var m = new Material { Color = new Color(200, 200, 200) };
        var light = new Light { Kind = LightKind.Point, Color = Color.White, Range = 1, Position = new Vector3(-s, s, z) };
        var scene = Scene(new Color(64, 64, 64), light);
        var expected = ClassicReference.Shade(new Vector3(-s, s, z), Toward, Color.White, Matrix4x4.Identity, m, scene, Vector3.Zero);
        Near(new Color(50, 50, 50), expected, " (reference: ambient only, 200 * 64 / 255)");
        var pixels = RenderAll(quad, m, scene, CameraFilling(s, z), Color.Red);
        Near(expected, pixels[1 * Size + 1], " next to vertex 0");
        Near(expected, pixels[32 * Size + 32], " at the centre");
    });

    [Fact] public void DrawMesh_with_a_disposed_mesh_throws_ObjectDisposedException() => Gpu(() => {
        var quad = Quad(2, 2);
        quad.Dispose();
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt);
        int calls = f.DrawCalls;
        var ex = Assert.Throws<ObjectDisposedException>(() =>
            f.DrawMesh(quad, new Material(), Matrix4x4.Identity, CameraFilling(2, 2), Scene(Color.Black)));
        Assert.Contains("Mesh", ex.ObjectName);
        Assert.Equal(calls, f.DrawCalls);
        Assert.Null(f.Viewport);
    });

    /// <summary>The point of the plane at <paramref name="z"/> seen through the centre of pixel (x, y) of the 64x64 target.</summary>
    private static Vector3 PointUnderPixel(int x, int y, float z, Camera camera)
    {
        float ndcX = (x + 0.5f) / Size * 2 - 1, ndcY = 1 - (y + 0.5f) / Size * 2;
        return new Vector3(ndcX * z / camera.Zoom, ndcY * z / camera.Zoom, z);   // square target: aspect 1
    }

    /// <summary>
    /// A UV sphere with smooth normals. Longitudes are offset so the point facing the camera lies inside a triangle,
    /// away from its edges.
    /// </summary>
    internal static Mesh Sphere(float radius, float z, int segments, int rings)
    {
        var vertices = new List<Vertex3D>();
        var indices = new List<uint>();
        for (int r = 0; r <= rings; r++)
        {
            float theta = -MathF.PI / 2 + MathF.PI * r / rings;   // latitude, bottom to top
            for (int k = 0; k <= segments; k++)
            {
                float phi = MathF.Tau * k / segments + MathF.PI / segments + 10 * MathF.PI / 180;   // longitude; 0 faces the camera
                var n = new Vector3(MathF.Sin(phi) * MathF.Cos(theta), MathF.Sin(theta), -MathF.Cos(phi) * MathF.Cos(theta));
                vertices.Add(new Vertex3D { Position = n * radius + new Vector3(0, 0, z), Normal = n, Color = Color.White });
            }
        }
        int row = segments + 1;
        for (int r = 0; r < rings; r++)
        {
            for (int k = 0; k < segments; k++)
            {
                uint bl = (uint)(r * row + k), br = bl + 1, tl = bl + (uint)row, tr = tl + 1;
                // Seen from outside, with longitude growing to the right on the camera's side: clockwise is tl, tr, br.
                indices.AddRange([tl, tr, br, br, bl, tl]);
            }
        }
        return Mesh.Create(vertices.ToArray(), indices.ToArray());
    }
}
