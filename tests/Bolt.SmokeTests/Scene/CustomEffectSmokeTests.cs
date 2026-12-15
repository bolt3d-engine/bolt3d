using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using Bolt.Scene;
using Xunit.Abstractions;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// The user's own camera effects on the real GPU: a greyscale file, each kind of parameter changing the picture as the
/// test computes it, setters that refuse a name and change nothing, a texture freed later reading white, the two ways of
/// sampling a texture the documentation gives, and what the driver refuses (a syntax error with its line, too many
/// uniforms). Opens a window on screen (the shared one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class CustomEffectSmokeTests(GpuFixture fixture, ITestOutputHelper output)
{
    private const int Width = 640, Height = 480;

    /// <summary>Replaces the picture by four quadrants: red, green (top), blue, grey 200 (bottom), opaque.</summary>
    private sealed class Quadrants : Effect
    {
        private readonly EffectShader _shader = null!;

        public Quadrants() => _shader = CreateShader("""
            vec4 effect(vec2 uv)
            {
                vec2 at = topDown(uv);
                if (at.y < 0.5) return at.x < 0.5 ? vec4(1.0, 0.0, 0.0, 1.0) : vec4(0.0, 1.0, 0.0, 1.0);
                return at.x < 0.5 ? vec4(0.0, 0.0, 1.0, 1.0) : vec4(vec3(200.0 / 255.0), 1.0);
            }
            """);

        protected override void Apply(EffectPass pass) => pass.Draw(_shader);
    }

    private static string WriteFile(string text)
    {
        var path = Path.Combine(Path.GetTempPath(), $"bolt-custom-effect-{Guid.NewGuid():N}.glsl");
        File.WriteAllText(path, text);
        return path;
    }

    private static CustomEffect Load(string text)
    {
        var path = WriteFile(text);
        try
        {
            var effect = CustomEffect.Load(path, out var error);
            Assert.True(effect is not null, error);
            return effect!;
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>The quadrants, then <paramref name="effect"/>, rendered into a target; the pixels, top row first.</summary>
    private Color[] Render(Effect? effect)
    {
        using var w = new World();
        w.SetDefaultViewport(0, 0, Width, Height);
        var cam = w.CreateCamera();
        using var seed = new Quadrants();
        cam.Effects.Add(seed);
        if (effect is not null) cam.Effects.Add(effect);
        using var rt = RenderTarget.Create(Width, Height, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        w.Render(f);
        var pixels = new Color[Width * Height];
        f.ReadPixels(0, 0, Width, Height, pixels);
        return pixels;
    }

    private static Color At(Color[] p, int x, int y) => p[y * Width + x];

    private static void Near(Color expected, Color actual, int tolerance = 2)
    {
        Assert.True(
            Math.Abs(expected.R - actual.R) <= tolerance && Math.Abs(expected.G - actual.G) <= tolerance &&
            Math.Abs(expected.B - actual.B) <= tolerance,
            $"expected about {expected}, got {actual}");
    }

    [Fact]
    public void A_greyscale_file_turns_each_quadrant_into_its_grey() => GpuThread.Run(() =>
    {
        using var grey = Load("""
            // greyscale: the picture's brightness in every channel
            vec4 effect(vec2 uv)
            {
                vec4 c = picture(uv);
                float g = dot(c.rgb, vec3(0.299, 0.587, 0.114));
                return vec4(vec3(g), 1.0);
            }
            """);
        var p = Render(grey);
        static Color G(double v) { var b = (byte)Math.Round(v * 255); return new Color(b, b, b); }
        Near(G(0.299), At(p, 160, 120));
        Near(G(0.587), At(p, 480, 120));
        Near(G(0.114), At(p, 160, 360));
        Near(new Color(200, 200, 200), At(p, 480, 360));
        Assert.All(new[] { At(p, 0, 0), At(p, 639, 479) }, c => Assert.Equal(255, c.A));
    });

    [Fact]
    public void Each_kind_of_parameter_changes_the_picture_as_computed() => GpuThread.Run(() =>
    {
        using var effect = Load("""
            uniform float uF;
            uniform vec2 uV2;
            uniform vec3 uV3;
            uniform vec4 uV4;
            uniform vec3 uC;
            vec4 effect(vec2 uv)
            {
                vec2 at = topDown(uv);
                if (at.x < 0.2) return vec4(vec3(uF), 1.0);
                if (at.x < 0.4) return vec4(uV2, 0.0, 1.0);
                if (at.x < 0.6) return vec4(uV3, 1.0);
                if (at.x < 0.8) return vec4(uV4.rgb * uV4.a, 1.0);
                return vec4(uC, 1.0);
            }
            """);
        Assert.True(effect.SetFloat("uF", 0.5f));
        Assert.True(effect.SetVector("uV2", new Vector4(0.25f, 0.75f, 9, 9), 2));
        Assert.True(effect.SetVector("uV3", new Vector4(1, 0.5f, 0, 9), 3));
        Assert.True(effect.SetVector("uV4", new Vector4(1, 0.5f, 0.25f, 0.5f), 4));
        Assert.True(effect.SetColor("uC", new Color(255, 128, 0)));
        var p = Render(effect);
        Near(new Color(128, 128, 128), At(p, 64, 240));
        Near(new Color(64, 191, 0), At(p, 192, 240));
        Near(new Color(255, 128, 0), At(p, 320, 240));
        Near(new Color(128, 64, 32), At(p, 448, 240));
        Near(new Color(255, 128, 0), At(p, 576, 240));
    });

    [Fact]
    public void A_wrong_kind_or_an_unknown_name_returns_false_and_changes_nothing() => GpuThread.Run(() =>
    {
        using var effect = Load("""
            uniform float uF;
            uniform vec3 uV;
            uniform sampler2D uT;
            vec4 effect(vec2 uv) { return vec4(vec3(uF) + uV, 1.0) * texture(uT, topDown(uv)); }
            """);
        effect.SetFloat("uF", 0.25f);
        effect.SetVector("uV", new Vector4(0.25f, 0, 0, 0), 3);
        var before = Render(effect);
        var texture = WorldTexture.Create(2, 2);
        Assert.False(effect.SetFloat("uV", 1));
        Assert.False(effect.SetFloat("uT", 1));
        Assert.False(effect.SetFloat("nothing", 1));
        Assert.False(effect.SetVector("uF", Vector4.One, 2));
        Assert.False(effect.SetVector("uV", Vector4.One, 4));
        Assert.False(effect.SetColor("uF", Color.Red));
        Assert.False(effect.SetTexture("uV", texture));
        Assert.False(effect.SetFloat("uF", float.NaN));
        Assert.Equal(before, Render(effect));
        Near(new Color(128, 64, 64), At(before, 100, 100));
        texture.Free();
    });

    [Fact]
    public void A_texture_parameter_reads_its_pixels_and_white_once_freed_or_never_set() => GpuThread.Run(() =>
    {
        using var effect = Load("""
            uniform sampler2D uOverlay;
            vec4 effect(vec2 uv) { return texture(uOverlay, topDown(uv)); }
            """);
        var white = Render(effect);   // nothing set: white
        Near(Color.White, At(white, 100, 100));
        Near(Color.White, At(white, 500, 400));

        var texture = WorldTexture.Create(2, 2, TextureFlags.ClampU | TextureFlags.ClampV);
        texture.SetPixels(0, [new Color(10, 20, 30), new Color(40, 50, 60), new Color(70, 80, 90), new Color(100, 110, 120)]);
        Assert.True(effect.SetTexture("uOverlay", texture));
        var p = Render(effect);
        // a full-picture overlay at topDown(uv): its top-left pixel over the top-left quarter, and so on
        Near(new Color(10, 20, 30), At(p, 160, 120));
        Near(new Color(40, 50, 60), At(p, 480, 120));
        Near(new Color(70, 80, 90), At(p, 160, 360));
        Near(new Color(100, 110, 120), At(p, 480, 360));

        texture.Free();
        Assert.Equal(white, Render(effect));
    });

    [Fact]
    public void A_tiling_texture_repeats_one_texel_per_pixel_from_the_top_left_corner() => GpuThread.Run(() =>
    {
        using var effect = Load("""
            uniform sampler2D uNoise;
            vec4 effect(vec2 uv)
            {
                vec2 tile = topDown(uv) * uPictureSize / vec2(textureSize(uNoise, 0));
                return texture(uNoise, tile);
            }
            """);
        var noise = new Color[4 * 4];
        var random = new Random(3);
        for (var i = 0; i < noise.Length; i++) noise[i] = new Color((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256));
        var texture = WorldTexture.Create(4, 4);
        texture.SetPixels(0, noise);
        effect.SetTexture("uNoise", texture);
        var p = Render(effect);
        foreach (var (x, y) in new[] { (0, 0), (1, 0), (3, 2), (5, 7), (322, 101), (639, 479) })
            Near(noise[(y % 4) * 4 + x % 4], At(p, x, y));
        texture.Free();
    });

    [Fact]
    public void A_syntax_error_is_not_loaded_and_the_error_has_the_drivers_message_and_the_files_line() => GpuThread.Run(() =>
    {
        var path = WriteFile("// line 1\nuniform float uF;\nvec4 effect(vec2 uv)\n{\n    return vec4(uF) +;\n}\n");
        try
        {
            Assert.Null(CustomEffect.Load(path, out var error));
            output.WriteLine(error);
            Assert.Contains("does not compile", error, StringComparison.Ordinal);
            Assert.Contains(path, error, StringComparison.Ordinal);
            Assert.Matches(new Regex(@"\b0?[(:]5[():]"), error);   // NVIDIA "0(5)", Mesa/AMD/Intel "0:5:", Mesa on Linux "0:5(19):"
        }
        finally
        {
            File.Delete(path);
        }
    });

    [Fact]
    public void Sixty_four_uniforms_load_and_a_long_driver_log_is_cut() => GpuThread.Run(() =>
    {
        var text = new StringBuilder();
        for (var i = 0; i < 64; i++) text.Append($"uniform vec4 u{i};\n");
        text.Append("vec4 effect(vec2 uv)\n{\n    vec4 s = picture(uv);\n");
        for (var i = 0; i < 64; i++) text.Append($"    s += u{i};\n");
        text.Append("    return s;\n}\n");
        using (var many = CustomEffect.FromSource(text.ToString(), out var error))
        {
            Assert.True(many is not null, error);
            Assert.True(many!.SetVector("u63", new Vector4(0.5f, 0, 0, 0), 4));
            Render(many);
        }

        // 60 type errors: the driver reports many lines; the error keeps the first 20
        var wrong = new StringBuilder();
        for (var i = 0; i < 60; i++) wrong.Append($"float a{i} = vec3(1.0);\n");
        wrong.Append("vec4 effect(vec2 uv) { return picture(uv); }\n");
        Assert.Null(CustomEffect.FromSource(wrong.ToString(), out var log));
        output.WriteLine(log);
        Assert.Contains("does not compile", log, StringComparison.Ordinal);
        Assert.True(log!.Split('\n').Length <= 25, "the driver's log is cut to its first lines");
    });

    [Fact]
    public void Two_nested_loops_of_128_run() => GpuThread.Run(() =>
    {
        using var effect = Load("""
            vec4 effect(vec2 uv)
            {
                float s = 0.0;
                for (int i = 0; i < 128; i++)
                {
                    for (int j = 0; j < 128; j++) { s += 1.0; }
                }
                return vec4(vec3(s / 16384.0), 1.0);
            }
            """);
        var p = Render(effect);
        Assert.Equal(new Color(255, 255, 255), At(p, 320, 240) with { A = 255 });
    });

    /// <summary>The worst texts the compile-time caps still accept, one per cause: statements the driver unrolls
    /// (16384 runs around 6 statements: 98306 unrolled), lookups written out (500 in straight code), and lookups
    /// written inside a loop (500 written, 8 runs: 4000 reads).</summary>
    public static TheoryData<string> WorstForTheCompiler => new() { "unrolled", "reads written", "reads written in a loop" };

    [Theory]
    [MemberData(nameof(WorstForTheCompiler))]
    public void The_worst_texts_for_the_compiler_compile_and_draw(string name) => GpuThread.Run(() =>
    {
        // a name new on every run: the driver's shader cache must not answer for the compiler
        var text = new StringBuilder($"uniform float uRun{Guid.NewGuid():N};\nvec4 effect(vec2 uv)\n{{\n    float x = 0.0;\n    vec4 c = vec4(0.0);\n");
        // work the compiler cannot fold away: each read at its own place, each unrolled statement depending on the
        // counters and on the one before; the result is kept alive and still white (step(-1, x) is 1 for x >= 0)
        string Reads(int statement, string shift) =>
            "    c += " + string.Join(" + ", Enumerable.Range(statement * 50, 50).Select(k => $"picture(uv + vec2(0.0005 * {k}.0{shift}, 0.0))")) + ";\n";
        switch (name)
        {
            case "unrolled":
                for (var i = 0; i < 14; i++) text.Append($"    for (int i{i} = 0; i{i} < 2; i{i}++) ");
                text.Append("{\n");
                for (var s = 0; s < 6; s++) text.Append($"        x = fract(sin(x * 12.9898 + float(i{s} + i{13 - s}) + {s}.5) * 43758.5453);\n");
                text.Append("    }\n    return vec4(vec3(step(-1.0, x)), 1.0);\n}\n");
                break;
            case "reads written":
                for (var s = 0; s < 10; s++) text.Append(Reads(s, ""));
                text.Append("    return vec4(vec3(step(-1.0, c.r)), 1.0);\n}\n");
                break;
            default:
                text.Append("    for (int i = 0; i < 8; i++)\n    {\n");
                for (var s = 0; s < 10; s++) text.Append(Reads(s, " + 0.01 * float(i)"));
                text.Append("    }\n    return vec4(vec3(step(-1.0, c.r)), 1.0);\n}\n");
                break;
        }
        var clock = System.Diagnostics.Stopwatch.StartNew();
        using var effect = CustomEffect.FromSource(text.ToString(), out var error);
        Assert.True(effect is not null, error);
        using var w = new World();
        w.SetDefaultViewport(0, 0, 4, 4);
        w.CreateCamera().Effects.Add(effect!);
        using var rt = RenderTarget.Create(4, 4, depth: true);
        var pixels = new Color[16];
        using (var f = fixture.Window.BeginFrame(Color.Black))
        {
            f.SetTarget(rt);
            w.Render(f);
            f.ReadPixels(0, 0, 4, 4, pixels);
        }
        output.WriteLine($"{name}: compiled and drawn in {clock.ElapsedMilliseconds} ms");
        Assert.All(pixels, p => Assert.Equal(new Color(255, 255, 255), p with { A = 255 }));
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(30), $"{name}: {clock.ElapsedMilliseconds} ms");
    });

    [Fact]
    public void The_deepest_text_the_checker_accepts_compiles_and_draws() => GpuThread.Run(() =>
    {
        // 16 loops nested (14 of 2 runs, 2 of 1: 16384 runs in all, the limit) and brackets 64 deep at the innermost
        // statement (the function's brace, 16 loop braces and 47 round brackets)
        var text = new StringBuilder("vec4 effect(vec2 uv)\n{\n    float s = 0.0;\n");
        for (var i = 0; i < 16; i++) text.Append($"    for (int i{i} = 0; i{i} < {(i < 14 ? 2 : 1)}; i{i}++) {{\n");
        text.Append("    s += ").Append('(', 47).Append("1.0").Append(')', 47).Append(";\n");
        text.Append('}', 16).Append("\n    return vec4(vec3(s / 16384.0), 1.0);\n}\n");
        Assert.NotNull(CustomEffectSource.Check(text.ToString(), out _));
        Assert.Null(CustomEffectSource.Check(text.ToString().Replace("(1.0)", "((1.0))", StringComparison.Ordinal), out var deeper));
        Assert.Contains("64", deeper, StringComparison.Ordinal);

        var clock = System.Diagnostics.Stopwatch.StartNew();
        using var effect = CustomEffect.FromSource(text.ToString(), out var error);
        Assert.True(effect is not null, error);
        using var w = new World();
        w.SetDefaultViewport(0, 0, 4, 4);
        var cam = w.CreateCamera();
        cam.Effects.Add(effect!);
        using var rt = RenderTarget.Create(4, 4, depth: true);
        var pixels = new Color[16];
        using (var f = fixture.Window.BeginFrame(Color.Black))
        {
            f.SetTarget(rt);
            w.Render(f);
            f.ReadPixels(0, 0, 4, 4, pixels);
        }
        output.WriteLine($"compiled and drawn in {clock.ElapsedMilliseconds} ms");
        Assert.All(pixels, p => Assert.Equal(new Color(255, 255, 255), p with { A = 255 }));
    });
}
