using System.Numerics;

namespace Bolt.SmokeTests;

/// <summary>
/// Colour write and polygon offset, drawn into 64x64 targets and read back. Opens a window on screen (the shared one of
/// the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class RenderStateSmokeTests(GpuFixture fixture)
{
    private Window w => fixture.Window;

    private static void Gpu(Action test) => GpuThread.Run(test);

    private const int Size = 64;

    private static void Near(Color expected, Color actual, string where = "")
    {
        bool near = Math.Abs(expected.R - actual.R) <= 2 && Math.Abs(expected.G - actual.G) <= 2
            && Math.Abs(expected.B - actual.B) <= 2 && Math.Abs(expected.A - actual.A) <= 2;
        Assert.True(near, $"Expected {expected} but read {actual}{where}.");
    }

    private static readonly string Vertex = ShaderPrelude.Vertex + """
        layout(location = 0) in vec3 aPosition;
        void main() { gl_Position = vec4(aPosition, 1.0); }
        """;

    private static Shader ColorShader() => Shader.Create(Vertex,
        ShaderPrelude.Fragment + "uniform vec4 uColor; out vec4 fragColor; void main() { fragColor = uColor; }");

    private static readonly VertexLayout Layout = new(new VertexElement("aPosition", VertexFormat.Float3));

    /// <summary>A triangle covering the whole viewport at depth <paramref name="z"/> (normalised device coordinates).</summary>
    private static Geometry FullScreenTriangle(float z = 0) =>
        Geometry.Create<Vector3>(Layout, [new(-1, -1, z), new(3, -1, z), new(-1, 3, z)], [0u, 1u, 2u]);

    /// <summary>A full-viewport quad tilted in depth: z = -0.5 on the left edge, 0.5 on the right.</summary>
    private static Geometry TiltedQuad() =>
        Geometry.Create<Vector3>(Layout, [new(-1, -1, -0.5f), new(1, -1, 0.5f), new(1, 1, 0.5f), new(-1, 1, -0.5f)],
            [0u, 1u, 2u, 0u, 2u, 3u]);

    private static readonly RenderState DepthWrite = new(BlendMode.None, DepthMode.TestAndWrite);

    private static void Fill(Frame f, Geometry g, Shader shader, Color color, in RenderState state)
    {
        shader.Set("uColor", color);
        f.Draw(g, shader, state);
    }

    [Fact] public void ColorWrite_false_leaves_colour_but_writes_depth_and_the_next_draw_writes_colour() => Gpu(() => {
        using var target = RenderTarget.Create(Size, Size, RenderTargetDepth.Texture);
        using var shader = ColorShader();
        using var near = FullScreenTriangle(-0.5f);
        using var behind = FullScreenTriangle(0.5f);
        using var front = FullScreenTriangle(-0.9f);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(target);
        f.Clear(Color.Black);
        Fill(f, near, shader, Color.White, DepthWrite with { ColorWrite = false });
        Near(Color.Black, target.ReadPixels()[32 * Size + 32], " (colour after a ColorWrite: false draw)");

        // Depth was written: something behind it is hidden.
        Fill(f, behind, shader, Color.Red, DepthWrite);
        Near(Color.Black, target.ReadPixels()[32 * Size + 32], " (a draw behind the depth-only one)");

        // The state is restored: a plain draw in front writes colour.
        Fill(f, front, shader, Color.Green, DepthWrite);
        Near(Color.Green, target.ReadPixels()[32 * Size + 32], " (a plain draw after the depth-only one)");
    });

    [Fact] public void A_clear_after_a_ColorWrite_false_draw_still_clears_colour() => Gpu(() => {
        using var target = RenderTarget.Create(Size, Size, true);
        using var shader = ColorShader();
        using var tri = FullScreenTriangle(0);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(target);
        f.Clear(Color.Black);
        Fill(f, tri, shader, Color.White, DepthWrite with { ColorWrite = false });
        f.Clear(Color.Blue);
        Near(Color.Blue, target.ReadPixels()[32 * Size + 32], " (Clear)");
        Fill(f, tri, shader, Color.White, DepthWrite with { ColorWrite = false });
        f.ClearColor(Color.Red);
        Near(Color.Red, target.ReadPixels()[32 * Size + 32], " (ClearColor)");

        using var source = RenderTarget.Create(Size, Size);
        f.SetTarget(source);
        f.Clear(Color.Green);
        f.SetTarget(target);
        Fill(f, tri, shader, Color.White, DepthWrite with { ColorWrite = false });
        f.Blit(source, new Rect(0, 0, Size, Size), target, new Rect(0, 0, Size, Size));
        Near(Color.Green, target.ReadPixels()[32 * Size + 32], " (Blit)");
    });

    [Fact] public void A_coplanar_second_draw_wins_without_an_offset_and_loses_when_pushed_back() => Gpu(() => {
        using var target = RenderTarget.Create(Size, Size, RenderTargetDepth.Texture);
        using var shader = ColorShader();
        using var tri = FullScreenTriangle(0);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(target);

        f.Clear(Color.Black);
        Fill(f, tri, shader, Color.Red, DepthWrite);
        Fill(f, tri, shader, Color.Green, DepthWrite);
        Near(Color.Green, target.ReadPixels()[32 * Size + 32], " (coplanar, no offset)");

        f.Clear(Color.Black);
        Fill(f, tri, shader, Color.Red, DepthWrite);
        Fill(f, tri, shader, Color.Green, DepthWrite with { Offset = new PolygonOffset(0, 4) });
        Near(Color.Red, target.ReadPixels()[32 * Size + 32], " (coplanar, pushed back by 4 units)");

        // The offset is not left behind: a plain coplanar draw passes again.
        Fill(f, tri, shader, Color.Blue, DepthWrite);
        Near(Color.Blue, target.ReadPixels()[32 * Size + 32], " (coplanar, plain after an offset draw)");
    });

    [Fact] public void The_slope_factor_pushes_back_a_tilted_surface() => Gpu(() => {
        using var target = RenderTarget.Create(Size, Size, true);
        using var shader = ColorShader();
        using var quad = TiltedQuad();
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(target);
        f.Clear(Color.Black);
        Fill(f, quad, shader, Color.Red, DepthWrite);
        Fill(f, quad, shader, Color.Green, DepthWrite with { Offset = new PolygonOffset(4, 0) });
        var px = target.ReadPixels();
        Near(Color.Red, px[32 * Size + 8], " (left, pushed back by slope)");
        Near(Color.Red, px[32 * Size + 56], " (right, pushed back by slope)");

        Fill(f, quad, shader, Color.Green, DepthWrite with { Offset = new PolygonOffset(-4, 0) });
        Near(Color.Green, target.ReadPixels()[32 * Size + 32], " (pulled forward by slope)");
    });
}
