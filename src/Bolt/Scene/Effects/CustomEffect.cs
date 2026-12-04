using System.Numerics;
using System.Text;
using Bolt.Graphics.Gpu;

namespace Bolt.Scene;

/// <summary>
/// A camera effect written by the user in GLSL, loaded from a file (<see cref="Load"/>) or a text
/// (<see cref="FromSource"/>), with parameters set by name. Add it to <see cref="CameraEntity.Effects"/> like any other
/// effect. A file that cannot be used is not loaded: the loader returns null and says why; it never throws.
/// </summary>
/// <remarks>
/// <para><b>The file.</b> UTF-8 text of at most 256 KB holding, in any order, uniform declarations (the parameters),
/// helper functions, <c>#define</c> constants and one function</para>
/// <code>vec4 effect(vec2 uv)</code>
/// <para>that returns the new colour of the picture at <c>uv</c>. There is no <c>#version</c> line and no <c>main</c>:
/// the engine supplies both (GLSL 3.30 core). For example, a greyscale effect:</para>
/// <code>
/// uniform float uAmount;   // 0: unchanged, 1: grey
///
/// vec4 effect(vec2 uv)
/// {
///     vec4 c = picture(uv);
///     float g = dot(c.rgb, vec3(0.299, 0.587, 0.114));
///     return vec4(mix(c.rgb, vec3(g), uAmount), 1.0);
/// }
/// </code>
/// <para><b>What the text may use without declaring it.</b> <c>uv</c> is a place in the picture: pass it, moved as you
/// like, to <c>vec4 picture(vec2 uv)</c> (the picture so far; beyond the camera's rectangle its edge pixels repeat) and
/// to <c>float sceneDepth(vec2 uv)</c> (how far away what the camera drew there is, in world units; the camera's far
/// distance where it drew nothing). <c>vec2 topDown(vec2 uv)</c> is the same place counted from the picture's top-left
/// corner (0,0) to its bottom-right (1,1). <c>uPictureSize</c> (vec2) is the picture's size in pixels and <c>uTime</c>
/// (float) the world's time in seconds (<see cref="World.Time"/>). The other inputs of <see cref="EffectShader"/>
/// (<c>uViewport</c>, <c>uDepthRange</c> and so on) are there too.</para>
/// <para><b>Parameters</b> are uniforms of type <c>float</c>, <c>vec2</c>, <c>vec3</c>, <c>vec4</c> or
/// <c>sampler2D</c>, one value each (no arrays), with or without a starting value (<c>uniform float uAmount = 1.0;</c>).
/// They are set by name with <see cref="SetFloat"/>, <see cref="SetVector"/>, <see cref="SetColor"/> and
/// <see cref="SetTexture"/>. A parameter never set has its starting value, or 0; a texture never set (or freed) reads
/// as white.</para>
/// <para><b>Textures</b> (at most 6 <c>uniform sampler2D</c>) are sampled with <c>texture(name, place)</c>, with the
/// texture's own filter and wrap settings. A texture loaded from a file or made by the program is stored top-down, so
/// its places are counted like <c>topDown(uv)</c>:</para>
/// <list type="bullet">
/// <item>an overlay stretched over the whole picture: <c>texture(uOverlay, topDown(uv))</c>;</item>
/// <item>a noise texture repeated one texel per pixel from the picture's top-left corner (the texture must repeat, as
/// textures do unless made with clamp flags):
/// <c>texture(uNoise, topDown(uv) * uPictureSize / vec2(textureSize(uNoise, 0)))</c>.</item>
/// </list>
/// <para>A texture a camera renders into is stored bottom-up: sample it at <c>uv</c> instead of <c>topDown(uv)</c>.
/// Inside a loop or a branch that differs between pixels, use <c>textureLod(name, place, 0.0)</c>.</para>
/// <para><b>Alpha.</b> The picture keeps its own alpha: the alpha <c>effect</c> returns is ignored.</para>
/// <para><b>What is refused</b> (the file is not loaded, with an error naming the line): a file that is missing,
/// unreadable, larger than 256 KB, not UTF-8 text, or empty; characters beyond ASCII outside comments; a backslash;
/// <c>#version</c> and <c>#extension</c>; a <c>#define</c> with parameters, or one that is not a constant (only
/// numbers, <c>+ - * / %</c>, brackets, vector constructors and other <c>#define</c> constants), or of a name the
/// engine's own code uses; no <c>effect</c> function; any mention of <c>main</c>, <c>uTexture0</c> or
/// <c>uTexture1</c>; <c>out</c> and <c>inout</c> parameters; functions named <c>texture</c>, <c>textureLod</c>,
/// <c>textureSize</c>, <c>clamp</c> or <c>mix</c>; uniforms of other types, arrays and blocks; more than 6 textures;
/// <c>while</c> and <c>do</c> loops; and every <c>for</c> loop that cannot be proven to end (below). A text the graphics
/// driver does not compile or link (a syntax error, too many uniforms) is not loaded either: the error is the driver's
/// log, whose line numbers are those of the file.</para>
/// <para><b>Loops.</b> So that no file can hang the graphics card, a <c>for</c> loop must have the form
/// <c>for (int i = A; i &lt; B; i++)</c> (or <c>i &lt;= B</c>; <c>++i</c> or <c>i += C</c>), where A, B and C are
/// whole numbers written in decimal or <c>#define</c> constants defined once to such a number, B is at most 256, C at
/// least 1, and the loop does not change <c>i</c>. A loop whose body is a single statement holding an <c>if</c> needs
/// braces. Loops may be nested at most 16 deep, and all loops together, counting loops inside loops and in the
/// functions called (and calls themselves), may run at most 65536 times for one pixel: two loops of 256, one inside the
/// other.</para>
/// <para><b>Loading</b> compiles the program at once on the current graphics device (so a window must be open), on the
/// graphics thread. Each load makes a new, independent effect, with its own parameter values. Parameter values are kept
/// by the effect and sent before every pass, so they survive a program compiled again (after
/// <see cref="Effect.ReleaseGraphics"/> or on another graphics device).</para>
/// </remarks>
public sealed class CustomEffect : Effect
{
    /// <summary>The largest camera effect file or text, in bytes: 256 KB.</summary>
    public const int MaxFileSize = 256 * 1024;

