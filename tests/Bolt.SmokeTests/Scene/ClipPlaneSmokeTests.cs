using System.Numerics;
using Bolt.Scene;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// <see cref="CameraEntity.ClipSurface"/> on the real GPU: a cube that a level or a tilted plane cuts is drawn only on
/// the plane's near side, the cut within one pixel of the plane's line on screen, with either lighting mode. Opens a
/// window on screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class ClipPlaneSmokeTests(GpuFixture fixture)
{
    private const int Size = 64;
    private static readonly Color Red = new(255, 0, 0), Blue = new(0, 0, 160);

    /// <summary>A camera at the origin looking along +Z, clearing to blue, and a full-bright red cube of half-size 2 at
    /// z = 5: its front face (z = 3) covers the middle of the 64x64 view, 32/3 pixels to a unit.</summary>
    private static (World World, CameraEntity Camera) Scene(LightingMode lighting)
    {
        var w = new World { Lighting = lighting };
        w.SetDefaultViewport(0, 0, Size, Size);
        var cam = w.CreateCamera();
        cam.ClearColor = Blue;
        var cube = w.CreateCube();
        cube.Color = Red;
        cube.Effects = MaterialEffects.FullBright;
        cube.SetPosition(0, 0, 5);
        cube.SetScale(2, 2, 2);
        return (w, cam);
    }

    private Color[] Render(World w)
    {
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        w.Render(f);
        var pixels = new Color[Size * Size];
        f.ReadPixels(0, 0, Size, Size, pixels);
        return pixels;
    }

    private static bool Near(Color expected, Color actual) =>
        Math.Abs(expected.R - actual.R) <= 8 && Math.Abs(expected.G - actual.G) <= 8 && Math.Abs(expected.B - actual.B) <= 8;

    /// <summary>Every pixel of the cube's front face is red on the plane's kept side and blue beyond it, except those
    /// whose centre lies within one pixel of the plane's line on the face.</summary>
    private static void CutAlongThePlane(Color[] pixels, Vector4 plane)
    {
        const float depth = 3, pixelsPerUnit = Size / 2f / depth;
        var across = new Vector2(plane.X, plane.Y).Length();
        int red = 0, blue = 0;
        for (int row = 12; row < 52; row++)
            for (int column = 12; column < 52; column++)
            {
                var p = new Vector3(((column + 0.5f) / (Size / 2f) - 1) * depth, (1 - (row + 0.5f) / (Size / 2f)) * depth, depth);
                var side = Vector3.Dot(new Vector3(plane.X, plane.Y, plane.Z), p) + plane.W;
                if (MathF.Abs(side) / across * pixelsPerUnit <= 1) continue;
                var expected = side >= 0 ? Red : Blue;
                var actual = pixels[row * Size + column];
                Assert.True(Near(expected, actual), $"pixel ({column}, {row}), {side:0.000} from the plane: expected {expected}, read {actual}");
                if (side >= 0) red++;
                else blue++;
            }
        Assert.True(red > 200 && blue > 200, $"{red} red and {blue} blue pixels");
    }

    [Theory]
    [InlineData(LightingMode.PerVertex)]
    [InlineData(LightingMode.PerPixel)]
    public void A_cube_half_below_a_level_plane_draws_only_its_upper_half(LightingMode lighting) => GpuThread.Run(() =>
    {
        var (w, cam) = Scene(lighting);
        using var _w = w;
        var water = w.CreatePivot();
        water.SetPosition(0, 0.5f, 0);
        cam.ClipSurface = water;
        var pixels = Render(w);
        CutAlongThePlane(pixels, new Vector4(0, 1, 0, -0.5f));
        // the line y = 0.5 on the face is 32 - 0.5 * 32/3 = 26.67 pixels from the top
        Assert.True(Near(Red, pixels[26 * Size + 32]), $"row 26 {pixels[26 * Size + 32]}");
        Assert.True(Near(Blue, pixels[27 * Size + 32]), $"row 27 {pixels[27 * Size + 32]}");

        cam.ClipSurface = null;   // off: the whole face again
        pixels = Render(w);
        Assert.True(Near(Red, pixels[45 * Size + 32]), $"row 45 {pixels[45 * Size + 32]}");
    });

    [Fact]
    public void A_tilted_plane_cuts_along_the_tilted_line() => GpuThread.Run(() =>
    {
        var (w, cam) = Scene(LightingMode.PerVertex);
        using var _w = w;
        var parent = w.CreatePivot();
        parent.SetScale(3, 3, 3);   // a scaled parent changes nothing but the origin
        var water = w.CreatePivot(parent);
        water.SetRotation(0, 0, 30);
        cam.ClipSurface = water;
        var normal = Vector3.Normalize(Entity.TFormVector(Vector3.UnitY, water, null));
        CutAlongThePlane(Render(w), new Vector4(normal, 0));
    });
}
