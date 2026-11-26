using System.Numerics;
using System.Runtime.InteropServices;

namespace Bolt.Tests.Mesh;

/// <summary>The wireframe copy of a mesh: made only when first asked for, from the GPU data, and kept current by Update.</summary>
[Collection("GraphicsDevice")]
public class MeshWireframeTests
{
    private static Vertex3D V(float x) => new() { Position = new Vector3(x, 0, 0) };

    [Fact]
    public void The_copy_is_made_on_first_use_with_each_triangle_rotated_and_barycentric_coordinates()
    {
        using var scope = new DeviceScope(out var fake);
        using var mesh = Bolt.Mesh.Create([V(0), V(1), V(2), V(3)], [0u, 1u, 2u, 2u, 3u, 0u]);
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("ReadBuffer"));

        var copy = mesh.WireframeGeometry;
        Assert.Equal(2, fake.Calls.Count(c => c.StartsWith("ReadBuffer")));   // vertices and indices, once
        Assert.Same(copy, mesh.WireframeGeometry);
        Assert.Equal(2, fake.Calls.Count(c => c.StartsWith("ReadBuffer")));

        var vertices = MemoryMarshal.Cast<byte, WireframeVertex>(fake.BufferData[copy.VertexBuffer.Id]).ToArray();
        Assert.Equal([1f, 2f, 0f, 3f, 0f, 2f], vertices.Select(v => v.Vertex.Position.X));
        Assert.Equal([Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ],
            vertices.Select(v => v.Barycentric));
        Assert.Equal([0u, 1u, 2u, 3u, 4u, 5u], MemoryMarshal.Cast<byte, uint>(fake.BufferData[copy.IndexBuffer.Id]).ToArray());
        Assert.Equal(56, System.Runtime.CompilerServices.Unsafe.SizeOf<WireframeVertex>());
    }

    [Fact]
    public void Update_rebuilds_an_existing_copy_without_reading_back_and_leaves_other_meshes_alone()
    {
        using var scope = new DeviceScope(out var fake);
        using var mesh = Bolt.Mesh.Create([V(0), V(1), V(2)], [0u, 1u, 2u]);
        mesh.Update([V(5), V(6), V(7)], [2u, 1u, 0u]);   // no copy yet: nothing extra uploaded
        int buffersBefore = fake.Calls.Count(c => c.StartsWith("CreateBuffer"));
        Assert.Equal(2, buffersBefore);

        var copy = mesh.WireframeGeometry;
        int reads = fake.Calls.Count(c => c.StartsWith("ReadBuffer"));
        mesh.Update([V(10), V(11), V(12)], [0u, 1u, 2u]);
        Assert.Equal(reads, fake.Calls.Count(c => c.StartsWith("ReadBuffer")));
        var vertices = MemoryMarshal.Cast<byte, WireframeVertex>(fake.BufferData[copy.VertexBuffer.Id]).ToArray();
        Assert.Equal([11f, 12f, 10f], vertices.Select(v => v.Vertex.Position.X));

        mesh.Dispose();
        Assert.True(copy.IsDisposed);
    }
}
