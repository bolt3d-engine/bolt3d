using System.Numerics;

namespace Bolt.SmokeTests;

/// <summary>
/// <see cref="Frame.DrawFullScreen"/> with <see cref="ShaderPrelude.FullScreenVertex"/>: a four-colour picture copied
/// through an identity fragment shader keeps each quadrant where it was, for a top-down (uploaded) and a bottom-up
/// (render-target) source, into a render target and into the window; <c>area</c> limits what is written. Opens a window
/// on screen (the shared one of the "Gpu" collection, 64x64).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class FullScreenPassSmokeTests(GpuFixture fixture)
{
    private Window w => fixture.Window;

    private static void Gpu(Action test) => GpuThread.Run(test);

    private const int Size = 64;

    private static readonly Color TopLeft = new(255, 0, 0, 255), TopRight = new(0, 255, 0, 255);
    private static readonly Color BottomLeft = new(0, 0, 255, 255), BottomRight = new(255, 255, 0, 255);

    private const string Identity = """
        uniform sampler2D uTexture0;
        in vec2 vUv;
        out vec4 fragColor;
        void main() { fragColor = texture(uTexture0, vUv); }
        """;

    private static Shader IdentityShader() => Shader.Create(ShaderPrelude.FullScreenVertex, ShaderPrelude.Fragment + Identity);

    /// <summary>The colour of the quadrant pixel (x, y) of a width x height picture lies in.</summary>
    private static Color Expected(int x, int y, int width = Size, int height = Size) =>
        y < height / 2 ? (x < width / 2 ? TopLeft : TopRight) : (x < width / 2 ? BottomLeft : BottomRight);

    /// <summary>A top-down texture (uploaded, top row first) with the four quadrants.</summary>
    private static Texture FourColours(int width = Size, int height = Size)
    {
        var px = new Color[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                px[y * width + x] = Expected(x, y, width, height);
        return Texture.Create(width, height, px);
    }

    private static void Near(Color expected, Color actual, string where)
    {
        bool near = Math.Abs(expected.R - actual.R) <= 2 && Math.Abs(expected.G - actual.G) <= 2
            && Math.Abs(expected.B - actual.B) <= 2 && Math.Abs(expected.A - actual.A) <= 2;
        Assert.True(near, $"Expected {expected} but read {actual} {where}.");
    }

    /// <summary>Every pixel matches the four-colour picture.</summary>
    private static void AssertFourColours(Color[] px, int width = Size, int height = Size)
    {
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                Near(Expected(x, y, width, height), px[y * width + x], $"at {x},{y}");
    }

    [Fact] public void A_top_down_source_is_copied_into_a_target_with_each_quadrant_where_it_was() => Gpu(() => {
        using var shader = IdentityShader();
        using var source = FourColours();
        Assert.False(source.IsBottomUp);
        using var target = RenderTarget.Create(Size, Size);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(target);
        f.Clear(Color.Black);
        f.DrawFullScreen(shader, [source]);
        f.SetTarget(null);
        AssertFourColours(target.ReadPixels());
    });

    [Fact] public void A_bottom_up_source_is_copied_into_a_target_with_each_quadrant_where_it_was() => Gpu(() => {
        using var shader = IdentityShader();
        using var picture = FourColours();
        using var source = RenderTarget.Create(Size, Size);
        using var target = RenderTarget.Create(Size, Size);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(source);
        f.Clear(Color.Black);
        f.DrawTexture(picture, Vector2.Zero);
        f.SetTarget(target);
        f.Clear(Color.Black);
        Assert.True(source.Texture.IsBottomUp);
        f.DrawFullScreen(shader, [source.Texture]);
        f.SetTarget(null);
        AssertFourColours(source.ReadPixels());   // the source itself is upright
        AssertFourColours(target.ReadPixels());
    });

    [Fact] public void Both_kinds_of_source_are_copied_into_the_window_with_each_quadrant_where_it_was() => Gpu(() => {
        using var shader = IdentityShader();
        using var f = w.BeginFrame(Color.Black);
        int width = f.Width, height = f.Height;   // the window's pixels, which may differ from 64 with display scaling
        using var topDown = FourColours(width, height);
        using var bottomUp = RenderTarget.Create(width, height);
        var px = new Color[width * height];

        f.DrawFullScreen(shader, [topDown]);
        f.ReadPixels(0, 0, width, height, px);
        AssertFourColours(px, width, height);

        f.SetTarget(bottomUp);
        f.DrawTexture(topDown, Vector2.Zero);
        f.SetTarget(null);
        f.Clear(Color.Black);
        f.DrawFullScreen(shader, [bottomUp.Texture]);
        f.ReadPixels(0, 0, width, height, px);
        AssertFourColours(px, width, height);
    });

    [Fact] public void Area_limits_what_is_written_without_moving_or_scaling_the_picture() => Gpu(() => {
        using var shader = IdentityShader();
        using var source = FourColours();
        using var target = RenderTarget.Create(Size, Size);
        var area = new Rect(8, 20, 40, 30);   // straddles all four quadrants, off centre
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(target);
        f.Clear(Color.Black);
        f.DrawFullScreen(shader, [source], area: area);
        f.SetTarget(null);
        var px = target.ReadPixels();
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                bool inside = x >= 8 && x < 48 && y >= 20 && y < 50;
                Near(inside ? Expected(x, y) : Color.Black, px[y * Size + x], $"at {x},{y} ({(inside ? "inside" : "outside")} the area)");
            }
    });

    [Fact] public void Without_an_area_the_current_viewport_is_covered_and_left_as_it_was() => Gpu(() => {
        using var shader = IdentityShader();
        using var source = FourColours();
        using var target = RenderTarget.Create(Size, Size);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(target);
        f.Clear(Color.Black);
        var viewport = new Rect(32, 0, 32, 32);   // the top-right quadrant
        f.Viewport = viewport;
        f.DrawFullScreen(shader, [source]);
        Assert.Equal(viewport, f.Viewport);
        // The viewport still maps the whole target into the top-right quadrant: a full-target rectangle fills it.
        f.DrawRectangle(new Rect(0, 0, Size / 2, Size), Color.White);   // left half of the target = left half of the viewport
        f.SetTarget(null);
        var px = target.ReadPixels();
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                Color expected = y >= 32 || x < 32 ? Color.Black : x < 48 ? Color.White : TopRight;
                Near(expected, px[y * Size + x], $"at {x},{y}");
            }
    });

    [Fact] public void vPicture_is_the_place_in_the_picture_from_the_top_left_whatever_the_row_order() => Gpu(() => {
        const string place = """
            in vec2 vPicture;
            out vec4 fragColor;
            void main() { fragColor = vec4(vPicture, 0.0, 1.0); }
            """;
        using var shader = Shader.Create(ShaderPrelude.FullScreenVertex, ShaderPrelude.Fragment + place);
        using var topDown = FourColours();
        using var bottomUp = RenderTarget.Create(Size, Size);
        using var target = RenderTarget.Create(Size, Size);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(target);
        foreach (var source in new[] { topDown, bottomUp.Texture })
        {
            f.Clear(Color.Black);
            f.DrawFullScreen(shader, [source]);
            var px = target.ReadPixels();
            foreach (var (x, y) in new[] { (4, 4), (60, 4), (4, 60), (40, 20) })
            {
                var expected = new Color((byte)MathF.Round((x + 0.5f) / Size * 255), (byte)MathF.Round((y + 0.5f) / Size * 255), 0, 255);
                Near(expected, px[y * Size + x], $"at {x},{y} (source bottom-up: {source.IsBottomUp})");
            }
        }
        f.SetTarget(null);
    });

    [Fact] public void The_blend_mode_is_used_and_the_frame_blend_and_scissor_are_left_alone() => Gpu(() => {
        const string half = """
            uniform sampler2D uTexture0;
            in vec2 vUv;
            out vec4 fragColor;
            void main() { fragColor = vec4(texture(uTexture0, vUv).rgb, 0.5); }
            """;
        using var shader = Shader.Create(ShaderPrelude.FullScreenVertex, ShaderPrelude.Fragment + half);
        using var source = FourColours();
        using var target = RenderTarget.Create(Size, Size);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(target);
        f.Clear(Color.Black);
        f.Scissor = new Rect(0, 0, 16, 16);
        f.DrawFullScreen(shader, [source], BlendMode.Alpha);
        Assert.Equal(BlendMode.Alpha, f.Blend);
        Assert.Equal(new Rect(0, 0, 16, 16), f.Scissor);
        f.SetTarget(null);
        var px = target.ReadPixels();
        // Half of each quadrant's colour over black, everywhere: the frame's scissor does not clip the pass.
        Near(new Color(128, 0, 0, 255), px[8 * Size + 8], "in the top-left quadrant");
        Near(new Color(128, 128, 0, 255), px[56 * Size + 56], "in the bottom-right quadrant");
    });
}
