using System.Numerics;

namespace Bolt.Tests.Graphics;

[Collection("GraphicsDevice")]
public class GeometryReadBackTests : IDisposable
{
    private readonly DeviceScope _scope;
    private readonly FakeGpuDevice _fake;
    private static readonly VertexLayout Layout = new(new VertexElement("aPosition", VertexFormat.Float2));

    public GeometryReadBackTests() => _scope = new DeviceScope(out _fake);

    public void Dispose() => _scope.Dispose();

    private static Geometry Triangle() =>
        Geometry.Create<Vector2>(Layout, [new(1, 2), new(3, 4), new(5, 6)], [2u, 1u, 0u]);

    [Fact]
    public void ReadVertices_and_ReadIndices_return_what_was_uploaded()
    {
        using var g = Triangle();
        var vertices = new Vector2[3];
        var indices = new uint[3];
        g.ReadVertices<Vector2>(vertices);
        g.ReadIndices(indices);
        Assert.Equal([new(1, 2), new(3, 4), new(5, 6)], vertices);
        Assert.Equal([2u, 1u, 0u], indices);
    }

    [Fact]
    public void Only_VertexCount_and_IndexCount_elements_are_read_into_a_longer_destination()
    {
        using var g = Triangle();
        var vertices = Enumerable.Repeat(new Vector2(-1), 5).ToArray();
        g.ReadVertices<Vector2>(vertices);
        Assert.Equal(new Vector2(-1), vertices[3]);
        Assert.Contains($"ReadBuffer {g.VertexBuffer.Id} 24", _fake.Calls);
    }

    [Fact]
    public void A_short_destination_a_wrong_vertex_size_and_a_disposed_geometry_throw()
    {
        var g = Triangle();
        Assert.Throws<ArgumentException>(() => g.ReadVertices<Vector2>(new Vector2[2]));
        Assert.Throws<ArgumentException>(() => g.ReadIndices(new uint[2]));
        Assert.Throws<ArgumentException>(() => g.ReadVertices<Vector3>(new Vector3[3]));
        g.Dispose();
        Assert.Throws<ObjectDisposedException>(() => g.ReadVertices<Vector2>(new Vector2[3]));
        Assert.Throws<ObjectDisposedException>(() => g.ReadIndices(new uint[3]));
    }

    [Fact]
    public void An_empty_geometry_reads_nothing()
    {
        using var g = Geometry.Create<Vector2>(Layout, ReadOnlySpan<Vector2>.Empty, ReadOnlySpan<uint>.Empty);
        _fake.Calls.Clear();
        g.ReadVertices<Vector2>(Span<Vector2>.Empty);
        g.ReadIndices(Span<uint>.Empty);
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("ReadBuffer"));
    }
}
