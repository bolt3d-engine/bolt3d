namespace Bolt.Tests;

/// <summary><see cref="Frame.DrawFullScreen"/> on the fake device: arguments, the draw call it makes, and the state it leaves.</summary>
[Collection("GraphicsDevice")]
public class FrameFullScreenTests : IDisposable
{
    private readonly DeviceScope _scope;
    private readonly FakeGpuDevice _fake;
    private readonly TestFrame _tf;
    private readonly Shader _s;

    public FrameFullScreenTests()
    {
        _scope = new DeviceScope(out _fake);
        _tf = new TestFrame(_fake, 100, 80);
        _s = Shader.Create(ShaderPrelude.FullScreenVertex, ShaderPrelude.Fragment + "void main() {}");
    }

    private Frame f => _tf.Frame;

    public void Dispose()
    {
        _tf.Dispose();
        _s.Dispose();
        _scope.Dispose();
    }

    private float BottomUpUniform => Assert.Single(_fake.Uniforms[(_s.Handle.Id, "uTexture0BottomUp")]);

    [Fact]
    public void A_null_shader_or_texture_and_more_than_eight_textures_throw_before_drawing()
    {
        using var t = Texture.Create(1, 1);
        Assert.Throws<ArgumentNullException>(() => f.DrawFullScreen(null!, [t]));
        var ex = Assert.Throws<ArgumentNullException>(() => f.DrawFullScreen(_s, [t, null!]));
        Assert.Equal("textures", ex.ParamName);
        Assert.Throws<ArgumentException>(() => f.DrawFullScreen(_s, Enumerable.Repeat(t, 9).ToArray()));
        Assert.Empty(_fake.DrawCalls);
    }

    [Fact]
    public void A_disposed_texture_throws()
    {
        var t = Texture.Create(1, 1);
        t.Dispose();
        Assert.Throws<ObjectDisposedException>(() => f.DrawFullScreen(_s, [t]));
        Assert.Empty(_fake.DrawCalls);
    }

    [Fact]
    public void One_unblended_draw_without_depth_or_culling_reading_the_textures_in_order()
    {
        using var a = Texture.Create(1, 1);
        using var b = Texture.Create(1, 1);
        f.DrawFullScreen(_s, [a, b]);
        var call = Assert.Single(_fake.DrawCalls);
        Assert.Equal(_s.Handle, call.Shader);
        Assert.Equal((2, a.Handle, b.Handle), (call.TextureCount, call.Textures[0], call.Textures[1]));
        Assert.Equal(new RenderState(BlendMode.None, DepthMode.None, CullMode.None, new Rect(0, 0, 100, 80)), call.State);
        Assert.Equal(3, call.IndexCount);
        Assert.Equal(1, f.DrawCalls);
    }

    [Fact]
    public void The_blend_mode_is_passed_and_the_frame_blend_and_scissor_do_not_apply_and_stay()
    {
        using var t = Texture.Create(1, 1);
        f.Scissor = new Rect(1, 1, 2, 2);
        f.DrawFullScreen(_s, [t], BlendMode.Additive);
        var call = Assert.Single(_fake.DrawCalls);
        Assert.Equal(BlendMode.Additive, call.State.Blend);
        Assert.Equal(new Rect(0, 0, 100, 80), call.State.Scissor);
        Assert.Equal((BlendMode.Alpha, new Rect(1, 1, 2, 2)), (f.Blend, f.Scissor));
    }

    [Fact]
    public void The_area_is_the_scissor_and_the_viewport_is_the_whole_target_during_the_pass_then_put_back()
    {
        using var t = Texture.Create(1, 1);
        f.Viewport = new Rect(10, 20, 30, 40);
        _fake.Calls.Clear();
        f.DrawFullScreen(_s, [t], area: new Rect(5, 6, 7, 8));
        Assert.Equal(new Rect(5, 6, 7, 8), Assert.Single(_fake.DrawCalls).State.Scissor);
        var order = _fake.Calls.Where(c => c.StartsWith("SetViewport") || c.StartsWith("Draw "))
            .Select(c => c.StartsWith("Draw ") ? "Draw" : c);
        Assert.Equal(["SetViewport 0,0 100x80", "Draw", "SetViewport 10,20 30x40"], order);
        Assert.Equal(new Rect(10, 20, 30, 40), f.Viewport);
    }

    [Fact]
    public void Without_an_area_the_current_viewport_is_covered()
    {
        using var t = Texture.Create(1, 1);
        f.Viewport = new Rect(10, 20, 30, 40);
        f.DrawFullScreen(_s, [t]);
        Assert.Equal(new Rect(10, 20, 30, 40), Assert.Single(_fake.DrawCalls).State.Scissor);
    }

    [Fact]
    public void An_empty_area_draws_nothing_and_leaves_the_viewport_alone()
    {
        using var t = Texture.Create(1, 1);
        _fake.Calls.Clear();
        f.DrawFullScreen(_s, [t], area: new Rect(5, 5, 0, 10));
        Assert.Empty(_fake.DrawCalls);
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("SetViewport"));
    }

    [Fact]
    public void The_row_order_of_texture_0_reaches_the_shader()
    {
        using var topDown = Texture.Create(4, 4);
        using var rt = RenderTarget.Create(4, 4);
        f.DrawFullScreen(_s, [topDown]);
        Assert.Equal(0f, BottomUpUniform);
        f.DrawFullScreen(_s, [rt.Texture, topDown]);
        Assert.Equal(1f, BottomUpUniform);
        f.DrawFullScreen(_s, []);
        Assert.Equal(0f, BottomUpUniform);
    }

    [Fact]
    public void The_triangle_is_made_once_per_device_and_freed_with_it()
    {
        using var t = Texture.Create(1, 1);
        int live = Diagnostics.LiveGraphicsResources;
        int buffers = _fake.Calls.Count(c => c.StartsWith("CreateBuffer"));
        f.DrawFullScreen(_s, [t]);
        f.DrawFullScreen(_s, [t]);
        Assert.Equal(live, Diagnostics.LiveGraphicsResources);
        var calls = _fake.DrawCalls;
        Assert.Equal((calls[0].VertexBuffer, calls[0].IndexBuffer), (calls[1].VertexBuffer, calls[1].IndexBuffer));
        Assert.Equal(buffers + 2, _fake.Calls.Count(c => c.StartsWith("CreateBuffer")));   // one vertex and one index buffer
        _tf.Dispose();
        Assert.Contains($"DestroyBuffer {calls[0].VertexBuffer.Id}", _fake.Calls);
        Assert.Contains($"DestroyBuffer {calls[0].IndexBuffer.Id}", _fake.Calls);
    }

    [Fact]
    public void After_the_frame_ends_it_throws()
    {
        f.Dispose();
        Assert.Throws<InvalidOperationException>(() => f.DrawFullScreen(_s, []));
    }

    [Fact]
    public void The_vertex_shader_declares_vUv_and_the_uniform_and_reads_location_0()
    {
        Assert.StartsWith(ShaderPrelude.Vertex, ShaderPrelude.FullScreenVertex);
        Assert.Contains("out vec2 vUv;", ShaderPrelude.FullScreenVertex);
        Assert.Contains("out vec2 vPicture;", ShaderPrelude.FullScreenVertex);
        Assert.Contains("uniform float uTexture0BottomUp;", ShaderPrelude.FullScreenVertex);
        Assert.Contains("layout(location = 0)", ShaderPrelude.FullScreenVertex);
    }
}
