using System.Numerics;

namespace Bolt.Tests;

[Collection("GraphicsDevice")]
public class FrameLifetimeTests : IDisposable
{
    private const string Ended = "This frame has ended. Draw inside window.BeginFrame() ... Dispose.";

    private readonly DeviceScope _scope;
    private readonly FakeGpuDevice _fake;
    private readonly TestFrame _tf;

    public FrameLifetimeTests()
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

    public static TheoryData<string> Members() =>
    [
        "Clear", "SetTarget", "DrawRectangle", "DrawRectangleLines", "DrawLine", "DrawTriangle", "DrawTriangleLines",
        "DrawOval", "DrawOvalLines", "DrawCircle", "DrawCircleLines", "DrawTexture", "DrawTextureTinted",
        "DrawTextureRect", "DrawText", "DrawTextDefault", "Draw", "Blend", "Scissor", "Viewport", "ReadPixel",
    ];

    [Theory]
    [MemberData(nameof(Members))]
    public void Every_drawing_member_throws_after_dispose(string member)
    {
        using var t = Texture.Create(1, 1);
        using var g = Geometry.Create<Vector3>(new VertexLayout(new VertexElement("aPosition", VertexFormat.Float3)), new Vector3[3], new uint[] { 0, 1, 2 });
        using var s = Shader.Create("v", "f");
        var font = Font.Default;
        f.Dispose();
        int before = _fake.Calls.Count;
        Action call = member switch
        {
            "Clear" => () => f.Clear(Color.Red),
            "SetTarget" => () => f.SetTarget(null),
            "DrawRectangle" => () => f.DrawRectangle(new Rect(0, 0, 4, 4), Color.Red),
            "DrawRectangleLines" => () => f.DrawRectangleLines(new Rect(0, 0, 4, 4), Color.Red),
            "DrawLine" => () => f.DrawLine(new(0, 0), new(5, 2), Color.Red),
            "DrawTriangle" => () => f.DrawTriangle(new(0, 0), new(1, 0), new(0, 1), Color.Red),
            "DrawTriangleLines" => () => f.DrawTriangleLines(new(0, 0), new(1, 0), new(0, 1), Color.Red),
            "DrawOval" => () => f.DrawOval(new Rect(0, 0, 9, 9), Color.Red),
            "DrawOvalLines" => () => f.DrawOvalLines(new Rect(0, 0, 9, 9), Color.Red),
            "DrawCircle" => () => f.DrawCircle(new(5, 5), 3, Color.Red),
            "DrawCircleLines" => () => f.DrawCircleLines(new(5, 5), 3, Color.Red),
            "DrawTexture" => () => f.DrawTexture(t, Vector2.Zero),
            "DrawTextureTinted" => () => f.DrawTexture(t, Vector2.Zero, Color.Red),
            "DrawTextureRect" => () => f.DrawTexture(t, new Rect(0, 0, 1, 1), new Rect(0, 0, 4, 4)),
            "DrawText" => () => f.DrawText(font, "A", Vector2.Zero, Color.Red),
            "DrawTextDefault" => () => f.DrawText("A", Vector2.Zero, Color.Red),
            "Draw" => () => f.Draw(g, s, new RenderState()),
            "Blend" => () => f.Blend = BlendMode.Additive,
            "Scissor" => () => f.Scissor = new Rect(0, 0, 1, 1),
            "Viewport" => () => f.Viewport = new Rect(0, 0, 1, 1),
            "ReadPixel" => () => f.ReadPixel(0, 0),
            _ => throw new ArgumentOutOfRangeException(nameof(member)),
        };
        var ex = Assert.Throws<InvalidOperationException>(call);
        Assert.Equal(Ended, ex.Message);
        Assert.Equal(before, _fake.Calls.Count);
    }

    [Fact]
    public void Begin_makes_the_same_frame_usable_again()
    {
        f.Dispose();
        Assert.Throws<InvalidOperationException>(() => f.DrawRectangle(new Rect(0, 0, 1, 1), Color.Red));
        f.Begin(100, 100, null);
        f.DrawRectangle(new Rect(0, 0, 1, 1), Color.Red);
        f.Dispose();
        Assert.Single(_fake.Quads());
    }

    [Fact]
    public void Disposing_twice_ends_the_frame_once()
    {
        f.Dispose();
        f.Dispose();
        Assert.Equal(1, _tf.EndCount);
    }

    [Fact]
    public void Dispose_on_the_wrong_thread_throws_and_leaves_the_frame_open()
    {
        Diagnostics.Enabled = true;
        Exception? caught = null;
        var thread = new Thread(() =>
        {
            try { f.Dispose(); } catch (Exception e) { caught = e; }
        });
        thread.Start();
        thread.Join();
        Assert.IsType<InvalidOperationException>(caught);
        Assert.Equal(0, _tf.EndCount);
        f.DrawRectangle(new Rect(0, 0, 1, 1), Color.Red);   // still open
        f.Dispose();
        Assert.Equal(1, _tf.EndCount);
    }
}
