using System.Numerics;
using System.Runtime.InteropServices;

namespace Bolt.Tests.Graphics;

/// <summary>A geometry with a second vertex stream: its own buffer and layout, the same vertex count, drawn together.</summary>
[Collection("GraphicsDevice")]
public class GeometryExtraStreamTests
{
    private static readonly VertexLayout Main = new(new VertexElement("aPosition", VertexFormat.Float2));
    private static readonly VertexLayout Extra = new(new VertexElement("aExtra", VertexFormat.Float1)) { FirstLocation = 1 };

    [Fact]
    public void Create_uploads_the_extra_stream_to_a_third_buffer_and_a_draw_names_it()
    {
        using var scope = new DeviceScope(out var fake);
        using var g = Geometry.Create<Vector2, float>(Main, new Vector2[3], Extra, [1f, 2f, 3f], [0u, 1u, 2u]);
        Assert.Same(Extra, g.ExtraLayout);
        Assert.Equal(3, g.VertexCount);
        Assert.Equal([1f, 2f, 3f], MemoryMarshal.Cast<byte, float>(fake.BufferData[g.ExtraVertexBuffer.Id]).ToArray());
        Assert.Equal(3, fake.Calls.Count(c => c.StartsWith("CreateBuffer")));

        using var tf = new TestFrame(fake);
        using var shader = Shader.Create("v", "f");
        tf.Frame.Draw(g, shader, new RenderState());
        var call = Assert.Single(fake.DrawCalls);
        Assert.Equal(g.ExtraVertexBuffer, call.ExtraVertexBuffer);
        Assert.Same(Extra, call.ExtraLayout);
    }

    [Fact]
    public void A_geometry_without_an_extra_stream_draws_without_one()
    {
        using var scope = new DeviceScope(out var fake);
        using var g = Geometry.Create<Vector2>(Main, new Vector2[3], [0u, 1u, 2u]);
        Assert.Null(g.ExtraLayout);
        using var tf = new TestFrame(fake);
        using var shader = Shader.Create("v", "f");
        tf.Frame.Draw(g, shader, new RenderState());
        var call = Assert.Single(fake.DrawCalls);
        Assert.False(call.ExtraVertexBuffer.IsValid);
        Assert.Null(call.ExtraLayout);
    }

    [Fact]
    public void The_extra_stream_must_have_one_element_per_vertex()
    {
        using var scope = new DeviceScope(out var fake);
        var e = Assert.Throws<ArgumentException>(() => Geometry.Create<Vector2, float>(Main, new Vector2[3], Extra, [1f, 2f], [0u, 1u, 2u]));
        Assert.Contains("2", e.Message);
        Assert.Contains("3", e.Message);
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("CreateBuffer"));
    }

    [Fact]
    public void The_extra_layout_must_stay_within_the_devices_vertex_attributes()
    {
        using var scope = new DeviceScope(out var fake);
        fake.MaxVertexAttributes = 4;
        var fits = new VertexLayout(new VertexElement("aA", VertexFormat.Float1), new VertexElement("aB", VertexFormat.Float1)) { FirstLocation = 2 };
        using (Geometry.Create<Vector2, Vector2>(Main, new Vector2[3], fits, new Vector2[3], [0u, 1u, 2u])) { }
        var beyond = new VertexLayout(new VertexElement("aA", VertexFormat.Float1), new VertexElement("aB", VertexFormat.Float1)) { FirstLocation = 3 };
        fake.Calls.Clear();
        var e = Assert.Throws<ArgumentException>(() =>
            Geometry.Create<Vector2, Vector2>(Main, new Vector2[3], beyond, new Vector2[3], [0u, 1u, 2u]));
        Assert.Contains("3..4", e.Message);
        Assert.Contains("4 vertex attributes", e.Message);
        Assert.DoesNotContain(fake.Calls, c => c.StartsWith("CreateBuffer"));
    }

    [Fact]
    public void The_two_layouts_must_feed_different_attribute_locations()
    {
        using var scope = new DeviceScope(out _);
        var overlapping = new VertexLayout(new VertexElement("aExtra", VertexFormat.Float1));
        var e = Assert.Throws<ArgumentException>(() =>
            Geometry.Create<Vector2, float>(Main, new Vector2[3], overlapping, new float[3], [0u, 1u, 2u]));
        Assert.Contains("location", e.Message);
    }

    [Fact]
    public void UpdateExtraVertices_replaces_only_the_extra_stream_and_keeps_the_count()
    {
        using var scope = new DeviceScope(out var fake);
        using var g = Geometry.Create<Vector2, float>(Main, new Vector2[3], Extra, new float[3], [0u, 1u, 2u], dynamic: true);
        fake.Calls.Clear();
        g.UpdateExtraVertices<float>([7f, 8f, 9f]);
        Assert.Equal([$"UpdateBuffer {g.ExtraVertexBuffer.Id} 12"], fake.Calls);
        Assert.Throws<ArgumentException>(() => g.UpdateExtraVertices<float>([1f]));

        var back = new float[3];
        g.ReadExtraVertices<float>(back);
        Assert.Equal([7f, 8f, 9f], back);
    }

    [Fact]
    public void Update_of_the_main_stream_alone_must_keep_the_vertex_count_and_Update_of_both_may_change_it()
    {
        using var scope = new DeviceScope(out _);
        using var g = Geometry.Create<Vector2, float>(Main, new Vector2[3], Extra, new float[3], [0u, 1u, 2u], dynamic: true);
        g.Update<Vector2>(new Vector2[3], [2u, 1u, 0u]);
        var e = Assert.Throws<ArgumentException>(() => g.Update<Vector2>(new Vector2[4], [0u, 1u, 2u]));
        Assert.Contains("extra", e.Message);
        Assert.Equal(3, g.VertexCount);

        g.Update<Vector2, float>(new Vector2[5], new float[5], [4u, 3u, 2u]);
        Assert.Equal(5, g.VertexCount);
        Assert.Throws<ArgumentException>(() => g.Update<Vector2, float>(new Vector2[5], new float[4], [0u, 1u, 2u]));
    }

    [Fact]
    public void Update_of_both_streams_needs_an_extra_stream()
    {
        using var scope = new DeviceScope(out _);
        using var g = Geometry.Create<Vector2>(Main, new Vector2[3], [0u, 1u, 2u]);
        Assert.Throws<InvalidOperationException>(() => g.Update<Vector2, float>(new Vector2[3], new float[3], [0u, 1u, 2u]));
        Assert.Throws<InvalidOperationException>(() => g.UpdateExtraVertices<float>(new float[3]));
    }

    [Fact]
    public void Dispose_destroys_the_extra_buffer_too()
    {
        using var scope = new DeviceScope(out var fake);
        var g = Geometry.Create<Vector2, float>(Main, new Vector2[3], Extra, new float[3], [0u, 1u, 2u]);
        int extra = g.ExtraVertexBuffer.Id;
        g.Dispose();
        Assert.Contains($"DestroyBuffer {extra}", fake.Calls);
    }
}
