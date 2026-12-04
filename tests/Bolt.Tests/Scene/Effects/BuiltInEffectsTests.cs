using System.Numerics;
using Bolt.Graphics.Gpu;
using Bolt.Scene;

namespace Bolt.Tests.Scene.Effects;

/// <summary>
/// The engine's own camera effects without a GPU: their settings (defaults, what is refused, what is clamped), that
/// settings which change nothing draw nothing, how many passes they make, and the size of the blur (its scratch targets
/// and taps) for absurd radii and tiny or odd viewports. What they do to pictures is tested on the GPU
/// (<c>BuiltInEffectsSmokeTests</c>).
/// </summary>
[Collection("GraphicsDevice")]
public sealed class BuiltInEffectsTests
{
    static (World World, CameraEntity Camera) Scene(int width = 64, int height = 64)
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, width, height);
        var cam = w.CreateCamera();
        w.CreateCube().SetPosition(0, 0, 5);
        return (w, cam);
    }

    /// <summary>The full-screen draws since <paramref name="from"/>: the effect passes.</summary>
    static List<DrawCall> Passes(FakeGpuDevice fake, int from = 0) =>
        fake.DrawCalls.Skip(from).Where(d => fake.ShaderSources[d.Shader.Id].Vertex == ShaderPrelude.FullScreenVertex).ToList();

    /// <summary>The sizes of the targets the passes since <paramref name="from"/> drew into, scratch targets only.</summary>
    static List<string> ScratchSizes(FakeGpuDevice fake, int from = 0) =>
        fake.Calls.Skip(from).Where(c => c.StartsWith("SetTarget ", StringComparison.Ordinal))
            .Select(c => c.Split(' ')[2]).ToList();

    // ---------------------------------------------------------------- settings

    [Fact]
    public void Defaults_are_those_of_the_design()
    {
        using var glow = new Glow();
        using var blur = new Blur();
        using var filter = new ColorFilter();
        using var smoothing = new EdgeSmoothing();
        Assert.Equal((0.8f, 1f, 8f), (glow.Threshold, glow.Strength, glow.Radius));
        Assert.Equal(4f, blur.Radius);
        Assert.Equal((Vector3.One, 1f, 1f, 1f), (filter.Tint, filter.Brightness, filter.Contrast, filter.Saturation));
        Assert.True(smoothing.Enabled);
    }

    public static TheoryData<float> Refused => new() { float.NaN, -0.001f, -1f, float.NegativeInfinity };

    [Theory]
    [MemberData(nameof(Refused))]
    public void Setters_refuse_NaN_and_negative_values_and_keep_the_old_one(float value)
    {
        using var glow = new Glow { Threshold = 0.5f, Strength = 2, Radius = 3 };
        using var blur = new Blur { Radius = 5 };
        using var filter = new ColorFilter { Tint = new Vector3(0.5f), Brightness = 2, Contrast = 3, Saturation = 4 };

        Assert.Throws<ArgumentOutOfRangeException>(() => glow.Threshold = value);
        Assert.Throws<ArgumentOutOfRangeException>(() => glow.Strength = value);
        Assert.Throws<ArgumentOutOfRangeException>(() => glow.Radius = value);
        Assert.Throws<ArgumentOutOfRangeException>(() => blur.Radius = value);
        Assert.Throws<ArgumentOutOfRangeException>(() => filter.Brightness = value);
        Assert.Throws<ArgumentOutOfRangeException>(() => filter.Contrast = value);
        Assert.Throws<ArgumentOutOfRangeException>(() => filter.Saturation = value);
        Assert.Throws<ArgumentOutOfRangeException>(() => filter.Tint = new Vector3(1, value, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => filter.Tint = new Vector3(value, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => filter.Tint = new Vector3(1, 1, value));

        Assert.Equal((0.5f, 2f, 3f), (glow.Threshold, glow.Strength, glow.Radius));
        Assert.Equal(5f, blur.Radius);
        Assert.Equal((new Vector3(0.5f), 2f, 3f, 4f), (filter.Tint, filter.Brightness, filter.Contrast, filter.Saturation));
    }

    [Fact]
    public void Infinite_settings_are_refused_except_a_radius_which_is_clamped()
    {
        using var glow = new Glow();
        using var blur = new Blur();
        using var filter = new ColorFilter();
        Assert.Throws<ArgumentOutOfRangeException>(() => glow.Threshold = float.PositiveInfinity);
        Assert.Throws<ArgumentOutOfRangeException>(() => glow.Strength = float.PositiveInfinity);
        Assert.Throws<ArgumentOutOfRangeException>(() => filter.Brightness = float.PositiveInfinity);
        Assert.Throws<ArgumentOutOfRangeException>(() => filter.Tint = new Vector3(float.PositiveInfinity));
        glow.Radius = float.PositiveInfinity;
        blur.Radius = float.PositiveInfinity;
        Assert.Equal((64f, 64f), (glow.Radius, blur.Radius));
    }

    [Fact]
    public void A_radius_is_clamped_to_64_and_zero_and_large_values_are_kept()
    {
        using var glow = new Glow { Radius = 10000 };
        using var blur = new Blur { Radius = 64.5f };
        Assert.Equal(64f, glow.Radius);
        Assert.Equal(64f, blur.Radius);
        glow.Radius = 0;
        blur.Radius = 0;
        Assert.Equal((0f, 0f), (glow.Radius, blur.Radius));

        using var big = new Glow { Threshold = 5, Strength = 1000 };
        using var filter = new ColorFilter { Tint = new Vector3(0, 7, 1000), Brightness = 0, Contrast = 0, Saturation = 100 };
        Assert.Equal((5f, 1000f), (big.Threshold, big.Strength));
        Assert.Equal((new Vector3(0, 7, 1000), 0f, 0f, 100f), (filter.Tint, filter.Brightness, filter.Contrast, filter.Saturation));
    }

    // ---------------------------------------------------------------- settings that change nothing draw nothing

    public static TheoryData<string> Identities => new()
    {
        "glow strength 0", "glow radius 0", "glow threshold 1", "glow threshold 1.01", "blur radius 0", "filter defaults",
    };

    static Effect Identity(string name) => name switch
    {
        "glow strength 0" => new Glow { Strength = 0 },
        "glow radius 0" => new Glow { Radius = 0 },
        "glow threshold 1" => new Glow { Threshold = 1 },
        "glow threshold 1.01" => new Glow { Threshold = 1.01f },
        "blur radius 0" => new Blur { Radius = 0 },
        "filter defaults" => new ColorFilter(),
        _ => throw new ArgumentException(name),
    };

    [Theory]
    [MemberData(nameof(Identities))]
    public void Settings_that_change_nothing_issue_no_draw(string name)
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        using var effect = Identity(name);
        cam.Effects.Add(effect);

        w.Render(tf.Frame);

        Assert.Empty(Passes(fake));
        Assert.DoesNotContain(fake.ShaderSources, s => s.Value.Vertex == ShaderPrelude.FullScreenVertex);   // nothing compiled
        w.Dispose();
    }

    [Theory]
    [InlineData("glow", 4)]
    [InlineData("blur", 4)]
    [InlineData("filter", 1)]
    [InlineData("smoothing", 1)]
    public void Each_effect_makes_a_fixed_number_of_passes(string kind, int count)
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        using Effect effect = kind switch
        {
            "glow" => new Glow(),
            "blur" => new Blur(),
            "filter" => new ColorFilter { Saturation = 0.5f },
            _ => new EdgeSmoothing(),
        };
        cam.Effects.Add(effect);

        w.Render(tf.Frame);
        Assert.Equal(count, Passes(fake).Count);
        var from = fake.DrawCalls.Count;
        w.Render(tf.Frame);
        Assert.Equal(count, Passes(fake, from).Count);
        w.Dispose();
    }

    [Fact]
    public void The_filters_settings_reach_its_shader()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        using var filter = new ColorFilter { Tint = new Vector3(1, 0.5f, 0.25f), Brightness = 2, Contrast = 3, Saturation = 4 };
        cam.Effects.Add(filter);

        w.Render(tf.Frame);

        var id = Assert.Single(Passes(fake)).Shader.Id;
        Assert.Equal([1f, 0.5f, 0.25f], fake.Uniforms[(id, "uTint")]);
        Assert.Equal([2f], fake.Uniforms[(id, "uBrightness")]);
        Assert.Equal([3f], fake.Uniforms[(id, "uContrast")]);
        Assert.Equal([4f], fake.Uniforms[(id, "uSaturation")]);
        w.Dispose();
    }

    // ---------------------------------------------------------------- the blur's size: bounded whatever the radius

    [Theory]
    // radius in pixels of the picture, smallest divisor → divisor, taps per side, step in scratch pixels
    [InlineData(4f, 1, 1, 4, 1f)]
    [InlineData(16f, 1, 1, 16, 1f)]
    [InlineData(17f, 1, 2, 9, 1f)]
    [InlineData(8f, 2, 2, 4, 1f)]
    [InlineData(32f, 2, 2, 16, 1f)]
    [InlineData(40f, 2, 4, 10, 1f)]
    [InlineData(64f, 2, 4, 16, 1f)]
    [InlineData(100f, 2, 8, 13, 1f)]
    [InlineData(256f, 2, 8, 16, 2f)]
    [InlineData(2000f, 1, 8, 16, 15.625f)]
    [InlineData(0.01f, 2, 2, 1, 1f)]
    public void A_blur_takes_a_bounded_number_of_taps_at_a_size_that_suits_its_radius(float pixels, int smallest, int divisor, int taps, float step)
    {
        var plan = SeparableBlur.Plan.For(pixels, smallest);
        Assert.Equal((divisor, taps, step), (plan.Divisor, plan.Taps, plan.Step));
        Assert.InRange(plan.Taps, 1, SeparableBlur.MaxTaps);
        Assert.True(plan.Sigma > 0, "sigma");
        Assert.Equal(Math.Max(pixels / divisor / 2, 1e-3f), plan.Sigma, 4);
    }

    [Fact]
    public void A_radius_is_in_pixels_of_a_480_pixel_high_picture()
    {
        Assert.Equal(8f, SeparableBlur.Pixels(8, 480));
        Assert.Equal(24f, SeparableBlur.Pixels(8, 1440));
        Assert.Equal(8f / 480, SeparableBlur.Pixels(8, 1), 6);
    }

    [Fact]
    public void A_glow_of_radius_10000_on_a_large_picture_is_clamped_and_takes_at_most_16_taps_at_an_eighth()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 2000, 1500);
        var (w, cam) = Scene(2000, 1500);
        using var glow = new Glow { Radius = 10000 };
        cam.Effects.Add(glow);

        w.Render(tf.Frame);

        var passes = Passes(fake);
        Assert.Equal(4, passes.Count);
        // 64 * 1500 / 480 = 200 pixels: an eighth of the size, 25 scratch pixels, 16 taps 1.5625 apart
        Assert.Equal(["250x188", "250x188", "250x188"], ScratchSizes(fake).Where(s => s != "2000x1500").ToList());
        var blur = passes[1].Shader.Id;
        Assert.Equal([16f], fake.Uniforms[(blur, "uTaps")]);
        Assert.Equal(1.5625f, fake.Uniforms[(blur, "uStep")][0], 4);
        Assert.Equal([8f], fake.Uniforms[(passes[0].Shader.Id, "uDivisor")]);
        w.Dispose();
    }

    [Theory]
    [InlineData(1, 1, "1x1")]
    [InlineData(41, 21, "21x11")]
    [InlineData(3, 1, "2x1")]
    public void Scratch_targets_of_tiny_and_odd_viewports_round_up_and_are_never_empty(int width, int height, string half)
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        cam.SetViewport(5, 7, width, height);
        using var glow = new Glow();
        cam.Effects.Add(glow);

        w.Render(tf.Frame);

        Assert.Equal(4, Passes(fake).Count);
        var scratch = ScratchSizes(fake).Where(s => s != "64x64").Distinct().ToList();
        Assert.Equal([half], scratch);
        w.Dispose();
    }

    [Fact]
    public void Disposing_a_built_in_effect_frees_its_shaders()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        var effects = new Effect[] { new Glow(), new Blur(), new ColorFilter { Brightness = 2 }, new EdgeSmoothing() };
        foreach (var e in effects) cam.Effects.Add(e);
        w.Render(tf.Frame);
        var made = Passes(fake).Select(p => p.Shader.Id).Distinct().Count();
        Assert.Equal(8, made);   // glow 3 (bright pass, blur, add), blur 3 (copy, blur, back), filter 1, smoothing 1

        var destroyed = fake.Calls.Count(c => c.StartsWith("DestroyShader", StringComparison.Ordinal));
        foreach (var e in effects) e.Dispose();
        Assert.Empty(cam.Effects);
        Assert.Equal(destroyed + made, fake.Calls.Count(c => c.StartsWith("DestroyShader", StringComparison.Ordinal)));
        w.Dispose();
    }
}
