using World3D;

namespace Bolt.SmokeTests;

/// <summary>
/// Runs the scene of <c>samples/World3D</c> for 3 frames in the shared 64x64 window, in each mode, and checks that
/// something is drawn at the centre and that the map camera drew into its corner. Opens a window on screen (the
/// shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class World3DSampleSmokeTests(GpuFixture fixture)
{
    private static void Gpu(Action test) => GpuThread.Run(test);

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    [InlineData(true, true, true)]
    public void The_scene_runs_for_three_frames(bool pixelLighting, bool wireframe, bool antialias) => Gpu(() =>
    {
        var window = fixture.Window;
        using var scene = new World3DScene { PixelLighting = pixelLighting, Wireframe = wireframe, Antialias = antialias };
        var map = World3DScene.MapViewport(window.Width, window.Height);
        for (int i = 0; i < 3; i++)
        {
            scene.Update(0.1f);
            using var frame = window.BeginFrame(Color.Black);
            scene.Draw(frame);
            var px = new Color[window.Width * window.Height];
            frame.ReadPixels(0, 0, window.Width, window.Height, px);
            if (!wireframe) Assert.False(Near(World3DScene.Sky, px[window.Height / 2 * window.Width + window.Width / 2]), "nothing at the centre");
            var corner = px[((int)map.Y + 1) * window.Width + (int)map.X + 1];
            Assert.True(Near(World3DScene.MapBackground, corner), $"the map's corner is {corner}");
        }
    });

    private static bool Near(Color a, Color b) =>
        Math.Abs(a.R - b.R) <= 2 && Math.Abs(a.G - b.G) <= 2 && Math.Abs(a.B - b.B) <= 2;
}