    /// <summary>How many textures (<c>uniform sampler2D</c>) a camera effect may declare: 6.</summary>
    public const int MaxTextures = 6;

    readonly EffectShader _shader;
    readonly Dictionary<string, Parameter> _parameters = new(StringComparer.Ordinal);
    readonly Parameter[] _numbers;
    readonly Parameter[] _textures;   // in declaration order: unit 2 + index
    readonly Texture[] _bound;
    Texture? _white;
    IGpuDevice? _whiteDevice;

    sealed class Parameter(string name, int size)
    {
        public string Name { get; } = name;
        public int Size { get; } = size;   // 1..4 components, 0 for a texture
        public Vector4 Value;
        public bool HasValue;
        public WorldTexture? Texture;
    }

    CustomEffect(CustomEffectSource.Checked text)
    {
        _shader = CreateShader(text.Code);
        foreach (var u in text.Uniforms) _parameters[u.Name] = new Parameter(u.Name, u.Size);
        _numbers = [.. _parameters.Values.Where(p => p.Size > 0)];
        _textures = [.. text.Uniforms.Where(u => u.Size == 0).Select(u => _parameters[u.Name])];
        _bound = new Texture[_textures.Length];
    }

    /// <summary>
    /// Loads a camera effect from the GLSL file <paramref name="path"/> (see <see cref="CustomEffect"/> for what it holds)
    /// and compiles it on the current graphics device. Never throws.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="error">Null when loaded; otherwise why not, naming the file and, where there is one, the line.</param>
    /// <returns>The new effect, or null when the file is not loaded.</returns>
    public static CustomEffect? Load(string path, out string? error)
    {
        if (string.IsNullOrEmpty(path))
        {
            error = "No camera effect file was named.";
            return null;
        }
        byte[] bytes;
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                error = $"Camera effect file '{path}' was not found.";
                return null;
            }
            if (info.Length > MaxFileSize)
            {
                error = TooLarge(path, info.Length);
                return null;
            }
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var buffer = new byte[MaxFileSize + 1];   // the file may have grown since its length was read
            var length = 0;
            int read;
            while (length < buffer.Length && (read = stream.Read(buffer, length, buffer.Length - length)) > 0) length += read;
            if (length > MaxFileSize)
            {
                error = TooLarge(path, stream.Length);
                return null;
            }
            bytes = buffer[..length];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException)
        {
            error = $"Camera effect file '{path}' could not be read: {e.Message}";
            return null;
        }

        string text;
        try
        {
            text = new UTF8Encoding(false, true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            error = $"Camera effect file '{path}' is not text: its bytes are not UTF-8.";
            return null;
        }
        var effect = FromSource(text, out error);
        if (error is not null) error = $"Camera effect file '{path}': {error}";
        return effect;
    }

    static string TooLarge(string path, long length) =>
        $"Camera effect file '{path}' is {length} bytes; a camera effect file may be at most {MaxFileSize} bytes (256 KB).";

    /// <summary>
    /// Makes a camera effect from GLSL text, as <see cref="Load"/> does from a file's text, and compiles it on the
    /// current graphics device. Never throws.
    /// </summary>
    /// <param name="glsl">The text (see <see cref="CustomEffect"/>).</param>
    /// <param name="error">Null when made; otherwise why not, naming the line where there is one.</param>
    /// <returns>The new effect, or null.</returns>
    public static CustomEffect? FromSource(string glsl, out string? error)
    {
        if (glsl is null)
        {
            error = "No camera effect text was given.";
            return null;
        }
        if (glsl.Length > MaxFileSize || Encoding.UTF8.GetByteCount(glsl) > MaxFileSize)
        {
            error = $"The camera effect text is {Encoding.UTF8.GetByteCount(glsl)} bytes; a camera effect may be at most {MaxFileSize} bytes (256 KB).";
            return null;
        }
        if (CustomEffectSource.Check(glsl, out error) is not { } text) return null;
        if (GraphicsDevice.Current is null)
        {
            error = "The camera effect cannot be compiled: there is no graphics device (create a Window first).";
            return null;
        }
        var effect = new CustomEffect(text);
        try
        {
            effect._shader.Compile();
            return effect;
        }
        catch (ShaderException e)
        {
            error = $"The camera effect does not compile: {Shorten(e.Message)}";
        }
        catch (InvalidOperationException e)   // not on the graphics thread
        {
            error = $"The camera effect cannot be compiled: {e.Message}";
        }
        effect.Dispose();
        return null;
    }

    /// <summary>A driver's log cut to its first lines: one error repeated for 5000 uniforms is not worth 5000 lines.</summary>
    static string Shorten(string log)
    {
        const int Lines = 20, Characters = 4000;
        var lines = log.Split('\n');
        var kept = string.Join('\n', lines.Take(Lines));
        if (kept.Length > Characters) kept = kept[..Characters];
        return lines.Length > Lines ? $"{kept}\n({lines.Length - Lines} more lines of the driver's log left out)" : kept;
    }

    Parameter? Find(string name, bool texture) =>
        name is not null && _parameters.TryGetValue(name, out var p) && (p.Size == 0) == texture ? p : null;

    /// <summary>Sets the <c>float</c> parameter <paramref name="name"/>.</summary>
    /// <returns>False, changing nothing, when the effect has no <c>float</c> parameter of that name (names are
    /// case-sensitive) or <paramref name="value"/> is NaN or infinite.</returns>
    public bool SetFloat(string name, float value) => Store(Find(name, false), 1, new Vector4(value, 0, 0, 0));

    /// <summary>Sets a <c>vec2</c>, <c>vec3</c> or <c>vec4</c> parameter to the first <paramref name="components"/>
    /// components of <paramref name="value"/>.</summary>
    /// <param name="name">The parameter.</param>
    /// <param name="value">The value; components beyond <paramref name="components"/> are not used.</param>
    /// <param name="components">2, 3 or 4: the size of the parameter's vector.</param>
    /// <returns>False, changing nothing, when the effect has no parameter of that name with that many components, or a
    /// component used is NaN or infinite.</returns>
    public bool SetVector(string name, Vector4 value, int components) =>
        components is >= 2 and <= 4 && Store(Find(name, false), components, value);

    /// <summary>Sets a <c>vec3</c> parameter to a colour's red, green and blue, or a <c>vec4</c> one to all four
    /// channels, each 0..1 (255 is 1).</summary>
    /// <returns>False, changing nothing, when the effect has no <c>vec3</c> or <c>vec4</c> parameter of that name.</returns>
    public bool SetColor(string name, Color value)
    {
        var p = Find(name, false);
        return p is { Size: 3 or 4 } && Store(p, p.Size, new Vector4(value.R, value.G, value.B, value.A) / 255f);
    }

    static bool Store(Parameter? p, int components, Vector4 value)
    {
        if (p is null || p.Size != components) return false;
        for (var i = 0; i < components; i++)
            if (!float.IsFinite(value[i])) return false;
        (p.Value, p.HasValue) = (value, true);
        return true;
    }

    /// <summary>
    /// Sets the texture parameter (<c>uniform sampler2D</c>) <paramref name="name"/> to frame 0 of
    /// <paramref name="texture"/>, or to white with null. The effect does not keep the texture alive: once the handle
    /// given is freed (<see cref="WorldTexture.Free"/>), the parameter reads as white.
    /// </summary>
    /// <returns>False, changing nothing, when the effect has no texture parameter of that name, or the texture is a cube
    /// map, the scene texture or already freed.</returns>
    public bool SetTexture(string name, WorldTexture? texture)
    {
        var p = Find(name, true);
        if (p is null) return false;
        if (texture is not null && (texture.IsFreed || texture.IsReleased || texture.IsCube || texture.IsSceneTexture)) return false;
        p.Texture = texture;
        return true;
    }

    /// <inheritdoc/>
    protected override void Apply(EffectPass pass)
    {
        foreach (var p in _numbers)
        {
            if (!p.HasValue) continue;
            var v = p.Value;
            switch (p.Size)
            {
                case 1: _shader.Set(p.Name, v.X); break;
                case 2: _shader.Set(p.Name, new Vector2(v.X, v.Y)); break;
                case 3: _shader.Set(p.Name, new Vector3(v.X, v.Y, v.Z)); break;
                default: _shader.Set(p.Name, v); break;
            }
        }
        try
        {
            for (var k = 0; k < _textures.Length; k++)
            {
                var p = _textures[k];
                _shader.Set(p.Name, 2 + k);
                if (p.Texture is { } t && (t.IsFreed || t.IsReleased)) p.Texture = null;
                _bound[k] = p.Texture?.GetFrame() ?? White();
            }
            pass.Draw(_shader, _bound);
        }
        finally
        {
            Array.Clear(_bound);   // the textures are not kept reachable
        }
    }

    /// <summary>A 1x1 white texture on the current device, made when first needed there.</summary>
    Texture White()
    {
        var device = GraphicsDevice.Require();
        if (_white is { IsDisposed: false } white && ReferenceEquals(_whiteDevice, device)) return white;
        _white?.Abandon();   // of another device: its GPU object went with it
        (_white, _whiteDevice) = (Texture.Create(1, 1, [Color.White]), device);
        return _white;
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        foreach (var p in _textures) p.Texture = null;
        if (_white is null) return;
        if (ReferenceEquals(_whiteDevice, GraphicsDevice.Current)) _white.Dispose();
        else _white.Abandon();
        _white = null;
    }
}

