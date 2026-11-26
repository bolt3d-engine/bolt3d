namespace Bolt.Tests.Graphics;

[Collection("GraphicsDevice")]
public class FrameClearTests : IDisposable
{
    private readonly DeviceScope _scope;
    private readonly FakeGpuDevice _fake;
    private readonly TestFrame _tf;

    public FrameClearTests()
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
    public void ClearColor_clears_only_colour_inside_the_viewport()
    {
        f.ClearColor(new Color(1, 2, 3, 4));
        Assert.Equal("ClearViewport color=1,2,3,4 depth=False", _fake.Calls.Last());
    }

    [Fact]
    public void ClearDepth_clears_only_depth_inside_the_viewport()
    {
        f.ClearDepth();
        Assert.Equal("ClearViewport color=none depth=True", _fake.Calls.Last());
    }

    [Fact]
    public void Clear_still_fills_the_whole_target_with_depth()
    {
        f.Viewport = new Rect(4, 4, 16, 16);
        f.Clear(Color.Blue);
        Assert.Equal("Clear 0,0,255,255 depth=True", _fake.Calls.Last());
    }

    [Fact]
    public void Pending_drawing_is_sent_before_a_viewport_clear()
    {
        f.DrawRectangle(new Rect(0, 0, 4, 4), Color.Red);
        f.ClearColor(Color.Black);
        int draw = _fake.Calls.FindIndex(c => c.StartsWith("Draw"));
        int clear = _fake.Calls.FindIndex(c => c.StartsWith("ClearViewport"));
        Assert.InRange(draw, 0, clear - 1);
    }

    [Fact]
    public void Clears_after_the_frame_ended_throw_and_an_empty_frame_clears_nothing()
    {
        f.Dispose();
        Assert.Throws<InvalidOperationException>(() => f.ClearColor(Color.Red));
        Assert.Throws<InvalidOperationException>(() => f.ClearDepth());
        using var empty = new TestFrame(_fake, 0, 0);
        _fake.Calls.Clear();
        empty.Frame.ClearColor(Color.Red);
        empty.Frame.ClearDepth();
        Assert.DoesNotContain(_fake.Calls, c => c.StartsWith("ClearViewport"));
    }
}
