using System.Numerics;

namespace Bolt.Tests;

[Collection("GraphicsDevice")]
public class FrameDrawTests : IDisposable
{
    private readonly DeviceScope _scope;
    private readonly FakeGpuDevice _fake;
    private readonly TestFrame _tf;
    private readonly Geometry _g;
    private readonly Shader _s;

    public FrameDrawTests()
    {
        _scope = new DeviceScope(out _fake);
        _tf = new TestFrame(_fake);
        _g = Geometry.Create<Vector3>(new VertexLayout(new VertexElement("aPosition", VertexFormat.Float3)),
            new Vector3[4], new uint[] { 0, 1, 2, 0, 2, 3 });
        _s = Shader.Create("v", "f");
    }

    private Frame f => _tf.Frame;

    public void Dispose()
    {
        _tf.Dispose();
        _g.Dispose();
        _s.Dispose();
        _scope.Dispose();
    }

    [Fact]
    public void Index_range_is_passed_through_and_minus_one_means_to_the_end()
    {
        f.Draw(_g, _s, new RenderState(), indexStart: 3);
        f.Draw(_g, _s, new RenderState(), indexStart: 0, indexCount: 3);
        var calls = _fake.DrawCalls;
        Assert.Equal((3, 3), (calls[0].IndexStart, calls[0].IndexCount));
        Assert.Equal((0, 3), (calls[1].IndexStart, calls[1].IndexCount));
    }

    [Fact]
    public void Bad_index_range_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => f.Draw(_g, _s, new RenderState(), indexStart: 7));
        Assert.Throws<ArgumentOutOfRangeException>(() => f.Draw(_g, _s, new RenderState(), indexStart: 3, indexCount: 4));
    }

    [Fact]
    public void Textures_are_bound_in_order()
    {
        using var a = Texture.Create(1, 1);
        using var b = Texture.Create(1, 1);
        f.Draw(_g, _s, new RenderState(), new[] { a, b });
        var call = Assert.Single(_fake.DrawCalls);
        Assert.Equal(2, call.TextureCount);
        Assert.Equal((a.Handle, b.Handle), (call.Textures[0], call.Textures[1]));
    }

    [Fact]
    public void More_than_eight_textures_throws()
    {
        using var t = Texture.Create(1, 1);
        var nine = Enumerable.Repeat(t, 9).ToArray();
        Assert.Throws<ArgumentException>(() => f.Draw(_g, _s, new RenderState(), nine));
    }

    [Fact]
    public void Render_state_is_passed_through_and_frame_scissor_does_not_apply()
    {
        f.Scissor = new Rect(0, 0, 5, 5);
        var state = new RenderState(BlendMode.Multiply, DepthMode.Test, CullMode.Back, new Rect(1, 1, 2, 2));
        f.Draw(_g, _s, state);
        f.Draw(_g, _s, new RenderState());
        Assert.Equal(state, _fake.DrawCalls[0].State);
        Assert.Null(_fake.DrawCalls[1].State.Scissor);
    }

    [Fact]
    public void Draw_uses_the_geometry_buffers_and_layout()
    {
        f.Draw(_g, _s, new RenderState());
        var call = Assert.Single(_fake.DrawCalls);
        Assert.Equal((_g.VertexBuffer, _g.IndexBuffer, _s.Handle), (call.VertexBuffer, call.IndexBuffer, call.Shader));
        Assert.Same(_g.Layout, call.Layout);
    }

    [Fact]
    public void Read_pixel_flushes_pending_drawing_first()
    {
        f.DrawRectangle(new Rect(0, 0, 1, 1), Color.Red);
        f.ReadPixel(0, 0);
        int draw = _fake.Calls.FindIndex(c => c.StartsWith("Draw"));
        int read = _fake.Calls.FindIndex(c => c.StartsWith("ReadPixels"));
        Assert.True(draw >= 0 && draw < read);
        Assert.Contains("ReadPixels 0,0 1x1", _fake.Calls);
    }

    [Fact]
    public void A_null_texture_throws_naming_the_parameter()
    {
        using var a = Texture.Create(1, 1);
        var ex = Assert.Throws<ArgumentNullException>(() => f.Draw(_g, _s, new RenderState(), new[] { a, null! }));
        Assert.Equal("textures", ex.ParamName);
        Assert.Empty(_fake.DrawCalls);
    }
}