/// <summary>
/// The checks of a <see cref="CustomEffect"/>'s text before it reaches the driver (see the remarks of
/// <see cref="CustomEffect"/> for what is refused), and what the text declares. Works on the text with comments blanked
/// and on its tokens, without running the preprocessor: what cannot be proven safe that way is refused.
/// </summary>
internal static class CustomEffectSource
{
    /// <summary>The largest bound of a <c>for</c> loop.</summary>
    public const int MaxLoopBound = 256;

    /// <summary>How many loop runs (and calls) one pixel may make in all.</summary>
    public const long MaxWork = 65536;

    /// <summary>How deep loops may be nested.</summary>
    public const int MaxNesting = 16;

    /// <summary>How deep functions may call each other (the scan's own recursion stays bounded).</summary>
    public const int MaxCallDepth = 64;

    /// <summary>A parameter: <see cref="Size"/> 1..4 components, or 0 for a texture.</summary>
    public sealed record Uniform(string Name, int Size);

    /// <summary>A text that passed: <see cref="Code"/> is what the driver gets (comments blanked, line for line).</summary>
    public sealed record Checked(string Code, IReadOnlyList<Uniform> Uniforms);

    enum Kind { Word, Number, Symbol }

    readonly record struct Token(Kind Kind, string Text, int Line);

