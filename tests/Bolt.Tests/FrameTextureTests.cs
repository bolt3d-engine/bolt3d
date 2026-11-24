using System.Numerics;

namespace Bolt.Tests;

[Collection("GraphicsDevice")]
public class FrameTextureTests : IDisposable
{
    private readonly DeviceScope _scope;
    private readonly FakeGpuDevice _fake;
    private readonly TestFrame _tf;

    public FrameTextureTests()
    {
        _scope = new DeviceScope(out _fake);
        _tf = new TestFrame(_fake);
    }

    private Frame f => _tf.Frame;

    public void Dispose()
    {
        _tf.Dispose();
        _scope.Dispose();
    }

    [Fact]
    public void Texture_draws_at_its_own_size_with_full_uvs()
    {
        using var t = Texture.Create(8, 4); f.DrawTexture(t, new Vector2(3, 5)); f.Dispose();
        var q = Assert.Single(_fake.Quads());
        Assert.Equal((new Vector2(3, 5), new Vector2(11, 9)), (q.min, q.max));
        Assert.Equal((new Vector2(0, 0), new Vector2(1, 1)), _fake.QuadUvs()[0]);
        Assert.Contains(_fake.Calls, c => c.StartsWith("Draw") && c.Contains($"tex=[{t.Handle.Id}]"));
    }

    [Fact]
    public void Tint_is_written_to_the_vertices()
    {
        using var t = Texture.Create(2, 2); f.DrawTexture(t, Vector2.Zero, Color.Red); f.Dispose();
        Assert.Equal(Color.Red, Assert.Single(_fake.Quads()).color);
    }

    [Fact]
    public void Shapes_and_a_texture_split_into_ordered_draws()
    {
        using var t = Texture.Create(1, 1);
        f.DrawRectangle(new Rect(0, 0, 1, 1), Color.Red); f.DrawTexture(t, Vector2.Zero); f.DrawRectangle(new Rect(0, 0, 1, 1), Color.Red);
        f.Dispose();
        Assert.Equal(3, _fake.Calls.Count(c => c.StartsWith("Draw")));
    }

    [Fact]
    public void Counters_report_draw_calls_and_quads_since_the_frame_began()
    {
        using var t = Texture.Create(4, 4);
        for (var i = 0; i < 100; i++)
            f.DrawTexture(t, new Rect(0, 0, 2, 2), new Rect(i, 0, 2, 2));
        Assert.Equal((0, 100), (f.DrawCalls, f.QuadsDrawn));   // nothing sent yet
        f.Flush();
        Assert.Equal((1, 100), (f.DrawCalls, f.QuadsDrawn));   // one batch: same texture, blend and scissor
        f.DrawRectangle(new Rect(0, 0, 1, 1), Color.Red);
        f.DrawTexture(t, Vector2.Zero);
        f.Blend = BlendMode.None;
        f.DrawTexture(t, Vector2.Zero);
        f.Flush();
        Assert.Equal((4, 103), (f.DrawCalls, f.QuadsDrawn));   // white texture, t, t with another blend
        f.DrawTriangle(Vector2.Zero, Vector2.One, Vector2.UnitX, Color.Red);   // a triangle is not a quad
        f.Flush();
        Assert.Equal((5, 103), (f.DrawCalls, f.QuadsDrawn));

        f.Dispose();
        f.Begin(100, 100, null);
        Assert.Equal((0, 0), (f.DrawCalls, f.QuadsDrawn));     // a new frame starts at zero
    }

    [Fact]
    public void A_raw_draw_counts_as_one_draw_call()
    {
        using var g = Geometry.Create<Vector3>(new VertexLayout(new VertexElement("aPosition", VertexFormat.Float3)),
            new Vector3[3], new uint[] { 0, 1, 2 });
        using var s = Shader.Create("v", "f");
        f.DrawRectangle(new Rect(0, 0, 1, 1), Color.Red);
        f.Draw(g, s, new RenderState());
        Assert.Equal((2, 1), (f.DrawCalls, f.QuadsDrawn));   // the pending rectangle's batch, then the raw draw
    }

