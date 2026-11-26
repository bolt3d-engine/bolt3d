using System.Numerics;

namespace Bolt.SmokeTests;

/// <summary>Creates and updates a <see cref="Mesh"/> on the real GPU. Opens a window on screen (the shared one of the "Gpu" collection).</summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class MeshSmokeTests(GpuFixture fixture)
{
    private static void Gpu(Action test) => GpuThread.Run(test);

    private static Vertex3D V(float x, float y) => new() { Position = new Vector3(x, y, 0), Color = Color.White };

    [Fact] public void Create_and_update_report_counts() => Gpu(() => {
        _ = fixture.Window;
        using var mesh = Mesh.Create([V(0, 0), V(1, 0), V(0, 1)], [0u, 1u, 2u], dynamic: true);
        Assert.Equal(3, mesh.VertexCount);
        Assert.Equal(1, mesh.TriangleCount);
        mesh.Update([V(0, 0), V(1, 0), V(0, 1), V(1, 1)], [0u, 1u, 2u, 2u, 1u, 3u]);
        Assert.Equal(4, mesh.VertexCount);
        Assert.Equal(2, mesh.TriangleCount);
        Assert.Throws<ArgumentException>(() => mesh.Update([V(0, 0)], [0u, 0u]));
    });
}