    sealed class Refusal(string message) : Exception(message);

    sealed record Loop(int Line, long Count, int BodyStart, int BodyEnd);

    sealed record Macro(int Count, long? Value);

    static readonly HashSet<string> Precisions = ["highp", "mediump", "lowp"];

    static readonly HashSet<string> Constructors =
    [
        "float", "int", "uint", "bool", "vec2", "vec3", "vec4", "ivec2", "ivec3", "ivec4", "uvec2", "uvec3", "uvec4",
        "bvec2", "bvec3", "bvec4", "mat2", "mat3", "mat4", "true", "false",
    ];

    static readonly HashSet<string> Keywords =
    [
        "for", "while", "do", "if", "else", "switch", "case", "default", "break", "continue", "return", "discard",
        "uniform", "in", "out", "inout", "const", "struct", "void", "precision", "layout", "highp", "mediump", "lowp",
        "sampler2D", "samplerCube", "flat", "smooth", "centroid", "invariant",
    ];

    /// <summary>Built-in functions the engine's own code calls: a user function of that name could replace them.</summary>
    static readonly HashSet<string> EngineBuiltIns = ["texture", "textureLod", "textureSize", "clamp", "mix"];

    static readonly HashSet<string> AssignOps = ["=", "+=", "-=", "*=", "/=", "%=", "<<=", ">>=", "&=", "|=", "^=", "++", "--"];

    static readonly string[] Symbols3 = ["<<=", ">>="];

    static readonly string[] Symbols2 = ["++", "--", "+=", "-=", "*=", "/=", "%=", "<=", ">=", "==", "!=", "&&", "||", "^^", "<<", ">>", "&=", "|=", "^="];

    // after the symbol tables: it tokenizes the header with them
    /// <summary>Names of the engine's own code (header and main), which a <c>#define</c> would change.</summary>
    static readonly HashSet<string> EngineNames = MakeEngineNames();

    static HashSet<string> MakeEngineNames()
    {
        var names = new HashSet<string>(StringComparer.Ordinal)
        {
            "main", "effect", "fragColor", "vUv", "uPassMap", "uKeepAlpha", "mix", "texture", "uTexture0", "vec4",
            "color", "rgb", "xy", "zw", "a",
        };
        var tokens = new List<Token>();
        Tokenize(EffectShader.Header, 1, tokens);
        foreach (var t in tokens)
            if (t.Kind == Kind.Word) names.Add(t.Text);
        return names;
    }

    /// <summary>Checks <paramref name="text"/>; null and an error when it is refused.</summary>
    public static Checked? Check(string text, out string? error)
    {
        try
        {
            error = null;
            return Run(text);
        }
        catch (Refusal r)
        {
            error = r.Message;
            return null;
        }
    }

