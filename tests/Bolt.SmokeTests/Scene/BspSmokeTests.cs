using Bolt.Scene;
using Bolt.Tests.Scene.Loading;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// Quake 3 levels (<see cref="BspModel"/>) on the real GPU: the room of the reader's tests seen from its middle, looking
/// at the wall ahead. Lit by its lightmap, the level ignores directional lights and the scene's ambient light (its own,
/// black by default, applies instead), point lights still light it, and a white lightmap shows the wall's texture as it
/// is. Opens a window on screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class BspSmokeTests(GpuFixture fixture) : IDisposable
{
    private const int Size = 64;
    private static readonly Color WallColour = new(200, 100, 50);

    private readonly string _dir = Directory.CreateTempSubdirectory("bolt-bsp-smoke-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    /// <summary>The room with every lightmap texel <paramref name="lightmap"/>, its wall texture beside it; a world with
    /// white scene ambient light and a directional light shining on the wall ahead, the camera in the middle.</summary>
    private (World World, BspModel Level) Scene(byte lightmap, LightingMode lighting)
    {
        var writer = BspWriter.Room();
        var texels = new byte[BspWriter.LightmapBytes];
        Array.Fill(texels, lightmap);
        writer.Lightmaps[0] = texels;
        var path = Path.Combine(_dir, "room.bsp");
        File.WriteAllBytes(path, writer.Build());
        PictureBaseline.WritePng(Path.Combine(_dir, "wall.png"), [WallColour, WallColour, WallColour, WallColour], 2, 2);
        PictureBaseline.WritePng(Path.Combine(_dir, "floor.png"), [Color.White, Color.White, Color.White, Color.White], 2, 2);

        var w = new World { Lighting = lighting, AmbientRgb = System.Numerics.Vector3.One };
        w.SetDefaultViewport(0, 0, Size, Size);
        w.CreateCamera().Far = 1000;
        w.CreateLight();   // directional, along +Z: onto the wall ahead
        var level = w.LoadBsp(path);
        Assert.NotNull(level);
        return (w, level);
    }

    private Color Centre(World w)
    {
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        w.Render(f);
        var pixels = new Color[Size * Size];
        f.ReadPixels(0, 0, Size, Size, pixels);
        return pixels[Size / 2 * Size + Size / 2];
    }

    private static bool Near(Color expected, Color actual) =>
        Math.Abs(expected.R - actual.R) <= 8 && Math.Abs(expected.G - actual.G) <= 8 && Math.Abs(expected.B - actual.B) <= 8;

    [Theory]
    [InlineData(LightingMode.PerVertex)]
    [InlineData(LightingMode.PerPixel)]
    public void A_black_lightmap_stays_black_under_a_directional_light_and_white_ambient(LightingMode lighting) => GpuThread.Run(() =>
    {
        var (w, _) = Scene(0, lighting);
        using var _w = w;
        var centre = Centre(w);
        Assert.True(Near(new Color(0, 0, 0), centre), $"read {centre}");
    });

    [Theory]
    [InlineData(LightingMode.PerVertex)]
    [InlineData(LightingMode.PerPixel)]
    public void A_point_light_inside_lights_a_black_lightmapped_wall(LightingMode lighting) => GpuThread.Run(() =>
    {
        var (w, _) = Scene(0, lighting);
        using var _w = w;
        var lamp = w.CreateLight(LightKind.Point);
        lamp.SetPosition(0, 0, 64);
        var centre = Centre(w);
        Assert.True(centre.R + centre.G + centre.B > 48, $"read {centre}");
    });

    [Theory]
    [InlineData(LightingMode.PerVertex)]
    [InlineData(LightingMode.PerPixel)]
    public void A_white_lightmap_shows_the_wall_texture(LightingMode lighting) => GpuThread.Run(() =>
    {
        var (w, _) = Scene(255, lighting);
        using var _w = w;
        var centre = Centre(w);
        Assert.True(Near(WallColour, centre), $"expected {WallColour}, read {centre}");
    });

    [Fact]
    public void The_level_ambient_light_lights_a_black_lightmapped_wall() => GpuThread.Run(() =>
    {
        var (w, level) = Scene(0, LightingMode.PerPixel);
        using var _w = w;
        w.AmbientRgb = System.Numerics.Vector3.Zero;   // the scene's does not reach the level: its own does
        level.AmbientRgb = System.Numerics.Vector3.One;
        var centre = Centre(w);
        Assert.True(Near(WallColour, centre), $"expected {WallColour}, read {centre}");
    });
}
