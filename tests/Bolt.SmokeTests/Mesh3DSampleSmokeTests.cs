using System.Numerics;
using Mesh3D;

namespace Bolt.SmokeTests;

/// <summary>
/// Runs the scene of <c>samples/Mesh3D</c> for 3 frames in the shared 64x64 window, in each mode, and checks that the
/// cube is at the centre and the 2D drawn before the 3D is still there. Opens a window on screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class Mesh3DSampleSmokeTests(GpuFixture fixture)
{
    private static void Gpu(Action test) => GpuThread.Run(test);

    private static void RunThreeFrames(Window window, bool pixelLighting, bool wireframe, bool antialias, bool expectCube)
    {
        using var scene = new Mesh3DScene { PixelLighting = pixelLighting, Wireframe = wireframe, Antialias = antialias };
        for (int i = 0; i < 3; i++)
        {
            using var frame = window.BeginFrame(Mesh3DScene.Background);
            scene.Draw(frame, i * 0.1f);
            var px = new Color[window.Width * window.Height];
            frame.ReadPixels(0, 0, window.Width, window.Height, px);
            var centre = px[window.Height / 2 * window.Width + window.Width / 2];
            if (expectCube) Assert.NotEqual(Mesh3DScene.Background, centre);
            Assert.Equal(new Color(60, 40, 90), px[(window.Height - 2) * window.Width + 1]);   // the 2D band drawn before the 3D
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void The_scene_draws_the_cube_at_the_centre(bool pixelLighting, bool antialias) => Gpu(() =>
        RunThreeFrames(fixture.Window, pixelLighting, wireframe: false, antialias, expectCube: true));

    [Fact] public void The_wireframe_scene_runs_with_and_without_antialiasing() => Gpu(() =>
    {
        RunThreeFrames(fixture.Window, false, wireframe: true, antialias: false, expectCube: false);
        RunThreeFrames(fixture.Window, true, wireframe: true, antialias: true, expectCube: false);
    });

    [Fact] public void The_helper_meshes_wind_clockwise_seen_from_outside() => Gpu(() =>
    {
        foreach (var (vertices, indices) in new[] { Mesh3DScene.CubeData(1), Mesh3DScene.SphereData(1, 8, 16) })
        {
            for (int i = 0; i < indices.Length; i += 3)
            {
                Vertex3D a = vertices[indices[i]], b = vertices[indices[i + 1]], c = vertices[indices[i + 2]];
                var area = Vector3.Cross(b.Position - a.Position, c.Position - a.Position);
                if (area.LengthSquared() < 1e-12f) continue;   // a sliver at a pole
                Assert.True(Vector3.Dot(area, a.Normal + b.Normal + c.Normal) > 0, $"Triangle {i / 3} is not clockwise from outside.");
            }
        }
    });
}