    static Checked Run(string text)
    {
        if (text.Length > 0 && text[0] == '﻿') text = text[1..];
        if (string.IsNullOrWhiteSpace(text)) throw new Refusal("The camera effect is empty: it must define vec4 effect(vec2 uv).");
        var code = Blank(text);

        // directives and tokens, line by line
        var tokens = new List<Token>();
        var macros = new Dictionary<string, Macro>(StringComparer.Ordinal);
        var undefined = new HashSet<string>(StringComparer.Ordinal);
        var lines = code.Split('\n');
        for (var n = 0; n < lines.Length; n++)
        {
            var line = lines[n];
            var trimmed = line.TrimStart(' ', '\t', '\r', '\v', '\f');
            if (trimmed.StartsWith('#')) Directive(trimmed[1..], n + 1, macros, undefined);
            else Tokenize(line, n + 1, tokens);
        }

        var match = Match(tokens);
        foreach (var t in tokens)
        {
            if (t.Kind != Kind.Word) continue;
            switch (t.Text)
            {
                case "while" or "do":
                    throw new Refusal($"Line {t.Line}: {t.Text} loops are not allowed: use a for loop with an int counter and a bound of at most {MaxLoopBound}.");
                case "main":
                    throw new Refusal($"Line {t.Line}: main is not allowed: the engine supplies main; define vec4 effect(vec2 uv) instead.");
                case "uTexture0" or "uTexture1":
                    throw new Refusal($"Line {t.Line}: {t.Text} is not allowed: read the picture with picture(uv) and its depth with sceneDepth(uv).");
                case "out" or "inout":
                    throw new Refusal($"Line {t.Line}: {t.Text} parameters are not allowed (a function could change a loop counter through one).");
            }
        }

        // what the outermost level declares
        var uniforms = new List<Uniform>();
        var functions = new Dictionary<string, List<(int Start, int End)>>(StringComparer.Ordinal);
        for (var i = 0; i < tokens.Count; i++)
        {
            var t = tokens[i];
            if (t.Text == "uniform" && t.Kind == Kind.Word) i = Declaration(tokens, match, i, uniforms);
            else if (t.Text == "{")
            {
                if (i >= 2 && tokens[i - 1].Text == ")" && match[i - 1] >= 1 && tokens[match[i - 1] - 1] is { Kind: Kind.Word } name)
                {
                    if (EngineBuiltIns.Contains(name.Text))
                        throw new Refusal($"Line {name.Line}: a function named {name.Text} is not allowed: it would replace the built-in {name.Text} that the engine's own code uses.");
                    if (!functions.TryGetValue(name.Text, out var bodies)) functions[name.Text] = bodies = [];
                    bodies.Add((i + 1, match[i]));
                }
                i = match[i];
            }
            else if (t.Text is "(" or "[") i = match[i];
        }
        var textures = uniforms.Count(u => u.Size == 0);
        if (textures > CustomEffect.MaxTextures)
            throw new Refusal($"The camera effect declares {textures} textures (uniform sampler2D); at most {CustomEffect.MaxTextures} are allowed.");
        if (!functions.ContainsKey("effect"))
            throw new Refusal("There is no function vec4 effect(vec2 uv): a camera effect must define it.");

        // every loop, then the work of effect
        var ends = new Dictionary<int, int>();
        var loops = new Dictionary<int, Loop>();
        for (var i = 0; i < tokens.Count; i++)
            if (tokens[i] is { Kind: Kind.Word, Text: "for" }) loops[i] = ParseLoop(tokens, match, ends, macros, undefined, i);
        var work = new Work(tokens, functions, loops);
        if (work.Function("effect", 0) > MaxWork)
            throw new Refusal($"The camera effect's loops and calls run more than {MaxWork} times for one pixel; at most {MaxWork} are allowed (as two loops of 256, one inside the other).");

        return new Checked(code, uniforms);
    }

    /// <summary>The text with comments turned into spaces (newlines kept, so lines stay where they were); refuses
    /// control characters anywhere, and characters beyond ASCII and backslashes outside comments.</summary>
    static string Blank(string text)
    {
        var line = 1;
        foreach (var c in text)
        {
            if (c == '\n') line++;
            else if ((c < 0x20 && c is not ('\t' or '\r' or '\v' or '\f')) || c == 0x7F)
                throw new Refusal($"Line {line} holds the control character 0x{(int)c:X2}: this is not text.");
        }
        var result = new StringBuilder(text.Length);
        line = 1;
        var n = text.Length;
        for (var i = 0; i < n;)
        {
            var c = text[i];
            var next = i + 1 < n ? text[i + 1] : '\0';
            if (c == '/' && next == '/')
            {
                while (i < n && text[i] != '\n')
                {
                    result.Append(text[i] == '\r' ? '\r' : ' ');
                    i++;
                }
            }
            else if (c == '/' && next == '*')
            {
                var start = line;
                result.Append("  ");
                i += 2;
                while (i < n && !(text[i] == '*' && i + 1 < n && text[i + 1] == '/'))
                {
                    if (text[i] == '\n') line++;
                    result.Append(text[i] is '\n' or '\r' ? text[i] : ' ');
                    i++;
                }
                if (i >= n) throw new Refusal($"Line {start}: a /* comment is not closed.");
                result.Append("  ");
                i += 2;
            }
            else
            {
                if (c == '\n') line++;
                else if (c > 127)
                {
                    var shown = char.IsHighSurrogate(c) && i + 1 < n ? text.Substring(i, 2) : c.ToString();
                    throw new Refusal($"Line {line}: the character '{shown}' is allowed only in comments.");
                }
                else if (c == '\\')
                    throw new Refusal($"Line {line}: a backslash is not allowed (GLSL has no use for one outside comments).");
                result.Append(c);
                i++;
            }
        }
        return result.ToString();
    }

