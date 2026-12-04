using System.Numerics;
using System.Runtime.InteropServices;

namespace Bolt.Tests.Graphics;

/// <summary>Per-instance attributes in a buffer of their own, drawn as many copies of a geometry in one draw call.</summary>
[Collection("GraphicsDevice")]
public class InstanceBufferTests
{
    private static readonly VertexLayout Main = new(new VertexElement("aPosition", VertexFormat.Float2));
    private static readonly VertexLayout PerInstance =
        new(new VertexElement("aOffset", VertexFormat.Float2), new VertexElement("aColor", VertexFormat.Float4)) { FirstLocation = 1 };

    [StructLayout(LayoutKind.Sequential)]
    private struct Instance
    {
        public Vector2 Offset;
        public Vector4 Color;
    }

    private static Geometry Triangle() => Geometry.Create<Vector2>(Main, new Vector2[3], [0u, 1u, 2u]);

    [Fact]
    public void Create_makes_a_dynamic_vertex_buffer_for_the_capacity_and_starts_empty()
    {
        using var scope = new DeviceScope(out var fake);
        using var b = InstanceBuffer.Create(PerInstance, 10);
        Assert.Same(PerInstance, b.Layout);
        Assert.Equal(0, b.Count);
        Assert.Equal(["CreateBuffer Vertex 240 dynamic=True"], fake.Calls);
    }

