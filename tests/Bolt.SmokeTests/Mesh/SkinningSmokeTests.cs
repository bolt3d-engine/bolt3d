using System.Numerics;
using Xunit.Abstractions;

namespace Bolt.SmokeTests;

/// <summary>
/// Skinned and morphed meshes through <see cref="Frame.DrawMesh"/>, drawn into a 64x64 render target and compared with
/// <see cref="ClassicReference"/>'s <c>Skin</c> and <c>Morph</c> followed by its lighting, within 2 per channel. Positions
/// are checked through the pixels a shape covers: the bounding box of the projected reference corners, within a pixel.
/// The camera sits at the origin looking along +Z; directional lights and no specular make every vertex of a flat
/// shape the same colour, which is then the colour of every pixel in both lighting modes. Opens a window on screen.
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class SkinningSmokeTests(GpuFixture fixture, ITestOutputHelper output)
{
    private const int Size = 64;

    private Window w => fixture.Window;

    private static void Gpu(Action test) => GpuThread.Run(test);

    private static readonly Vector3 Toward = new(0, 0, -1);
    private static readonly Camera Cam = new() { Zoom = 2.5f, Near = 0.05f, Far = 100 };
    private static readonly uint[] QuadIndices = [0u, 1u, 2u, 2u, 3u, 0u];

    private static void Near(Color expected, Color actual, string what = "")
    {
        bool near = Math.Abs(expected.R - actual.R) <= 2 && Math.Abs(expected.G - actual.G) <= 2
            && Math.Abs(expected.B - actual.B) <= 2;
        Assert.True(near, $"Expected {expected} but read {actual}{what}.");
    }

    private static Vertex3D V(float x, float y, float z, Vector3? normal = null) =>
        new() { Position = new Vector3(x, y, z), Normal = normal ?? Toward, Color = Color.White };

    /// <summary>A square of half-size <paramref name="s"/> at depth <paramref name="z"/>: top-left, top-right, bottom-right, bottom-left.</summary>
    private static Vertex3D[] Square(float s, float z) => [V(-s, s, z), V(s, s, z), V(s, -s, z), V(-s, -s, z)];

    private static SceneSettings Scene(LightingMode mode, Vector3 lightDirection, bool wireframe = false)
    {
        var scene = new SceneSettings { Ambient = new Color(40, 40, 40), Lighting = mode, Wireframe = wireframe };
        scene.Lights.Add(new Light { Kind = LightKind.Directional, Color = new Color(200, 200, 200), Direction = Vector3.Normalize(lightDirection) });
        return scene;
    }

    private Color[] RenderAll(Mesh mesh, Material material, SceneSettings scene, Matrix4x4? world = null,
        Matrix4x4[]? bones = null, float morph = 0)
    {
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        f.DrawMesh(mesh, material, world ?? Matrix4x4.Identity, Cam, scene, bones: bones, morph: morph);
        var pixels = new Color[Size * Size];
        f.ReadPixels(0, 0, Size, Size, pixels);
        return pixels;
    }

    /// <summary>Where a world-space point lands, in pixels from the top-left corner of the 64x64 target.</summary>
    private static Vector2 Project(Vector3 p)
    {
        var clip = Vector4.Transform(new Vector4(p, 1), Cam.View * Cam.GetProjection(Size, Size));
        return new Vector2((clip.X / clip.W + 1) / 2 * Size, (1 - clip.Y / clip.W) / 2 * Size);
    }

    private static (int Left, int Top, int Right, int Bottom) Covered(Color[] pixels)
    {
        int left = Size, top = Size, right = -1, bottom = -1;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                if (pixels[y * Size + x] == Color.Black) continue;
                left = Math.Min(left, x); right = Math.Max(right, x);
                top = Math.Min(top, y); bottom = Math.Max(bottom, y);
            }
        return (left, top, right, bottom);
    }

    /// <summary>The pixels whose centres the projected points' bounding box holds, compared with what was covered, within 1.</summary>
    private static void CoversProjected(Color[] pixels, IEnumerable<Vector3> worldCorners, string what)
    {
        var screen = worldCorners.Select(Project).ToArray();
        static int In(float x) => Math.Clamp((int)x, 0, Size - 1);
        int left = In(MathF.Ceiling(screen.Min(p => p.X) - 0.5f)), right = In(MathF.Floor(screen.Max(p => p.X) - 0.5f));
        int top = In(MathF.Ceiling(screen.Min(p => p.Y) - 0.5f)), bottom = In(MathF.Floor(screen.Max(p => p.Y) - 0.5f));
        var got = Covered(pixels);
        bool near = Math.Abs(got.Left - left) <= 1 && Math.Abs(got.Right - right) <= 1
            && Math.Abs(got.Top - top) <= 1 && Math.Abs(got.Bottom - bottom) <= 1;
        Assert.True(near, $"Expected columns {left}..{right}, rows {top}..{bottom} covered but got columns {got.Left}..{got.Right}, rows {got.Top}..{got.Bottom}{what}.");
    }

    private static Color PixelAt(Color[] pixels, Vector2 p) => pixels[(int)p.Y * Size + (int)p.X];

    private static Vector3 Centroid(IEnumerable<Vector3> points)
    {
        var a = points.ToArray();
        return a.Aggregate(Vector3.Zero, (s, p) => s + p) / a.Length;
    }

    // ---- Bones ----

    private static readonly BoneWeights Half = new() { B0 = 0, W0 = 0.5f, B1 = 1, W1 = 0.5f };

    /// <summary>Bone 0 moves right; bone 1 turns 60 degrees about the vertical through the square's centre and scales by 1.5.</summary>
    private static Matrix4x4[] TwoBones(float z) =>
    [
        Matrix4x4.CreateTranslation(0.4f, 0, 0),
        Matrix4x4.CreateTranslation(0, 0, -z) * Matrix4x4.CreateRotationY(60 * MathF.PI / 180) * Matrix4x4.CreateScale(1.5f)
            * Matrix4x4.CreateTranslation(0, 0, z),
    ];

    [Theory]
    [InlineData(LightingMode.PerVertex)]
    [InlineData(LightingMode.PerPixel)]
    public void Vertices_weighted_half_and_half_take_the_weighted_position_and_normal(LightingMode mode) => Gpu(() => {
        var square = Square(1, 4);
        using var mesh = Mesh.CreateSkinned(square, [Half, Half, Half, Half], QuadIndices);
        var bones = TwoBones(4);
        var world = Matrix4x4.CreateTranslation(0.1f, 0, 1);   // the model's own transform comes after the bones
        var m = new Material();
        var scene = Scene(mode, new Vector3(0.9f, -0.2f, 1));
        var skinned = square.Select(v => ClassicReference.Skin(v.Position, v.Normal, Half, bones)).ToArray();
        var expected = ClassicReference.Shade(skinned[0].Position, skinned[0].Normal, Color.White, world, m, scene, Vector3.Zero);
        var unskinned = ClassicReference.Shade(square[0].Position, Toward, Color.White, world, m, scene, Vector3.Zero);
        Assert.True(Math.Abs(expected.R - unskinned.R) > 10, $"reference sanity: skinning should change the colour ({expected} vs {unskinned})");

        var pixels = RenderAll(mesh, m, scene, world, bones);
        var corners = skinned.Select(s => Vector3.Transform(s.Position, world)).ToArray();
        Near(expected, PixelAt(pixels, Project(Centroid(corners))), $" ({mode})");
        CoversProjected(pixels, corners, $" ({mode})");
    });

    [Fact]
    public void Each_of_the_four_weight_slots_counts_with_its_own_bone() => Gpu(() => {
        var square = Square(0.5f, 4);
        var weights = new BoneWeights { B0 = 3, W0 = 0.1f, B1 = 2, W1 = 0.2f, B2 = 1, W2 = 0.3f, B3 = 0, W3 = 0.4f };
        Matrix4x4[] bones =
        [
            Matrix4x4.CreateTranslation(1.2f, 0, 0), Matrix4x4.CreateTranslation(0, 1.2f, 0),
            Matrix4x4.CreateTranslation(0, 0, 2), Matrix4x4.CreateTranslation(-1.2f, 0, 0),
        ];
        using var mesh = Mesh.CreateSkinned(square, [weights, weights, weights, weights], QuadIndices);
        var scene = Scene(LightingMode.PerVertex, Vector3.UnitZ);
        var pixels = RenderAll(mesh, new Material(), scene, bones: bones);
        CoversProjected(pixels, square.Select(v => ClassicReference.Skin(v.Position, v.Normal, weights, bones).Position), "");
    });

    [Fact]
    public void A_vertex_whose_weights_add_up_to_zero_is_not_skinned() => Gpu(() => {
        var square = Square(1, 4);
        using var mesh = Mesh.CreateSkinned(square, new BoneWeights[4], QuadIndices);
        var scene = Scene(LightingMode.PerVertex, new Vector3(0.4f, -0.3f, 1));
        var m = new Material();
        var pixels = RenderAll(mesh, m, scene, bones: [Matrix4x4.CreateTranslation(5, 5, 5)]);
        CoversProjected(pixels, square.Select(v => v.Position), "");
        Near(ClassicReference.Shade(square[0].Position, Toward, Color.White, Matrix4x4.Identity, m, scene, Vector3.Zero), pixels[32 * Size + 32]);
    });

    /// <summary>
    /// A strip of two squares along x at depth 6: left column on bone 0 (identity), middle column half and half, right
    /// column on bone 1 (turned 50 degrees about the middle column, then moved up 0.5). Every triangle of the right
    /// square starts at a middle vertex, every triangle of the left square at a left vertex.
    /// </summary>
    private static (Vertex3D[] Vertices, BoneWeights[] Weights, uint[] Indices, Matrix4x4[] Bones) Strip()
    {
        Vertex3D[] v = [V(-2, 1, 6), V(0, 1, 6), V(2, 1, 6), V(-2, -1, 6), V(0, -1, 6), V(2, -1, 6)];
        var left = new BoneWeights { B0 = 0, W0 = 1 };
        var right = new BoneWeights { B0 = 1, W0 = 1 };
        BoneWeights[] weights = [left, Half, right, left, Half, right];
        // Lt Mt Mb, Lb Lt Mb | Mt Rt Rb, Mb Mt Rb: clockwise as the camera sees them.
        uint[] indices = [0, 1, 4, 3, 0, 4, 1, 2, 5, 4, 1, 5];
        Matrix4x4[] bones =
        [
            Matrix4x4.Identity,
            Matrix4x4.CreateTranslation(0, 0, -6) * Matrix4x4.CreateRotationY(-50 * MathF.PI / 180) * Matrix4x4.CreateTranslation(0, 0.5f, 6),
        ];
        return (v, weights, indices, bones);
    }

    [Theory]
    [InlineData(LightingMode.PerVertex)]
    [InlineData(LightingMode.PerPixel)]
    public void A_strip_bent_by_two_bones_flat_shaded_takes_each_triangles_first_vertex_after_skinning(LightingMode mode) => Gpu(() => {
        var (v, weights, indices, bones) = Strip();
        using var mesh = Mesh.CreateSkinned(v, weights, indices);
        var m = new Material { Effects = MaterialEffects.FlatShaded };
        var scene = Scene(mode, new Vector3(0.6f, -0.2f, 1));
        var skinned = v.Select((x, i) => ClassicReference.Skin(x.Position, x.Normal, weights[i], bones)).ToArray();
        Color Ref(int i) => ClassicReference.Shade(skinned[i].Position, skinned[i].Normal, Color.White, Matrix4x4.Identity, m, scene, Vector3.Zero);
        Assert.True(Math.Abs(Ref(0).R - Ref(1).R) > 10, $"reference sanity: the middle column turns ({Ref(0)} vs {Ref(1)})");
        Assert.Equal(0.25f, skinned[1].Position.Y - 1, 4);   // reference sanity: half of bone 1's lift

        var pixels = RenderAll(mesh, m, scene, bones: bones);
        Near(Ref(0), PixelAt(pixels, Project(Centroid([skinned[0].Position, skinned[1].Position, skinned[3].Position, skinned[4].Position]))),
            $" in the left square ({mode})");
        Near(Ref(1), PixelAt(pixels, Project(Centroid([skinned[1].Position, skinned[2].Position, skinned[4].Position, skinned[5].Position]))),
            $" in the right square, the middle vertex's colour ({mode})");

        // The top edge just left of the middle column runs from the left top vertex to the lifted middle one.
        Vector2 a = Project(skinned[0].Position), b = Project(skinned[1].Position);
        float column = 30.5f, edge = a.Y + (b.Y - a.Y) * (column - a.X) / (b.X - a.X);
        int top = Enumerable.Range(0, Size).First(y => pixels[y * Size + 30] != Color.Black);
        Assert.InRange(top, (int)MathF.Ceiling(edge - 0.5f) - 1, (int)MathF.Ceiling(edge - 0.5f) + 1);
        Assert.True(Project(v[1].Position).Y - b.Y > 2.5f, "reference sanity: the lift is several pixels");
    });

    [Theory]
    [InlineData(LightingMode.PerVertex)]
    [InlineData(LightingMode.PerPixel)]
    public void Wireframe_draws_the_edges_of_the_skinned_shape(LightingMode mode) => Gpu(() => {
        var square = Square(1, 4);
        using var mesh = Mesh.CreateSkinned(square, [Half, Half, Half, Half], QuadIndices);
        var bones = TwoBones(4);
        var m = new Material();
        var filled = RenderAll(mesh, m, Scene(mode, new Vector3(0.4f, -0.3f, 1)), bones: bones);
        var scene = Scene(mode, new Vector3(0.4f, -0.3f, 1), wireframe: true);
        var lines = RenderAll(mesh, m, scene, bones: bones);
        var skinned = square.Select(v => ClassicReference.Skin(v.Position, v.Normal, Half, bones)).ToArray();
        var expected = ClassicReference.Shade(skinned[0].Position, skinned[0].Normal, Color.White, Matrix4x4.Identity, m, scene, Vector3.Zero);
        var centre = Project(Centroid(skinned.Select(s => s.Position)));
        int row = (int)centre.Y, left = Enumerable.Range(0, Size).First(x => filled[row * Size + x] != Color.Black);
        Near(expected, lines[row * Size + left], $" on the left edge ({mode})");
        // Inside the first triangle, away from all its edges (the diagonal runs through the centre).
        Assert.Equal(Color.Black, PixelAt(lines, Project(Centroid(skinned[..3].Select(s => s.Position)))));
    });

    // ---- Frames ----

    /// <summary>The second frame: wider, moved right, tilted back on the right, normals turned towards +x.</summary>
    private static MorphTarget[] SecondFrame(Vertex3D[] first) =>
        first.Select(v => new MorphTarget
        {
            Position = new Vector3(v.Position.X * 1.4f + 0.2f, v.Position.Y * 1.2f, v.Position.Z + v.Position.X * 0.5f),
            Normal = Vector3.Normalize(new Vector3(0.6f, 0, -0.8f)),
        }).ToArray();

    [Theory]
    [InlineData(LightingMode.PerVertex, 0f)]
    [InlineData(LightingMode.PerVertex, 0.5f)]
    [InlineData(LightingMode.PerVertex, 1f)]
    [InlineData(LightingMode.PerPixel, 0f)]
    [InlineData(LightingMode.PerPixel, 0.5f)]
    [InlineData(LightingMode.PerPixel, 1f)]
    public void A_morphed_square_lies_between_its_two_frames(LightingMode mode, float t) => Gpu(() => {
        var first = Square(1, 4);
        var second = SecondFrame(first);
        using var mesh = Mesh.CreateMorphed(first, second, QuadIndices);
        var m = new Material();
        var scene = Scene(mode, new Vector3(0.3f, -0.4f, 1));
        var mixed = first.Select((v, i) => ClassicReference.Morph(v.Position, v.Normal, second[i], t)).ToArray();
        var expected = ClassicReference.Shade(mixed[0].Position, mixed[0].Normal, Color.White, Matrix4x4.Identity, m, scene, Vector3.Zero);
        var pixels = RenderAll(mesh, m, scene, morph: t);
        Near(expected, PixelAt(pixels, Project(Centroid(mixed.Select(x => x.Position)))), $" at {t} ({mode})");
        CoversProjected(pixels, mixed.Select(x => x.Position), $" at {t} ({mode})");
    });

    [Fact]
    public void UpdateMorph_and_Update_swap_the_pair_of_frames() => Gpu(() => {
        var a = Square(0.6f, 4);
        var b = Square(1, 4).Select(v => v with { Position = v.Position + new Vector3(0.5f, 0, 0) }).ToArray();
        var c = Square(1.4f, 5);
        static MorphTarget[] AsTarget(Vertex3D[] v) => v.Select(x => new MorphTarget { Position = x.Position, Normal = x.Normal }).ToArray();
        using var mesh = Mesh.CreateMorphed(a, AsTarget(b), QuadIndices, dynamic: true);
        var m = new Material();
        var scene = Scene(LightingMode.PerVertex, Vector3.UnitZ);
        CoversProjected(RenderAll(mesh, m, scene, morph: 1), b.Select(v => v.Position), " (frame b)");
        mesh.Update(b, QuadIndices);
        mesh.UpdateMorph(AsTarget(c));
        CoversProjected(RenderAll(mesh, m, scene, morph: 0), b.Select(v => v.Position), " (frame b, now first)");
        CoversProjected(RenderAll(mesh, m, scene, morph: 1), c.Select(v => v.Position), " (frame c)");
    });

    [Fact]
    public void Wireframe_draws_the_edges_of_the_morphed_shape() => Gpu(() => {
        var first = Square(1, 4);
        var second = SecondFrame(first);
        using var mesh = Mesh.CreateMorphed(first, second, QuadIndices);
        var m = new Material();
        var filled = RenderAll(mesh, m, Scene(LightingMode.PerVertex, new Vector3(0.3f, -0.4f, 1)), morph: 1);
        var scene = Scene(LightingMode.PerVertex, new Vector3(0.3f, -0.4f, 1), wireframe: true);
        var lines = RenderAll(mesh, m, scene, morph: 1);
        var expected = ClassicReference.Shade(second[0].Position, second[0].Normal, Color.White, Matrix4x4.Identity, m, scene, Vector3.Zero);
        var centre = Project(Centroid(second.Select(x => x.Position)));
        int row = (int)centre.Y, left = Enumerable.Range(0, Size).First(x => filled[row * Size + x] != Color.Black);
        Near(expected, lines[row * Size + left], " on the left edge");
        Assert.Equal(Color.Black, PixelAt(lines, Project(Centroid(second[..3].Select(x => x.Position)))));
    });

    [Fact]
    public void Updating_a_skinned_mesh_moves_its_wireframe_too() => Gpu(() => {
        var square = Square(1, 4);
        var weights = new[] { Half, Half, Half, Half };
        using var mesh = Mesh.CreateSkinned(square, weights, QuadIndices, dynamic: true);
        var bones = TwoBones(4);
        var m = new Material();
        var scene = Scene(LightingMode.PerVertex, new Vector3(0.4f, -0.3f, 1), wireframe: true);
        var before = square.Select(v => ClassicReference.Skin(v.Position, v.Normal, Half, bones).Position).ToArray();
        CoversProjected(RenderAll(mesh, m, scene, bones: bones), before, " (before the update)");

        var moved = square.Select(v => v with { Position = v.Position * new Vector3(0.5f, 0.5f, 1) + new Vector3(-0.6f, 0.4f, 0) }).ToArray();
        mesh.Update(moved, QuadIndices);
        var after = moved.Select(v => ClassicReference.Skin(v.Position, v.Normal, Half, bones).Position).ToArray();
        Assert.True(Vector2.Distance(Project(Centroid(before)), Project(Centroid(after))) > 5, "reference sanity: the shape moves several pixels");
        CoversProjected(RenderAll(mesh, m, scene, bones: bones), after, " (after the update)");
    });

    [Fact]
    public void The_bones_this_device_has_room_for_follow_the_engines_formula() => Gpu(() => {
        int vectors = Shader.MaxVertexUniformVectors, capacity = Mesh.MaxBonesOnThisDevice;
        output.WriteLine($"{vectors} vertex uniform vectors: room for {capacity} bones");
        Assert.Equal(Math.Clamp((vectors - ClassicShader.ReservedVertexVectors) / 3, 0, Mesh.MaxBones), capacity);
    });

    [Fact]
    public void A_draw_with_all_128_bones_uses_the_last_one() => Gpu(() => {
        if (Mesh.MaxBonesOnThisDevice < Mesh.MaxBones)
        {
            // xUnit 2 cannot skip from inside a test: the reason is logged and the test passes without drawing.
            output.WriteLine($"Skipped: this device has room for {Mesh.MaxBonesOnThisDevice} bones, fewer than {Mesh.MaxBones}.");
            return;
        }
        var square = Square(0.5f, 4);
        var last = new BoneWeights { B0 = Mesh.MaxBones - 1, W0 = 1 };
        using var mesh = Mesh.CreateSkinned(square, [last, last, last, last], QuadIndices);
        var bones = Enumerable.Repeat(Matrix4x4.Identity, Mesh.MaxBones).ToArray();
        bones[^1] = Matrix4x4.CreateTranslation(0.8f, -0.5f, 0);
        var pixels = RenderAll(mesh, new Material(), Scene(LightingMode.PerVertex, Vector3.UnitZ), bones: bones);
        CoversProjected(pixels, square.Select(v => Vector3.Transform(v.Position, bones[^1])), "");
    });
}