    /// <summary>A preprocessor line, <paramref name="rest"/> following its <c>#</c>.</summary>
    static void Directive(string rest, int line, Dictionary<string, Macro> macros, HashSet<string> undefined)
    {
        rest = rest.TrimStart(' ', '\t');
        var word = new string([.. rest.TakeWhile(IsWordChar)]);
        rest = rest[word.Length..];
        switch (word)
        {
            case "version":
                throw new Refusal($"Line {line}: #version is not allowed: the engine supplies the version line.");
            case "extension":
                throw new Refusal($"Line {line}: #extension is not allowed: camera effects are GLSL 3.30 core, without extensions.");
            case "undef":
                undefined.Add(new string([.. rest.TrimStart(' ', '\t').TakeWhile(IsWordChar)]));
                return;
            case "define":
                break;
            default:
                return;
        }
        rest = rest.TrimStart(' ', '\t');
        var name = new string([.. rest.TakeWhile(IsWordChar)]);
        if (name.Length == 0) return;   // the driver says what is wrong
        var body = rest[name.Length..];
        if (body.StartsWith('('))
            throw new Refusal($"Line {line}: #define {name}( with parameters is not allowed: a #define may only name a constant.");
        if (EngineNames.Contains(name))
            throw new Refusal($"Line {line}: #define {name} is not allowed: {name} is a name the engine's own code uses.");
        if (Keywords.Contains(name) || Constructors.Contains(name))
            throw new Refusal($"Line {line}: #define {name} is not allowed: {name} is a word of GLSL itself.");
        var tokens = new List<Token>();
        Tokenize(body, line, tokens);
        foreach (var t in tokens)
        {
            var allowed = t.Kind switch
            {
                Kind.Number => true,
                Kind.Symbol => t.Text is "+" or "-" or "*" or "/" or "%" or "(" or ")" or ",",
                _ => Constructors.Contains(t.Text) || macros.ContainsKey(t.Text),
            };
            if (!allowed)
                throw new Refusal($"Line {line}: #define {name} must be a constant (numbers, + - * / %, brackets, vector constructors and other #define constants), but it holds '{t.Text}'.");
        }
        long? value = tokens.Count == 1 && Integer(tokens[0].Text, out var v) ? v : null;
        macros[name] = new Macro(macros.TryGetValue(name, out var known) ? known.Count + 1 : 1, value);
    }

    static bool IsWordChar(char c) => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_';

    /// <summary>A whole number in decimal without a suffix or leading zeros.</summary>
    static bool Integer(string text, out long value)
    {
        value = 0;
        if (text.Length == 0 || text.Length > 9 || (text.Length > 1 && text[0] == '0')) return false;
        foreach (var c in text)
        {
            if (c is < '0' or > '9') return false;
            value = value * 10 + (c - '0');
        }
        return true;
    }

    static void Tokenize(string text, int line, List<Token> tokens)
    {
        var n = text.Length;
        for (var i = 0; i < n;)
        {
            var c = text[i];
            if (c == '\n') { line++; i++; continue; }
            if (char.IsWhiteSpace(c)) { i++; continue; }
            var start = i;
            if (c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or '_')
            {
                while (i < n && IsWordChar(text[i])) i++;
                tokens.Add(new Token(Kind.Word, text[start..i], line));
            }
            else if (c is >= '0' and <= '9' || (c == '.' && i + 1 < n && text[i + 1] is >= '0' and <= '9'))
            {
                while (i < n)
                {
                    if (IsWordChar(text[i]) || text[i] == '.') i++;
                    else if (text[i] is '+' or '-' && text[i - 1] is 'e' or 'E' && !text.AsSpan(start, i - start).Contains('x')
                             && !text.AsSpan(start, i - start).Contains('X')) i++;
                    else break;
                }
                tokens.Add(new Token(Kind.Number, text[start..i], line));
            }
            else
            {
                var length = 1;
                if (i + 3 <= n && Array.IndexOf(Symbols3, text.Substring(i, 3)) >= 0) length = 3;
                else if (i + 2 <= n && Array.IndexOf(Symbols2, text.Substring(i, 2)) >= 0) length = 2;
                i += length;
                tokens.Add(new Token(Kind.Symbol, text[start..i], line));
            }
        }
    }

    /// <summary>For every bracket, the index of its partner (-1 for other tokens).</summary>
    static int[] Match(List<Token> tokens)
    {
        var match = new int[tokens.Count];
        Array.Fill(match, -1);
        var open = new Stack<int>();
        for (var i = 0; i < tokens.Count; i++)
        {
            var t = tokens[i].Text;
            if (tokens[i].Kind != Kind.Symbol) continue;
            if (t is "(" or "[" or "{") open.Push(i);
            else if (t is ")" or "]" or "}")
            {
                var opening = t == ")" ? "(" : t == "]" ? "[" : "{";
                if (open.Count == 0) throw new Refusal($"Line {tokens[i].Line}: this {t} has no {opening} before it.");
                var o = open.Pop();
                if (tokens[o].Text != opening) throw new Refusal($"Line {tokens[o].Line}: this {tokens[o].Text} is not closed.");
                (match[o], match[i]) = (i, o);
            }
        }
        if (open.Count > 0)
        {
            var o = open.Pop();
            throw new Refusal($"Line {tokens[o].Line}: this {tokens[o].Text} is not closed.");
        }
        return match;
    }

