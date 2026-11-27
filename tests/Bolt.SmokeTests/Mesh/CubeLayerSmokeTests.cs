using System.Numerics;

namespace Bolt.SmokeTests;

/// <summary>
/// Cube-map texture layers in the classic shader, drawn into a 64x64 render target and compared with
/// <see cref="ClassicReference"/>'s cube direction and face table. Faces are flat colours (or quadrants of flat colour),
/// so a pixel whose direction is away from face and quadrant edges has one exact expected colour; pixels near an edge
/// are skipped (see <see cref="Expect"/>). Expected directions come from the analytic surface under each pixel (a ray
/// from the camera), not from the mesh. Both lighting modes. Opens a window on screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class CubeLayerSmokeTests(GpuFixture fixture)
{
    private const int Size = 64, FaceSize = 8;

    private Window w => fixture.Window;

    private static void Gpu(Action test) => GpuThread.Run(test);

    private static readonly LightingMode[] BothModes = [LightingMode.PerVertex, LightingMode.PerPixel];

    /// <summary>One flat colour per face, in CubeFace order: Left, Forward, Right, Backward, Up, Down.</summary>
    private static readonly Color[] FaceColours =
        [new(255, 0, 255), new(250, 250, 250), new(0, 255, 255), new(160, 80, 0), new(60, 120, 255), new(255, 128, 128)];

    /// <summary>The Up face's quadrants for the orientation test: picture top-left, top-right, bottom-left, bottom-right.</summary>
    private static readonly Color[] UpQuadrants = [new(255, 0, 0), new(0, 200, 0), new(0, 0, 255), new(255, 255, 0)];

    private static void Near(Color expected, Color actual, string what)
    {
        bool near = Math.Abs(expected.R - actual.R) <= 2 && Math.Abs(expected.G - actual.G) <= 2 && Math.Abs(expected.B - actual.B) <= 2;
        Assert.True(near, $"Expected {expected} but read {actual}{what}.");
    }

    /// <summary>Face pictures (top row first) and the cube made from them.</summary>
    private static (CubeTexture Cube, Color[][] Faces) SixColourCube(bool quarteredUp = false)
    {
        var faces = new Color[6][];
        for (int i = 0; i < 6; i++) faces[i] = Enumerable.Repeat(FaceColours[i], FaceSize * FaceSize).ToArray();
        if (quarteredUp)
        {
            var up = faces[(int)CubeFace.Up];
            for (int y = 0; y < FaceSize; y++)
                for (int x = 0; x < FaceSize; x++)
                    up[y * FaceSize + x] = UpQuadrants[(y < FaceSize / 2 ? 0 : 2) + (x < FaceSize / 2 ? 0 : 1)];
        }
        var cube = CubeTexture.Create(FaceSize);
        for (int i = 0; i < 6; i++) cube.SetPixels((CubeFace)i, faces[i]);
        return (cube, faces);
    }

    /// <summary>
    /// The colour a direction shows, or null when it is near a face edge or a change of colour within the face (the texel
    /// would differ 0.15 away in either picture axis), where filtering and the mesh's own normals make it uncertain.
    /// </summary>
    private static Color? Expect(Color[][] faces, Vector3 direction, double slack = 0.15)
    {
        var (face, right, up, margin) = ClassicReference.CubeFaceAt(direction);
        if (margin < slack) return null;
        var c = ClassicReference.CubeTexel(faces[(int)face], FaceSize, right, up);
        foreach (var (dr, du) in new[] { (-slack, 0.0), (slack, 0.0), (0.0, -slack), (0.0, slack) })
            if (ClassicReference.CubeTexel(faces[(int)face], FaceSize, right + dr, up + du) != c) return null;
        return c;
    }

    /// <summary>A camera at <paramref name="position"/> looking at <paramref name="target"/>, 90 degrees wide.</summary>
    private static Camera Looking(Vector3 position, Vector3 target, Vector3 up) =>
        new() { View = Matrix4x4.CreateLookAtLeftHanded(position, target, up), Zoom = 1, Near = 0.05f, Far = 100 };

    /// <summary>The camera's world position and the world direction through the centre of pixel (x, y).</summary>
    private static (Vector3 Origin, Vector3 Direction) Ray(Camera camera, int x, int y)
    {
        Assert.True(Matrix4x4.Invert(camera.View, out var toWorld));
        float ndcX = (x + 0.5f) / Size * 2 - 1, ndcY = 1 - (y + 0.5f) / Size * 2;
        var d = Vector3.TransformNormal(new Vector3(ndcX / camera.Zoom, ndcY / camera.Zoom, 1), toWorld);
        return (toWorld.Translation, Vector3.Normalize(d));
    }

    private Color[] Render(Mesh mesh, Material material, SceneSettings scene, Camera camera, ReadOnlySpan<Matrix4x4> bones = default)
    {
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        f.DrawMesh(mesh, material, Matrix4x4.Identity, camera, scene, bones: bones);
        var pixels = new Color[Size * Size];
        f.ReadPixels(0, 0, Size, Size, pixels);
        return pixels;
    }

    private static Color At(Color[] pixels, int x, int y) => pixels[y * Size + x];

    private static Material FullBrightCube(CubeTexture cube, CubeMode mode) =>
        new() { Effects = MaterialEffects.FullBright, Layers = { [0] = new TextureLayer { Cube = cube, CubeMode = mode } } };

    public enum Side { Front, Back, Above }

    private static Camera CameraOn(Side side) => side switch
    {
        Side.Front => Looking(new Vector3(0, 0, -4), Vector3.Zero, Vector3.UnitY),
        Side.Back => Looking(new Vector3(0, 0, 4), Vector3.Zero, Vector3.UnitY),
        _ => Looking(new Vector3(0, 4, 0), Vector3.Zero, Vector3.UnitZ),
    };

    [Theory]
    [InlineData(CubeMode.Reflection, Side.Front, CubeFace.Backward)]
    [InlineData(CubeMode.Reflection, Side.Back, CubeFace.Forward)]
    [InlineData(CubeMode.Reflection, Side.Above, CubeFace.Up)]
    [InlineData(CubeMode.Normal, Side.Front, CubeFace.Backward)]
    [InlineData(CubeMode.Normal, Side.Back, CubeFace.Forward)]
    [InlineData(CubeMode.Normal, Side.Above, CubeFace.Up)]
    [InlineData(CubeMode.Refraction, Side.Front, CubeFace.Forward)]
    [InlineData(CubeMode.Refraction, Side.Back, CubeFace.Backward)]
    [InlineData(CubeMode.Refraction, Side.Above, CubeFace.Down)]
    public void A_sphere_shows_the_face_the_modes_direction_points_at(CubeMode mode, Side side, CubeFace centreFace) => Gpu(() => {
        const float radius = 1.5f;
        using var sphere = LightingSmokeTests.Sphere(radius, z: 0, segments: 48, rings: 32);
        var (cube, faces) = SixColourCube();
        using var _ = cube;
        var camera = CameraOn(side);
        foreach (var lighting in BothModes)
        {
            var pixels = Render(sphere, FullBrightCube(cube, mode), new SceneSettings { Lighting = lighting }, camera);
            Near(FaceColours[(int)centreFace], At(pixels, 32, 32), $" at the centre ({mode}, camera {side}, {lighting})");

            var seen = new HashSet<Color>();
            for (int y = 2; y < Size; y += 4)
                for (int x = 2; x < Size; x += 4)
                {
                    var (o, d) = Ray(camera, x, y);
                    // Ray and sphere at the origin: |o + t d| = r.
                    float b = Vector3.Dot(o, d), c = o.LengthSquared() - radius * radius, disc = b * b - c;
                    if (disc <= 0) continue;
                    var p = o + (-b - MathF.Sqrt(disc)) * d;
                    var n = p / radius;
                    if (Vector3.Dot(n, -d) < 0.4f) continue;   // close to the outline the mesh's facets differ most
                    if (Expect(faces, ClassicReference.CubeDirection(mode, p, n, o)) is not { } expected) continue;
                    Near(expected, At(pixels, x, y), $" at ({x},{y}) ({mode}, camera {side}, {lighting})");
                    seen.Add(expected);
                }
            if (mode == CubeMode.Reflection) Assert.True(seen.Count >= 3, $"Only {seen.Count} faces checked in the reflection.");
        }
    });

    [Fact] public void A_floor_reflects_the_Up_face_the_right_way_round() => Gpu(() => {
        // Seen from above at a slant, a floor's reflection vectors point up: the Up face, whose picture has +X to the right
        // and -Z at the top. Four quadrants of different colour catch a mirrored or turned reflection.
        Vertex3D V(float x, float z) => new() { Position = new Vector3(x, 0, z), Normal = Vector3.UnitY, Color = Color.White };
        using var floor = Mesh.Create([V(-6, 6), V(6, 6), V(6, -6), V(-6, -6)], [0u, 1u, 2u, 2u, 3u, 0u]);
        var (cube, faces) = SixColourCube(quarteredUp: true);
        using var _ = cube;
        var camera = Looking(new Vector3(0, 4, -1), new Vector3(0, 0, 1), Vector3.UnitY);
        var m = FullBrightCube(cube, CubeMode.Reflection);
        m.Effects |= MaterialEffects.TwoSided;
        foreach (var lighting in BothModes)
        {
            var pixels = Render(floor, m, new SceneSettings { Lighting = lighting }, camera);
            var seen = new HashSet<Color>();
            for (int y = 1; y < Size; y += 3)
                for (int x = 1; x < Size; x += 3)
                {
                    var (o, d) = Ray(camera, x, y);
                    if (d.Y >= -0.05f) continue;
                    var p = o + (-o.Y / d.Y) * d;
                    if (MathF.Abs(p.X) > 5.5f || MathF.Abs(p.Z) > 5.5f) continue;
                    if (Expect(faces, ClassicReference.CubeDirection(CubeMode.Reflection, p, Vector3.UnitY, o)) is not { } expected) continue;
                    Near(expected, At(pixels, x, y), $" at ({x},{y}) ({lighting})");
                    seen.Add(expected);
                }
            foreach (var q in UpQuadrants) Assert.Contains(q, seen);
        }
    });

    /// <summary>A square of half-size 2 at z = 2 facing the camera at the origin, clockwise, with coordinates 0..1 from the top-left.</summary>
    private static Vertex3D[] Square()
    {
        Vertex3D V(float x, float y, float u, float v) => new()
        {
            Position = new Vector3(x, y, 2), Normal = -Vector3.UnitZ, Color = Color.White, TexCoord0 = new Vector2(u, v),
        };
        return [V(-2, 2, 0, 0), V(2, 2, 1, 0), V(2, -2, 1, 1), V(-2, -2, 0, 1)];
    }

    private static readonly uint[] SquareIndices = [0u, 1u, 2u, 2u, 3u, 0u];

    /// <summary>The view shows the middle 80% of <see cref="Square"/>.</summary>
    private static Camera SquareCamera() => new() { Zoom = 1.25f, Near = 0.05f, Far = 100 };

    private static (Material Material, SceneSettings Scene) LitGrey(LightingMode lighting)
    {
        var scene = new SceneSettings { Ambient = new Color(60, 60, 60), Lighting = lighting };
        scene.Lights.Add(new Light { Kind = LightKind.Directional, Color = new Color(150, 150, 150), Direction = Vector3.UnitZ });
        return (new Material { Color = new Color(200, 200, 200) }, scene);
    }

    private static readonly (int X, int Y)[] Quarters = [(16, 16), (48, 16), (16, 48), (48, 48)];

    [Theory]
    [InlineData(LayerBlend.Multiply)]
    [InlineData(LayerBlend.Add)]
    public void A_cube_layer_blends_over_the_lit_colour(LayerBlend blend) => Gpu(() => {
        using var square = Mesh.Create(Square(), SquareIndices);
        var (cube, _) = SixColourCube();
        using var c = cube;
        foreach (var lighting in BothModes)
        {
            var (m, scene) = LitGrey(lighting);
            m.Layers[0] = new TextureLayer { Cube = cube, CubeMode = CubeMode.Normal, Blend = blend };
            var pixels = Render(square, m, scene, SquareCamera());
            var (rgba, spec) = ClassicReference.Start(new Vector3(0, 0, 2), -Vector3.UnitZ, Color.White, Matrix4x4.Identity, m, scene, Vector3.Zero);
            // The normal is -Z everywhere: the Backward face.
            var expected = ClassicReference.Finish(ClassicReference.Layer(rgba, blend, false, FaceColours[(int)CubeFace.Backward]), spec);
            foreach (var (x, y) in Quarters) Near(expected, At(pixels, x, y), $" for {blend} at ({x},{y}) ({lighting})");
        }
    });

    [Fact] public void A_cube_layer_1_is_applied_after_a_2D_layer_0() => Gpu(() => {
        using var square = Mesh.Create(Square(), SquareIndices);
        var (cube, faces) = SixColourCube();
        using var c = cube;
        Color[] texels = [new(200, 100, 50), new(30, 220, 140), new(250, 250, 10), new(90, 40, 180)];
        using var texture = Texture.Create(2, 2, texels);
        texture.Filter = TextureFilter.Nearest;
        var camera = SquareCamera();
        foreach (var lighting in BothModes)
        {
            var (m, scene) = LitGrey(lighting);
            m.Layers[0] = new TextureLayer { Texture = texture, Blend = LayerBlend.Multiply };
            m.Layers[1] = new TextureLayer { Cube = cube, Blend = LayerBlend.Add };   // reflection: the default
            var pixels = Render(square, m, scene, camera);
            var (lit, spec) = ClassicReference.Start(new Vector3(0, 0, 2), -Vector3.UnitZ, Color.White, Matrix4x4.Identity, m, scene, Vector3.Zero);
            for (int i = 0; i < Quarters.Length; i++)
            {
                var (x, y) = Quarters[i];
                var (o, d) = Ray(camera, x, y);
                var p = o + (2 / d.Z) * d;
                var cubeTexel = Expect(faces, ClassicReference.CubeDirection(CubeMode.Reflection, p, -Vector3.UnitZ, o));
                Assert.NotNull(cubeTexel);
                var rgba = ClassicReference.Layer(lit, LayerBlend.Multiply, false, texels[i]);
                rgba = ClassicReference.Layer(rgba, LayerBlend.Add, false, cubeTexel.Value);
                Near(ClassicReference.Finish(rgba, spec), At(pixels, x, y), $" at ({x},{y}) ({lighting})");
            }
        }
    });

    [Fact] public void A_skinned_mesh_looks_its_cube_up_with_the_skinned_normal() => Gpu(() => {
        // One bone turns the square 30 degrees about the vertical through its centre: the reflection at the centre then
        // leaves the Backward face for a side face.
        var square = Square();
        var all = new BoneWeights { B0 = 0, W0 = 1 };
        using var mesh = Mesh.CreateSkinned(square, [all, all, all, all], SquareIndices);
        var centre = new Vector3(0, 0, 2);
        Matrix4x4[] bones = [Matrix4x4.CreateTranslation(-centre) * Matrix4x4.CreateRotationY(MathF.PI / 6) * Matrix4x4.CreateTranslation(centre)];
        var (cube, faces) = SixColourCube();
        using var c = cube;
        var m = FullBrightCube(cube, CubeMode.Reflection);
        m.Effects |= MaterialEffects.TwoSided;
        var (_, normal) = ClassicReference.Skin(square[0].Position, square[0].Normal, all, bones);
        var direction = ClassicReference.CubeDirection(CubeMode.Reflection, centre, normal, Vector3.Zero);
        var face = ClassicReference.CubeFaceAt(direction).Face;
        Assert.True(face is CubeFace.Left or CubeFace.Right, $"The turned square should reflect a side face, not {face}.");
        var expected = Expect(faces, direction);
        Assert.NotNull(expected);
        foreach (var lighting in BothModes)
        {
            var pixels = Render(mesh, m, new SceneSettings { Lighting = lighting }, SquareCamera(), bones);
            Near(expected.Value, At(pixels, 32, 32), $" at the centre ({lighting})");
        }
    });

    [Fact] public void Flat_shading_lights_flat_but_looks_the_cube_up_with_the_smooth_normal() => Gpu(() => {
        // Blitz3D's flat shading changes only the lighting; the texture coordinates (here the direction) still follow
        // the interpolated vertex normals. A square facing the camera whose left vertices' normals lean 30 degrees one
        // way and the right ones' 30 degrees the other: smooth, the reflection near the middle stays on the Backward
        // face; with each triangle's first vertex normal (0 top-left and 2 bottom-right) it would show a side face.
        var square = Square();
        var leanLeft = Vector3.TransformNormal(-Vector3.UnitZ, Matrix4x4.CreateRotationY(MathF.PI / 6));
        var leanRight = Vector3.TransformNormal(-Vector3.UnitZ, Matrix4x4.CreateRotationY(-MathF.PI / 6));
        for (int i = 0; i < 4; i++) square[i].Normal = square[i].Position.X < 0 ? leanLeft : leanRight;
        using var mesh = Mesh.Create(square, SquareIndices);
        var (cube, faces) = SixColourCube();
        using var _ = cube;
        var camera = SquareCamera();
        var m = FullBrightCube(cube, CubeMode.Reflection);
        m.Effects |= MaterialEffects.FlatShaded;
        Assert.NotEqual(CubeFace.Backward, ClassicReference.CubeFaceAt(
            ClassicReference.CubeDirection(CubeMode.Reflection, new Vector3(0, 0, 2), leanLeft, Vector3.Zero)).Face);
        foreach (var lighting in BothModes)
        {
            var pixels = Render(mesh, m, new SceneSettings { Lighting = lighting }, camera);
            foreach (var (x, y) in new[] { (24, 20), (40, 20), (24, 44), (40, 44) })
            {
                var (o, d) = Ray(camera, x, y);
                var p = o + (2 / d.Z) * d;
                float u = (p.X + 2) / 4;   // the square is parallel to the picture: normals interpolate linearly across it
                var n = Vector3.Lerp(leanLeft, leanRight, u);
                var expected = Expect(faces, ClassicReference.CubeDirection(CubeMode.Reflection, p, n, o));
                Assert.Equal(FaceColours[(int)CubeFace.Backward], expected);
                Near(expected!.Value, At(pixels, x, y), $" at ({x},{y}) ({lighting})");
            }
        }
    });
}
