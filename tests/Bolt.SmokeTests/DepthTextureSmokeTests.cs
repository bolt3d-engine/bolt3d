using System.Numerics;
using Xunit.Abstractions;

namespace Bolt.SmokeTests;

/// <summary>
/// Depth textures, comparison sampling, targets over existing textures and depth copies, drawn into 64x64 targets and
/// read back. Opens a window on screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class DepthTextureSmokeTests(GpuFixture fixture, ITestOutputHelper output)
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

    private static Shader FragmentShader(string body) => Shader.Create(Vertex, ShaderPrelude.Fragment + body);

    private static readonly VertexLayout Layout = new(new VertexElement("aPosition", VertexFormat.Float3));

    /// <summary>A triangle covering the whole viewport at depth <paramref name="z"/> (normalised device coordinates).</summary>
    private static Geometry FullScreenTriangle(float z = 0) =>
        Geometry.Create<Vector3>(Layout, [new(-1, -1, z), new(3, -1, z), new(-1, 3, z)], [0u, 1u, 2u]);

    /// <summary>A quad covering the left half of the viewport at depth <paramref name="z"/>.</summary>
    private static Geometry LeftHalf(float z) =>
        Geometry.Create<Vector3>(Layout, [new(-1, -1, z), new(0, -1, z), new(0, 1, z), new(-1, 1, z)], [0u, 1u, 2u, 0u, 2u, 3u]);

    private static readonly RenderState Opaque = new(BlendMode.None);
    private static readonly RenderState DepthWrite = new(BlendMode.None, DepthMode.TestAndWrite);

    /// <summary>Into the current target (with depth): far (z = 0.5, depth 0.75) everywhere, near (z = -0.5, depth 0.25) on the left half.</summary>
    private static void DrawNearLeftFarRight(Frame f)
    {
        using var shader = FragmentShader("out vec4 fragColor; void main() { fragColor = vec4(1.0); }");
        using var far = FullScreenTriangle(0.5f);
        using var near = LeftHalf(-0.5f);
        f.Draw(far, shader, DepthWrite);
        f.Draw(near, shader, DepthWrite);
        f.Flush();
    }

    /// <summary>Draws a pass that reads <paramref name="depth"/> through <paramref name="body"/> into a plain target and reads it back.</summary>
    private Color[] SamplePass(Frame f, Texture depth, string body, Action<Shader>? set = null)
    {
        using var shader = FragmentShader(body);
        set?.Invoke(shader);
        using var tri = FullScreenTriangle();
        using var rt = RenderTarget.Create(Size, Size);
        f.SetTarget(rt);
        f.Clear(Color.Black);
        f.Draw(tri, shader, Opaque, [depth]);
        var px = rt.ReadPixels();
        f.SetTarget(null);
        return px;
    }

    private const string ReadDepth = """
        uniform sampler2D uTexture0;
        out vec4 fragColor;
        void main() { fragColor = vec4(texture(uTexture0, gl_FragCoord.xy / 64.0).r, 0.0, 0.0, 1.0); }
        """;

    private static void AssertNearLeftFarRight(Color[] px)
    {
        // Depth 0.25 reads as 64 (of 255), depth 0.75 as 191.
        for (int y = 4; y < Size; y += 16)
        {
            Near(new Color(64, 0, 0, 255), px[y * Size + 8], $" (left, near) at row {y}");
            Near(new Color(191, 0, 0, 255), px[y * Size + 56], $" (right, far) at row {y}");
        }
    }

    [Fact] public void A_depth_texture_target_keeps_the_depths_drawn_and_a_second_pass_reads_them() => Gpu(() => {
        using var target = RenderTarget.Create(Size, Size, RenderTargetDepth.Texture);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(target);
        f.Clear(Color.Black);
        DrawNearLeftFarRight(f);
        var px = SamplePass(f, target.DepthTexture, ReadDepth);
        AssertNearLeftFarRight(px);
        Near(Color.White, target.ReadPixels()[32 * Size + 32]);   // the colour texture was drawn too
    });

    [Fact] public void A_depth_only_target_keeps_the_depths_drawn() => Gpu(() => {
        using var target = RenderTarget.CreateDepthOnly(Size, Size);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(target);
        f.Clear(Color.Black);
        DrawNearLeftFarRight(f);
        AssertNearLeftFarRight(SamplePass(f, target.DepthTexture, ReadDepth));
    });

    [Fact] public void Comparison_sampling_gives_0_and_1_either_side_of_the_reference() => Gpu(() => {
        using var target = RenderTarget.Create(Size, Size, RenderTargetDepth.Texture);
        target.DepthTexture.Compare = true;
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(target);
        f.Clear(Color.Black);
        DrawNearLeftFarRight(f);
        const string compare = """
            uniform sampler2DShadow uTexture0;
            uniform float uReference;
            out vec4 fragColor;
            void main() { fragColor = vec4(texture(uTexture0, vec3(gl_FragCoord.xy / 64.0, uReference)), 0.0, 0.0, 1.0); }
            """;
        // LEQUAL: 1 where the reference is at or in front of the stored depth.
        var px = SamplePass(f, target.DepthTexture, compare, s => s.Set("uReference", 0.5f));
        Near(new Color(0, 0, 0, 255), px[32 * Size + 8], " (left: 0.5 behind 0.25)");
        Near(new Color(255, 0, 0, 255), px[32 * Size + 56], " (right: 0.5 in front of 0.75)");
        px = SamplePass(f, target.DepthTexture, compare, s => s.Set("uReference", 0.1f));
        Near(new Color(255, 0, 0, 255), px[32 * Size + 8], " (left: 0.1 in front of 0.25)");
        px = SamplePass(f, target.DepthTexture, compare, s => s.Set("uReference", 0.9f));
        Near(new Color(0, 0, 0, 255), px[32 * Size + 56], " (right: 0.9 behind 0.75)");

        target.DepthTexture.Compare = false;   // back to plain depth values
        AssertNearLeftFarRight(SamplePass(f, target.DepthTexture, ReadDepth));
    });

    [Fact] public void CreateOver_a_top_down_texture_keeps_its_picture_and_takes_a_drawn_corner() => Gpu(() => {
        // Top half blue, bottom half green, top row first as a loaded texture has it.
        var pixels = new Color[Size * Size];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = i / Size < Size / 2 ? Color.Blue : Color.Green;
        using var texture = Texture.Create(Size, Size, pixels);
        Assert.False(texture.IsBottomUp);
        using var over = RenderTarget.CreateOver(texture, RenderTargetDepth.None);
        Assert.True(texture.IsBottomUp);
        Assert.Equal(pixels, texture.ReadPixels());   // read back top row first, as before

        using var shown = RenderTarget.Create(Size, Size);
        using (var f = w.BeginFrame(Color.Black))
        {
            f.SetTarget(over);
            f.DrawRectangle(new Rect(0, 0, 8, 8), Color.Red);   // top-left corner
            f.SetTarget(shown);
            f.Clear(Color.Black);
            f.DrawTexture(texture, Vector2.Zero);
            f.Flush();
        }
        var px = shown.ReadPixels();
        Near(Color.Red, px[2 * Size + 2], " (the corner)");
        Near(Color.Blue, px[2 * Size + 40], " (top half)");
        Near(Color.Blue, px[20 * Size + 4], " (top half, below the corner)");
        Near(Color.Green, px[50 * Size + 4], " (bottom half)");
        Near(Color.Red, texture.ReadPixels()[2 * Size + 2], " (read back from the texture)");

        texture.SetPixels(Size - 1, Size - 1, 1, 1, [Color.Yellow]);   // bottom-right stays bottom-right
        Near(Color.Yellow, over.ReadPixels()[Size * Size - 1]);
    });

    [Fact] public void BlitDepth_from_a_4_sample_target_into_a_depth_texture_target_keeps_depth_order() => Gpu(() => {
        using var ms = RenderTarget.Create(Size, Size, true, 4);
        using var target = RenderTarget.Create(Size, Size, RenderTargetDepth.Texture);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(ms);
        f.Clear(Color.Black);
        DrawNearLeftFarRight(f);
        f.SetTarget(target);
        f.Clear(Color.Black);   // depth 1 everywhere before the copy
        f.SetTarget(null);
        f.BlitDepth(ms, target);
        AssertNearLeftFarRight(SamplePass(f, target.DepthTexture, ReadDepth));
    });

    [Fact] public void BlitDepth_between_plain_targets_lets_later_drawing_test_against_the_copy() => Gpu(() => {
        using var source = RenderTarget.Create(Size, Size, RenderTargetDepth.Buffer);
        using var destination = RenderTarget.Create(Size, Size, depth: true);
        using var shader = FragmentShader("uniform vec4 uColor; out vec4 fragColor; void main() { fragColor = uColor; }");
        using var middle = FullScreenTriangle(0);   // depth 0.5: behind the near half, in front of the far one
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(source);
        f.Clear(Color.Black);
        DrawNearLeftFarRight(f);
        f.SetTarget(destination);
        f.Clear(Color.Black);
        f.BlitDepth(source, destination);
        shader.Set("uColor", Color.Green);
        f.Draw(middle, shader, DepthWrite);
        var px = destination.ReadPixels();
        Near(Color.Black, px[32 * Size + 8], " (left: hidden by the copied near depth)");
        Near(Color.Green, px[32 * Size + 56], " (right: in front of the copied far depth)");
    });

    [Fact] public void A_1x1_depth_texture_target_works_and_one_above_MaxSize_throws() => Gpu(() => {
        using var target = RenderTarget.Create(1, 1, RenderTargetDepth.Texture);
        using (var f = w.BeginFrame(Color.Black))
        {
            f.SetTarget(target);
            f.Clear(Color.Black);   // depth 1
            var px = SamplePass(f, target.DepthTexture, ReadDepth);
            Near(new Color(255, 0, 0, 255), px[32 * Size + 32]);
        }
        int max = Texture.MaxSize;
        output.WriteLine($"MaxSize {max}");
        Assert.Throws<ArgumentOutOfRangeException>(() => RenderTarget.Create(max + 1, 1, RenderTargetDepth.Texture));
        Assert.Throws<ArgumentOutOfRangeException>(() => RenderTarget.CreateDepthOnly(1, max + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Texture.Create(max + 1, 1, TextureFormat.Depth24));
    });

    [Fact] public void R8_and_Rg8_textures_can_be_created_and_sampled() => Gpu(() => {
        using var r8 = Texture.Create(4, 4, TextureFormat.R8);
        using var rg8 = Texture.Create(4, 4, TextureFormat.Rg8);
        Assert.Equal(TextureFormat.R8, r8.Format);
        using var f = w.BeginFrame(Color.Black);
        // The texels are undefined, but the channels a format lacks read as known values: 0 for G and B, 1 for A.
        const string raw = """
            uniform sampler2D uTexture0;
            out vec4 fragColor;
            void main() { fragColor = texture(uTexture0, vec2(0.5)); }
            """;
        var r = SamplePass(f, r8, raw)[32 * Size + 32];
        Assert.Equal((0, 0, 255), (r.G, r.B, r.A));
        var rg = SamplePass(f, rg8, raw)[32 * Size + 32];
        Assert.Equal((0, 255), (rg.B, rg.A));
    });
}