    static string At(List<Token> tokens, int i) => i >= 0 && i < tokens.Count ? tokens[i].Text : "";

    /// <summary>A uniform declaration at <paramref name="i"/>; returns the index of its <c>;</c>.</summary>
    static int Declaration(List<Token> tokens, int[] match, int i, List<Uniform> uniforms)
    {
        var line = tokens[i].Line;
        var j = i + 1;
        if (Precisions.Contains(At(tokens, j))) j++;
        var type = At(tokens, j);
        var size = type switch { "float" => 1, "vec2" => 2, "vec3" => 3, "vec4" => 4, "sampler2D" => 0, _ => -1 };
        j++;
        while (true)
        {
            var name = j < tokens.Count ? tokens[j] : default;
            var after = At(tokens, j + 1);
            if (size < 0 || name.Kind != Kind.Word || after is not (";" or "," or "="))
            {
                var shown = string.Join(" ", tokens.Skip(i).Take(Math.Max(2, j + 2 - i)).Select(t => t.Text).TakeWhile(t => t is not (";" or "{")));
                throw new Refusal($"Line {line}: '{shown}' is not allowed: camera effect parameters are uniforms of type float, vec2, vec3, vec4 or sampler2D, one value each (no arrays, structs or blocks).");
            }
            if (!uniforms.Exists(u => u.Name == name.Text)) uniforms.Add(new Uniform(name.Text, size));
            j++;
            if (At(tokens, j) == "=")   // a starting value, up to the next , or ;
            {
                j++;
                while (j < tokens.Count && At(tokens, j) is not ("," or ";"))
                    j = match[j] >= 0 && At(tokens, j) is "(" or "[" or "{" ? match[j] + 1 : j + 1;
            }
            if (At(tokens, j) == ",") { j++; continue; }
            return j;   // the ; (or the end: the driver says what is wrong)
        }
    }

    /// <summary>Checks the <c>for</c> loop at <paramref name="i"/>: its count of runs and its body.</summary>
    static Loop ParseLoop(List<Token> tokens, int[] match, Dictionary<int, int> ends, Dictionary<string, Macro> macros,
        HashSet<string> undefined, int i)
    {
        var line = tokens[i].Line;
        string counter = "i";
        Refusal Fail(string why) => new(
            $"Line {line}: this for loop cannot be proven to end: {why}. Write for (int i = A; i < B; i++) (or ++i, or i += C) " +
            $"with whole numbers or #define constants A, B and C, B at most {MaxLoopBound} and C at least 1, and leave i unchanged in the loop.");

        if (At(tokens, i + 1) != "(") throw Fail("for must be followed by (");
        var close = match[i + 1];
        var parts = new List<List<Token>> { new() };
        for (var k = i + 2; k < close; k++)
        {
            if (tokens[k].Text == ";") { parts.Add([]); continue; }
            parts[^1].Add(tokens[k]);
            if (match[k] > k) // a bracket inside the header: keep it whole
                for (var m = k + 1; m <= match[k]; m++) parts[^1].Add(tokens[m]);
            if (match[k] > k) k = match[k];
        }
        if (parts.Count != 3) throw Fail("its header must have three parts separated by ;");

        long Constant(Token t, string what)
        {
            if (t.Kind == Kind.Number)
                return Integer(t.Text, out var v) ? v : throw Fail($"its {what} {t.Text} is not a whole number written in decimal");
            if (t.Kind == Kind.Word && macros.TryGetValue(t.Text, out var m))
            {
                if (undefined.Contains(t.Text)) throw Fail($"its {what} {t.Text} is #undef'd somewhere");
                if (m.Count > 1) throw Fail($"its {what} {t.Text} is defined more than once");
                return m.Value ?? throw Fail($"its {what} {t.Text} is not defined as a whole number");
            }
            throw Fail($"its {what} {t.Text} is not a whole number or a #define constant");
        }

        var init = parts[0];
        var s = init.Count > 0 && Precisions.Contains(init[0].Text) ? 1 : 0;
        if (init.Count - s != 4 || init[s].Text != "int" || init[s + 1].Kind != Kind.Word || init[s + 2].Text != "=")
            throw Fail("the counter must be declared as int i = A");
        counter = init[s + 1].Text;
        var from = Constant(init[s + 3], "start");

        var cond = parts[1];
        if (cond.Count != 3 || cond[0].Text != counter || cond[1].Text is not ("<" or "<="))
            throw Fail($"the condition must be {counter} < B or {counter} <= B");
        var bound = Constant(cond[2], "bound");
        if (bound > MaxLoopBound)
            throw Fail(cond[2].Text == bound.ToString(System.Globalization.CultureInfo.InvariantCulture)
                ? $"its bound {bound} is more than {MaxLoopBound}"
                : $"its bound {cond[2].Text} ({bound}) is more than {MaxLoopBound}");

        var incr = parts[2];
        long step;
        if (incr.Count == 2 && ((incr[0].Text == counter && incr[1].Text == "++") || (incr[0].Text == "++" && incr[1].Text == counter))) step = 1;
        else if (incr.Count == 3 && incr[0].Text == counter && incr[1].Text == "+=")
        {
            step = Constant(incr[2], "step");
            if (step < 1) throw Fail($"its step {counter} += {incr[2].Text} must be at least 1");
        }
        else throw Fail($"the step must be {counter}++, ++{counter} or {counter} += C");

        var span = bound - from + (cond[1].Text == "<=" ? 1 : 0);
        var count = span <= 0 ? 0 : (span + step - 1) / step;

        var bodyStart = close + 1;
        var bodyEnd = StatementEnd(tokens, match, ends, bodyStart);
        if (At(tokens, bodyStart) is not ("{" or "for"))
            for (var k = bodyStart; k < bodyEnd; k++)
                if (tokens[k].Text is "if" or "else" or "switch")
                    throw Fail("its body must be in braces { } when it holds an if, else or switch");
        for (var k = bodyStart; k < bodyEnd; k++)
            if (tokens[k].Text == counter && tokens[k].Kind == Kind.Word && (AssignOps.Contains(At(tokens, k + 1)) || At(tokens, k - 1) is "++" or "--"))
                throw Fail($"the loop changes {counter}");
        return new Loop(line, count, bodyStart, bodyEnd);
    }

