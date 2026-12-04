using System.Numerics;
using System.Text;
using Bolt.Graphics.Gpu;
using Bolt.Scene;

namespace Bolt.Tests.Scene.Effects;

/// <summary>
/// The user's own camera effects without a GPU: every file and text that is refused (Review Focus 4), one test per
/// case, with the words of its error; the loop rule as a table of loops that are accepted and refused; which textures
/// the text declares and the units they get; the kinds of parameters the setters accept; values that survive a rebuilt
/// program; a texture parameter freed later. What the effects do to pictures, and the driver's own refusals, are tested
/// on the GPU (<c>CustomEffectSmokeTests</c>).
/// </summary>
[Collection("GraphicsDevice")]
public sealed class CustomEffectTests : IDisposable
{
    const string Grey = """
        vec4 effect(vec2 uv)
        {
            vec4 c = picture(uv);
            float g = dot(c.rgb, vec3(0.299, 0.587, 0.114));
            return vec4(vec3(g), c.a);
        }
        """;

    readonly string _folder = Path.Combine(Path.GetTempPath(), "bolt-custom-effect-" + Guid.NewGuid().ToString("N"));

    public CustomEffectTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try { Directory.Delete(_folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    string File(string name, byte[] bytes)
    {
        var path = Path.Combine(_folder, name);
        System.IO.File.WriteAllBytes(path, bytes);
        return path;
    }

    string File(string name, string text) => File(name, Encoding.UTF8.GetBytes(text));

    static (World World, CameraEntity Camera) Scene()
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, 64, 64);
        var cam = w.CreateCamera();
        return (w, cam);
    }

    static List<DrawCall> Passes(FakeGpuDevice fake, int from = 0) =>
        fake.DrawCalls.Skip(from).Where(d => fake.ShaderSources[d.Shader.Id].Vertex == ShaderPrelude.FullScreenVertex).ToList();

    /// <summary>Refused by <see cref="CustomEffect.FromSource"/> with a device present: null, an error holding every
    /// one of <paramref name="words"/>, and nothing compiled.</summary>
    static string Refused(string source, params string[] words)
    {
        using var scope = new DeviceScope(out var fake);
        var effect = CustomEffect.FromSource(source, out var error);
        Assert.Null(effect);
        Assert.NotNull(error);
        foreach (var word in words) Assert.Contains(word, error, StringComparison.Ordinal);
        Assert.DoesNotContain("CreateShader", fake.Calls);
        return error!;
    }

    static void AssertWhite(FakeGpuDevice fake, GpuHandle texture)
    {
        var rgba = new byte[4];
        fake.ReadTexturePixels(texture, 0, 0, 1, 1, rgba);
        Assert.Equal(new byte[] { 255, 255, 255, 255 }, rgba);
    }

    static CustomEffect Loaded(string source)
    {
        var effect = CustomEffect.FromSource(source, out var error);
        Assert.True(effect is not null, error);
        Assert.Null(error);
        return effect!;
    }

    // ---------------------------------------------------------------- files

