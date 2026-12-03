using System.Numerics;

namespace Bolt.Tests.Graphics;

[Collection("GraphicsDevice")]
public class RenderStateTests : IDisposable
{
    private readonly DeviceScope _scope;
    private readonly FakeGpuDevice _fake;
    private readonly TestFrame _tf;

    public RenderStateTests()
    {
        _scope = new DeviceScope(out _fake);
        _tf = new TestFrame(_fake);
    }

    public void Dispose()
    {
        _tf.Dispose();
        _scope.Dispose();
    }

    [Fact]
    public void Defaults_write_colour_and_have_no_offset()
    {
        var state = new RenderState();
        Assert.True(state.ColorWrite);
        Assert.Equal(new PolygonOffset(0, 0), state.Offset);
        Assert.Equal(default, state.Offset);
        // new RenderState() of a record struct is all zeroes, not the constructor's defaults: zero must still write colour.
        Assert.True(default(RenderState).ColorWrite);
        Assert.Equal(new RenderState(Blend: default), default(RenderState));
    }

    [Fact]
    public void The_four_argument_constructor_is_unchanged()
    {
        var state = new RenderState(BlendMode.None, DepthMode.Test, CullMode.Back, new Rect(1, 2, 3, 4));
        Assert.Equal((BlendMode.None, DepthMode.Test, CullMode.Back, (Rect?)new Rect(1, 2, 3, 4)),
            (state.Blend, state.Depth, state.Cull, state.Scissor));
        Assert.True(state.ColorWrite);
        Assert.Equal(default, state.Offset);
    }

    [Fact]
    public void Colour_write_and_offset_take_part_in_equality()
    {
        var plain = new RenderState(BlendMode.None, DepthMode.TestAndWrite);
        Assert.NotEqual(plain, plain with { ColorWrite = false });
        Assert.NotEqual(plain, plain with { Offset = new PolygonOffset(1, 2) });
        Assert.Equal(plain with { Offset = new PolygonOffset(1, 2) }, plain with { Offset = new PolygonOffset(1, 2) });
        var offset = new PolygonOffset(1.5f, 4);
        Assert.Equal((1.5f, 4f), (offset.Factor, offset.Units));
    }

    [Fact]
    public void A_draw_passes_colour_write_and_offset_to_the_device()
    {
        using var g = Geometry.Create<Vector3>(new VertexLayout(new VertexElement("aPosition", VertexFormat.Float3)),
            new Vector3[3], [0u, 1u, 2u]);
        using var s = Shader.Create("v", "f");
        var state = new RenderState(BlendMode.None, DepthMode.TestAndWrite, ColorWrite: false, Offset: new PolygonOffset(2, 8));
        _tf.Frame.Draw(g, s, state);
        _tf.Frame.Draw(g, s, new RenderState());
        Assert.Equal(state, _fake.DrawCalls[0].State);
        Assert.True(_fake.DrawCalls[1].State.ColorWrite);
        Assert.Equal(default, _fake.DrawCalls[1].State.Offset);
    }

    [Fact]
    public void The_2D_batcher_writes_colour_without_an_offset()
    {
        _tf.Frame.DrawRectangle(new Rect(0, 0, 4, 4), Color.Red);
        _tf.Frame.Flush();
        var call = Assert.Single(_fake.DrawCalls);
        Assert.True(call.State.ColorWrite);
        Assert.Equal(default, call.State.Offset);
    }
}