    /// <summary>Where the statement that starts at <paramref name="start"/> ends (the index after it): a block, a
    /// chain of loops ending in one, or up to its <c>;</c>.</summary>
    static int StatementEnd(List<Token> tokens, int[] match, Dictionary<int, int> ends, int start)
    {
        if (ends.TryGetValue(start, out var known)) return known;
        var chain = new List<int>();
        var k = start;
        while (At(tokens, k) == "for" && At(tokens, k + 1) == "(" && !ends.ContainsKey(k))
        {
            chain.Add(k);
            k = match[k + 1] + 1;
        }
        int end;
        if (ends.TryGetValue(k, out var e)) end = e;
        else if (At(tokens, k) == "{") end = match[k] + 1;
        else
        {
            end = k;
            while (end < tokens.Count && tokens[end].Text != ";")
            {
                if (tokens[end].Text is "{" or "}") break;
                end = match[end] > end ? match[end] + 1 : end + 1;
            }
            if (At(tokens, end) != ";") throw new Refusal($"Line {(k < tokens.Count ? tokens[k].Line : tokens[^1].Line)}: a statement here has no ; at its end.");
            end++;
        }
        ends[k] = end;
        foreach (var c in chain) ends[c] = end;
        ends[start] = end;
        return end;
    }

    /// <summary>How many loop runs and calls a function or a stretch of tokens makes, at most; saturates above
    /// <see cref="MaxWork"/>.</summary>
    sealed class Work(List<Token> tokens, Dictionary<string, List<(int Start, int End)>> functions, Dictionary<int, Loop> loops)
    {
        readonly Dictionary<string, long> _known = new(StringComparer.Ordinal);
        readonly HashSet<string> _busy = new(StringComparer.Ordinal);

        public long Function(string name, int depth)
        {
            if (_known.TryGetValue(name, out var w)) return w;
            if (depth > MaxCallDepth)
                throw new Refusal($"Functions call each other more than {MaxCallDepth} deep (through {name}).");
            if (!_busy.Add(name)) return 1;   // recursion: GLSL refuses it, and the driver says so
            long most = 1;
            foreach (var (start, end) in functions[name]) most = Math.Max(most, Range(start, end, 0, depth));
            _busy.Remove(name);
            return _known[name] = most;
        }

        long Range(int start, int end, int nesting, int depth)
        {
            long sum = 0;
            for (var k = start; k < end;)
            {
                var t = tokens[k];
                if (t.Kind == Kind.Word && t.Text == "for" && loops.TryGetValue(k, out var loop))
                {
                    if (nesting + 1 > MaxNesting) throw new Refusal($"Line {loop.Line}: loops are nested more than {MaxNesting} deep.");
                    var inner = loop.Count * Range(loop.BodyStart, loop.BodyEnd, nesting + 1, depth);
                    if (inner > MaxWork)
                        throw new Refusal($"Line {loop.Line}: the loops here run more than {MaxWork} times in all for one pixel (counting loops inside loops and in the functions called); at most {MaxWork} are allowed, as two loops of 256 one inside the other.");
                    sum += inner;
                    k = Math.Max(loop.BodyEnd, k + 1);
                }
                else
                {
                    if (t.Kind == Kind.Word && functions.ContainsKey(t.Text) && At(tokens, k + 1) == "(")
                        sum += Function(t.Text, depth + 1);
                    k++;
                }
                if (sum > MaxWork) return MaxWork + 1;
            }
            return Math.Max(1, sum);
        }
    }
}
