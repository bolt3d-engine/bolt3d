using System.Numerics;

namespace Bolt.SmokeTests;

/// <summary>
/// Fresnel on the GPU (<see cref="TextureLayer.Fresnel"/>): a white layer over a full-bright black sphere, mixed in by
/// <c>facing + (1 - facing) * pow(1 - abs(dot(N, V)), power)</c>, so each pixel's grey is that factor. The test
/// works the factor out itself for the ideal sphere under each pixel (N from the sphere's centre, V towards the camera)
/// and compares, with the face-on point, 60 degrees and a grazing 80 degrees checked by name; for a 2D layer and a
/// cube layer. A normal map bends the N fresnel uses; the back of a two-sided surface follows the viewing angle as its
/// front does. Fresnel off, or with a factor of exactly 1, gives exactly the
/// pixels of a draw without it. Opens a window on screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class FresnelSmokeTests(GpuFixture fixture)
{
    private const int Size = 128;
    private const float Radius = 1, Depth = 2.5f;

    private Window w => fixture.Window;

    private static void Gpu(Action test) => GpuThread.Run(test);

    private static readonly uint[] QuadIndices = [0u, 1u, 2u, 2u, 3u, 0u];

    private static Camera Cam() => new() { Zoom = 1.6f, Near = 0.05f, Far = 100 };

    private static readonly Color Background = new(0, 0, 255);

    private Color[] Render(Mesh mesh, Material material, Matrix4x4 world)
    {
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Background);
        f.ClearDepth();
        f.DrawMesh(mesh, material, world, Cam(), new SceneSettings { Lighting = LightingMode.PerPixel });
        var pixels = new Color[Size * Size];
        f.ReadPixels(0, 0, Size, Size, pixels);
        return pixels;
    }

    /// <summary>The direction from the camera (at the origin, looking along +Z) through the centre of a pixel.</summary>
    private static Vector3 Ray(int x, int y)
    {
        float ndcX = (x + 0.5f) / Size * 2 - 1, ndcY = 1 - (y + 0.5f) / Size * 2;
        return Vector3.Normalize(new Vector3(ndcX / Cam().Zoom, ndcY / Cam().Zoom, 1));   // a square target: aspect 1
    }

    private static float Factor(float facing, float power, float cosine) =>
        facing + (1 - facing) * MathF.Pow(1 - MathF.Abs(cosine), power);

    private static Material BlackWith(TextureLayer layer)
    {
        var m = new Material { Color = Color.Black, Effects = MaterialEffects.FullBright };
        m.Layers[0] = layer;
        return m;
    }

    [Theory]
    [InlineData(false, 0.1f, 5f)]
    [InlineData(false, 0.4f, 2f)]
    [InlineData(true, 0.1f, 5f)]
    public void A_white_layer_on_a_black_sphere_shows_the_fresnel_factor_of_the_viewing_angle(bool cubeLayer, float facing, float power) => Gpu(() =>
    {
        using var sphere = LightingSmokeTests.Sphere(Radius, Depth, 96, 48);
        using var white = Texture.Create(2, 2, Enumerable.Repeat(Color.White, 4).ToArray());
        using var cube = CubeTexture.Create(1);
        for (int face = 0; face < 6; face++) cube.SetPixels((CubeFace)face, [Color.White]);
        var layer = cubeLayer ? new TextureLayer { Cube = cube, Blend = LayerBlend.Alpha } : new TextureLayer { Texture = white, Blend = LayerBlend.Alpha };
        layer.Fresnel = (facing, power);
        var pixels = Render(sphere, BlackWith(layer), Matrix4x4.Identity);

        var centre = new Vector3(0, 0, Depth);
        int compared = 0;
        (float Cosine, int X, int Y, Color Read)[] named = [(1, 0, 0, default), (0.5f, 0, 0, default), (MathF.Cos(80 * MathF.PI / 180), 0, 0, default)];
        float[] closest = [9, 9, 9];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                var d = Ray(x, y);
                float b = Vector3.Dot(d, centre), c = centre.LengthSquared() - Radius * Radius, disc = b * b - c;
                if (disc <= 0) continue;
                var p = d * (b - MathF.Sqrt(disc));   // the near side of the sphere
                float cosine = Vector3.Dot(Vector3.Normalize(p - centre), -d);
                if (cosine < 0.17f) continue;   // the rim, where the polygons part from the sphere (80 degrees and beyond)
                float f = Factor(facing, power, cosine);
                byte grey = (byte)MathF.Round(f * 255);
                var actual = pixels[y * Size + x];
                Assert.True(Math.Abs(actual.R - grey) <= 3 && actual.R == actual.G && actual.G == actual.B,
                    $"Expected grey {grey} (factor {f:0.0000}, cos {cosine:0.0000}) but read {actual} at ({x},{y}).");
                compared++;
                for (int i = 0; i < named.Length; i++)
                    if (MathF.Abs(cosine - named[i].Cosine) < closest[i])
                    {
                        closest[i] = MathF.Abs(cosine - named[i].Cosine);
                        named[i] = (named[i].Cosine, x, y, actual);
                    }
            }
        Assert.True(compared > 4000, $"Only {compared} pixels compared.");
        foreach (var (i, angle) in new[] { (0, 0), (1, 60), (2, 80) })
        {
            Assert.True(closest[i] < 0.01f, $"No pixel within 0.01 of the cosine of {angle} degrees.");
            byte grey = (byte)MathF.Round(Factor(facing, power, named[i].Cosine) * 255);
            Assert.True(Math.Abs(named[i].Read.R - grey) <= 3, $"At {angle} degrees ({named[i].X},{named[i].Y}): expected {grey}, read {named[i].Read}.");
        }
        // The formula's own numbers at those angles: facing face-on, more at 60 degrees, nearly all at grazing.
        Assert.Equal(facing, Factor(facing, power, 1), 5);
        Assert.True(Factor(facing, power, 0.5f) > facing && Factor(facing, power, 0.17f) > Factor(facing, power, 0.5f));
    });

    [Fact]
    public void Fresnel_uses_the_normal_after_the_normal_map() => Gpu(() =>
    {
        // A square facing the camera, its normal map tilting every normal about 60 degrees towards +X (the way U grows).
        Vertex3D V(float x, float y, float u, float v) => new()
            { Position = new Vector3(x, y, 0), Normal = new Vector3(0, 0, -1), Color = Color.White, TexCoord0 = new Vector2(u, v) };
        using var square = Mesh.Create([V(-1, 1, 0, 0), V(1, 1, 1, 0), V(1, -1, 1, 1), V(-1, -1, 0, 1)], QuadIndices);
        var tilt = new Color(238, 128, 192);
        using var normalMap = Texture.Create(2, 2, Enumerable.Repeat(tilt, 4).ToArray());
        using var white = Texture.Create(2, 2, Enumerable.Repeat(Color.White, 4).ToArray());
        const float Facing = 0.05f, Power = 2;
        var flat = BlackWith(new TextureLayer { Texture = white, Blend = LayerBlend.Alpha, Fresnel = (Facing, Power) });
        var bent = BlackWith(new TextureLayer { Texture = white, Blend = LayerBlend.Alpha, Fresnel = (Facing, Power) });
        bent.Layers[1] = new TextureLayer { Texture = normalMap, Role = TextureRole.NormalMap };
        var world = Matrix4x4.CreateTranslation(0, 0, 3);
        var plain = Render(square, flat, world);
        var pixels = Render(square, bent, world);

        static float D(byte c) => Math.Clamp((c - 128f) / 127f, -1, 1);
        // +X of the texture (U grows) is world +X, up in the picture world +Y, out of the surface -Z (towards the camera).
        var n = Vector3.Normalize(new Vector3(D(tilt.R), D(tilt.G), -D(tilt.B)));
        Assert.InRange(MathF.Acos(Vector3.Dot(n, new Vector3(0, 0, -1))) * 180 / MathF.PI, 59, 61);
        foreach (var (x, y) in new[] { (64, 64), (50, 70), (80, 55), (70, 80) })
        {
            var p = Ray(x, y) * (3 / Ray(x, y).Z);
            var v = Vector3.Normalize(-p);
            byte expectedBent = (byte)MathF.Round(Factor(Facing, Power, Vector3.Dot(n, v)) * 255);
            byte expectedFlat = (byte)MathF.Round(Factor(Facing, Power, Vector3.Dot(new Vector3(0, 0, -1), v)) * 255);
            Assert.True(Math.Abs(pixels[y * Size + x].R - expectedBent) <= 3, $"Expected {expectedBent} but read {pixels[y * Size + x]} at ({x},{y}).");
            Assert.True(Math.Abs(plain[y * Size + x].R - expectedFlat) <= 3, $"Expected {expectedFlat} but read {plain[y * Size + x]} at ({x},{y}), no normal map.");
            Assert.True(pixels[y * Size + x].R - plain[y * Size + x].R > 25,
                $"The normal map should raise the factor at ({x},{y}): {plain[y * Size + x]} without, {pixels[y * Size + x]} with it.");
        }
    });

    [Theory]
    [InlineData(0f)]
    [InlineData(0.6f)]
    public void The_back_of_a_two_sided_surface_follows_the_viewing_angle_as_its_front_does(float turn) => Gpu(() =>
    {
        // A two-sided square facing the camera (normal -Z), turned by `turn` about Y; then the same square turned half a
        // circle more, so the camera sees its back (its normal points away) at the same angles.
        Vertex3D V(float x, float y) => new()
            { Position = new Vector3(x, y, 0), Normal = new Vector3(0, 0, -1), Color = Color.White, TexCoord0 = new Vector2(x / 2 + 0.5f, 0.5f - y / 2) };
        using var square = Mesh.Create([V(-1, 1), V(1, 1), V(1, -1), V(-1, -1)], QuadIndices);
        using var white = Texture.Create(2, 2, Enumerable.Repeat(Color.White, 4).ToArray());
        const float Facing = 0.1f, Power = 2;
        var material = BlackWith(new TextureLayer { Texture = white, Blend = LayerBlend.Alpha, Fresnel = (Facing, Power) });
        material.Effects |= MaterialEffects.TwoSided;
        var move = Matrix4x4.CreateTranslation(0, 0, 3);
        var front = Render(square, material, Matrix4x4.CreateRotationY(turn) * move);
        var back = Render(square, material, Matrix4x4.CreateRotationY(turn + MathF.PI) * move);

        var normal = Vector3.TransformNormal(new Vector3(0, 0, -1), Matrix4x4.CreateRotationY(turn));
        int compared = 0;
        for (int y = 4; y < Size; y += 8)
            for (int x = 4; x < Size; x += 8)
            {
                if (front[y * Size + x] == Background) continue;
                compared++;
                var d = Ray(x, y);
                float cosine = Vector3.Dot(normal, -d);   // the front's normal; the back's is its opposite
                byte grey = (byte)MathF.Round(Factor(Facing, Power, cosine) * 255);
                Assert.True(Math.Abs(front[y * Size + x].R - grey) <= 3, $"Front: expected {grey} but read {front[y * Size + x]} at ({x},{y}).");
                Assert.True(Math.Abs(back[y * Size + x].R - grey) <= 3, $"Back: expected {grey} but read {back[y * Size + x]} at ({x},{y}).");
            }
        Assert.True(compared > 50, $"Only {compared} pixels compared.");
    });

    [Fact]
    public void Fresnel_off_or_with_a_factor_of_exactly_1_gives_exactly_the_pixels_of_a_draw_without_it() => Gpu(() =>
    {
        Vertex3D V(float x, float y, float u, float v) => new()
            { Position = new Vector3(x, y, 0), Normal = new Vector3(0, 0, -1), Color = Color.White, TexCoord0 = new Vector2(u, v) };
        using var square = Mesh.Create([V(-1, 1, 0, 0), V(1, 1, 1, 0), V(1, -1, 1, 1), V(-1, -1, 0, 1)], QuadIndices);
        var gradient = new Color[16 * 16];
        for (int i = 0; i < gradient.Length; i++) gradient[i] = new Color((byte)(i % 16 * 16), (byte)(i / 16 * 16), (byte)(255 - i), (byte)(128 + i / 2));
        using var picture = Texture.Create(16, 16, gradient);
        picture.Filter = TextureFilter.Linear;
        using var flat = Texture.Create(2, 2, Enumerable.Repeat(new Color(128, 128, 128), 4).ToArray());
        var world = Matrix4x4.CreateRotationY(0.6f) * Matrix4x4.CreateTranslation(0, 0, 3);

        Material With(LayerBlend blend, (float, float)? fresnel, bool distortionLayer)
        {
            var m = new Material { Color = new Color(200, 180, 160), Effects = MaterialEffects.FullBright | MaterialEffects.TwoSided };
            m.Layers[0] = new TextureLayer { Texture = picture, Blend = blend, Fresnel = fresnel };
            if (distortionLayer) m.Layers[1] = new TextureLayer { Texture = flat, Role = TextureRole.Distortion };
            return m;
        }

        foreach (var blend in new[] { LayerBlend.Alpha, LayerBlend.Multiply, LayerBlend.Add, LayerBlend.Multiply2x })
        {
            var today = Render(square, With(blend, null, false), world);   // the surfaces piece is off: today's program
            Assert.True(today.Count(c => c != Background) > 1000);
            Assert.Equal(today, Render(square, With(blend, null, true), world));            // the piece on, fresnel off
            Assert.Equal(today, Render(square, With(blend, (1, 3), false), world));         // facing 1: a factor of 1
            Assert.Equal(today, Render(square, With(blend, (0.3f, 0), false), world));      // power 0: a factor of 1
            Assert.NotEqual(today, Render(square, With(blend, (0, 1), false), world));
        }
    });
}
