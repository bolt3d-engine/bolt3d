using System.Numerics;

namespace Bolt.Tests.Graphics;

[Collection("GraphicsDevice")]
public class GeometryTests
{
    [Fact]
    public void Geometry_rejects_vertex_size_mismatch()
    {
        using var scope = new DeviceScope(out _);
        var layout = new VertexLayout(new VertexElement("aPosition", VertexFormat.Float3));
        var ex = Assert.Throws<ArgumentException>(() => Geometry.Create<Vector2>(layout, new Vector2[3], new uint[] { 0, 1, 2 }));
        Assert.Contains("8", ex.Message);
        Assert.Contains("12", ex.Message);
    }

    [Fact]
    public void Create_uploads_vertices_and_indices_to_two_buffers()
    {
        using var scope = new DeviceScope(out var fake);
        var layout = new VertexLayout(new VertexElement("aPosition", VertexFormat.Float2));
        using var g = Geometry.Create<Vector2>(layout, new[] { new Vector2(1, 2), new Vector2(3, 4), new Vector2(5, 6) },
            new uint[] { 0, 1, 2 }, dynamic: true);
        Assert.Equal(3, g.IndexCount);
        Assert.Same(layout, g.Layout);
        Assert.Contains("CreateBuffer Vertex 24 dynamic=True", fake.Calls);
        Assert.Contains("CreateBuffer Index 12 dynamic=True", fake.Calls);
        Assert.Equal(24, fake.BufferData[g.VertexBuffer.Id].Length);
        Assert.Equal(12, fake.BufferData[g.IndexBuffer.Id].Length);
    }

    [Fact]
    public void Update_replaces_data_and_index_count()
    {
        using var scope = new DeviceScope(out var fake);
        var layout = new VertexLayout(new VertexElement("aPosition", VertexFormat.Float2));
        using var g = Geometry.Create<Vector2>(layout, new Vector2[3], new uint[] { 0, 1, 2 }, dynamic: true);
        g.Update<Vector2>(new Vector2[4], new uint[] { 0, 1, 2, 0, 2, 3 });
        Assert.Equal(6, g.IndexCount);
        Assert.Equal(32, fake.BufferData[g.VertexBuffer.Id].Length);
        Assert.Equal(24, fake.BufferData[g.IndexBuffer.Id].Length);
    }

    [Fact]
    public void Dispose_destroys_both_buffers()
    {
        using var scope = new DeviceScope(out var fake);
        var layout = new VertexLayout(new VertexElement("aPosition", VertexFormat.Float2));
        var g = Geometry.Create<Vector2>(layout, new Vector2[3], new uint[] { 0, 1, 2 });
        var (vb, ib) = (g.VertexBuffer.Id, g.IndexBuffer.Id);
        g.Dispose();
        Assert.Contains($"DestroyBuffer {vb}", fake.Calls);
        Assert.Contains($"DestroyBuffer {ib}", fake.Calls);
    }

    [Fact]
    public void Create_rejects_an_index_past_the_last_vertex()
    {
        using var scope = new DeviceScope(out var fake);
        var layout = new VertexLayout(new VertexElement("aPosition", VertexFormat.Float2));
        var ex = Assert.Throws<ArgumentException>(() => Geometry.Create<Vector2>(layout, new Vector2[3], new uint[] { 0, 1, 3 }));
        Assert.Contains("3", ex.Message);
        Assert.Contains("3 vertices", ex.Message);
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("CreateBuffer"));
    }

    [Fact]
    public void Update_rejects_an_index_past_the_last_vertex_and_keeps_the_old_data()
    {
        using var scope = new DeviceScope(out var fake);
        var layout = new VertexLayout(new VertexElement("aPosition", VertexFormat.Float2));
        using var g = Geometry.Create<Vector2>(layout, new Vector2[3], new uint[] { 0, 1, 2 }, dynamic: true);
        int uploads = fake.Calls.Count(c => c.StartsWith("UpdateBuffer"));
        var ex = Assert.Throws<ArgumentException>(() => g.Update<Vector2>(new Vector2[4], new uint[] { 0, 1, 2, 0, 2, 7 }));
        Assert.Contains("7", ex.Message);
        Assert.Contains("4 vertices", ex.Message);
        Assert.Equal(3, g.IndexCount);
        Assert.Equal(3, g.VertexCount);
        Assert.Equal(uploads, fake.Calls.Count(c => c.StartsWith("UpdateBuffer")));
    }

    [Fact]
    public void Vertex_count_is_stored_on_create_and_update()
    {
        using var scope = new DeviceScope(out _);
        var layout = new VertexLayout(new VertexElement("aPosition", VertexFormat.Float2));
        using var g = Geometry.Create<Vector2>(layout, new Vector2[3], new uint[] { 0, 1, 2 }, dynamic: true);
        Assert.Equal(3, g.VertexCount);
        g.Update<Vector2>(new Vector2[5], new uint[] { 4, 3, 2 });
        Assert.Equal(5, g.VertexCount);
    }
}
