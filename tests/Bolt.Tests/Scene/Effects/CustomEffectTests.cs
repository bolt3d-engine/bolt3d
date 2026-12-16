using System.Numerics;
using System.Text;
using Bolt.Graphics.Gpu;
using Bolt.Scene;
using Bolt.Testing;

namespace Bolt.Tests.Scene.Effects;

/// <summary>
/// The user's own camera effects without a GPU: every file and text that is refused (Review Focus 4), one test per
/// case, with the words of its error; the loop rule as a table of loops that are accepted and refused; which textures
/// the text declares and the units they get; the kinds of parameters the setters accept; values that survive a rebuilt
/// program; a texture parameter freed later. What the effects do to pictures, and the driver's own refusals, are tested
/// on the GPU (<c>CustomEffectSmokeTests</c>).
/// </summary>
[Collection("GraphicsDevice")]
public sealed class CustomEffectTests(Xunit.Abstractions.ITestOutputHelper output) : IDisposable
{
    const string Grey = """
        vec4 effect(vec2 uv)
        {
            vec4 c = picture(uv);
            float g = dot(c.rgb, vec3(0.299, 0.587, 0.114));
            return vec4(vec3(g), c.a);
        }
        """;

    readonly string _folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "bolt-custom-effect-" + Guid.NewGuid().ToString("N"))).FullName;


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
    public void A_file_larger_than_64_KB_is_not_loaded_and_one_of_exactly_64_KB_is()
    {
        using var scope = new DeviceScope(out var fake);
        var exact = Grey + new string(' ', CustomEffect.MaxFileSize - Encoding.UTF8.GetByteCount(Grey));
        using (var effect = CustomEffect.Load(File("exact.glsl", exact), out var error))
            Assert.True(effect is not null, error);

        Assert.Null(CustomEffect.Load(File("over.glsl", exact + " "), out var over));
        Assert.Contains("65537 bytes", over, StringComparison.Ordinal);
        Assert.Contains("at most 65536 bytes (64 KB)", over, StringComparison.Ordinal);
        Assert.Null(CustomEffect.FromSource(exact + " ", out over));
        Assert.Contains("64 KB", over, StringComparison.Ordinal);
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
        var error = Refused("vec4 effect(vec2 uv)\n{ return picture(uv); }\0\0\0", "Line 2", "control character U+0000", "not text");
        Assert.Null(CustomEffect.Load(File("nul.glsl", "vec4 effect(vec2 uv) {\u0001 return picture(uv); }"), out error));
        Assert.Contains("U+0001", error, StringComparison.Ordinal);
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
        Refused("vec4 effect(vec2 uv)\n{\n  float é = 1.0; return picture(uv); }", "Line 3", "U+00E9", "only in comments");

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
    public void Defines_of_constants_are_accepted()
    {
        using var scope = new DeviceScope(out _);
        using var effect = Loaded("""
            #define PI 3.14159
            #define TAU (2.0 * PI)
            #define TINT vec3(1.0, 0.5, 1e-2)
            #define NEG (-1.0)
            #define f 2.0
            vec4 effect(vec2 uv) { float d = 1.0; float x = f; return picture(uv) * vec4(TINT * TAU * NEG * d * x, 1.0); }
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
        "for (int i = 0; i < 128; i++) { for (int j = 0; j < 128; j++) { s += float(i + j); } }",
        "for (int i = 0; i < 128; i++) { s += heavy(s); }",
        "for (int i = 0; i < CN; i++) { s += float(CN); }",
        "for (int i = 0; i < 4; i++) { w[i] = 1.0; s += w[i] + float(i == 2) + float(-i); }",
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
        { "for (int i = 0; i < 16; i++ { }", "braces { } inside ( )" },
        { "for (int i = 0; i < 16; i++ ;", "not closed" },
        { "for (int i = 0; i < 128; i++) { for (int j = 0; j < 128; j++) { for (int k = 0; k < 2; k++) { } } }", "16384" },
        { "for (int i = 0; i < 128; i++) { for (int j = 0; j < 128; j++) { s += helper(s); } }", "16384" },
        { "for (int i = 0; i < 256; i++) { s += heavy(s); }", "16384" },
        { "for (int i = 0; i < 16; i++) { (i) = 0; }", "changes i" },
        { "for (int i = 0; i < 16; i++) { (i)--; }", "changes i" },
        { "for (int i = 0; i < 16; i++) { --(i); }", "changes i" },
        { "for (int i = 0; i < 16; i++) { ((i)) += 1; }", "changes i" },
        { "for (int i = 0; i < 16; i++) { ++ ( ( i ) ); }", "changes i" },
        { "for (int i = 0; i < 16; i++) { s += frexp(1.0, i); }", "changes i" },
        { "for (int i = 0; i < 16; i++) { imulExtended(1, 2, n, (i)); }", "changes i" },
        { "for (int i = 0; i < 16; i++) { uint c; uaddCarry(1u, 2u, c); usubBorrow(1u, 2u, i); }", "changes i" },
        { "for (int i = 0; i < 16; i++) { umulExtended(1u, 2u, i, i); }", "changes i" },
        { "for (int i = 0; i < 16; i++) { s += modf(1.0, i); }", "changes i" },
        { "for (int i = 0; i < 16; i++) if (s > 1.0) { s = 0.0; }", "braces" },
        { "for (int i = 0; i < 16; i++) switch (n) { default: break; }", "braces" },
        { "for (int i = 0; i < CN2; i++) { }", "CN2" },
        { "for (int i = 0; i < CLOCAL; i++) { int CLOCAL = 1000; }", "CLOCAL" },
    };

    const string LoopPrelude = """
        #define STEPS 16
        #define START 3
        #define STEP 5
        #define BIG 300
        const int CN = 9;
        const int CN2 = 9;
        const int CN2 = 10;
        const int CLOCAL = 3;
        float helper(float s) { for (int k = 0; k < 2; k++) { s += 1.0; } return s; }
        float heavy(float s) { for (int k = 0; k < 128; k++) { s += 1.0; } return s; }
        """;

    static string InEffect(string loop) =>
        LoopPrelude + "\nvec4 effect(vec2 uv)\n{\n    float s = 0.0;\n    int n = 4; float w[4];\n    " + loop + "\n    return picture(uv) * s;\n}\n";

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
        Refused(text.ToString(), "16384");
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

    // ---------------------------------------------------------------- texts that once passed the checker (fix round 1)

    const string HiddenLoop = """
        vec4 effect(vec2 uv)
        {
            for (int i = 0; i < 4; i++)
        #if 0
            ;
        #endif
            { i = 0; }
            return picture(uv);
        }
        """;

    const string LateDefine = """
        int N = 2000000000;
        vec4 effect(vec2 uv)
        {
            vec4 c = vec4(0.0);
            for (int i = 0; i < N; i++)
                for (int j = 0; j < N; j++)
                    c += picture(uv + vec2(float(i), float(j)) * 0.0001);
            return c;
        }
        #define N 4
        """;

    static string Loops256(string name) =>
        $"float {name}(float x) {{ for (int i = 0; i < 256; i++) {{ for (int j = 0; j < 256; j++) {{ x += 1.0; }} }} return x; }}\n";

    /// <summary>Each text is refused at the line given, the error naming <c>word</c>.</summary>
    public static TheoryData<string, string, int, string> Hostile => new()
    {
        // C1: only #define; no conditional compilation that the checker would read differently from the driver
        { "C1 #if around a loop's empty body", HiddenLoop, 4, "#if" },
        { "C1 #if hiding a sampler", "#if 0\nuniform sampler2D s;\n#endif\n" + Grey, 1, "#if" },
        { "C1 #ifdef", "#ifdef X\n#endif\n" + Grey, 1, "#ifdef" },
        { "C1 #ifndef", "#ifndef X\n#endif\n" + Grey, 1, "#ifndef" },
        { "C1 #else", "#else\n" + Grey, 1, "#else" },
        { "C1 #elif", "#elif 1\n" + Grey, 1, "#elif" },
        { "C1 #endif", "#endif\n" + Grey, 1, "#endif" },
        { "C1 #undef", "#define A 1\n#undef A\n" + Grey, 2, "#undef" },
        { "C1 #include", "#include \"x.glsl\"\n" + Grey, 1, "#include" },
        { "C1 #pragma", "#pragma optimize(on)\n" + Grey, 1, "#pragma" },
        { "C1 #line", "#line 1\n" + Grey, 1, "#line" },
        { "C1 #error", "#error stop\n" + Grey, 1, "#error" },
        { "C1 unknown directive", "#frobnicate\n" + Grey, 1, "#frobnicate" },
        { "C1 a lone #", "#\n" + Grey, 1, "#" },
        { "C1 # in code", "vec4 effect(vec2 uv) { return picture(uv) # ; }", 1, "#" },
        // C2: a #define counts from its own line on, and its name is used nowhere before it
        { "C2 bound defined after use", LateDefine, 10, "N" },
        { "C2 start defined after use", "int S = -2000000000;\nvec4 effect(vec2 uv) { for (int i = S; i < 4; i++) { } return picture(uv); }\n#define S 0", 3, "S" },
        { "C2 step defined after use", "vec4 effect(vec2 uv) { for (int i = 0; i < 4; i += T) { } return picture(uv); }\n#define T 1", 2, "T" },
        { "C2 define declared later", "#define N 4\nvec4 effect(vec2 uv) { int N = 3; return picture(uv); }", 2, "N" },
        { "C2 define twice", "#define N 4\n#define N 5\n" + Grey, 2, "N" },
        // C4: a #define body is a balanced constant
        { "C4 open bracket", "#define L (\n" + Grey, 1, "(" },
        { "C4 close bracket", "#define R )\n" + Grey, 1, ")" },
        { "C4 unbalanced", "#define O (1.0\n" + Grey, 1, "(" },
        { "C4 hidden calls", "#define L (\n#define R )\n" + Loops256("f1") + Loops256("f2") + Loops256("f3") +
            "vec4 effect(vec2 uv) { float x = 1.0; x += f3 L x R; return picture(uv) * x; }", 1, "(" },
        { "C4 hidden sampler", "#define C )\n#define O (\nfloat a = float(1.0 C; uniform sampler2D s; float b = O 1.0);\n" + Grey, 1, ")" },
        { "C4 brace", "#define B {\n" + Grey, 1, "{" },
        { "C4 square bracket", "#define Q [\n" + Grey, 1, "[" },
        { "C4 comma outside brackets", "#define K 1.0, 2.0\n" + Grey, 1, "," },
        { "C4 empty", "#define E\n" + Grey, 1, "E" },
        // C5: line ends and white space that GLSL reads differently
        { "C5 lone carriage return", "float q;\r#define K i\nvec4 effect(vec2 uv) { for (int i = 0; i < 4; i++) { K = 0; } return picture(uv); }", 1, "carriage return" },
        { "C5 lone carriage return after a directive", "#define zzz 1\r#define K i\n" + Grey, 1, "carriage return" },
        { "C5 vertical tab in a directive", "#define\vK i\n" + Grey, 1, "U+000B" },
        { "C5 vertical tab after #", "#\vdefine K i\n" + Grey, 1, "U+000B" },
        { "C5 form feed", "\f" + Grey, 1, "U+000C" },
        { "C5 comment over several lines on a #define", "#define K 1 /*\n*/ + 2\n" + Grey, 1, "comment" },
        // I1: recursion
        { "I1 a function calling itself", "float f(float x) { return f(x); }\n" + Grey, 1, "f" },
        { "I1 functions calling each other", "float g(float x);\nfloat f(float x) { return g(x); }\nfloat g(float x) { return f(x); }\n" + Grey, 2, "f" },
        // I2: depth and counts
        { "I2 brackets 65 deep", "vec4 effect(vec2 uv) { return picture(uv) * " + new string('(', 64) + "1.0" + new string(')', 64) + "; }", 1, "64" },
        { "I2 loops in a function nobody calls", "void f() {\n" + string.Concat(Enumerable.Range(0, 17).Select(i => $"for (int i{i} = 0; i{i} < 1; i{i}++) ")) + "{ }\n}\n" + Grey, 2, "16" },
        { "I2 a loop outside a function", "for (int i = 0; i < 2; i++) { }\n" + Grey, 1, "outside a function" },
        { "I2 65 uniforms", string.Concat(Enumerable.Range(0, 65).Select(i => $"uniform float u{i};\n")) + Grey, 65, "64" },
        { "I2 257 functions", string.Concat(Enumerable.Range(0, 257).Select(i => $"float f{i}() {{ return 1.0; }}\n")) + Grey, 257, "256" },
        // found by the random texts: C reads this as one number, a driver may read 1e+1, e+ and discard
        { "a malformed number hiding a word", "vec4 effect(vec2 uv) { return picture(uv); 1e+1e+discard; }", 1, "number" },
        { "a function inside another", "vec4 effect(vec2 uv) {\nfloat f(float x) { return f(x); }\nreturn picture(uv); }", 2, "outermost" },
        { "braces inside brackets", "vec4 effect(vec2 uv) { return picture(uv); }\nfloat a = (\n{ 1.0 });", 3, "inside (" },
        // minor
        { "discard", "vec4 effect(vec2 uv)\n{\n    discard;\n}", 3, "discard" },
        { "a declared engine uniform", "uniform float uTime;\n" + Grey, 1, "uTime" },
        { "a local named like an engine uniform", "vec4 effect(vec2 uv) { float uArea = 1.0; return picture(uv) * uArea; }", 1, "uArea" },
        { "an overload of an engine helper", "vec4 picture(vec2 uv, float k) { return vec4(k); }\n" + Grey, 1, "picture" },
        { "a reserved sampler", "vec4 effect(vec2 uv) { return texture(uTexture3, uv); }", 1, "uTexture3" },
        { "the chain's pass map", "vec4 effect(vec2 uv) { return picture(uPassMap.xy); }", 1, "uPassMap" },
    };

    [Theory]
    [MemberData(nameof(Hostile))]
    public void Texts_the_checker_cannot_prove_bounded_and_clamped_are_refused_with_their_line(string name, string text, int line, string word)
    {
        var error = Refused(text, $"Line {line}:");
        Assert.True(error.Contains(word, StringComparison.Ordinal), $"{name}: '{word}' is not in: {error}");
    }

    // ---------------------------------------------------------------- texts that passed fix round 1 (fix round 2)

    const string Loops128 = "for (int i = 0; i < 128; i++) { for (int j = 0; j < 128; j++) { x += 1.0; } }";

    static string Repeat(string piece, int count) => string.Concat(Enumerable.Repeat(piece, count));

    /// <summary>Each text is refused at the line given, the error naming <c>word</c>.</summary>
    public static TheoryData<string, string, int, string> Hostile2 => new()
    {
        // N1: no call outside a function: a global's initialiser runs for every pixel, unchecked
        { "N1 a global initialised by a call", "float h(float x) { for (int i = 0; i < 100; i++) { x += 0.005; } return x; }\nfloat gx = h(0.0);\nvec4 effect(vec2 uv) { return vec4(gx, 0.0, 0.0, 1.0); }", 2, "h(" },
        { "N1 a const global initialised by a call", "float h(float x) { return x * 2.0; }\nconst float gx = h(0.25);\nvec4 effect(vec2 uv) { return vec4(gx, 0.0, 0.0, 1.0); }", 2, "h(" },
        { "N1 a call inside a constructor", "float h(float x) { return x; }\nfloat gx = float(h(0.0));\n" + Grey, 2, "h(" },
        { "N1 a global reading a texture", "uniform sampler2D t;\nvec4 g = texture(t, vec2(0.5));\n" + Grey, 2, "texture(" },
        // N2: every function is checked completely, called or not, whatever its count so far
        { "N2 an endless loop after the cap", "float u(float x)\n{\n    " + Loops128 + "\n    " + Loops128 + "\n    for (;;) { x += 1.0; }\n    return x;\n}\n" + Grey, 5, "cannot be proven" },
        { "N2 a counter change after the cap", "float u(float x)\n{\n    " + Loops128 + "\n    " + Loops128 + "\n    for (int k = 0; k < 4; k++) { k = 0; }\n    return x;\n}\n" + Grey, 5, "changes k" },
        { "N2 a zero-run loop hiding an endless one", "float h(float x) { " + Loops128 + " return x; }\nvec4 effect(vec2 uv)\n{\n    float x = 0.0;\n    for (int z = 0; z < 0; z++) { x += h(1.0); x += h(1.0);\n        for (;;) { }\n    }\n    return picture(uv) * x;\n}", 6, "cannot be proven" },
        { "N2 a function over the cap nobody calls", "float u(float x)\n{\n    " + Loops128 + "\n    " + Loops128 + "\n    return x;\n}\n" + Grey, 1, "16384" },
        { "N2 endless loops nested in a zero-run loop", "vec4 effect(vec2 uv) { for (int z = 0; z < 0; z++) { " + Repeat("for(;;)", 100) + " { } } return picture(uv); }", 1, "cannot be proven" },
        // N3: a name after } or ] is declared too
        { "N3 a struct-typed texture", "struct R { float a; } texture(sampler2D s, vec2 p) { R r; r.a = 0.25; return r; }\nvec4 effect(vec2 uv) { return vec4(1.0); }", 1, "texture" },
        { "N3 a struct-typed mix", "struct R { float a; } mix(float a, float b, float c) { R r; r.a = 0.25; return r; }\nvec4 effect(vec2 uv) { return vec4(1.0); }", 1, "mix" },
        { "N3 an array-typed texture", "vec4[1] texture(sampler2D s, vec2 p) { return vec4[1](vec4(0.25)); }\nvec4 effect(vec2 uv) { return vec4(1.0); }", 1, "texture" },
        { "N3 a struct-typed function", "struct R { float a; } f(float x) { R r; r.a = x; return r; }\n" + Grey, 1, "struct" },
        { "N3 a struct declarator named like an input", "struct S { float a; } uTime;\n" + Grey, 1, "uTime" },
        // N4: lookups and size
        { "N4 a 128x128 loop reading a texture", "uniform sampler2D t;\nvec4 effect(vec2 uv)\n{\n    vec4 x = vec4(0.0);\n    for (int i = 0; i < 128; i++) for (int j = 0; j < 128; j++) { x += texture(t, uv); }\n    return x;\n}", 5, "4096" },
        { "N4 reads through a call", "uniform sampler2D t;\nvec4 r(vec2 uv) { return texture(t, uv) + picture(uv); }\nvec4 effect(vec2 uv)\n{\n    vec4 x = vec4(0.0);\n    for (int i = 0; i < 64; i++) for (int j = 0; j < 64; j++) { x += r(uv); }\n    return x;\n}", 6, "4096" },
        { "N4 reads without loops", "vec4 effect(vec2 uv)\n{\n    vec4 x = vec4(0.0);\n" + Repeat("    x += " + Repeat("picture(uv) + ", 379) + "picture(uv);\n", 11) + "    return x;\n}", 5, "500" },   // fix round 3: the written-out cap comes first
        { "N4 2001 statements", "vec4 effect(vec2 uv)\n{\n    float s = 0.0;\n" + Repeat("s += 1.0;\n", 1999) + "    return picture(uv) * s;\n}", 2003, "2000" },
        // N5: nesting without brackets
        { "N5 a statement of 2001 words", "vec4 effect(vec2 uv) { float a = 1.0; float b = " + Repeat("a + ", 1000) + "a; return picture(uv) * b; }", 1, "2000" },
        { "N5 65 ifs without braces", "vec4 effect(vec2 uv) { float a = 0.0; " + Repeat("if (a < 1.0) ", 65) + "a = 1.0; return picture(uv); }", 1, "64" },
        { "N5 65 else ifs", "vec4 effect(vec2 uv) { float a = 0.0; if (a < 0.0) a = 1.0; " + Repeat("else if (a < 1.0) a = 1.0; ", 65) + "return picture(uv); }", 1, "64" },
        { "N5 65 else ifs with braces", "vec4 effect(vec2 uv) { float a = 0.0; if (a < 0.0) { } " + Repeat("else if (a < 1.0) { a = 1.0; } ", 65) + "return picture(uv); }", 1, "64" },
        // also
        { "gl_FragDepth", "vec4 effect(vec2 uv) { gl_FragDepth = 0.0; return vec4(1.0); }", 1, "gl_FragDepth" },
        { "gl_FragData", "vec4 effect(vec2 uv) { gl_FragData[0] = vec4(0.0); return vec4(1.0); }", 1, "gl_FragData" },
        { "gl_SampleMask", "vec4 effect(vec2 uv) { gl_SampleMask[0] = 0; return vec4(1.0); }", 1, "gl_SampleMask" },
        { "a #define as a call's arguments", "float h(float x) { return x; }\n#define M (1.0)\nvec4 effect(vec2 uv) { return picture(uv) * h M; }", 3, "M" },
        { "a #define of an operator", "#define P +\nvec4 effect(vec2 uv) { float n = 0.0; for (int i = 0; i < 4; i++) { int k = +P i; } return picture(uv); }", 1, "P" },
        { "a #define of a slash", "#define S /\nvec4 effect(vec2 uv) { float q = 1.0 S/ 2.0;\n return vec4(q); }", 1, "S" },
        { "a #define of a negative number", "#define NEG -1.0\n" + Grey, 1, "NEG" },
        { "a #define of an expression outside brackets", "#define T 1.0 * 2.0\n" + Grey, 1, "T" },
        { "a layout qualifier", "layout(binding = 0) uniform sampler2D mine;\nvec4 effect(vec2 uv) { return texture(mine, uv); }", 1, "layout" },
        { "a global input", "in vec2 vPicture;\nvec4 effect(vec2 uv) { return vec4(vPicture, 0.0, 1.0); }", 1, "in" },
        { "a global input block", "in B { vec2 q; } blk;\nvec4 effect(vec2 uv) { return vec4(1.0); }", 1, "in" },
        { "a uniform inside a function", "vec4 effect(vec2 uv) { uniform float u; return picture(uv); }", 1, "uniform" },
        { "a counter with a swizzle", "vec4 effect(vec2 uv) { float n = 0.0; for (int i = 0; i < 4; i++) { i.x = 5; n += 0.125; } return vec4(n, 0.0, 0.0, 1.0); }", 1, "changes i" },
        { "a counter with an index", "vec4 effect(vec2 uv) { float n = 0.0; for (int i = 0; i < 4; i++) { i[0] = 5; n += 0.125; } return vec4(n, 0.0, 0.0, 1.0); }", 1, "changes i" },
        { "a digraph for #", "%:define N 4\nvec4 effect(vec2 uv) { return vec4(1.0); }", 1, "%:" },
        { "a trigraph for #", "??=define N 4\nvec4 effect(vec2 uv) { return vec4(1.0); }", 1, "??" },
        { "a huge array","vec4 effect(vec2 uv) { float big[100000000]; big[0] = uv.x; return vec4(big[0]); }", 1, "256" },
    };

    [Theory]
    [MemberData(nameof(Hostile2))]
    public void Texts_that_passed_fix_round_1_are_refused_with_their_line(string name, string text, int line, string word)
    {
        Assert.True(Encoding.UTF8.GetByteCount(text) <= CustomEffect.MaxFileSize, $"{name}: the text is too long for the test");
        var error = Refused(text, $"Line {line}:");
        Assert.True(error.Contains(word, StringComparison.Ordinal), $"{name}: '{word}' is not in: {error}");
    }

    [Fact]
    public void A_file_full_of_the_largest_arrays_is_refused_by_the_total_of_their_numbers()
    {
        // 64 KB of mat4 m[256] declarations: each is within the cap of one array, together they would ask the driver
        // for millions of numbers. Refused once the arrays hold more than 16384 numbers (four mat4[256] are 16384).
        var text = new StringBuilder("vec4 effect(vec2 uv)\n{\n");
        for (var line = 0; text.Length < CustomEffect.MaxFileSize - 2000; line++)
            text.Append("    mat4 ").AppendJoin(", ", Enumerable.Range(0, 60).Select(i => $"m{line}_{i}[256]")).Append(";\n");
        text.Append("    return picture(uv);\n}\n");
        Assert.True(Encoding.UTF8.GetByteCount(text.ToString()) <= CustomEffect.MaxFileSize);
        Refused(text.ToString(), "Line 3:", "16384");
        Assert.Equal(16384, CustomEffectSource.MaxArrayNumbers);

        // the fifth mat4[256] of separate statements is refused too
        Refused("vec4 effect(vec2 uv)\n{\n" + string.Concat(Enumerable.Range(0, 5).Select(i => $"    mat4 m{i}[256];\n")) +
            "    return picture(uv);\n}\n", "Line 7:", "16384");

        // three mat4[256] and four vec4[256] are exactly 16384: one float more is refused
        const string AtLimit = """
            vec4 effect(vec2 uv)
            {
                mat4 m[256], n[256], o[256];
                vec4 v[256], w[256], x[256], y[256];
                return picture(uv);
            }
            """;
        var atLimit = CustomEffectSource.Check(AtLimit, out var atLimitError);
        Assert.True(atLimit is not null, atLimitError);
        Refused(AtLimit.Replace("    return", "    float f[1];\n    return"), "Line 5:", "16384");
    }

    [Fact]
    public void An_ordinary_effect_with_a_few_arrays_loads()
    {
        using var scope = new DeviceScope(out _);
        Loaded("""
            const float W[5] = float[5](0.1, 0.2, 0.4, 0.2, 0.1);
            struct Tap { vec2 at; float w; };
            vec4 effect(vec2 uv)
            {
                vec2 offsets[16];
                Tap taps[8];
                mat4 m[4], n[256];
                float sum[256];
                for (int i = 0; i < 16; i++) offsets[i] = vec2(float(i), 0.0) * 0.001;
                taps[0].w = W[2];
                vec4 c = picture(uv + offsets[3]) * taps[0].w;
                return c + vec4(sum[0] * 0.0) + m[0][0] * 0.0 + n[0][0] * 0.0;
            }
            """).Dispose();
    }

    /// <summary>An effect whose body is <paramref name="body"/> (from line 3), returning the picture.</summary>
    static string EffectOf(string body) => "vec4 effect(vec2 uv)\n{\n" + body + "    return picture(uv);\n}\n";

    /// <summary>Arrays holding 16256 numbers on lines 3 to 5: three mat4[256], three vec4[256] and a vec4[224].</summary>
    const string Hold16256 = "    mat4 f0[256], f1[256], f2[256];\n    vec4 g0[256], g1[256], g2[256];\n    vec4 g3[224];\n";

    /// <summary>The same with 16364 numbers: the last array a vec4[251].</summary>
    const string Hold16364 = "    mat4 f0[256], f1[256], f2[256];\n    vec4 g0[256], g1[256], g2[256];\n    vec4 g3[251];\n";

    static void Accepted(string text)
    {
        var result = CustomEffectSource.Check(text, out var error);
        Assert.True(result is not null, error);
    }

    [Fact]
    public void Every_name_after_a_sized_type_counts_towards_the_total_with_its_element_size()
    {
        // (a) names without brackets after a sized type: each holds the whole type (mat4[256]: 4096 numbers)
        Accepted(EffectOf("    mat4[256] a0, a1, a2, a3;\n"));                                   // 16384
        Refused(EffectOf("    mat4[256] a0, a1, a2, a3, a4;\n"), "Line 3:", "16384");             // 20480

        // (b) names with brackets after a sized type: the type's elements, the name's sizes and the element's numbers
        Accepted(EffectOf("    mat4[16] a[16], b[16], c[16], d[16];\n"));                         // 4 x 16 x 16 x 16
        Refused(EffectOf("    mat4[16] a[16], b[16], c[16], d[16], e[16];\n"), "Line 3:", "16384");

        // counted exactly: mat4[4] a, b holds 128 numbers, vec2[5] o, w 20
        Accepted(EffectOf(Hold16256 + "    mat4[4] a, b;\n"));
        Refused(EffectOf(Hold16256 + "    mat4[4] a, b;\n    float z[1];\n"), "Line 7:", "16384");
        Accepted(EffectOf(Hold16364 + "    vec2[5] o, w;\n"));
        Refused(EffectOf(Hold16364 + "    vec2[5] o, w;\n    float z[1];\n"), "Line 7:", "16384");

        // parameters of a sized type count as well
        Accepted("float f(mat4[256] a, mat4[256] b, mat4[256] c, mat4[256] d) { return 0.0; }\n" + Grey);
        Refused("float f(mat4[256] a, mat4[256] b, mat4[256] c, mat4[256] d, mat4[256] e) { return 0.0; }\n" + Grey, "Line 1:", "16384");

        // the cap of 256 elements holds for each name
        Refused(EffectOf("    vec4[16] a[17];\n"), "Line 3:", "256");
        Refused(EffectOf("    mat4[16] a, b[17];\n"), "Line 3:", "256");

        // Gaussian tables as effects write them still load
        Accepted("const float[5] W = float[5](0.06, 0.24, 0.4, 0.24, 0.06);\nvec4 effect(vec2 uv)\n{\n" +
            "    float[5] w = float[5](0.06, 0.24, 0.4, 0.24, 0.06);\n    vec2[5] o, t;\n" +
            "    return picture(uv) * (w[2] + W[2]);\n}\n");
    }

    /// <summary>What the limits still allow, at each limit.</summary>
    public static TheoryData<string, string> AtTheLimits => new()
    {
        { "4096 reads", "uniform sampler2D t;\nvec4 effect(vec2 uv) { vec4 x = vec4(0.0); for (int i = 0; i < 64; i++) { for (int j = 0; j < 64; j++) { x += texture(t, uv); } } return x; }" },
        { "2000 statements", "vec4 effect(vec2 uv)\n{\n    float s = 0.0;\n" + Repeat("s += 1.0;\n", 1998) + "    return picture(uv) * s;\n}" },
        { "64 ifs without braces", "vec4 effect(vec2 uv) { float a = 0.0; " + Repeat("if (a < 1.0) ", 64) + "a = 1.0; return picture(uv); }" },
        { "64 else ifs", "vec4 effect(vec2 uv) { float a = 0.0; if (a < 0.0) { } " + Repeat("else if (a < 1.0) { a = 1.0; } ", 64) + "return picture(uv); }" },
        { "constant globals", "#define TAU (2.0 * 3.14159)\nconst float HALF = 0.5;\nconst vec3 TINT = vec3(1.0, HALF, TAU) * 2.0;\nfloat gs[4];\n" + Grey },
        { "a struct and a function returning it", "struct R { float a; };\nR f(float x) { R r; r.a = x; return r; }\nvec4 effect(vec2 uv) { return picture(uv) * f(1.0).a; }" },
        { "macro shapes", "#define A 1.0\n#define B (A * 2.0)\n#define C vec3(A, B, (-1.0))\n#define D (-1.0)\n#define E A\nvec4 effect(vec2 uv) { return picture(uv) * vec4(C * D * E, 1.0); }" },
        { "a block after an if", "vec4 effect(vec2 uv) { float a = 0.0; if (a < 1.0) { a = 1.0; } a = 2.0; return picture(uv) * a; }" },
        // fix round 3
        { "a statement of exactly 2000 words and signs", "vec4 effect(vec2 uv) { float a = 1.0; float b = " + Repeat("a + ", 998) + "a; return picture(uv) * b; }" },
        { "a 3x3 kernel from -1", "vec4 effect(vec2 uv) { vec4 s = vec4(0.0); for (int y = -1; y <= 1; y++) { for (int x = -1; x <= 1; x++) { s += picture(uv + vec2(float(x), float(y)) / uPictureSize); } } return s / 9.0; }" },
        { "a start of -4", "vec4 effect(vec2 uv) { float s = 0.0; for (int i = -4; i <= 4; i++) { s += float(i); } return picture(uv) * s; }" },
        { "a start of minus a #define", "#define N 3\nvec4 effect(vec2 uv) { float s = 0.0; for (int i = -N; i <= N; i++) { s += float(i); } return picture(uv) * s; }" },
        { "a start of minus a const int", "const int R = 2;\nvec4 effect(vec2 uv) { float s = 0.0; for (int i = -R; i <= R; i++) { s += float(i); } return picture(uv) * s; }" },
        { "a start of -256", "vec4 effect(vec2 uv) { float s = 0.0; for (int i = -256; i < 0; i++) { s += 1.0; } return picture(uv) * s; }" },
        { "matNxM in a global", "const mat2x3 M = mat2x3(1.0);\nconst mat4x2 N2 = mat4x2(0.5);\n" + Grey },
        { "a constant array", "const float A[3] = float[3](1.0, 2.0, 3.0);\n" + Grey },
        { "a table of 256 numbers", "const float T[256] = float[256](" + string.Join(", ", Enumerable.Range(0, 256).Select(i => $"{i}.0")) + ");\n" + Grey },
        { "arrays sized by constants", "#define N 256\nconst int K = 16;\nvec4 effect(vec2 uv) { float a[N]; float b[K]; a[0] = 1.0; b[0] = a[0]; return picture(uv) * b[0]; }" },
        { "500 reads written out", "vec4 effect(vec2 uv)\n{\n    vec4 x = vec4(0.0);\n" + Repeat("    x += " + Repeat("picture(uv) + ", 49) + "picture(uv);\n", 10) + "    return x;\n}" },
        { "99001 unrolled statements", "float u(float x)\n{\n    for (int i = 0; i < 10; i++) { for (int j = 0; j < 10; j++) { for (int k = 0; k < 10; k++) {\n" + Repeat("        x += 1.0;\n", 99) + "    } } }\n    return x;\n}\n" + Grey },
        // fix round 4: an index by a variable after a comma or a block is not an array size
        { "an offset table indexed in a constructor", "const float O[3] = float[3](0.0, 1.0, 2.0);\nvec4 effect(vec2 uv) { vec4 s = vec4(0.0); for (int i = 0; i < 3; i++) { s += picture(uv + vec2(O[i], O[i]) / uPictureSize); } return s / 3.0; }" },
        { "an index in a call's second argument", "const float W[3] = float[3](0.25, 0.5, 0.25);\nfloat f(float a, float b) { return a + b; }\nvec4 effect(vec2 uv) { float s = 0.0; for (int i = 0; i < 3; i++) { s = f(s, W[i]); } return picture(uv) * s; }" },
        { "an index in dot's second argument", "vec4 effect(vec2 uv) { vec2 m[2]; m[0] = vec2(1.0, 0.0); m[1] = vec2(0.0, 1.0); float s = 0.0; for (int i = 0; i < 2; i++) { s += dot(uv, m[i]); } return picture(uv) * s; }" },
        { "a constant and a variable index in a constructor", "vec4 effect(vec2 uv) { float a[2]; a[0] = 0.5; a[1] = 1.0; int k = 1; return picture(uv) * vec4(vec2(a[0], a[k]), 1.0, 1.0); }" },
        { "an index after a block", "vec4 effect(vec2 uv) { float a[2]; a[0] = 0.5; a[1] = 0.5; int k = 0; if (uv.x > 0.5) { k = 1; } a[k] = 1.0; return picture(uv) * a[0]; }" },
        { "an index after a comma operator", "vec4 effect(vec2 uv) { float a[2]; float x; int k = 1; a[0] = 0.5; x = 1.0, a[k] = 2.0; return picture(uv) * a[k] * x; }" },
        { "an index by a constant that is not a whole number", "#define N 4\n#define H (N / 2)\nvec4 effect(vec2 uv) { float w[N]; w[H] = 1.0; return picture(uv) * w[H]; }" },
        { "a size that is a number in brackets", "#define N (4)\n#define M ((N))\n#define L M\nvec4 effect(vec2 uv) { float a[N]; float b[M]; float c[L]; a[0] = 1.0; b[0] = a[0]; c[0] = b[0]; for (int i = 0; i < L; i++) { c[0] += 1.0; } return picture(uv) * c[0]; }" },
        { "256 elements in two dimensions", "vec4 effect(vec2 uv) { float a[16][16]; a[0][0] = 1.0; return picture(uv) * a[0][0]; }" },
        { "two arrays of 200 in one declaration", "vec4 effect(vec2 uv) { vec2 a[200], b[200]; a[0] = uv; b[0] = a[0]; return picture(b[0]); }" },
        { "a struct that holds an array, and an array of a plain struct", "struct S { float a[256]; };\nstruct P { float a; };\nvec4 effect(vec2 uv) { S s; P p[4]; s.a[0] = 1.0; p[0].a = s.a[0]; return picture(uv) * p[0].a; }" },
        // fix round 5: a struct's size counts
        { "an array of a small struct", "struct Light { vec3 pos; vec3 color; float power; };\nvec4 effect(vec2 uv) { Light l[4]; l[0].power = 1.0; return picture(uv) * l[0].power; }" },
        { "a struct of exactly 256 numbers", "struct S { mat4 m[16]; };\nvec4 effect(vec2 uv) { S s; s.m[0] = mat4(1.0); return picture(uv) * s.m[0][0][0]; }" },
        { "four structs of 64 numbers", "struct S { mat4 m[4]; };\nvec4 effect(vec2 uv) { S s[4]; s[0].m[0] = mat4(1.0); return picture(uv) * s[0].m[0][0][0]; }" },
        { "an array of a struct that holds a small array", "struct S { float a[2]; };\nvec4 effect(vec2 uv) { S s[8]; s[0].a[1] = 1.0; return picture(uv) * s[0].a[1]; }" },
        { "a struct of structs within the cap", "struct A { vec4 a, b; };\nstruct B { A x, y; highp float w[16]; };\nvec4 effect(vec2 uv) { B b[8]; b[0].w[0] = 1.0; return picture(uv) * b[0].w[0]; }" },
        { "a variable named like a struct", "struct S { float a; };\nvec4 effect(vec2 uv) { float S[4]; int k = 1; S[k] = 1.0; return picture(uv) * S[k]; }" },
        { "256 numbers in an array without a size", "const float T[] = float[](" + string.Join(", ", Enumerable.Range(0, 256).Select(i => $"{i}.0")) + ");\n" + Grey },
    };

    /// <summary>Each text is refused at the line given, the error naming <c>word</c>.</summary>
    public static TheoryData<string, string, int, string> Hostile3 => new()
    {
        // F1: what the driver unrolls and how many reads are written
        { "F1 100101 unrolled statements", "float u(float x)\n{\n    for (int i = 0; i < 10; i++) { for (int j = 0; j < 10; j++) { for (int k = 0; k < 10; k++) {\n" + Repeat("        x += 1.0;\n", 100) + "    } } }\n    return x;\n}\n" + Grey, 1, "100000" },
        { "F1 unrolled through a call", "float h(float x)\n{\n" + Repeat("    x += 1.0;\n", 50) + "    return x;\n}\nvec4 effect(vec2 uv)\n{\n    float s = 0.0;\n    for (int i = 0; i < 64; i++) { for (int j = 0; j < 32; j++) { s += h(1.0); } }\n    return picture(uv) * s;\n}", 55, "100000" },
        { "F1 14 nested loops of 2 around 7 statements", "float u(float x)\n{\n" + string.Concat(Enumerable.Range(0, 14).Select(n => $"for (int i{n} = 0; i{n} < 2; i{n}++) ")) + "{\n" + Repeat("    x += 1.0;\n", 7) + "}\n    return x;\n}\n" + Grey, 1, "100000" },
        { "F1 501 reads written out", "vec4 effect(vec2 uv)\n{\n    vec4 x = vec4(0.0);\n" + Repeat("    x += " + Repeat("picture(uv) + ", 49) + "picture(uv);\n", 10) + "    x += picture(uv);\n    return x;\n}", 14, "500" },
        // arrays
        { "an array sized by a #define over the cap", "#define BIG 100000000\nvec4 effect(vec2 uv) { float big[BIG]; big[0] = uv.x; return vec4(big[0]); }", 2, "256" },
        { "an array sized by an expression", "vec4 effect(vec2 uv) { float big[10000 * 10000]; big[0] = uv.x; return vec4(big[0]); }", 1, "size" },
        { "an array sized by a const over the cap", "const int BIG = 100000000;\nvec4 effect(vec2 uv) { float big[BIG]; big[0] = uv.x; return vec4(big[0]); }", 2, "256" },
        { "an array of 257", "vec4 effect(vec2 uv) { float a[257]; a[0] = 1.0; return picture(uv) * a[0]; }", 1, "256" },
        { "an array-typed declaration sized by an expression", "struct S { float a; };\nvec4 effect(vec2 uv) { S[1 + 1] s; return picture(uv); }", 2, "size" },
        // loop starts
        { "a start of -257", "vec4 effect(vec2 uv) { for (int i = -257; i < 0; i++) { } return picture(uv); }", 1, "-256" },
        { "a start of 300", "vec4 effect(vec2 uv) { for (int i = 300; i < 256; i++) { } return picture(uv); }", 1, "256" },
        { "a start of two minus signs", "vec4 effect(vec2 uv) { for (int i = - - 1; i < 4; i++) { } return picture(uv); }", 1, "counter" },
        // a type is not a constant
        { "a #define of a type", "#define V vec4\nV texture(sampler2D s, vec2 p) { return V(0.25); }\nvec4 effect(vec2 uv) { return vec4(1.0); }", 1, "V" },
    };

    [Theory]
    [MemberData(nameof(Hostile3))]
    public void Texts_that_passed_fix_round_2_are_refused_with_their_line(string name, string text, int line, string word)
    {
        Assert.True(Encoding.UTF8.GetByteCount(text) <= CustomEffect.MaxFileSize, $"{name}: the text is too long for the test");
        var error = Refused(text, $"Line {line}:");
        Assert.True(error.Contains(word, StringComparison.Ordinal), $"{name}: '{word}' is not in: {error}");
    }

    /// <summary>Each text is refused at the line given, the error naming <c>word</c>.</summary>
    public static TheoryData<string, string, int, string> Hostile4 => new()
    {
        // the cap is on all the elements of one declaration
        { "65536 elements in two dimensions", "vec4 effect(vec2 uv) { float a[256][256]; a[0][0] = 1.0; return picture(uv) * a[0][0]; }", 1, "256" },
        { "a second dimension sized by an expression", "vec4 effect(vec2 uv) { float a[2][10000 * 10000]; return picture(uv); }", 1, "size" },
        { "a second dimension without a size", "vec4 effect(vec2 uv) { float a[][300]; return picture(uv); }", 1, "size" },
        { "sizes after the type and after the name", "vec4 effect(vec2 uv) { float[16] a[17]; return picture(uv); }", 1, "256" },
        { "sizes after the type and after a later name", "vec4 effect(vec2 uv) { float[16] a, b[17]; return picture(uv); }", 1, "256" },
        { "a later name sized by an expression", "vec4 effect(vec2 uv) { float x = 1.0, b[4 * 4]; return picture(uv) * x; }", 1, "size" },
        { "an array of a struct that holds an array", "struct S { float a[256]; };\nvec4 effect(vec2 uv) { S s[256]; return picture(uv); }", 2, "struct" },
        { "an array type of a struct that holds an array", "struct S { float a[256]; };\nvec4 effect(vec2 uv) { S[2] s; return picture(uv); }", 2, "struct" },
        { "an array of a struct that holds one through another", "struct S { float a[256]; };\nstruct T { S s; };\nvec4 effect(vec2 uv) { T x, t[2]; return picture(uv); }", 3, "struct" },
        { "an array of a struct without a name that holds an array", "struct { float a[256]; } s[256];\n" + Grey, 1, "struct" },
        { "a later name after values in braces", "vec4 effect(vec2 uv) { float a[2] = { 1.0, 2.0 }, b[4 * 4]; return picture(uv) * a[0]; }", 1, "size" },
        { "a later name after a first array", "vec4 effect(vec2 uv) { float a[4], b[10000 * 10000]; return picture(uv); }", 1, "size" },
        { "a struct array type sized by an expression, without a name", "struct S { float a; };\nvoid f(S[4 * 4]);\n" + Grey, 2, "size" },
        // constants
        { "a size that is a calculation in brackets", "#define N (2 * 8)\nvec4 effect(vec2 uv) { float a[N]; return picture(uv); }", 2, "an array size must be" },
        { "a size that is 257 in brackets", "#define N (257)\nvec4 effect(vec2 uv) { float a[N]; return picture(uv); }", 2, "256" },
        { "a size that is a #define of 257", "#define N 257\nvec4 effect(vec2 uv) { float a[N]; return picture(uv); }", 2, "256" },
        { "a size that is a const of 257", "const int N = 257;\nvec4 effect(vec2 uv) { float a[N]; return picture(uv); }", 2, "256" },
        { "a size that is a product", "vec4 effect(vec2 uv) { float a[4 * 4]; return picture(uv); }", 1, "an array size must be" },
    };

    [Theory]
    [MemberData(nameof(Hostile4))]
    public void Texts_that_passed_fix_round_3_are_refused_with_their_line(string name, string text, int line, string word)
    {
        var error = Refused(text, $"Line {line}:");
        Assert.True(error.Contains(word, StringComparison.Ordinal), $"{name}: '{word}' is not in: {error}");
    }

    static string Levels(string first) =>
        first + "\n" + string.Concat(Enumerable.Range(1, 11).Select(n => $"struct L{n} {{ L{n - 1} a, b, c, d, e, f, g, h, i, j; }};\n"))
        + "vec4 effect(vec2 uv) { L11 x; return picture(uv); }";

    /// <summary>Each text is refused at the line given, the error naming <c>word</c>.</summary>
    public static TheoryData<string, string, int, string> Hostile5 => new()
    {
        // a struct holds at most 256 numbers, and counts by its size in an array
        { "twelve levels of structs of ten fields", Levels("struct L0 { mat4 a, b, c, d, e, f, g, h, i, j; };"), 2, "struct L1 " },
        { "twelve levels over an array of 256", Levels("struct L0 { float a[256]; };"), 2, "struct L1 " },
        { "a struct of 257 numbers", "struct S { mat4 m[16]; float x; };\n" + Grey, 1, "struct S " },
        { "a struct of 257 numbers after its type", "struct S { float[257] a; };\n" + Grey, 1, "256" },
        { "a struct inside a struct", "struct A { struct B { float x; } b; };\n" + Grey, 1, "inside" },
        { "a struct's array sized by an expression", "struct S { float a[4 * 4]; };\n" + Grey, 1, "an array size must be" },
        { "five structs of 64 numbers", "struct S { mat4 m[4]; };\nvec4 effect(vec2 uv) { S s[5]; return picture(uv); }", 2, "256" },
        { "structs of 64 numbers, sizes after the type and the name", "struct S { mat4 m[4]; };\nvec4 effect(vec2 uv) { S[2] s[3]; return picture(uv); }", 2, "256" },
        { "five structs of 64 numbers in an array without a size", "struct S { mat4 m[4]; };\nvec4 effect(vec2 uv) { S s; S[] t = S[](s, s, s, s, s); return picture(uv); }", 2, "256" },
        { "a struct array type sized by an expression, its name also a variable's", "struct S { float a; };\nfloat g(float S) { return S; }\nvoid f(S[4 * 4]);\n" + Grey, 3, "an array size must be" },
        // an array without a size holds what its value holds
        { "600 numbers in an array without a size", "const float T[] = float[](" + string.Join(", ", Enumerable.Range(0, 600).Select(i => $"{i}.0")) + ");\n" + Grey, 1, "256" },
        { "257 numbers in an array type without a size", "const float[] T = float[](" + string.Join(", ", Enumerable.Range(0, 257).Select(i => $"{i}.0")) + ");\n" + Grey, 1, "256" },
        { "300 numbers in braces", "vec4 effect(vec2 uv) { float a[] = { " + string.Join(", ", Enumerable.Range(0, 300).Select(i => $"{i}.0")) + " }; return picture(uv) * a[0]; }", 1, "256" },
    };

    [Theory]
    [MemberData(nameof(Hostile5))]
    public void Texts_that_passed_fix_round_4_are_refused_with_their_line(string name, string text, int line, string word)
    {
        var error = Refused(text, $"Line {line}:");
        Assert.True(error.Contains(word, StringComparison.Ordinal), $"{name}: '{word}' is not in: {error}");
    }

    [Theory]
    [MemberData(nameof(AtTheLimits))]
    public void Texts_at_the_limits_are_accepted(string name, string text)
    {
        var result = CustomEffectSource.Check(text, out var error);
        Assert.True(result is not null, $"{name}: {error}");
    }

    [Fact]
    public void The_checker_writes_the_byte_order_mark_as_an_escape() =>
        Assert.DoesNotContain(((char)0xFEFF).ToString(), System.IO.File.ReadAllText(Path.Combine(SourceFolder(), "CustomEffectSource.cs")), StringComparison.Ordinal);

    static string SourceFolder([System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(RepositoryFolders.SourceFolder(here), "..", "..", "..", "..", "src", "Bolt", "Scene", "Effects"));

    [Fact]
    public void A_carriage_return_and_line_feed_ends_a_line_and_the_driver_gets_a_line_feed()
    {
        using var scope = new DeviceScope(out var fake);
        using var effect = Loaded("#define K 2.0\r\n" + Grey.ReplaceLineEndings("\r\n"));
        Assert.DoesNotContain('\r', fake.FragmentSources.Last());
    }

    [Fact]
    public void Names_the_engine_does_not_need_are_free_and_its_inputs_may_be_read()
    {
        using var scope = new DeviceScope(out _);
        using var effect = Loaded("""
            #define n 2.0
            uniform sampler2D uNoise;
            float d(float x) { return x * n; }
            vec4 effect(vec2 uv)
            {
                float x = uTime + uPictureSize.x + uDepthRange.y + uDepthScale + uOrthographic + uViewport.z + uArea.w;
                vec2 color = topDown(uv);
                return picture(uv) * d(x) * scratchTexel(uNoise).x;
            }
            """);
    }

    [Fact]
    public void Global_const_int_bounds_are_accepted_only_when_declared_once_before_use() =>
        Refused("vec4 effect(vec2 uv) { for (int i = 0; i < M; i++) { } return picture(uv); }\nconst int M = 4;", "Line 1", "M");

    [Fact]
    public void Echoed_names_are_cut_to_40_characters()
    {
        var name = new string('a', 5000);
        var error = Refused($"#define {name} x\n" + Grey, "Line 1");
        Assert.True(error.Length < 400, error);
        Assert.Contains(new string('a', 40) + "...", error, StringComparison.Ordinal);
        Assert.DoesNotContain(new string('a', 41), error, StringComparison.Ordinal);
    }

    [Fact]
    public void Setters_of_a_disposed_effect_throw_and_do_not_keep_the_texture()
    {
        using var scope = new DeviceScope(out _);
        var effect = Loaded("uniform float uF;\nuniform sampler2D uT;\nvec4 effect(vec2 uv) { return picture(uv) * uF * texture(uT, uv); }");
        var texture = WorldTexture.Create(4, 4);
        effect.SetTexture("uT", texture);
        effect.Dispose();
        Assert.Throws<ObjectDisposedException>(() => effect.SetFloat("uF", 1));
        Assert.Throws<ObjectDisposedException>(() => effect.SetVector("uF", Vector4.One, 2));
        Assert.Throws<ObjectDisposedException>(() => effect.SetColor("uF", Color.Red));
        Assert.Throws<ObjectDisposedException>(() => effect.SetTexture("uT", texture));
        texture.Free();
    }

    /// <summary>Pieces that can make every construct of the refuse list, and some that make good effects.</summary>
    static readonly string[] Pieces =
    [
        "#define K i\n", "#define N 4\n", "#define L (\n", "#define R )\n", "#if 0\n", "#endif\n", "#pragma x\n", "#\n", "#",
        "\r", "\r\n", "\v", "\f", "\n", " ", "(", ")", "{", "}", ";", "i = 0;", "K = 0;",
        "for (int i = 0; i < 4; i++) { (i) = 0; }", "for (int i = 0; i < 4; i++) { --(i); }",
        "for (int i = 0; i < 4; i++) { s += frexp(1.0, i); }", "for (int i = 0; i < 4; i++) { K = 0; }",
        "for (int i = 0; i < 4; i++) ", "for (int i = 0; i < N; i++) ", "for (int i = 0; i < 300; i++) ",
        "uniform sampler2D s;\n", "float f(float x) { return f(x); }\n", "vec4 effect(vec2 uv) { return picture(uv); }\n",
        "vec4 effect(vec2 uv) {", "return picture(uv);", "while (true) ", "uTexture0", "uTexture3", "discard;",
        "N", "K", "s", "1e+1e+", "int N = 9;\n", "float x = 1.0;",
        // fix round 2: a global initialised by a call, a struct-typed function, a function over the cap nobody calls
        "float g(float x) { return x; }\n", GlobalCall, StructTexture, OverCap, "for (;;) { }", "#define P +\n", "+P i",
        "gl_FragDepth = 0.0;",
    ];

    const string GlobalCall = "float gx = g(0.0);\n";
    const string StructTexture = "struct R { float a; } texture(sampler2D q, vec2 p) { R r; return r; }\n";
    const string OverCap = "float u(float x) { for (int i = 0; i < 128; i++) { for (int j = 0; j < 128; j++) { x += 1.0; } } for (int k = 0; k < 2; k++) { x += 1.0; } return x; }\n";

    /// <summary>The oracle: no accepted text holds any of these anywhere (words matched whole), nor
    /// <see cref="GlobalCall"/> at the outermost level, nor a lone carriage return, nor a # that does not start
    /// #define.</summary>
    static readonly string[] Forbidden =
    [
        "#if", "#endif", "#pragma", "\v", "\f", "while", "uTexture0", "uTexture3", "discard", "for (int i = 0; i < 4; i++) { (i) = 0; }", "for (int i = 0; i < 4; i++) { --(i); }",
        "for (int i = 0; i < 4; i++) { s += frexp(1.0, i); }", "for (int i = 0; i < 300",
        "return f(x)", "#define L (", "#define R )", "#define K i",
        StructTexture, OverCap, "for (;;)", "#define P +", "gl_FragDepth",
    ];

    [Fact]
    public void Random_texts_never_throw_and_none_holding_a_refused_construct_is_accepted()
    {
        var random = new Random(11);
        var accepted = 0;
        for (var n = 0; n < 20000; n++)
        {
            var text = new StringBuilder();
            if (random.Next(2) == 0) text.Append("vec4 effect(vec2 uv) { return picture(uv); }\n");
            var count = random.Next(1, 24);
            var globalCall = false;
            for (var k = 0; k < count; k++)
            {
                var piece = Pieces[random.Next(Pieces.Length)];
                // the pieces hold no comments, so counting braces gives the level a piece lands on
                var level = text.ToString().Count(c => c == '{') - text.ToString().Count(c => c == '}');
                if (piece == GlobalCall && level == 0) globalCall = true;
                text.Append(piece);
            }
            var source = text.ToString();
            var result = CustomEffectSource.Check(source, out var error);
            Assert.True(result is null == error is not null);
            if (result is null) continue;
            accepted++;
            Assert.False(globalCall, $"accepted a global initialised by a call: {source}");
            foreach (var f in Forbidden)
            {
                // whole words for words: "uTexture3int" is another name
                var pattern = (char.IsLetterOrDigit(f[0]) ? @"\b" : "") + System.Text.RegularExpressions.Regex.Escape(f) +
                              (char.IsLetterOrDigit(f[^1]) ? @"\b" : "");
                Assert.False(System.Text.RegularExpressions.Regex.IsMatch(source, pattern), $"accepted with '{f}': {source}");
            }
            Assert.False(System.Text.RegularExpressions.Regex.IsMatch(source, @"\r(?!\n)"), $"accepted a lone carriage return: {source}");
            Assert.False(System.Text.RegularExpressions.Regex.IsMatch(source, @"#(?!define )"), $"accepted a # that is not #define: {source}");
        }
        Assert.True(accepted > 100, $"only {accepted} texts were accepted: the property is not exercised");
    }

    /// <summary>Texts of the largest size allowed, built to make a careless checker slow.</summary>
    public static TheoryData<string> Slow => new()
    {
        "uniform list", "exponent chain", "open brackets", "loop chain", "functions", "long name", "defines", "statements",
        "call chain", "loops in a row", "nested loops in calls",
    };

    static string Fill(Func<int, string> piece, string start = "", string end = "")
    {
        var text = new StringBuilder(start);
        for (var i = 0; text.Length + end.Length + piece(i).Length < CustomEffect.MaxFileSize - 64; i++) text.Append(piece(i));
        return text.Append(end).ToString();
    }

    [Theory]
    [MemberData(nameof(Slow))]
    public void Any_text_of_the_largest_size_is_checked_within_2_seconds(string name)
    {
        var text = name switch
        {
            "uniform list" => Fill(i => $"a{i},", "uniform float ", "b;\n" + Grey),
            "exponent chain" => Fill(_ => "1e+", "vec4 effect(vec2 uv) { return vec4(", "1); }"),
            "open brackets" => Fill(_ => "("),
            "loop chain" => Fill(i => $"for (int i{i} = 0; i{i} < 2; i{i}++) ", "void f() {\n", "{ }\n}\n" + Grey),
            "functions" => Fill(i => $"float f{i}(float x) {{ return x; }}\n", "", Grey),
            "long name" => Fill(_ => "a", "float ", ";\n" + Grey),
            "defines" => Fill(i => $"#define D{i} {i}\n", "", Grey),
            "statements" => Fill(_ => "s += 1.0;\n", "vec4 effect(vec2 uv) { float s = 0.0;\n", "return picture(uv) * s; }"),
            "call chain" => Fill(i => $"float f{i + 1}(float x) {{ return f{i}(x); }}\n", "float f0(float x) { return x; }\n", Grey),
            "loops in a row" => Fill(i => $"for (int i{i} = 0; i{i} < 2; i{i}++) {{ s += 1.0; }}\n", "vec4 effect(vec2 uv) { float s = 0.0;\n", "return picture(uv) * s; }"),
            _ => Fill(i => $"float f{i}(float x) {{ for (int a = 0; a < 2; a++) {{ for (int b = 0; b < 2; b++) {{ x += f{Math.Max(0, i - 1)}(x); }} }} return x; }}\n", "", Grey),
        };
        Assert.True(Encoding.UTF8.GetByteCount(text) <= CustomEffect.MaxFileSize);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        CustomEffectSource.Check(text, out _);
        clock.Stop();
        output.WriteLine($"{name}: {clock.Elapsed.TotalMilliseconds:F0} ms");
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(2), $"{name}: {clock.Elapsed.TotalMilliseconds:F0} ms");
    }

    [Fact]
    public void Every_uniform_of_the_engines_header_may_not_be_declared()
    {
        var names = System.Text.RegularExpressions.Regex.Matches(EffectShader.Header, @"uniform\s+\w+\s+(\w+);").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(18, names.Count);
        foreach (var name in names)
        {
            Assert.True(CustomEffectSource.Internal.Contains(name) || CustomEffectSource.ReadableInputs.Contains(name), name);
            Refused($"uniform float {name};\n" + Grey, "Line 1", name);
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
