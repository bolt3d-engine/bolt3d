using System.Numerics;

namespace Bolt.Tests;

[Collection("GraphicsDevice")]
public class FrameShapeTests : IDisposable
{
    private readonly DeviceScope _scope;
    private readonly FakeGpuDevice _fake;
    private readonly TestFrame _tf;

    public FrameShapeTests()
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
    public void Rectangle_covers_exact_pixels()
    {
        f.DrawRectangle(new Rect(10, 10, 5, 5), Color.Red); f.Dispose();
        var q = Assert.Single(_fake.Quads());
        Assert.Equal((new Vector2(10, 10), new Vector2(15, 15), Color.Red), q);
    }

    [Fact]
    public void Horizontal_line_includes_both_end_pixels()
    {
        f.DrawLine(new(10, 10), new(14, 10), Color.White); f.Dispose();
        var q = Assert.Single(_fake.Quads());
        Assert.Equal((new Vector2(10, 10), new Vector2(15, 11)), (q.min, q.max));
    }

    [Fact]
    public void Line_drawn_backwards_covers_the_same_pixels()
    {
        f.DrawLine(new(14, 10), new(10, 10), Color.White); f.Dispose();
        var q = Assert.Single(_fake.Quads());
        Assert.Equal((new Vector2(10, 10), new Vector2(15, 11)), (q.min, q.max));
    }

    [Fact]
    public void Vertical_line_includes_both_end_pixels()
    {
        f.DrawLine(new(3, 9), new(3, 5), Color.White); f.Dispose();
        var q = Assert.Single(_fake.Quads());
        Assert.Equal((new Vector2(3, 5), new Vector2(4, 10)), (q.min, q.max));
    }

    /// <summary>How many times each pixel is covered by the quads drawn so far (every quad must be whole-pixel aligned).</summary>
    private Dictionary<(int X, int Y), int> Coverage(int skipQuads = 0)
    {
        var cover = new Dictionary<(int X, int Y), int>();
        foreach (var (min, max, _) in _fake.Quads().Skip(skipQuads))
        {
            Assert.True(min.X == MathF.Floor(min.X) && min.Y == MathF.Floor(min.Y) && max.X == MathF.Floor(max.X) && max.Y == MathF.Floor(max.Y),
                $"Quad {min}..{max} is not on whole pixels.");
            for (int y = (int)min.Y; y < (int)max.Y; y++)
                for (int x = (int)min.X; x < (int)max.X; x++)
                    cover[(x, y)] = cover.GetValueOrDefault((x, y)) + 1;
        }
        return cover;
    }

    private HashSet<(int X, int Y)> LinePixels(Vector2 from, Vector2 to)
    {
        using var tf = new TestFrame(_fake);
        int before = _fake.Quads().Count;
        tf.Frame.DrawLine(from, to, Color.White);
        tf.Frame.Dispose();
        var cover = Coverage(before);
        Assert.All(cover, kv => Assert.True(kv.Value == 1, $"Pixel {kv.Key} is covered {kv.Value} times."));
        return cover.Keys.ToHashSet();
    }

