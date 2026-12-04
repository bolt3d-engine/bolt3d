using System.Numerics;

namespace Bolt.SmokeTests;

/// <summary>
/// Sway on the GPU (<see cref="Material.Sway"/>): a tall, thin plant-like strip, 4 units high from its origin, with a
/// flat bright marker at its top (red) and one just below its base (green, heights -0.2 to 0), seen from straight
/// above through an orthographic camera, so a marker's on-screen place is its world X and Z. The test measures each
/// marker's centre (the mean of its pixels) and compares it with where the formula puts it: a vertex moves by
/// <c>amount * h * (sin a, 0, sin a * cos a)</c> in world space, h its height above the entity's origin in world units
/// (negative heights do not move), <c>a = time * speed + 0.7 * x + 1.3 * z</c> with (x, z) the entity's world
/// position. Full-bright vertex colours, so every program draws the same colours. Opens a window on screen (the
/// shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class SwaySmokeTests(GpuFixture fixture)
{
    private const int Size = 200;
    private const float Top = 4, Tab = 0.15f;

    private Window w => fixture.Window;

    private static void Gpu(Action test) => GpuThread.Run(test);

    private static readonly Color Red = new(255, 0, 0), Green = new(0, 255, 0), Dark = new(30, 30, 30);

    /// <summary>Straight down from 10 units up: screen right is world +X, screen up is world +Z; 5 units across.</summary>
    private static readonly Camera Above = new()
    {
        Projection = CameraProjection.Orthographic, Zoom = 0.4f, Near = 1, Far = 100,
        View = Matrix4x4.Invert(Matrix4x4.CreateRotationX(MathF.PI / 2) * Matrix4x4.CreateTranslation(0, 10, 0), out var view) ? view : default,
    };

    private static readonly Vector3 TopCentre = new(0.8f, Top, 0), BaseCentre = new(-0.8f, -0.1f, 0);

    private static Vertex3D V(Vector3 p, Color c) => new() { Position = p, Normal = Vector3.UnitY, Color = c };

    /// <summary>A horizontal square of half-size <see cref="Tab"/> around <paramref name="c"/>.</summary>
    private static Vertex3D[] Square(Vector3 c, Color colour) =>
    [
        V(c + new Vector3(-Tab, 0, Tab), colour), V(c + new Vector3(Tab, 0, Tab), colour),
        V(c + new Vector3(Tab, 0, -Tab), colour), V(c + new Vector3(-Tab, 0, -Tab), colour),
    ];

    /// <summary>The strip: a dark, nearly vertical quad rising from height 0 to 4 (edge-on from above, behind the
    /// markers in Z so it never covers them), the top marker at height 4 and the base marker sloping from height 0 to
    /// -0.2 across X.</summary>
    private static (Vertex3D[] Vertices, uint[] Indices) Strip()
    {
        var vertices = new List<Vertex3D>
        {
            V(new(-0.8f, 0, 0.4f), Dark), V(new(0.8f, Top, 0.4f), Dark), V(new(0.8f, Top, 0.42f), Dark), V(new(-0.8f, 0, 0.42f), Dark),
        };
        vertices.AddRange(Square(TopCentre, Red));
        // The base marker slopes from height 0 to -0.2 across X; its mean height is BaseCentre's.
        vertices.AddRange(
        [
            V(BaseCentre + new Vector3(-Tab, 0.1f, Tab), Green), V(BaseCentre + new Vector3(Tab, -0.1f, Tab), Green),
            V(BaseCentre + new Vector3(Tab, -0.1f, -Tab), Green), V(BaseCentre + new Vector3(-Tab, 0.1f, -Tab), Green),
        ]);
        var indices = new List<uint>();
        for (uint q = 0; q < 3; q++) indices.AddRange([4 * q, 4 * q + 1, 4 * q + 2, 4 * q + 2, 4 * q + 3, 4 * q]);
        return (vertices.ToArray(), indices.ToArray());
    }

    private static Material Bright(Vector2 sway) =>
        new() { Effects = MaterialEffects.FullBright | MaterialEffects.VertexColor | MaterialEffects.TwoSided, Sway = sway };

    private Color[] Render(Mesh mesh, Material material, Matrix4x4 world, float time, Matrix4x4[]? bones = null)
    {
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        f.ClearDepth();
        f.DrawMesh(mesh, material, world, Above, new SceneSettings { Time = time }, bones: bones);
        var pixels = new Color[Size * Size];
        f.ReadPixels(0, 0, Size, Size, pixels);
        return pixels;
    }

    /// <summary>Where a world point lands, in pixels from the top-left corner.</summary>
    private static Vector2 Project(Vector3 p)
    {
        var clip = Vector4.Transform(new Vector4(p, 1), Above.View * Above.GetProjection(Size, Size));
        return new Vector2((clip.X / clip.W + 1) / 2 * Size, (1 - clip.Y / clip.W) / 2 * Size);
    }

    /// <summary>The mean of the pixel centres showing <paramref name="colour"/>.</summary>
    private static Vector2 Centre(Color[] pixels, Color colour)
    {
        double x = 0, y = 0;
        int n = 0;
        for (int py = 0; py < Size; py++)
            for (int px = 0; px < Size; px++)
                if (pixels[py * Size + px] == colour)
                {
                    x += px + 0.5;
                    y += py + 0.5;
                    n++;
                }
        Assert.True(n > 50, $"Only {n} pixels of {colour}.");
        return new Vector2((float)(x / n), (float)(y / n));
    }

    /// <summary>The formula: where a world point of an entity whose world matrix is <paramref name="world"/> goes.</summary>
    private static Vector3 Swayed(Vector3 p, Matrix4x4 world, Vector2 sway, float time)
    {
        var origin = world.Translation;
        float h = MathF.Max(p.Y - origin.Y, 0);
        double a = (double)time * sway.Y + 0.7 * origin.X + 1.3 * origin.Z;
        float s = (float)Math.Sin(a), c = (float)Math.Cos(a);
        return p + sway.X * h * new Vector3(s, 0, s * c);
    }

    /// <summary>Within <paramref name="tolerance"/> pixels on each axis. A marker covers whole pixels, so each of its
    /// edges is where the nearest pixel centre is: its measured centre is within half a pixel of the true one.</summary>
    private static void AssertNear(Vector2 expected, Vector2 actual, string what, float tolerance = 0.55f) =>
        Assert.True(MathF.Abs(expected.X - actual.X) <= tolerance && MathF.Abs(expected.Y - actual.Y) <= tolerance,
            $"{what}: expected ({expected.X:0.00}, {expected.Y:0.00}) but measured ({actual.X:0.00}, {actual.Y:0.00}).");

    /// <summary>Draws the strip and checks both markers against the formula. The base marker's centre moves by the
    /// sway at its own height, which is at most 0 (heights -0.2 to 0): it does not move.</summary>
    private void Check(Matrix4x4 world, Vector2 sway, float time, string what)
    {
        var (vertices, indices) = Strip();
        using var mesh = Mesh.Create(vertices, indices);
        var pixels = Render(mesh, Bright(sway), world, time);
        var top = Vector3.Transform(TopCentre, world);
        var expectedTop = Swayed(top, world, sway, time);
        AssertNear(Project(expectedTop), Centre(pixels, Red), $"{what}, top");
        AssertNear(Project(Vector3.Transform(BaseCentre, world)), Centre(pixels, Green), $"{what}, base");
    }

    [Fact]
    public void At_time_0_with_phase_0_nothing_moves() => Gpu(() =>
    {
        var (vertices, indices) = Strip();
        using var mesh = Mesh.Create(vertices, indices);
        var still = Render(mesh, Bright(Vector2.Zero), Matrix4x4.Identity, 0);
        AssertNear(Project(TopCentre), Centre(still, Red), "no sway, top");   // the test's own projection holds
        AssertNear(Project(BaseCentre), Centre(still, Green), "no sway, base");
        var swaying = Render(mesh, Bright(new Vector2(0.1f, 2)), Matrix4x4.Identity, 0);
        Assert.Equal(still, swaying);
    });

    [Theory]
    [InlineData(0.4f)]
    [InlineData(1.3f)]
    [InlineData(2.2f)]
    public void The_top_moves_by_the_formula_and_the_base_does_not(float time) => Gpu(() =>
    {
        var sway = new Vector2(0.1f, 2);
        Check(Matrix4x4.Identity, sway, time, $"time {time}");
        // A real move, in both X and Z: at least several pixels.
        var moved = Project(Swayed(TopCentre, Matrix4x4.Identity, sway, time)) - Project(TopCentre);
        Assert.True(MathF.Abs(moved.X) > 5 && MathF.Abs(moved.Y) > 2, $"The test's move is too small: {moved}.");
    });

    [Fact]
    public void The_top_moves_between_two_times_by_the_difference_of_the_formula() => Gpu(() =>
    {
        var (vertices, indices) = Strip();
        using var mesh = Mesh.Create(vertices, indices);
        var sway = new Vector2(0.12f, 1.5f);
        Check(Matrix4x4.Identity, sway, 0.3f, "time 0.3");
        Check(Matrix4x4.Identity, sway, 1.1f, "time 1.1");
        var first = Centre(Render(mesh, Bright(sway), Matrix4x4.Identity, 0.3f), Red);
        var second = Centre(Render(mesh, Bright(sway), Matrix4x4.Identity, 1.1f), Red);
        var expected = Project(Swayed(TopCentre, Matrix4x4.Identity, sway, 1.1f)) - Project(Swayed(TopCentre, Matrix4x4.Identity, sway, 0.3f));
        Assert.True(expected.Length() > 10, $"The test's move is too small: {expected}.");
        AssertNear(expected, second - first, "the move from time 0.3 to 1.1", tolerance: 1.1f);   // two half-pixel errors
    });

    [Fact]
    public void A_negative_amount_sways_the_other_way() => Gpu(() =>
    {
        Check(Matrix4x4.Identity, new Vector2(-0.1f, 2), 0.4f, "amount -0.1");
        var plus = Project(Swayed(TopCentre, Matrix4x4.Identity, new Vector2(0.1f, 2), 0.4f)) - Project(TopCentre);
        var minus = Project(Swayed(TopCentre, Matrix4x4.Identity, new Vector2(-0.1f, 2), 0.4f)) - Project(TopCentre);
        Assert.Equal(-plus.X, minus.X, 3);
    });

    [Fact]
    public void The_phase_comes_from_the_entitys_world_position_so_neighbours_differ() => Gpu(() =>
    {
        var sway = new Vector2(0.1f, 2);
        var here = Matrix4x4.CreateTranslation(0.3f, 0, -0.4f);
        Check(here, sway, 0, "at (0.3, 0, -0.4), time 0");   // phase 0.21 - 0.52: moved at time 0
        Check(here, sway, 0.9f, "at (0.3, 0, -0.4), time 0.9");
        var a = Swayed(Vector3.Transform(TopCentre, here), here, sway, 0) - Vector3.Transform(TopCentre, here);
        Assert.True(a.Length() > 0.05f);
        // The entity's height does not change h: a strip standing on a raised origin sways as one on the ground.
        var raised = Matrix4x4.CreateTranslation(0, 1.5f, 0);
        Check(raised, sway, 0.7f, "raised by 1.5");
    });

    [Theory]
    [InlineData(30f, 1.5f, 1.5f, 1.5f)]
    [InlineData(-50f, 1.2f, 0.75f, 0.8f)]   // a non-uniform scale: h is still the world height, the move still world X and Z
    public void A_turned_and_scaled_entity_sways_along_world_X_and_Z_by_its_world_height(float degrees, float sx, float sy, float sz) => Gpu(() =>
    {
        var world = Matrix4x4.CreateScale(sx, sy, sz) * Matrix4x4.CreateRotationY(degrees * MathF.PI / 180) * Matrix4x4.CreateTranslation(-0.2f, 0, 0.1f);
        Check(world, new Vector2(0.08f, 2), 0.6f, $"turned {degrees}, scaled ({sx}, {sy}, {sz})");
    });

    [Fact]
    public void A_skinned_strip_sways_from_where_its_bones_put_it() => Gpu(() =>
    {
        // Every vertex on bone 0, which lifts the strip by 0.5: the top is then 4.5 above the origin and the base
        // marker 0.3 to 0.5, so it sways a little too.
        var (vertices, indices) = Strip();
        var weights = Enumerable.Repeat(new BoneWeights { W0 = 1 }, vertices.Length).ToArray();
        using var mesh = Mesh.CreateSkinned(vertices, weights, indices);
        Matrix4x4[] bones = [Matrix4x4.CreateTranslation(0, 0.5f, 0)];
        var sway = new Vector2(0.1f, 2);
        const float Time = 0.4f;
        var pixels = Render(mesh, Bright(sway), Matrix4x4.Identity, Time, bones);
        var top = Vector3.Transform(TopCentre, bones[0]);
        var bottom = Vector3.Transform(BaseCentre, bones[0]);
        AssertNear(Project(Swayed(top, Matrix4x4.Identity, sway, Time)), Centre(pixels, Red), "skinned, top");
        AssertNear(Project(Swayed(bottom, Matrix4x4.Identity, sway, Time)), Centre(pixels, Green), "skinned, base");
        Assert.True(Vector2.Distance(Project(Swayed(bottom, Matrix4x4.Identity, sway, Time)), Project(bottom)) > 1, "The skinned base should move.");
    });
}
