using System.Numerics;

namespace Bolt.SmokeTests;

/// <summary>
/// Texture coordinate sources on the GPU (<see cref="TextureCoordSource"/>). <see cref="TextureCoordSource.Screen"/>:
/// a texture the size of the target, on a turned mesh, shows at each pixel the texel a full-target
/// <see cref="Frame.DrawTexture(Texture, Rect, Rect, float, Vector2, Color?)"/> of it shows there, for a texture loaded
/// top-down or rendered bottom-up, drawn into a render target or into the window, and inside a camera with a small
/// viewport. <see cref="TextureCoordSource.WorldTop"/>: a tilted patch shows the texel at (world X, -world Z) under each
/// pixel whatever its own texture coordinates; scale 2 doubles the period; seen from above with +Z up the picture, a
/// picture reads upright. Materials are full-bright and white, so a
/// pixel is its texel. Opens a window on screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class CoordSourceSmokeTests(GpuFixture fixture)
{
    private Window w => fixture.Window;

    private static void Gpu(Action test) => GpuThread.Run(test);

    private static readonly uint[] QuadIndices = [0u, 1u, 2u, 2u, 3u, 0u];

    private static readonly Color[] Quarters = [new(220, 40, 40), new(40, 200, 60), new(50, 60, 220), new(230, 210, 40)];

    private static Material FullBright(Texture texture, TextureCoordSource source, Vector2? scale = null)
    {
        var m = new Material { Color = Color.White, Effects = MaterialEffects.FullBright | MaterialEffects.TwoSided };
        m.Layers[0] = new TextureLayer { Texture = texture, CoordSource = source, Scale = scale ?? Vector2.One };
        return m;
    }

    /// <summary>Four coloured quarters (top-left, top-right, bottom-left, bottom-right), or with <paramref name="grid"/>
    /// a one-pixel checkerboard of light and dark (each pixel unlike its four neighbours). No pixel is black.</summary>
    private static Color[] Picture(int width, int height, bool grid)
    {
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = grid
                    ? ((x + y) % 2 == 0 ? new Color(235, 225, 215) : new Color(30, 40, 50))
                    : Quarters[(y < height / 2 ? 0 : 2) + (x < width / 2 ? 0 : 1)];
        return pixels;
    }

    /// <summary>A square of half-size 1, its own UVs running the "wrong" way, turned about three axes and moved to z 3.</summary>
    private static Mesh TurnedSquare(float size, out Matrix4x4 world)
    {
        Vertex3D V(float x, float y, float u, float v) => new()
            { Position = new Vector3(x, y, 0), Normal = new Vector3(0, 0, -1), Color = Color.White, TexCoord0 = new Vector2(u, v) };
        world = Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationZ(30 * MathF.PI / 180) * Matrix4x4.CreateRotationY(35 * MathF.PI / 180)
            * Matrix4x4.CreateRotationX(-20 * MathF.PI / 180) * Matrix4x4.CreateTranslation(0.1f, -0.05f, 3);
        return Mesh.Create([V(-1, 1, 0.9f, 3), V(1, 1, -2, 0.2f), V(1, -1, 7, -1), V(-1, -1, 0.3f, 0.3f)], QuadIndices);
    }

    private static Color[] Read(Frame f)
    {
        var pixels = new Color[f.Width * f.Height];
        f.ReadPixels(0, 0, f.Width, f.Height, pixels);
        return pixels;
    }

    /// <summary>Every pixel the mesh covered (not the black clear colour) equals the reference within 2 per channel;
    /// at least <paramref name="atLeast"/> of them.</summary>
    private static void ShowsReference(Color[] reference, Color[] actual, int width, int atLeast, string what)
    {
        int covered = 0;
        for (int i = 0; i < actual.Length; i++)
        {
            var a = actual[i];
            if (a == Color.Black) continue;
            covered++;
            var e = reference[i];
            Assert.True(Math.Abs(e.R - a.R) <= 2 && Math.Abs(e.G - a.G) <= 2 && Math.Abs(e.B - a.B) <= 2,
                $"Expected {e} but read {a} at ({i % width},{i / width}), {what}.");
        }
        Assert.True(covered >= atLeast, $"The mesh should cover at least {atLeast} pixels, not {covered}, {what}.");
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void A_screen_placed_texture_shows_each_texel_at_its_own_pixel_as_a_full_target_draw_does(
        bool rendered, bool intoWindow, bool grid) => Gpu(() =>
    {
        using var f = w.BeginFrame(Color.Black);
        using var target = RenderTarget.Create(80, 60, depth: true);
        if (!intoWindow) f.SetTarget(target);
        int width = f.Width, height = f.Height;
        using var file = Texture.Create(width, height, Picture(width, height, grid));
        Assert.False(file.IsBottomUp);
        using var rendering = RenderTarget.Create(width, height);
        var picture = file;
        if (rendered)
        {
            // The same picture drawn into a render target: stored bottom-up.
            f.SetTarget(rendering);
            f.Clear(Color.Black);
            f.DrawTexture(file, new Rect(0, 0, width, height), new Rect(0, 0, width, height));
            f.SetTarget(intoWindow ? null : target);
            picture = rendering.Texture;
            Assert.True(picture.IsBottomUp);
        }

        f.Clear(Color.Black);
        f.DrawTexture(picture, new Rect(0, 0, width, height), new Rect(0, 0, width, height));
        var reference = Read(f);
        Assert.Equal(Picture(width, height, grid), reference);   // the contract's own picture

        using var mesh = TurnedSquare(1, out var world);
        f.Clear(Color.Black);
        f.ClearDepth();
        f.DrawMesh(mesh, FullBright(picture, TextureCoordSource.Screen), world, new Camera { Near = 0.05f, Far = 100 }, new SceneSettings());
        ShowsReference(reference, Read(f), width, width * height / 30,
            $"{(rendered ? "rendered" : "file")} texture into the {(intoWindow ? "window" : "render target")}{(grid ? ", grid" : "")}");
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void In_a_camera_with_a_small_viewport_the_picture_still_lines_up_with_the_target(bool rendered) => Gpu(() =>
    {
        const int Width = 72, Height = 56;
        var viewport = new Rect(12, 20, 30, 24);
        using var f = w.BeginFrame(Color.Black);
        using var file = Texture.Create(Width, Height, Picture(Width, Height, grid: false));
        using var rendering = RenderTarget.Create(Width, Height);
        using var target = RenderTarget.Create(Width, Height, depth: true);
        var picture = file;
        if (rendered)
        {
            f.SetTarget(rendering);
            f.Clear(Color.Black);
            f.DrawTexture(file, new Rect(0, 0, Width, Height), new Rect(0, 0, Width, Height));
            picture = rendering.Texture;
        }
        f.SetTarget(target);
        f.Clear(Color.Black);
        f.DrawTexture(picture, new Rect(0, 0, Width, Height), new Rect(0, 0, Width, Height));
        var reference = Read(f);

        // Over the viewport's middle the picture's quarters meet (36, 28): all four show inside it.
        using var mesh = TurnedSquare(2.5f, out var world);
        f.Clear(Color.Black);
        f.ClearDepth();
        f.DrawMesh(mesh, FullBright(picture, TextureCoordSource.Screen), world,
            new Camera { Near = 0.05f, Far = 100, Viewport = viewport }, new SceneSettings());
        var actual = Read(f);
        ShowsReference(reference, actual, Width, 300, $"{(rendered ? "rendered" : "file")} texture in viewport {viewport}");
        for (int i = 0; i < actual.Length; i++)
        {
            int x = i % Width, y = i / Width;
            if (x < 12 || x >= 42 || y < 20 || y >= 44) Assert.Equal(Color.Black, actual[i]);
        }
        foreach (var quarter in Quarters) Assert.Contains(quarter, actual);
    });

    private const int Size = 96;

    /// <summary>A camera 4 units above the origin looking straight down: world X to the right, world Z up the picture.</summary>
    private static Camera FromAbove() => new()
    {
        Zoom = 1.6f, Near = 0.05f, Far = 100,
        View = new Matrix4x4(1, 0, 0, 0, 0, 0, -1, 0, 0, 1, 0, 0, 0, 0, 4, 1),
    };

    /// <summary>A patch of 3 x 3 units in the object's XZ plane with the given texture coordinates at its corners.</summary>
    private static Mesh Patch(Vector2[] uvs)
    {
        Vertex3D V(float x, float z, Vector2 uv) => new()
            { Position = new Vector3(x, 0, z), Normal = Vector3.UnitY, Color = Color.White, TexCoord0 = uv, TexCoord1 = uv * 3 };
        return Mesh.Create([V(-1.5f, 1.5f, uvs[0]), V(1.5f, 1.5f, uvs[1]), V(1.5f, -1.5f, uvs[2]), V(-1.5f, -1.5f, uvs[3])], QuadIndices);
    }

    /// <summary>Tilted about X and Z and moved: a slope, not level.</summary>
    private static readonly Matrix4x4 Slope = Matrix4x4.CreateRotationX(25 * MathF.PI / 180) * Matrix4x4.CreateRotationZ(-15 * MathF.PI / 180)
        * Matrix4x4.CreateTranslation(0.3f, -0.2f, 0.2f);

    /// <summary>
    /// Pins <see cref="TextureCoordSource.WorldTop"/>'s orientation: U is world X and V is minus world Z. One tile of a
    /// 2 x 2 picture (four different quarters, nearest filter, clamped) lies on a level square from X 0 to 1 and Z -1
    /// to 0, seen from straight above with world X to the right and world +Z up the picture. Texel row 0 (the
    /// picture's top) lies at the +Z side of the tile (Z from -0.5 to 0) and texel column 0 at its -X side (X from 0 to
    /// 0.5), so on screen the picture reads upright and unmirrored: each quarter of the square shows the same quarter
    /// of the picture. The same for a texture loaded top-down and one rendered into (stored bottom-up).
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_world_placed_picture_seen_from_above_with_plus_Z_up_reads_upright(bool rendered) => Gpu(() =>
    {
        using var file = Texture.Create(2, 2, Quarters);
        using var rendering = RenderTarget.Create(2, 2);
        using var target = RenderTarget.Create(Size, Size, depth: true);
        using var f = w.BeginFrame(Color.Black);
        var picture = file;
        if (rendered)
        {
            f.SetTarget(rendering);
            f.Clear(Color.Black);
            f.DrawTexture(file, new Rect(0, 0, 2, 2), new Rect(0, 0, 2, 2));
            picture = rendering.Texture;
            Assert.True(picture.IsBottomUp);
        }
        picture.Filter = TextureFilter.Nearest;
        picture.Wrap = TextureWrap.Clamp;

        Vertex3D V(float x, float z) => new()
            { Position = new Vector3(x, 0, z), Normal = Vector3.UnitY, Color = Color.White, TexCoord0 = new Vector2(5, -7) };
        using var square = Mesh.Create([V(0, 0), V(1, 0), V(1, -1), V(0, -1)], QuadIndices);
        // From 4 units above (0.5, 0, -0.5), the square's middle: X to the right, +Z up the picture; the square fills the
        // middle half of the target (pixels 24 to 72 each way).
        var camera = new Camera
        {
            Zoom = 4, Near = 0.05f, Far = 100,
            View = new Matrix4x4(1, 0, 0, 0, 0, 0, -1, 0, 0, 1, 0, 0, -0.5f, 0.5f, 4, 1),
        };
        f.SetTarget(target);
        f.Clear(Color.Black);
        f.ClearDepth();
        f.DrawMesh(square, FullBright(picture, TextureCoordSource.WorldTop), Matrix4x4.Identity, camera, new SceneSettings());
        var pixels = Read(f);
        string what = rendered ? "rendered texture" : "file texture";
        // Quarter i of the picture (top-left, top-right, bottom-left, bottom-right) in the same quarter of the square.
        (int X, int Y)[] middles = [(36, 36), (60, 36), (36, 60), (60, 60)];
        for (int i = 0; i < 4; i++)
            for (int dy = -8; dy <= 8; dy++)
                for (int dx = -8; dx <= 8; dx++)
                {
                    int x = middles[i].X + dx, y = middles[i].Y + dy;
                    Assert.True(Quarters[i] == pixels[y * Size + x], $"Expected {Quarters[i]} but read {pixels[y * Size + x]} at ({x},{y}), {what}.");
                }
        Assert.Equal(Color.Black, pixels[10 * Size + 10]);   // outside the square
    });

    [Theory]
    [InlineData(1f, 0)]
    [InlineData(1f, 1)]
    [InlineData(2f, 0)]
    [InlineData(2f, 1)]
    public void A_world_placed_texture_repeats_every_unit_of_world_X_and_Z_on_a_slope_whatever_the_meshs_own_coordinates(
        float scale, int uvSet) => Gpu(() =>
    {
        Vector2[] uvs = uvSet == 0
            ? [new(0, 0), new(1, 0), new(1, 1), new(0, 1)]
            : [new(0.7f, -3), new(0.7f, -3), new(12, 0.25f), new(-5, 9)];
        using var mesh = Patch(uvs);
        using var texture = Texture.Create(2, 2, Quarters);
        texture.Filter = TextureFilter.Nearest;
        texture.Wrap = TextureWrap.Repeat;
        var camera = FromAbove();

        using var target = RenderTarget.Create(Size, Size, depth: true);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(target);
        f.Clear(Color.Black);
        f.DrawMesh(mesh, FullBright(texture, TextureCoordSource.WorldTop, new Vector2(scale)), Slope, camera, new SceneSettings());
        var pixels = Read(f);

        var viewProj = camera.View * camera.GetProjection(Size, Size);
        Assert.True(Matrix4x4.Invert(viewProj, out var inverseViewProj));
        Assert.True(Matrix4x4.Invert(Slope, out var inverseWorld));
        int compared = 0;
        var seen = new HashSet<Color>();
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float ndcX = (x + 0.5f) / Size * 2 - 1, ndcY = 1 - (y + 0.5f) / Size * 2;
                Vector3 Unproject(float z)
                {
                    var h = Vector4.Transform(new Vector4(ndcX, ndcY, z, 1), inverseViewProj);
                    return Vector3.Transform(new Vector3(h.X, h.Y, h.Z) / h.W, inverseWorld);
                }
                Vector3 a = Unproject(-1), b = Unproject(1);
                var local = a + (b - a) * (a.Y / (a.Y - b.Y));   // where the ray meets the patch's plane
                if (MathF.Abs(local.X) > 1.45f || MathF.Abs(local.Z) > 1.45f) continue;   // off or at the edge
                var p = Vector3.Transform(local, Slope);
                float u = p.X / scale, v = -p.Z / scale;   // V is minus world Z
                float fu = u - MathF.Floor(u), fv = v - MathF.Floor(v);
                static bool NearSeam(float t) => MathF.Abs(t - 0.5f) < 0.03f || t < 0.03f || t > 0.97f;
                if (NearSeam(fu) || NearSeam(fv)) continue;
                var expected = Quarters[(fv < 0.5f ? 0 : 2) + (fu < 0.5f ? 0 : 1)];
                var actual = pixels[y * Size + x];
                Assert.True(expected == actual,
                    $"Expected {expected} but read {actual} at ({x},{y}), world ({p.X:0.000}, {p.Z:0.000}), scale {scale}, UV set {uvSet}.");
                seen.Add(actual);
                compared++;
            }
        Assert.True(compared > 1500, $"Only {compared} pixels compared.");
        Assert.Equal(4, seen.Count);
    });
}