    [Fact]
    public void Shallow_diagonal_line_covers_one_pixel_per_column()
    {
        var px = LinePixels(new(0, 0), new(4, 2));
        Assert.Equal(5, px.Count);
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, px.Select(p => p.X).Order().ToArray());
        Assert.Contains((0, 0), px); Assert.Contains((4, 2), px);
    }

    [Fact]
    public void Long_shallow_line_covers_eleven_pixels()
    {
        var px = LinePixels(new(0, 0), new(10, 3));
        Assert.Equal(11, px.Count);
        Assert.Equal(Enumerable.Range(0, 11), px.Select(p => p.X).Order());
        Assert.Contains((0, 0), px); Assert.Contains((10, 3), px);
    }

    [Fact]
    public void Diagonal_line_drawn_backwards_covers_the_same_pixels()
    {
        foreach (var (a, b) in new (Vector2, Vector2)[] { (new(0, 0), new(4, 2)), (new(0, 0), new(10, 3)), (new(0, 0), new(2, 4)), (new(3, 1), new(0, 4)) })
        {
            var forward = LinePixels(a, b);
            var backward = LinePixels(b, a);
            Assert.True(forward.SetEquals(backward), $"{a}->{b} and back differ.");
        }
    }

    [Fact]
    public void Steep_line_covers_one_pixel_per_row()
    {
        var px = LinePixels(new(0, 0), new(2, 4));
        Assert.Equal(5, px.Count);
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, px.Select(p => p.Y).Order().ToArray());
        Assert.Contains((0, 0), px); Assert.Contains((2, 4), px);
    }

    [Fact]
    public void Line_at_45_degrees_covers_the_diagonal_pixels()
    {
        var px = LinePixels(new(0, 0), new(3, 3));
        Assert.True(px.SetEquals(new[] { (0, 0), (1, 1), (2, 2), (3, 3) }));
    }

    [Fact]
    public void Diagonal_line_is_drawn_as_one_quad_per_run_of_pixels()
    {
        f.DrawLine(new(0, 0), new(10, 1), Color.White); f.Dispose();
        var quads = _fake.Quads();
        Assert.Equal(2, quads.Count);   // two horizontal runs
        Assert.All(quads, q => Assert.Equal(1f, q.max.Y - q.min.Y));
    }

    [Fact]
    public void Rectangle_outline_stays_inside_the_rectangle()
    {
        f.DrawRectangleLines(new Rect(10, 10, 5, 5), Color.White); f.Dispose();
        var quads = _fake.Quads(); Assert.Equal(4, quads.Count);
        Assert.All(quads, q => { Assert.True(q.min.X >= 10 && q.min.Y >= 10 && q.max.X <= 15 && q.max.Y <= 15); });
        Assert.Equal(new Vector2(10, 10), new Vector2(quads.Min(q => q.min.X), quads.Min(q => q.min.Y)));
        Assert.Equal(new Vector2(15, 15), new Vector2(quads.Max(q => q.max.X), quads.Max(q => q.max.Y)));
    }

    [Fact]
    public void Oval_is_a_fan_with_the_documented_segment_count()
    {
        f.DrawOval(new Rect(10, 20, 40, 20), Color.Green); f.Dispose();
        Assert.Equal(15 * 3, _fake.LastIndexData().Length);   // max(12, ceil(60 / 4)) = 15 triangles
    }

    [Fact]
    public void Small_oval_has_at_least_twelve_segments()
    {
        f.DrawCircle(new Vector2(20, 20), 2, Color.Green); f.Dispose();
        Assert.Equal(12 * 3, _fake.LastIndexData().Length);
    }

    [Fact]
    public void Oval_stays_inside_its_bounds()
    {
        f.DrawOval(new Rect(10, 20, 40, 20), Color.Green); f.Dispose();
        var v = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, Vertex2D>(_fake.BufferData.First(b => b.Value.Length % 24 == 0 && b.Value.Length > 0).Value);
        foreach (var p in v)
            Assert.True(p.Position.X >= 9.999f && p.Position.X <= 50.001f && p.Position.Y >= 19.999f && p.Position.Y <= 40.001f);
    }

    [Fact]
    public void Triangle_is_one_triangle()
    {
        f.DrawTriangle(new(0, 0), new(5, 0), new(0, 5), Color.Blue); f.Dispose();
        Assert.Equal(3, _fake.LastIndexData().Length);
    }

    [Fact]
    public void Triangle_outline_covers_no_pixel_twice()
    {
        f.DrawTriangleLines(new(0, 0), new(10, 0), new(0, 10), Color.Blue); f.Dispose();
        var cover = Coverage();
        Assert.All(cover, kv => Assert.True(kv.Value == 1, $"Pixel {kv.Key} is covered {kv.Value} times."));
        Assert.Equal(30, cover.Count);   // 11 + 11 + 11 pixels per side, minus the 3 shared corners
        Assert.Contains((0, 0), cover.Keys); Assert.Contains((10, 0), cover.Keys); Assert.Contains((0, 10), cover.Keys);
    }

    [Fact]
    public void Circle_outline_stays_in_bounds_and_covers_each_pixel_once()
    {
        f.DrawCircleLines(new Vector2(50, 50), 10, Color.White); f.Dispose();
        var quads = _fake.Quads();
        Assert.All(quads, q => Assert.True(q.min.X >= 39 && q.min.Y >= 39 && q.max.X <= 61 && q.max.Y <= 61));
        var cover = Coverage();
        Assert.All(cover, kv => Assert.True(kv.Value == 1, $"Pixel {kv.Key} is covered {kv.Value} times."));
        Assert.Equal((40, 59), (cover.Keys.Min(p => p.X), cover.Keys.Max(p => p.X)));   // traced at radius 9.5 around (50, 50)
    }

    [Fact]
    public void Scissor_and_blend_apply_to_shapes()
    {
        f.Scissor = new Rect(1, 2, 3, 4); f.Blend = BlendMode.Additive;
        f.DrawRectangle(new Rect(0, 0, 5, 5), Color.White); f.Dispose();
        var call = Assert.Single(_fake.DrawCalls);
        Assert.Equal(new RenderState(BlendMode.Additive, DepthMode.None, CullMode.None, new Rect(1, 2, 3, 4)), call.State);
    }

    [Fact]
    public void Scissor_is_in_target_pixels_whatever_the_viewport()
    {
        f.Viewport = new Rect(10, 20, 50, 50);
        f.Scissor = new Rect(1, 2, 3, 4);
        f.DrawRectangle(new Rect(0, 0, 5, 5), Color.White);
        Assert.Equal(new Rect(1, 2, 3, 4), f.Scissor);   // not moved or scaled by the viewport
        f.Scissor = null;
        Assert.Equal(new Rect(10, 20, 50, 50), f.Viewport);   // and not touching it
        f.Dispose();
        Assert.Equal(new Rect(1, 2, 3, 4), Assert.Single(_fake.DrawCalls).State.Scissor);
    }

    [Fact]
    public void Begin_sets_projection_target_and_clears_when_given_a_colour()
    {
        using var other = new TestFrame(_fake, 200, 50, Color.Blue);
        Assert.Contains("SetTarget 0 200x50", _fake.Calls);
        Assert.Contains("Clear 0,0,255,255 depth=True", _fake.Calls);
        var m = _fake.LastMatrix("uProjection");
        Assert.Equal(2f / 200, m.M11, 5);
        Assert.Equal(-2f / 50, m.M22, 5);
    }

    [Fact]
    public void Begin_resets_blend_and_scissor()
    {
        f.Blend = BlendMode.Multiply; f.Scissor = new Rect(0, 0, 1, 1);
        f.Dispose();
        f.Begin(100, 100, null);
        Assert.Equal(BlendMode.Alpha, f.Blend);
        Assert.Null(f.Scissor);
    }

    [Fact]
    public void Set_target_updates_size_flushes_and_can_return_to_the_window()
    {
        using var rt = RenderTarget.Create(30, 20);
        f.DrawRectangle(new Rect(0, 0, 1, 1), Color.Red);
        f.SetTarget(rt);
        Assert.Equal((30, 20), (f.Width, f.Height));
        int draw = _fake.Calls.FindIndex(c => c.StartsWith("Draw"));
        int set = _fake.Calls.FindLastIndex(c => c.StartsWith("SetTarget") && c.EndsWith("30x20"));
        Assert.True(draw >= 0 && draw < set);
        Assert.Equal(2f / 30, _fake.LastMatrix("uProjection").M11, 5);
        f.SetTarget(null);
        Assert.Equal((100, 100), (f.Width, f.Height));
        Assert.Equal("SetTarget 0 100x100", _fake.Calls.Last(c => c.StartsWith("SetTarget")));
    }

    [Fact]
    public void Zero_sized_frame_discards_every_draw_without_touching_the_device()
    {
        using var t = Texture.Create(1, 1);
        using var g = Geometry.Create<Vector3>(new VertexLayout(new VertexElement("aPosition", VertexFormat.Float3)), new Vector3[3], new uint[] { 0, 1, 2 });
        using var s = Shader.Create("v", "f");
        using var zero = new TestFrame(_fake, begin: false);
        int before = _fake.Calls.Count;
        var z = zero.Frame;
        z.Begin(0, 50, Color.Red);
        z.Clear(Color.Red);
        z.DrawRectangle(new Rect(0, 0, 4, 4), Color.Red); z.DrawRectangleLines(new Rect(0, 0, 4, 4), Color.Red);
        z.DrawLine(new(0, 0), new(5, 5), Color.Red); z.DrawTriangle(new(0, 0), new(1, 0), new(0, 1), Color.Red);
        z.DrawTriangleLines(new(0, 0), new(1, 0), new(0, 1), Color.Red);
        z.DrawOval(new Rect(0, 0, 9, 9), Color.Red); z.DrawOvalLines(new Rect(0, 0, 9, 9), Color.Red);
        z.DrawCircle(new(5, 5), 3, Color.Red); z.DrawCircleLines(new(5, 5), 3, Color.Red);
        z.DrawTexture(t, Vector2.Zero); z.DrawTexture(t, Vector2.Zero, Color.Red);
        z.DrawTexture(t, new Rect(0, 0, 1, 1), new Rect(0, 0, 4, 4), 30);
        z.Draw(g, s, new RenderState());
        Assert.Equal(Color.Transparent, z.ReadPixel(0, 0));
        Assert.Equal(before, _fake.Calls.Count);
        z.Dispose();
        Assert.Equal(new[] { "End" }, _fake.Calls.Skip(before).ToArray());
    }

    [Fact]
    public void Setting_the_viewport_flushes_pending_2d_and_reaches_the_device()
    {
        f.DrawRectangle(new Rect(0, 0, 1, 1), Color.Red);
        f.Viewport = new Rect(0, 0, 50, 100);
        int draw = _fake.Calls.FindIndex(c => c.StartsWith("Draw"));
        int viewport = _fake.Calls.IndexOf("SetViewport 0,0 50x100");
        Assert.True(draw >= 0 && draw < viewport, string.Join(" | ", _fake.Calls));
        Assert.Equal(new Rect(0, 0, 50, 100), f.Viewport);
        Assert.Equal(2f / 100, _fake.LastMatrix("uProjection").M11, 5);   // the projection stays that of the full target
        f.Viewport = null;
        Assert.Equal("SetViewport 0,0 100x100", _fake.Calls[^1]);
    }

    [Fact]
    public void Begin_and_set_target_reset_the_viewport()
    {
        using var rt = RenderTarget.Create(30, 20);
        f.Viewport = new Rect(1, 2, 3, 4);
        f.SetTarget(rt);
        Assert.Null(f.Viewport);
        f.Viewport = new Rect(1, 2, 3, 4);
        f.Dispose();
        f.Begin(100, 100, null);
        Assert.Null(f.Viewport);
    }
}