    [Fact]
    public void A_good_file_loads_and_draws_one_pass()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        using var effect = CustomEffect.Load(File("grey.glsl", Grey), out var error);
        Assert.Null(error);
        Assert.NotNull(effect);
        cam.Effects.Add(effect!);
        w.Render(tf.Frame);
        var pass = Assert.Single(Passes(fake));
        Assert.Contains("float g = dot(c.rgb", fake.ShaderSources[pass.Shader.Id].Fragment, StringComparison.Ordinal);
        w.Dispose();
    }

    [Fact]
    public void A_missing_file_is_not_loaded()
    {
        var path = Path.Combine(_folder, "nothing.glsl");
        Assert.Null(CustomEffect.Load(path, out var error));
        Assert.Contains("was not found", error, StringComparison.Ordinal);
        Assert.Contains(path, error, StringComparison.Ordinal);
    }

    [Fact]
    public void No_file_name_and_a_folder_are_not_loaded()
    {
        Assert.Null(CustomEffect.Load("", out var error));
        Assert.Contains("No camera effect file", error, StringComparison.Ordinal);
        Assert.Null(CustomEffect.Load(null!, out error));
        Assert.NotNull(error);
        Assert.Null(CustomEffect.Load(_folder, out error));
        Assert.Contains("was not found", error, StringComparison.Ordinal);
        Assert.Null(CustomEffect.Load("bad\0name.glsl", out error));
        Assert.NotNull(error);
    }

    [Fact]
    public void An_unreadable_file_is_not_loaded()
    {
        var path = File("locked.glsl", Grey);
        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Null(CustomEffect.Load(path, out var error));
            Assert.Contains("could not be read", error, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void A_file_larger_than_256_KB_is_not_loaded_and_one_of_exactly_256_KB_is()
    {
        using var scope = new DeviceScope(out var fake);
        var exact = Grey + new string(' ', CustomEffect.MaxFileSize - Encoding.UTF8.GetByteCount(Grey));
        using (var effect = CustomEffect.Load(File("exact.glsl", exact), out var error))
            Assert.True(effect is not null, error);

        Assert.Null(CustomEffect.Load(File("over.glsl", exact + " "), out var over));
        Assert.Contains("262145 bytes", over, StringComparison.Ordinal);
        Assert.Contains("at most 262144 bytes (256 KB)", over, StringComparison.Ordinal);
        Assert.Null(CustomEffect.FromSource(exact + " ", out over));
        Assert.Contains("256 KB", over, StringComparison.Ordinal);
    }

    [Fact]
    public void A_50_MB_file_is_refused_from_its_length_without_reading_it()
    {
        var path = Path.Combine(_folder, "huge.glsl");
        using (var stream = new FileStream(path, FileMode.Create)) stream.SetLength(50L * 1024 * 1024);
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Null(CustomEffect.Load(path, out var error));
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 1024 * 1024, "the file was read");
        Assert.Contains("52428800 bytes", error, StringComparison.Ordinal);
    }

    [Fact]
    public void Bytes_that_are_not_UTF8_are_not_loaded()
    {
        var bytes = new byte[4096];
        new Random(5).NextBytes(bytes);
        bytes[0] = 0xC3; bytes[1] = 0x28;   // an invalid two-byte sequence, whatever the rest
        Assert.Null(CustomEffect.Load(File("rubbish.bin", bytes), out var error));
        Assert.Contains("not text", error, StringComparison.Ordinal);
        Assert.Contains("UTF-8", error, StringComparison.Ordinal);
    }

    [Fact]
    public void Valid_UTF8_holding_control_characters_is_not_loaded()
    {
        var error = Refused("vec4 effect(vec2 uv)\n{ return picture(uv); }\0\0\0", "Line 2", "control character 0x00", "not text");
        Assert.Null(CustomEffect.Load(File("nul.glsl", "vec4 effect(vec2 uv) {\u0001 return picture(uv); }"), out error));
        Assert.Contains("0x01", error, StringComparison.Ordinal);
    }

    [Fact]
    public void An_empty_file_is_not_loaded()
    {
        Assert.Null(CustomEffect.Load(File("empty.glsl", []), out var error));
        Assert.Contains("is empty", error, StringComparison.Ordinal);
        Refused("  \r\n\t \n", "is empty");
        Assert.Null(CustomEffect.FromSource(null!, out error));
        Assert.NotNull(error);
    }

    [Fact]
    public void A_byte_order_mark_and_text_beyond_ASCII_in_comments_are_accepted()
    {
        using var scope = new DeviceScope(out var fake);
        using var effect = CustomEffect.Load(File("bom.glsl", "﻿// Graustufen – für Effekte ✓\n/* ünïcödé */\n" + Grey), out var error);
        Assert.True(effect is not null, error);
        // the driver gets the comments as spaces, so it never sees anything but ASCII
        Assert.All(fake.FragmentSources.Last(), c => Assert.True(c < 128));
    }

    [Fact]
    public void Text_beyond_ASCII_outside_comments_is_refused() =>
        Refused("vec4 effect(vec2 uv)\n{\n  float é = 1.0; return picture(uv); }", "Line 3", "'é'", "only in comments");

    [Fact]
    public void An_unclosed_comment_is_refused() =>
        Refused(Grey + "\n/* not closed", "Line 7", "not closed");

    [Fact]
    public void A_backslash_is_refused() =>
        Refused("vec4 effect(vec2 uv) { return pic\\\nture(uv); }", "Line 1", "backslash");

    // ---------------------------------------------------------------- what the engine supplies

    [Fact]
    public void A_version_line_is_refused() =>
        Refused("#version 330 core\n" + Grey, "Line 1", "#version", "engine supplies");

    [Fact]
    public void An_extension_line_is_refused() =>
        Refused("  #  extension GL_ARB_gpu_shader5 : enable\n" + Grey, "Line 1", "#extension");

    [Fact]
    public void A_text_without_an_effect_function_is_refused()
    {
        Refused("// only a comment\nuniform float uF;\nvec4 notEffect(vec2 uv) { return picture(uv); }", "vec4 effect(vec2 uv)");
        Refused("vec4 effect(vec2 uv);", "vec4 effect(vec2 uv)");   // a prototype is not a definition
    }

    [Fact]
    public void A_main_function_is_refused() =>
        Refused(Grey + "\nvoid main() { }", "Line 7", "main", "engine supplies");

    [Theory]
    [InlineData("uTexture0")]
    [InlineData("uTexture1")]
    public void The_chains_own_picture_and_depth_textures_are_refused(string name) =>
        Refused($"vec4 effect(vec2 uv)\n{{\n    return texture({name}, uv);\n}}", "Line 3", name, "picture(uv)", "sceneDepth(uv)");

    [Fact]
    public void Out_and_inout_parameters_are_refused()
    {
        Refused("void f(inout int k) { k = 0; }\n" + Grey, "Line 1", "inout");
        Refused("void f(out float k) { k = 0.0; }\n" + Grey, "Line 1", "out");
    }

    [Theory]
    [InlineData("vec2 clamp(vec2 v, vec2 a, vec2 b) { return v; }")]
    [InlineData("vec4 mix(vec4 a, vec4 b, float t) { return a; }")]
    [InlineData("vec4 texture(sampler2D s, vec2 uv) { return vec4(1.0); }")]
    [InlineData("vec4 textureLod(sampler2D s, vec2 uv, float l) { return vec4(1.0); }")]
    public void A_function_that_would_replace_a_built_in_one_the_engine_uses_is_refused(string function) =>
        Refused(function + "\n" + Grey, "Line 1", "would replace");

    // ---------------------------------------------------------------- #define

    [Fact]
    public void A_define_with_parameters_is_refused() =>
        Refused("#define TWICE(x) ((x) * 2.0)\n" + Grey, "Line 1", "#define", "parameters");

    [Theory]
    [InlineData("#define LOOP for", "for")]
    [InlineData("#define FOREVER while", "while")]
    [InlineData("#define ENTRY main", "main")]
    [InlineData("#define U uniform", "uniform")]
    [InlineData("#define SET 1 = 0", "=")]
    [InlineData("#define PASTE a ## b", "#")]
    [InlineData("#define C vec3(1.0, 0.5, x)", "x")]
    public void A_define_that_is_not_a_constant_is_refused(string define, string word) =>
        Refused(define + "\n" + Grey, "Line 1", "#define", "constant", word);

    [Theory]
    [InlineData("uKeepAlpha")]
    [InlineData("texture")]
    [InlineData("picture")]
    [InlineData("uTexture2")]
    [InlineData("effect")]
    public void A_define_of_a_name_the_engine_uses_is_refused(string name) =>
        Refused($"#define {name} 1.0\n" + Grey, "Line 1", name, "engine");

    [Fact]
    public void Defines_of_constants_and_other_directives_are_accepted()
    {
        using var scope = new DeviceScope(out _);
        using var effect = Loaded("""
            #define PI 3.14159
            #define TAU (2.0 * PI)
            #define TINT vec3(1.0, 0.5, 1e-2)
            #define STEPS 8
            #ifdef STEPS
            #pragma optimize(on)
            #endif
            #undef STEPS
            vec4 effect(vec2 uv) { return picture(uv) * vec4(TINT * TAU, 1.0); }
            """);
    }

    // ---------------------------------------------------------------- loops

    [Fact]
    public void A_while_loop_is_refused() =>
        Refused("vec4 effect(vec2 uv)\n{\n    while (true) { }\n    return picture(uv);\n}", "Line 3", "while");

    [Fact]
    public void A_do_loop_is_refused() =>
        Refused("vec4 effect(vec2 uv)\n{\n    do { } while (false);\n    return picture(uv);\n}", "Line 3", "do");

    public static TheoryData<string> AcceptedLoops => new()
    {
        "for (int i = 0; i < 256; i++) { s += 1.0; }",
        "for (int i = 0; i <= 16; ++i) { s += 1.0; }",
        "for (int i = 4; i < 8; i += 2) { s += float(i); }",
        "for (highp int i = 0; i < 10; i++) s += picture(uv + vec2(float(i))).r;",
        "for (int i = 0; i < STEPS; i++) { s += 1.0; }",
        "for (int i = START; i < 200; i += STEP) { s += 1.0; }",
        "for (int i = 0; i < 256; i++) { for (int j = 0; j < 256; j++) { s += float(i + j); } }",
        "for (int i = 0; i < 16; i++) for (int j = 0; j < 16; j++) s += 1.0;",
        "for (int i = 0; i < 16; i++) { if (s > 3.0) break; if (i == 2) continue; s += float(i == 3); }",
        "for (int i = 0; i < 256; i++) { s += helper(s); }",
        "for (int i = 0; i < 3; i++) { int j = i; j = 5; s += float(j); }",
    };

    public static TheoryData<string, string> RefusedLoops => new()
    {
        { "for (int i = 0; i < 257; i++) { }", "257" },
        { "for (int i = 0; i < 1000; i++) { }", "1000" },
        { "for (int i = 0; i < n; i++) { }", "n" },
        { "for (int i = 0; i < BIG; i++) { }", "BIG" },
        { "for (int i = 0; i < TWICE; i++) { }", "TWICE" },
        { "for (int i = 0; i < GONE; i++) { }", "GONE" },
        { "for (int i = 0; i < 0x10; i++) { }", "0x10" },
        { "for (int i = 0; i < 16u; i++) { }", "16u" },
        { "for (float x = 0.0; x < 1.0; x += 0.1) { }", "int" },
        { "for (uint i = 0u; i < 16u; i++) { }", "int" },
        { "for (int i = 16; i > 0; i--) { }", "i < " },
        { "for (int i = 0; i < 16; i--) { }", "i++" },
        { "for (int i = 0; i < 16; i += 0) { }", "at least 1" },
        { "for (int i = 0; i < 16; i -= 1) { }", "i++" },
        { "for (int i = 0; i < 16; i *= 2) { }", "i++" },
        { "for (int i = 0; i < 16; ) { }", "i++" },
        { "for (;;) { }", "int" },
        { "for (int i = 0; ; i++) { }", "i < " },
        { "for (int i = 0, j = 0; i < 16; i++) { }", "int" },
        { "for (int i = 0; j < 16; i++) { }", "i < " },
        { "for (int i = 0; i < 16; j++) { }", "i++" },
        { "for (int i = 0; i < 16; i++) { i = 0; }", "changes i" },
        { "for (int i = 0; i < 16; i++) { i--; }", "changes i" },
        { "for (int i = 0; i < 16; i++) { --i; }", "changes i" },
        { "for (int i = 0; i < 16; i++) { i -= 1; }", "changes i" },
        { "for (int i = 0; i < 16; i++) { for (int i = 0; i < 2; i++) { } }", "changes i" },
        { "for (int i = 0; i < 16; i++) if (s > 1.0) s = 0.0; else s += 1.0;", "braces" },
        { "for (int i = 0; i < 16; i++ { }", "not closed" },
        { "for (int i = 0; i < 256; i++) { for (int j = 0; j < 256; j++) { for (int k = 0; k < 2; k++) { } } }", "65536" },
        { "for (int i = 0; i < 256; i++) { for (int j = 0; j < 256; j++) { s += helper(s); } }", "65536" },
        { "for (int i = 0; i < 256; i++) { s += heavy(s) + heavy(s); }", "65536" },
    };

    const string LoopPrelude = """
        #define STEPS 16
        #define START 3
        #define STEP 5
        #define BIG 300
        #define TWICE 8
        #define TWICE 9
        #define GONE 4
        #undef GONE
        float helper(float s) { for (int k = 0; k < 2; k++) { s += 1.0; } return s; }
        float heavy(float s) { for (int k = 0; k < 256; k++) { s += 1.0; } return s; }
        """;

    static string InEffect(string loop) =>
        LoopPrelude + "\nvec4 effect(vec2 uv)\n{\n    float s = 0.0;\n    int n = 4;\n    " + loop + "\n    return picture(uv) * s;\n}\n";

    [Theory]
    [MemberData(nameof(AcceptedLoops))]
    public void Loops_proven_to_end_are_accepted(string loop)
    {
        using var scope = new DeviceScope(out _);
        using var effect = Loaded(InEffect(loop));
    }

    [Theory]
    [MemberData(nameof(RefusedLoops))]
    public void Loops_not_proven_to_end_are_refused_with_their_line(string loop, string word)
    {
        var lines = LoopPrelude.Split('\n').Length + 5;   // the loop is on this line of InEffect's text
        var error = Refused(InEffect(loop), $"Line {lines}");
        var reason = error.Split(". Write for")[0];   // not the hint that follows, which shows a good loop
        Assert.Contains(word, reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Calls_that_double_at_each_level_are_counted_as_loops_are()
    {
        var text = new StringBuilder("float f0(float s) { return s + 1.0; }\n");
        for (var i = 1; i <= 20; i++) text.Append($"float f{i}(float s) {{ return f{i - 1}(s) + f{i - 1}(s); }}\n");
        text.Append("vec4 effect(vec2 uv) { return picture(uv) * f20(1.0); }\n");
        Refused(text.ToString(), "65536");
    }

    [Fact]
    public void Loops_nested_more_than_16_deep_are_refused()
    {
        var text = new StringBuilder("vec4 effect(vec2 uv)\n{\n float s = 0.0;\n");
        for (var i = 0; i < 17; i++) text.Append($"for (int i{i} = 0; i{i} < 1; i{i}++) {{\n");
        text.Append(new string('}', 17)).Append("\nreturn picture(uv) * s;\n}\n");
        Refused(text.ToString(), "16");
    }

    [Fact]
    public void A_loop_in_a_function_effect_does_not_call_is_checked_too() =>
        Refused("void unused() { for (int i = 0; i < 1000; i++) { } }\n" + Grey, "Line 1", "1000");

    [Fact]
    public void Random_text_never_throws()
    {
        using var scope = new DeviceScope(out _);
        const string alphabet = "forwhiledo(){};=<+-*/#\n uniform sampler2D vec4 effect uv int i 0 256 [] , . \\ main define out";
        var parts = alphabet.Split(' ');
        var random = new Random(11);
        for (var n = 0; n < 3000; n++)
        {
            var text = new StringBuilder();
            var count = random.Next(1, 60);
            for (var k = 0; k < count; k++)
            {
                text.Append(random.Next(3) == 0 ? alphabet[random.Next(alphabet.Length)].ToString() : parts[random.Next(parts.Length)]);
                if (random.Next(4) == 0) text.Append(' ');
            }
            var effect = CustomEffect.FromSource(text.ToString(), out var error);
            Assert.True(effect is null == error is not null);
            effect?.Dispose();
        }
    }

    // ---------------------------------------------------------------- uniforms and textures

    [Theory]
    [InlineData("uniform samplerCube uSky;", "samplerCube")]
    [InlineData("uniform sampler3D uVolume;", "sampler3D")]
    [InlineData("uniform int uCount;", "int")]
    [InlineData("uniform mat4 uMatrix;", "mat4")]
    [InlineData("uniform float uWeights[4];", "uWeights")]
    [InlineData("uniform sampler2D uMany[2];", "uMany")]
    [InlineData("struct S { sampler2D t; };\nuniform S uS;", "S")]
    [InlineData("uniform Block { vec4 v; };", "Block")]
    public void Uniforms_that_are_not_parameters_are_refused(string declaration, string word) =>
        Refused(declaration + "\n" + Grey, "uniform", word, "float, vec2, vec3, vec4 or sampler2D");

    [Fact]
    public void Seven_textures_are_refused()
    {
        var declarations = string.Concat(Enumerable.Range(0, 7).Select(i => $"uniform sampler2D uT{i};\n"));
        Refused(declarations + Grey, "7 textures", "at most 6");
    }

    [Fact]
    public void Textures_get_units_2_to_7_in_order_of_declaration_and_unset_ones_read_white()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        using var effect = Loaded("""
            uniform sampler2D uNoise;            // unit 2
            uniform float uMix;
            uniform lowp sampler2D uOverlay, uMask;   // units 3 and 4
            // uniform sampler2D uCommented;
            vec4 effect(vec2 uv) { return picture(uv) * texture(uNoise, uv) * texture(uOverlay, uv) * texture(uMask, uv) * uMix; }
            """);
        var noise = WorldTexture.Create(8, 8);
        Assert.True(effect.SetTexture("uOverlay", noise));
        cam.Effects.Add(effect);
        var whites = fake.Calls.Count(c => c == "CreateTexture 1x1 Nearest Clamp");
        w.Render(tf.Frame);

        var pass = Assert.Single(Passes(fake));
        Assert.Equal([2f], fake.Uniforms[(pass.Shader.Id, "uNoise")]);
        Assert.Equal([3f], fake.Uniforms[(pass.Shader.Id, "uOverlay")]);
        Assert.Equal([4f], fake.Uniforms[(pass.Shader.Id, "uMask")]);
        Assert.False(fake.Uniforms.ContainsKey((pass.Shader.Id, "uCommented")));
        Assert.Equal(5, pass.TextureCount);
        Assert.Equal(noise.GetFrame()!.Handle.Id, pass.Textures[3].Id);
        // unset textures are one 1x1 white texture
        Assert.Equal(pass.Textures[2].Id, pass.Textures[4].Id);
        Assert.NotEqual(noise.GetFrame()!.Handle.Id, pass.Textures[2].Id);
        Assert.Equal(whites + 1, fake.Calls.Count(c => c == "CreateTexture 1x1 Nearest Clamp"));
        AssertWhite(fake, pass.Textures[2]);
        noise.Free();
        w.Dispose();
    }

    [Fact]
    public void Each_setter_accepts_only_parameters_of_its_kind()
    {
        using var scope = new DeviceScope(out _);
        using var effect = Loaded("""
            uniform float uF;
            uniform vec2 uV2;
            uniform vec3 uV3;
            uniform vec4 uV4 = vec4(1.0);
            uniform sampler2D uT;
            const float uLocal = 1.0;
            vec4 effect(vec2 uv) { return picture(uv) * uF * vec4(uV2, uV3.x, uV4.x) * texture(uT, uv) * uLocal; }
            """);
        var texture = WorldTexture.Create(4, 4);

        Assert.True(effect.SetFloat("uF", 1));
        Assert.True(effect.SetVector("uV2", Vector4.One, 2));
        Assert.True(effect.SetVector("uV3", Vector4.One, 3));
        Assert.True(effect.SetVector("uV4", Vector4.One, 4));
        Assert.True(effect.SetColor("uV3", Color.Red));
        Assert.True(effect.SetColor("uV4", Color.Red));
        Assert.True(effect.SetTexture("uT", texture));
        Assert.True(effect.SetTexture("uT", null));

        Assert.False(effect.SetFloat("uV2", 1));
        Assert.False(effect.SetFloat("uT", 1));
        Assert.False(effect.SetFloat("uLocal", 1));
        Assert.False(effect.SetFloat("unknown", 1));
        Assert.False(effect.SetFloat("uf", 1));   // names are exact
        Assert.False(effect.SetFloat(null!, 1));
        Assert.False(effect.SetVector("uV2", Vector4.One, 3));
        Assert.False(effect.SetVector("uV4", Vector4.One, 2));
        Assert.False(effect.SetVector("uF", Vector4.One, 1));
        Assert.False(effect.SetVector("uV3", Vector4.One, 5));
        Assert.False(effect.SetColor("uF", Color.Red));
        Assert.False(effect.SetColor("uV2", Color.Red));
        Assert.False(effect.SetColor("uT", Color.Red));
        Assert.False(effect.SetTexture("uF", texture));
        Assert.False(effect.SetTexture("unknown", texture));
        texture.Free();
    }

    [Fact]
    public void Values_reach_the_shader_and_are_sent_again_to_a_rebuilt_program()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        using var effect = Loaded("""
            uniform float uF;
            uniform vec2 uV2;
            uniform vec3 uC3;
            uniform vec4 uV4;
            vec4 effect(vec2 uv) { return picture(uv) * uF * vec4(uV2, uC3.x, uV4.x); }
            """);
        effect.SetFloat("uF", 0.5f);
        effect.SetVector("uV2", new Vector4(1, 2, 3, 4), 2);
        effect.SetColor("uC3", new Color(255, 0, 51));
        effect.SetVector("uV4", new Vector4(1, 2, 3, 4), 4);
        cam.Effects.Add(effect);

        for (var round = 0; round < 2; round++)
        {
            var from = fake.DrawCalls.Count;
            w.Render(tf.Frame);
            var id = Assert.Single(Passes(fake, from)).Shader.Id;
            Assert.Equal([0.5f], fake.Uniforms[(id, "uF")]);
            Assert.Equal([1f, 2f], fake.Uniforms[(id, "uV2")]);
            Assert.Equal([1f, 0f, 0.2f], fake.Uniforms[(id, "uC3")]);
            Assert.Equal([1f, 2f, 3f, 4f], fake.Uniforms[(id, "uV4")]);
            effect.ReleaseGraphics();   // the next round compiles a new program
        }
        Assert.Equal(2, fake.FragmentSources.Count(f => f.Contains("uniform vec3 uC3;", StringComparison.Ordinal)));
        w.Dispose();
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void NaN_and_infinite_values_are_refused_and_the_old_value_stays(float bad)
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        using var effect = Loaded("uniform float uF;\nuniform vec3 uV;\nvec4 effect(vec2 uv) { return picture(uv) * uF * uV.x; }");
        Assert.True(effect.SetFloat("uF", 2));
        Assert.True(effect.SetVector("uV", new Vector4(1, 2, 3, 99), 3));
        Assert.False(effect.SetFloat("uF", bad));
        Assert.False(effect.SetVector("uV", new Vector4(1, bad, 3, 0), 3));
        Assert.True(effect.SetVector("uV", new Vector4(4, 5, 6, bad), 3));   // only the components sent count
        cam.Effects.Add(effect);
        w.Render(tf.Frame);
        var id = Assert.Single(Passes(fake)).Shader.Id;
        Assert.Equal([2f], fake.Uniforms[(id, "uF")]);
        Assert.Equal([4f, 5f, 6f], fake.Uniforms[(id, "uV")]);
        w.Dispose();
    }

    [Fact]
    public void A_texture_freed_later_reads_as_the_white_texture()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        using var effect = Loaded("uniform sampler2D uT;\nvec4 effect(vec2 uv) { return picture(uv) * texture(uT, topDown(uv)); }");
        var texture = WorldTexture.Create(4, 4);
        var shared = texture.Share();
        Assert.True(effect.SetTexture("uT", texture));
        cam.Effects.Add(effect);
        w.Render(tf.Frame);
        Assert.Equal(texture.GetFrame()!.Handle.Id, Passes(fake)[0].Textures[2].Id);

        texture.Free();   // the handle given is freed; the texture lives on in the other holder
        var from = fake.DrawCalls.Count;
        w.Render(tf.Frame);
        var bound = Assert.Single(Passes(fake, from)).Textures[2];
        Assert.NotEqual(shared.GetFrame()!.Handle.Id, bound.Id);
        AssertWhite(fake, bound);

        Assert.False(effect.SetTexture("uT", texture));   // a freed handle cannot be given
        shared.Free();
        w.Dispose();
    }

    [Fact]
    public void A_cube_map_and_the_scene_texture_are_refused_as_parameters()
    {
        using var scope = new DeviceScope(out _);
        using var w = new World();
        using var effect = Loaded("uniform sampler2D uT;\nvec4 effect(vec2 uv) { return picture(uv) * texture(uT, uv); }");
        var cube = WorldTexture.Create(8, 8, TextureFlags.CubeMap);
        Assert.False(effect.SetTexture("uT", cube));
        Assert.False(effect.SetTexture("uT", w.SceneTexture));
        var shown = w.SceneTexture.Share();
        Assert.False(effect.SetTexture("uT", shown));
        shown.Free();
        cube.Free();
    }

    [Fact]
    public void Two_loads_of_one_file_are_independent_effects()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var (w, cam) = Scene();
        var path = File("two.glsl", "uniform float uF;\nvec4 effect(vec2 uv) { return picture(uv) * uF; }");
        using var a = CustomEffect.Load(path, out _)!;
        using var b = CustomEffect.Load(path, out _)!;
        Assert.NotSame(a, b);
        a.SetFloat("uF", 0.25f);
        b.SetFloat("uF", 0.75f);
        cam.Effects.Add(a);
        cam.Effects.Add(b);
        w.Render(tf.Frame);
        var passes = Passes(fake);
        Assert.Equal(2, passes.Count);
        Assert.Equal([0.25f], fake.Uniforms[(passes[0].Shader.Id, "uF")]);
        Assert.Equal([0.75f], fake.Uniforms[(passes[1].Shader.Id, "uF")]);
        w.Dispose();
    }

    // ---------------------------------------------------------------- compiling

    [Fact]
    public void A_text_the_driver_refuses_is_not_loaded_with_the_drivers_log()
    {
        using var scope = new DeviceScope(out var fake);
        fake.ShaderFails = _ => true;
        Assert.Null(CustomEffect.FromSource(Grey, out var error));
        Assert.Contains("does not compile", error, StringComparison.Ordinal);
        Assert.Contains("too many uniforms", error, StringComparison.Ordinal);
        Assert.Null(CustomEffect.Load(File("refused.glsl", Grey), out error));
        Assert.Contains("too many uniforms", error, StringComparison.Ordinal);
        Assert.Contains("refused.glsl", error, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_a_graphics_device_nothing_is_loaded()
    {
        GraphicsDevice.Set(null);
        Assert.Null(CustomEffect.FromSource(Grey, out var error));
        Assert.Contains("no graphics device", error, StringComparison.Ordinal);
    }

    [Fact]
    public void The_text_compiled_is_the_users_with_comments_blanked_line_for_line()
    {
        using var scope = new DeviceScope(out var fake);
        using var effect = Loaded("// first\n/* second\nthird */ uniform float uF;\n" + Grey);
        var fragment = fake.FragmentSources.Last();
        var body = fragment[(fragment.IndexOf("#line 1\n", StringComparison.Ordinal) + 8)..];
        Assert.StartsWith("        \n         \n         uniform float uF;\nvec4 effect(vec2 uv)", body, StringComparison.Ordinal);
    }
}
