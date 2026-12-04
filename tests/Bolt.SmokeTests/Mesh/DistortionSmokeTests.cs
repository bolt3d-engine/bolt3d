using System.Numerics;

namespace Bolt.SmokeTests;

/// <summary>
/// Distortion layers on the GPU (<see cref="TextureRole.Distortion"/>, <see cref="TextureLayer.Distortion"/>): a
/// square covering the whole 80 x 60 target shows a picture placed by <see cref="TextureCoordSource.Screen"/> (four
/// coloured quarters, nearest filter); a uniform distortion texture moves where the picture is looked up by its decoded
/// texel times the strength, in target widths and heights, so the quarters' edges move by a whole number of pixels the
/// test works out from the texel and the strength. Several distortion layers add up; strength 0, a flat texel and
/// layers placed by their UVs leave the picture exactly as it was. Materials are full-bright and white, so a pixel is
/// its texel. Opens a window on screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class DistortionSmokeTests(GpuFixture fixture)
{
    private const int Width = 80, Height = 60;

    private Window w => fixture.Window;

    private static void Gpu(Action test) => GpuThread.Run(test);

    private static readonly uint[] QuadIndices = [0u, 1u, 2u, 2u, 3u, 0u];

    private static readonly Color[] Quarters = [new(220, 40, 40), new(40, 200, 60), new(50, 60, 220), new(230, 210, 40)];

    /// <summary>The colour of the picture's last column, which a clamped lookup past the right edge shows.</summary>
    private static readonly Color LastColumn = new(250, 250, 250);

    /// <summary>Four coloured quarters, the last column <see cref="LastColumn"/>.</summary>
    private static Color[] Picture()
    {
        var pixels = new Color[Width * Height];
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                pixels[y * Width + x] = x == Width - 1 ? LastColumn : Quarters[(y < Height / 2 ? 0 : 2) + (x < Width / 2 ? 0 : 1)];
        return pixels;
    }

    /// <summary>A square at z 2, much larger than the view, its UVs 0..1 over the middle of the view.</summary>
    private static Mesh Cover()
    {
        Vertex3D V(float x, float y) => new()
            { Position = new Vector3(x, y, 2), Normal = new Vector3(0, 0, -1), Color = Color.White, TexCoord0 = new Vector2(x / 2 + 0.5f, 0.5f - y / 2) };
        return Mesh.Create([V(-4, 4), V(4, 4), V(4, -4), V(-4, -4)], QuadIndices);
    }

    private static Texture Uniform(byte r, byte g)
    {
        var t = Texture.Create(2, 2, Enumerable.Repeat(new Color(r, g, 128), 4).ToArray());
        t.Wrap = TextureWrap.Repeat;
        return t;
    }

    /// <summary>A texel channel as the shader decodes it: (c - 128) / 127.</summary>
    private static float Decode(byte c) => Math.Clamp((c - 128f) / 127f, -1, 1);

    private static Material FullBright(params TextureLayer[] layers)
    {
        var m = new Material { Color = Color.White, Effects = MaterialEffects.FullBright | MaterialEffects.TwoSided };
        for (int i = 0; i < layers.Length; i++) m.Layers[i] = layers[i];
        return m;
    }

    private static TextureLayer OnScreen(Texture picture) => new() { Texture = picture, CoordSource = TextureCoordSource.Screen };

    private static TextureLayer Distortion(Texture texture, float strength) =>
        new() { Texture = texture, Role = TextureRole.Distortion, Distortion = strength };

    /// <summary>Draws the square with <paramref name="material"/> into a fresh 80 x 60 target and reads it.</summary>
    private Color[] Render(Material material)
    {
        using var mesh = Cover();
        using var target = RenderTarget.Create(Width, Height, depth: true);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(target);
        f.Clear(Color.Black);
        f.ClearDepth();
        f.DrawMesh(mesh, material, Matrix4x4.Identity, new Camera { Zoom = 1.6f, Near = 0.05f, Far = 100 }, new SceneSettings());
        var pixels = new Color[Width * Height];
        f.ReadPixels(0, 0, Width, Height, pixels);
        return pixels;
    }

    /// <summary>The first column of row <paramref name="y"/> that shows <paramref name="colour"/>, or -1.</summary>
    private static int FirstColumn(Color[] pixels, int y, Color colour)
    {
        for (int x = 0; x < Width; x++) if (pixels[y * Width + x] == colour) return x;
        return -1;
    }

    /// <summary>The first row of column <paramref name="x"/> that shows <paramref name="colour"/>, or -1.</summary>
    private static int FirstRow(Color[] pixels, int x, Color colour)
    {
        for (int y = 0; y < Height; y++) if (pixels[y * Width + x] == colour) return y;
        return -1;
    }

    /// <summary>The first pixel (column or row) whose centre, moved by <paramref name="shift"/> (in target sizes), is
    /// looked up at or past the picture's middle: where the quarters' edge shows. The test stays clear of a centre
    /// within a tenth of a pixel of the edge.</summary>
    private static int ExpectedEdge(float shift, int size)
    {
        float edge = size / 2f - shift * size - 0.5f;   // pixel x is looked up at (x + 0.5) / size + shift
        Assert.True(MathF.Abs(edge - MathF.Round(edge)) > 0.1f, $"The test's shift puts a pixel centre too close to the edge ({edge}).");
        return (int)MathF.Ceiling(edge);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_uniform_distortion_of_half_right_moves_the_screen_placed_picture_by_half_the_strength_of_the_target_width(
        bool rendered) => Gpu(() =>
    {
        using var file = Texture.Create(Width, Height, Picture());
        using var rendering = RenderTarget.Create(Width, Height);
        using var right = Uniform(191, 128);   // +0.496, 0: the closest 8-bit texel to (+0.5, 0)
        const float Strength = 0.25f;
        Texture picture = file;
        if (rendered)
        {
            using var f = w.BeginFrame(Color.Black);
            f.SetTarget(rendering);
            f.Clear(Color.Black);
            f.DrawTexture(file, new Rect(0, 0, Width, Height), new Rect(0, 0, Width, Height));
            picture = rendering.Texture;
            Assert.True(picture.IsBottomUp);
        }

        var still = Render(FullBright(OnScreen(picture)));
        Assert.Equal(Width / 2, FirstColumn(still, 10, Quarters[1]));
        var moved = Render(FullBright(OnScreen(picture), Distortion(right, Strength)));
        float shift = Decode(191) * Strength;
        Assert.True(MathF.Abs(shift * Width - 0.5f * Strength * Width) < 0.1f);   // half the strength of the width
        int edge = ExpectedEdge(shift, Width);
        Assert.Equal(30, edge);
        foreach (int y in new[] { 0, 10, 29 }) Assert.Equal(edge, FirstColumn(moved, y, Quarters[1]));
        foreach (int y in new[] { 30, 45, 59 }) Assert.Equal(edge, FirstColumn(moved, y, Quarters[3]));
        // Past the right edge the lookup clamps (a rendered texture and Texture.Create clamp by default): the last column.
        float lastLooked = (Width - 0.5f) / Width + shift;
        Assert.True(lastLooked > 1);
        for (int x = 70; x < Width; x++) Assert.Equal(LastColumn, moved[10 * Width + x]);
    });

    [Fact]
    public void A_repeating_picture_wraps_around_where_a_shifted_lookup_leaves_the_target() => Gpu(() =>
    {
        using var picture = Texture.Create(Width, Height, Picture());
        picture.Wrap = TextureWrap.Repeat;
        using var right = Uniform(191, 128);
        var moved = Render(FullBright(OnScreen(picture), Distortion(right, 0.25f)));
        // Pixel 70 of row 10 is looked up at (70.5 + 9.92) / 80 = 1.005: column 0 of the picture, top-left quarter.
        Assert.Equal(LastColumn, moved[10 * Width + 69]);
        Assert.Equal(Quarters[0], moved[10 * Width + 70]);
    });

    [Fact]
    public void A_distortion_down_the_picture_moves_the_picture_up() => Gpu(() =>
    {
        using var picture = Texture.Create(Width, Height, Picture());
        using var down = Uniform(128, 191);   // 0, +0.496: +V, down the target
        const float Strength = 0.2f;
        var moved = Render(FullBright(OnScreen(picture), Distortion(down, Strength)));
        int edge = ExpectedEdge(Decode(191) * Strength, Height);
        Assert.Equal(24, edge);
        foreach (int x in new[] { 0, 20, 39 }) Assert.Equal(edge, FirstRow(moved, x, Quarters[2]));
        Assert.Equal(Width / 2, FirstColumn(moved, 5, Quarters[1]));   // not moved across
    });

    [Fact]
    public void Several_distortion_layers_add_up_and_a_negative_texel_moves_the_other_way() => Gpu(() =>
    {
        using var picture = Texture.Create(Width, Height, Picture());
        using var right = Uniform(191, 128);
        using var left = Uniform(65, 128);   // -0.496
        var one = Render(FullBright(OnScreen(picture), Distortion(right, 0.25f)));
        var two = Render(FullBright(OnScreen(picture), Distortion(right, 0.15f), Distortion(right, 0.10f)));
        Assert.Equal(30, FirstColumn(two, 10, Quarters[1]));
        Assert.Equal(one, two);

        var back = Render(FullBright(OnScreen(picture), Distortion(left, 0.25f)));
        int edge = ExpectedEdge(Decode(65) * 0.25f, Width);
        Assert.Equal(50, edge);
        Assert.Equal(edge, FirstColumn(back, 10, Quarters[1]));

        // Three layers that cancel out: +0.25 right, -0.25 right (a negative strength), and the -0.496 texel at 0.
        var none = Render(FullBright(OnScreen(picture), Distortion(right, 0.25f), Distortion(right, -0.25f), Distortion(left, 0)));
        Assert.Equal(Render(FullBright(OnScreen(picture))), none);
    });

    [Fact]
    public void Strength_0_a_flat_texel_and_layers_placed_by_their_UVs_leave_the_picture_exactly_as_it_was() => Gpu(() =>
    {
        using var picture = Texture.Create(Width, Height, Picture());
        using var right = Uniform(191, 128);
        using var flat = Uniform(128, 128);
        var still = Render(FullBright(OnScreen(picture)));
        Assert.Equal(still, Render(FullBright(OnScreen(picture), Distortion(right, 0))));
        Assert.Equal(still, Render(FullBright(OnScreen(picture), Distortion(flat, 1))));
        Assert.Equal(still, Render(FullBright(Distortion(flat, 1), OnScreen(picture))));   // the order does not matter

        // A layer placed by its UVs is not moved: the same picture with and without a strong distortion layer.
        var byUv = new TextureLayer { Texture = picture };
        var plain = Render(FullBright(byUv));
        Assert.Contains(Quarters[3], plain);
        Assert.Equal(plain, Render(FullBright(byUv, Distortion(right, 0.25f))));
    });

    /// <summary>A 2 x 1 distortion texture, repeating, nearest: <paramref name="left"/> in its left half and
    /// <paramref name="right"/> in its right half (blue 128).</summary>
    private static Texture Halves(Color left, Color right)
    {
        var t = Texture.Create(2, 1, [left, right]);
        t.Wrap = TextureWrap.Repeat;
        t.Filter = TextureFilter.Nearest;
        return t;
    }

    /// <summary>Where the quarters' horizontal edge shows in column <paramref name="x"/>: the first row showing a lower
    /// quarter's colour, the left or right one by where column <paramref name="lookedUpX"/> of the picture lies.</summary>
    private static int EdgeRow(Color[] pixels, int x, float lookedUpX) => FirstRow(pixels, x, Quarters[lookedUpX < Width / 2f ? 2 : 3]);

    [Fact]
    public void A_distortion_layer_placed_by_the_world_from_above_shifts_only_where_its_distorting_half_lies_and_its_offset_moves_that() => Gpu(() =>
    {
        // The water of the demo: a distortion layer placed by WorldTop and scrolled by its offset. Its texture is half
        // "down" (0, +0.496) and half neutral; with scale 4 its U is world X / 4 - offset, so the distorting half covers
        // world X 0..2 (+ offset * 4), the neutral one -2..0: one boundary in the view, at world X = offset * 4.
        using var picture = Texture.Create(Width, Height, Picture());
        using var distortion = Halves(new Color(128, 191, 128), new Color(128, 128, 128));
        const float Strength = 0.2f, ScaleX = 4;
        int shifted = ExpectedEdge(Decode(191) * Strength, Height), still = Height / 2;
        Assert.Equal(24, shifted);
        // The square is at z 2 seen with zoom 1.6: world X maps to pixel column 40 + X * 1.6 / 2 * 40 = 40 + 32 X.
        static float Column(float worldX) => Width / 2f + worldX * 1.6f / 2 * (Width / 2f);

        int previousBoundary = -1;
        foreach (float offset in new[] { 0f, 0.125f, -0.0625f })
        {
            var layer = new TextureLayer
            {
                Texture = distortion, Role = TextureRole.Distortion, Distortion = Strength,
                CoordSource = TextureCoordSource.WorldTop, Scale = new Vector2(ScaleX, 1), Offset = new Vector2(offset, 0),
            };
            var moved = Render(FullBright(OnScreen(picture), layer));
            float boundaryX = offset * ScaleX;   // U = 0 where world X / 4 - offset = 0
            int boundary = (int)MathF.Ceiling(Column(boundaryX) - 0.5f);   // the first column whose centre is past it
            Assert.True(MathF.Abs(Column(boundaryX) - 0.5f - MathF.Round(Column(boundaryX) - 0.5f)) > 0.1f);
            for (int x = 0; x < Width - 1; x++)   // the picture's last column is all LastColumn
                Assert.True(EdgeRow(moved, x, x + 0.5f) == (x >= boundary ? shifted : still),
                    $"Offset {offset}: column {x} has its edge at row {EdgeRow(moved, x, x + 0.5f)}; the distorting half starts at column {boundary}.");
            if (previousBoundary < 0) Assert.Equal(40, boundary);
            previousBoundary = boundary;
        }
        // The boundary moved by the offset times the scale in world units: 0.5 (16 columns) for 0.125, -0.25 for -0.0625.
        Assert.Equal(56, (int)MathF.Ceiling(Column(0.125f * ScaleX) - 0.5f));
        Assert.Equal(32, previousBoundary);
    });

    [Fact]
    public void A_distortion_layer_placed_by_the_screen_is_read_at_the_undistorted_screen_position() => Gpu(() =>
    {
        // A uniform layer moves the picture right by 0.124 of the width (9.92 columns). A second distortion layer,
        // placed by the screen, is neutral on the left half of the target and "down" on the right: it is read where the
        // pixel is, not where the first layer moves the lookup to, so its boundary stays at column 40 (read at the moved
        // position it would start at column 31).
        using var picture = Texture.Create(Width, Height, Picture());
        using var right = Uniform(191, 128);
        using var downOnTheRight = Halves(new Color(128, 128, 128), new Color(128, 191, 128));
        const float Across = 0.25f, Down = 0.2f;
        var screenPlaced = new TextureLayer { Texture = downOnTheRight, Role = TextureRole.Distortion, Distortion = Down, CoordSource = TextureCoordSource.Screen };
        var moved = Render(FullBright(OnScreen(picture), Distortion(right, Across), screenPlaced));
        float across = Decode(191) * Across * Width;
        int shifted = ExpectedEdge(Decode(191) * Down, Height), still = Height / 2;
        for (int x = 0; x < 69; x++)   // from column 69 on the lookup reaches the picture's last column (LastColumn)
            Assert.True(EdgeRow(moved, x, x + 0.5f + across) == (x >= Width / 2 ? shifted : still),
                $"Column {x} has its edge at row {EdgeRow(moved, x, x + 0.5f + across)}.");
        // And alone it splits at the same column.
        var alone = Render(FullBright(OnScreen(picture), screenPlaced));
        for (int x = 0; x < Width - 1; x++) Assert.Equal(x >= Width / 2 ? shifted : still, EdgeRow(alone, x, x + 0.5f));
    });
}