    [Fact]
    public void Create_rejects_a_bad_layout_or_capacity()
    {
        using var scope = new DeviceScope(out var fake);
        Assert.Throws<ArgumentNullException>(() => InstanceBuffer.Create(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => InstanceBuffer.Create(PerInstance, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => InstanceBuffer.Create(PerInstance, int.MaxValue));
        Assert.Throws<ArgumentException>(() => InstanceBuffer.Create(new VertexLayout()));
        Assert.Empty(fake.Calls);
    }

    [Fact]
    public void Update_uploads_the_instances_and_sets_the_count_growing_past_the_capacity()
    {
        using var scope = new DeviceScope(out var fake);
        using var b = InstanceBuffer.Create(PerInstance, 2);
        var five = Enumerable.Range(0, 5).Select(i => new Instance { Offset = new(i, 0) }).ToArray();
        b.Update<Instance>(five);
        Assert.Equal(5, b.Count);
        Assert.Equal(5 * 24, fake.BufferData[b.Buffer.Id].Length);
        Assert.Equal(4f, BitConverter.ToSingle(fake.BufferData[b.Buffer.Id], 4 * 24));

        b.Update<Instance>(new Instance[1]);
        Assert.Equal(1, b.Count);
        b.Update<Instance>([]);
        Assert.Equal(0, b.Count);
    }

    [Fact]
    public void Update_rejects_a_type_whose_size_is_not_the_stride()
    {
        using var scope = new DeviceScope(out _);
        using var b = InstanceBuffer.Create(PerInstance);
        Assert.Throws<ArgumentException>(() => b.Update<Vector2>(new Vector2[3]));
        Assert.Equal(0, b.Count);
    }

    [Fact]
    public void A_draw_is_one_call_with_the_count_and_the_instance_buffer()
    {
        using var scope = new DeviceScope(out var fake);
        using var g = Triangle();
        using var b = InstanceBuffer.Create(PerInstance);
        b.Update<Instance>(new Instance[100]);
        using var tf = new TestFrame(fake);
        using var shader = Shader.Create("v", "f");
        fake.Calls.Clear();
        tf.Frame.Draw(g, shader, new RenderState(), b);

        var call = Assert.Single(fake.DrawCalls);
        Assert.Equal(100, call.InstanceCount);
        Assert.Equal(b.Buffer, call.InstanceBuffer);
        Assert.Same(PerInstance, call.InstanceLayout);
        Assert.Equal((0, 3), (call.IndexStart, call.IndexCount));
        Assert.Equal(1, tf.Frame.DrawCalls);
        Assert.Contains(fake.Calls, c => c.StartsWith("Draw ") && c.EndsWith(" instances=100"));
    }

    [Fact]
    public void A_plain_draw_is_not_instanced_and_its_call_string_is_unchanged()
    {
        using var scope = new DeviceScope(out var fake);
        using var g = Triangle();
        using var tf = new TestFrame(fake);
        using var shader = Shader.Create("v", "f");
        fake.Calls.Clear();
        tf.Frame.Draw(g, shader, new RenderState());
        var call = Assert.Single(fake.DrawCalls);
        Assert.Equal(0, call.InstanceCount);
        Assert.False(call.InstanceBuffer.IsValid);
        Assert.Null(call.InstanceLayout);
        Assert.Equal($"Draw vb={g.VertexBuffer.Id} ib={g.IndexBuffer.Id} shader={shader.Handle.Id} tex=[] blend=None indices=0+3",
            Assert.Single(fake.Calls));
    }

    [Fact]
    public void Zero_instances_draw_nothing()
    {
        using var scope = new DeviceScope(out var fake);
        using var g = Triangle();
        using var b = InstanceBuffer.Create(PerInstance);
        using var tf = new TestFrame(fake);
        using var shader = Shader.Create("v", "f");
        tf.Frame.Draw(g, shader, new RenderState(), b);
        b.Update<Instance>(new Instance[3]);
        b.Update<Instance>([]);
        tf.Frame.Draw(g, shader, new RenderState(), b);
        Assert.Empty(fake.DrawCalls);
        Assert.Equal(0, tf.Frame.DrawCalls);
    }

    [Fact]
    public void Index_range_and_textures_pass_through_as_in_a_plain_draw()
    {
        using var scope = new DeviceScope(out var fake);
        using var g = Geometry.Create<Vector2>(Main, new Vector2[4], [0u, 1u, 2u, 0u, 2u, 3u]);
        using var b = InstanceBuffer.Create(PerInstance);
        b.Update<Instance>(new Instance[2]);
        using var t = Texture.Create(1, 1);
        using var tf = new TestFrame(fake);
        using var shader = Shader.Create("v", "f");
        tf.Frame.Draw(g, shader, new RenderState(), b, [t], indexStart: 3);
        var call = Assert.Single(fake.DrawCalls);
        Assert.Equal((3, 3), (call.IndexStart, call.IndexCount));
        Assert.Equal(t.Handle, call.Textures[0]);
        Assert.Throws<ArgumentOutOfRangeException>(() => tf.Frame.Draw(g, shader, new RenderState(), b, indexStart: 7));
    }

    [Fact]
    public void A_disposed_instance_buffer_cannot_be_updated_or_drawn()
    {
        using var scope = new DeviceScope(out var fake);
        using var g = Triangle();
        var b = InstanceBuffer.Create(PerInstance);
        b.Update<Instance>(new Instance[2]);
        int id = b.Buffer.Id;
        b.Dispose();
        Assert.Contains($"DestroyBuffer {id}", fake.Calls);
        Assert.Throws<ObjectDisposedException>(() => b.Update<Instance>(new Instance[1]));
        using var tf = new TestFrame(fake);
        using var shader = Shader.Create("v", "f");
        Assert.Throws<ObjectDisposedException>(() => tf.Frame.Draw(g, shader, new RenderState(), b));
        Assert.Empty(fake.DrawCalls);
    }

    [Fact]
    public void A_null_instance_buffer_throws()
    {
        using var scope = new DeviceScope(out var fake);
        using var g = Triangle();
        using var tf = new TestFrame(fake);
        using var shader = Shader.Create("v", "f");
        var e = Assert.Throws<ArgumentNullException>(() => tf.Frame.Draw(g, shader, new RenderState(), (InstanceBuffer)null!));
        Assert.Equal("instances", e.ParamName);
    }

    [Fact]
    public void Instance_locations_must_not_overlap_the_geometrys()
    {
        using var scope = new DeviceScope(out var fake);
        using var g = Triangle();
        using var b = InstanceBuffer.Create(new VertexLayout(new VertexElement("aOffset", VertexFormat.Float2)));   // location 0
        b.Update<Vector2>(new Vector2[2]);
        using var tf = new TestFrame(fake);
        using var shader = Shader.Create("v", "f");
        var e = Assert.Throws<ArgumentException>(() => tf.Frame.Draw(g, shader, new RenderState(), b));
        Assert.Equal("instances", e.ParamName);
        Assert.Contains("0..0", e.Message);
        Assert.Contains("first location of 1", e.Message);
        Assert.Empty(fake.DrawCalls);
    }

    [Fact]
    public void Instance_locations_must_not_overlap_the_geometrys_extra_stream()
    {
        using var scope = new DeviceScope(out var fake);
        var extra = new VertexLayout(new VertexElement("aExtra", VertexFormat.Float1)) { FirstLocation = 1 };
        using var g = Geometry.Create<Vector2, float>(Main, new Vector2[3], extra, new float[3], [0u, 1u, 2u]);
        using var b = InstanceBuffer.Create(PerInstance);   // locations 1..2
        b.Update<Instance>(new Instance[2]);
        using var tf = new TestFrame(fake);
        using var shader = Shader.Create("v", "f");
        var e = Assert.Throws<ArgumentException>(() => tf.Frame.Draw(g, shader, new RenderState(), b));
        Assert.Contains("1..2", e.Message);
        Assert.Contains("extra", e.Message);
        Assert.Empty(fake.DrawCalls);
    }

    [Fact]
    public void Instance_locations_must_stay_within_the_devices_vertex_attributes()
    {
        using var scope = new DeviceScope(out var fake);
        fake.MaxVertexAttributes = 2;
        using var g = Triangle();
        using var b = InstanceBuffer.Create(PerInstance);   // locations 1..2
        b.Update<Instance>(new Instance[2]);
        using var tf = new TestFrame(fake);
        using var shader = Shader.Create("v", "f");
        var e = Assert.Throws<ArgumentException>(() => tf.Frame.Draw(g, shader, new RenderState(), b));
        Assert.Contains("1..2", e.Message);
        Assert.Contains("2 vertex attributes", e.Message);
        Assert.Empty(fake.DrawCalls);
    }
}