    [Fact]
    public void Render_target_texture_is_sampled_with_v_flipped()
    {
        // A render target's texture is stored bottom-up, so its top row is at v = 1.
        using var rt = RenderTarget.Create(8, 4);
        f.DrawTexture(rt.Texture, new Rect(0, 1, 8, 2), new Rect(0, 0, 8, 2)); f.Dispose();
        var q = _fake.QuadVertices()[0];
        Assert.Equal(new Vector2(0, 0.75f), q[0].TexCoord);   // top-left
        Assert.Equal(new Vector2(1, 0.25f), q[2].TexCoord);   // bottom-right
    }

    [Fact]
    public void Source_rectangle_selects_part_of_the_texture()
    {
        using var t = Texture.Create(10, 10);
        f.DrawTexture(t, new Rect(2, 4, 5, 3), new Rect(20, 30, 50, 30)); f.Dispose();
        Assert.Equal((new Vector2(0.2f, 0.4f), new Vector2(0.7f, 0.7f)), _fake.QuadUvs()[0]);
        var q = Assert.Single(_fake.Quads());
        Assert.Equal((new Vector2(20, 30), new Vector2(70, 60)), (q.min, q.max));
    }

    [Fact]
    public void Negative_source_width_flips_the_image()
    {
        using var t = Texture.Create(10, 10);
        f.DrawTexture(t, new Rect(10, 0, -10, 10), new Rect(0, 0, 10, 10)); f.Dispose();
        var c = _fake.QuadVertices()[0];
        Assert.Equal(1f, c[0].TexCoord.X, 5);   // top-left shows the right edge of the image
        Assert.Equal(0f, c[1].TexCoord.X, 5);
    }

    [Fact]
    public void Rotation_of_90_degrees_turns_right_to_down()
    {
        using var t = Texture.Create(10, 10);
        f.DrawTexture(t, new Rect(0, 0, 10, 10), new Rect(50, 50, 10, 10), rotationDegrees: 90);
        f.Dispose();
        var topRight = _fake.QuadCorners()[0][1];                 // corner order: TL, TR, BR, BL
        Assert.Equal(50, topRight.X, 3); Assert.Equal(60, topRight.Y, 3);
    }

    [Fact]
    public void Origin_stays_where_the_destination_position_says()
    {
        using var t = Texture.Create(10, 10);
        f.DrawTexture(t, new Rect(0, 0, 10, 10), new Rect(50, 50, 10, 10), 37, new Vector2(5, 5));
        f.Dispose();
        var c = _fake.QuadCorners()[0];
        var centre = (c[0] + c[2]) / 2;
        Assert.Equal(50f, centre.X, 3); Assert.Equal(50f, centre.Y, 3);
    }

    [Fact]
    public void Custom_draw_flushes_pending_2d_first()
    {
        using var g = Geometry.Create<Vector3>(new VertexLayout(new VertexElement("aPosition", VertexFormat.Float3)), new Vector3[3], new uint[] { 0, 1, 2 });
        using var s = Shader.Create("v", "f");
        f.DrawRectangle(new Rect(0, 0, 1, 1), Color.Red); f.Draw(g, s, new RenderState(Depth: DepthMode.TestAndWrite));
        f.Dispose();
        var draws = _fake.Calls.Where(c => c.StartsWith("Draw")).ToList();
        Assert.Equal(2, draws.Count); Assert.Contains($"shader={s.Handle.Id}", draws[1]); Assert.EndsWith("indices=0+3", draws[1]);
    }

    [Fact]
    public void Drawing_a_disposed_texture_throws()
    {
        var t = Texture.Create(1, 1); t.Dispose();
        Assert.Throws<ObjectDisposedException>(() => f.DrawTexture(t, Vector2.Zero));
    }

    [Fact]
    public void Dispose_calls_on_end_once_after_flushing()
    {
        f.DrawRectangle(new Rect(0, 0, 1, 1), Color.Red);
        f.Dispose(); f.Dispose();
        Assert.Equal(1, _tf.EndCount);
        Assert.Equal("End", _fake.Calls[^1]);
        Assert.StartsWith("Draw", _fake.Calls[^2]);
    }
}
