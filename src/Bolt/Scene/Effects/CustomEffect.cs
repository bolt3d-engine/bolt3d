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
/// <para><b>The file.</b> UTF-8 text of at most 64 KB holding, in any order, uniform declarations (the parameters),
/// <c>#define</c> constants, helper functions and one function</para>
/// <code>vec4 effect(vec2 uv)</code>
/// <para>that returns the new colour of the picture at <c>uv</c>. There is no <c>#version</c> line and no <c>main</c>:
/// the engine supplies both (GLSL 3.30 core). For example, a blur across the picture tinted by a texture:</para>
/// <code>
/// #define TAPS 8                 // a constant: a #define comes before every use of its name
/// uniform float uRadius;         // pixels; set with SetFloat("uRadius", 4)
/// uniform sampler2D uTint;       // set with SetTexture("uTint", texture); white until set
///
/// vec4 effect(vec2 uv)
/// {
///     vec3 sum = vec3(0.0);
///     for (int i = 0; i &lt; TAPS; i++)
///     {
///         vec2 offset = vec2(float(i) - float(TAPS - 1) * 0.5, 0.0) * uRadius / uPictureSize;
///         sum += picture(uv + offset).rgb;
///     }
///     vec3 tint = texture(uTint, topDown(uv)).rgb;
///     return vec4(sum / float(TAPS) * tint, 1.0);
/// }
/// </code>
/// <para><b>What the text may use without declaring it.</b> <c>uv</c> is a place in the picture: pass it, moved as you
/// like, to <c>vec4 picture(vec2 uv)</c> (the picture so far; beyond the camera's rectangle its edge pixels repeat) and
/// to <c>float sceneDepth(vec2 uv)</c> (how far away what the camera drew there is, in world units; the camera's far
/// distance where it drew nothing). <c>vec2 topDown(vec2 uv)</c> is the same place counted from the picture's top-left
/// corner (0,0) to its bottom-right (1,1); <c>scratch</c> and <c>scratchTexel</c> are there too. Inputs that may be
/// read: <c>uPictureSize</c> (vec2, the picture's size in pixels), <c>uTime</c> (float, the world's time in seconds,
/// <see cref="World.Time"/>), <c>uDepthRange</c>, <c>uDepthScale</c>, <c>uOrthographic</c>, <c>uViewport</c> and
/// <c>uArea</c> (see <see cref="EffectShader"/>). These names, and <c>texture</c>, <c>textureLod</c>,
/// <c>textureSize</c>, <c>clamp</c> and <c>mix</c>, may not be declared or <c>#define</c>d by the file.</para>
/// <para><b>Parameters</b> are uniforms of type <c>float</c>, <c>vec2</c>, <c>vec3</c>, <c>vec4</c> or
/// <c>sampler2D</c>, one value each (no arrays, structs or blocks), at most 64, with or without a starting value
/// (<c>uniform float uAmount = 1.0;</c>). They are set by name with <see cref="SetFloat"/>, <see cref="SetVector"/>,
/// <see cref="SetColor"/> and <see cref="SetTexture"/>. A parameter never set has its starting value, or 0.</para>
/// <para><b>Textures</b> (at most 6 <c>uniform sampler2D</c>) are sampled with <c>texture(name, place)</c>, with the
/// texture's own filter and wrap settings; one never set, or whose handle was freed, reads as white. A texture loaded
/// from a file or made by the program is stored top-down, so its places are counted like <c>topDown(uv)</c>:</para>
/// <list type="bullet">
/// <item>an overlay stretched over the whole picture: <c>texture(uOverlay, topDown(uv))</c>;</item>
/// <item>a noise texture repeated one texel per pixel from the picture's top-left corner (the texture must repeat, as
/// textures do unless made with clamp flags):
/// <c>texture(uNoise, topDown(uv) * uPictureSize / vec2(textureSize(uNoise, 0)))</c>.</item>
/// </list>
/// <para>A texture a camera renders into is stored bottom-up: sample it at <c>uv</c> instead of <c>topDown(uv)</c>.
/// Inside a loop or a branch that differs between pixels, use <c>textureLod(name, place, 0.0)</c>.</para>
/// <para><b>Alpha.</b> The picture keeps its own alpha: the alpha <c>effect</c> returns is ignored. Every pixel gets a
/// colour: <c>discard</c> is not allowed.</para>
/// <para><b>Loops.</b> So that no file can hang the graphics card, every loop is a <c>for</c> loop inside a function,
/// of the form <c>for (int i = A; i &lt; B; i++)</c>, where the condition may also be <c>i &lt;= B</c> and the step
/// <c>++i</c> or <c>i += C</c>. Each of A, B and C is a whole number written in decimal (<c>16</c>), a <c>#define</c>
/// constant defined as one (<c>#define N 16</c>), or a global <c>const int N = 16;</c> declared once before the loop and
/// whose name is declared nowhere else. A may also be one of these after a minus sign (<c>-1</c>, <c>-N</c>) and lies from
/// -256 to 256; B is at most 256; C is at least 1. So <c>for (int x = -1; x &lt;= 1; x++)</c> and
/// <c>for (int i = -N; i &lt;= N; i++)</c> are fine. The loop may not change <c>i</c> (no assignment, <c>++</c> or
/// <c>--</c> on it, in brackets or not, no swizzle or index on it, and it is not passed to <c>frexp</c>, <c>modf</c> or
/// the other built-ins that write an argument). A loop body that is not in braces is one simple statement (no
/// <c>if</c>, <c>else</c> or <c>switch</c>). Loops are nested at most 16 deep, and all loops together, counting loops
/// inside loops and in the functions called (and the calls themselves), run at most 16384 times for one pixel: two loops
/// of 128, one inside the other. <c>while</c> and <c>do</c> loops and recursion are not allowed; functions call each
/// other at most 64 deep, and a file has at most 256 functions.</para>
/// <para><b>Texture reads.</b> All reads together may happen at most 4096 times for one pixel (a kernel of 64x64):
/// every call of <c>picture</c>, <c>sceneDepth</c>, <c>scratch</c> and of a <c>texture...</c> or <c>texelFetch...</c>
/// built-in counts 1, times the runs of the loops around it, and through the functions that make it. At most 500 reads
/// may be written in the file (each call written counted once): write a loop instead of a long list. The limits on
/// runs and reads hold for every function, called or not.</para>
/// <para><b>Size.</b> At most 2000 statements (each <c>;</c> outside a <c>for</c> loop's brackets), each of at most 2000
/// words and signs; <c>if</c> and <c>else</c> nested at most 64 deep without braces, and at most 64 <c>else if</c> in
/// one chain. Every function, once the graphics driver unrolls its loops, is at most 100,000 statements: each statement
/// counts once per run of the loops around it (a loop that runs 0 times counts once), and through the functions it
/// calls; 16384 runs around 6 statements is near the limit. Arrays hold at most 256 elements (a table of 256 numbers
/// written out fits in one statement): all the sizes of one declaration multiplied, each a whole number or a constant,
/// as a loop's bound (a <c>#define</c> may put the number in brackets); an array without a size holds the values
/// written for it, counted the same way. A struct holds at most 256 numbers: a float, int or bool counts 1, a
/// <c>vec3</c> 3, a <c>mat4</c> 16, an array field its elements, a struct field what that struct holds; an array of
/// structs counts every number (four structs of 64 numbers are at the limit), and a struct is defined on its own, not
/// inside another. The arrays of the whole file hold at most 16384 numbers together
/// (<c>CustomEffectSource.MaxArrayNumbers</c>): each counts its elements times the numbers of one (a <c>vec4</c> 4, a
/// <c>mat4</c> 16), so four <c>mat4 m[256]</c> are the limit. Every name declared counts, local, global, parameter,
/// struct field or function result: with a type that has sizes, each name is such an array, with or without brackets
/// of its own (<c>mat4[4] a, b</c> holds 128 numbers, <c>mat4[16] a[16]</c> 4096); an array constructor
/// (<c>float[5](...)</c>) counts too. An index is any expression. With these
/// limits, the worst texts we could build compiled in 0.8 to 1.8 seconds on the test machine (NVIDIA, Windows); other
/// drivers may take longer.</para>
/// <para><b>Outside functions.</b> A global's value holds only numbers, operators, constructors of built-in types
/// (<c>vec3(...)</c>) and constants: no calls (a global's value is worked out for every pixel, before <c>effect</c>).
/// Define a struct on its own, not as a function's return type (<c>struct R { float a; };</c> then <c>R f()</c>).
/// <c>layout</c>, global <c>in</c> declarations, uniforms inside functions or structs, and <c>gl_FragDepth</c>,
/// <c>gl_FragData</c> and <c>gl_SampleMask</c> are refused: an effect changes only the colour of the picture.</para>
/// <para><b>Directives.</b> The only directive is <c>#define NAME value</c> at the start of a line, where the value is
/// one constant operand: a number (<c>8</c>, <c>3.14159</c>), an earlier <c>#define</c> constant, a bracket
/// (<c>(2.0 * PI)</c>, <c>(-1.0)</c>) or a constructor call (<c>vec3(1.0, 0.5, 0.0)</c>), holding only numbers,
/// <c>+ - * / %</c>, brackets, commas, constructors and earlier constants. A <c>#define</c> has no parameters, comes before
/// every use of its name, is defined once, and its name is not declared as anything else. <c>#if</c>,
/// <c>#ifdef</c>, <c>#undef</c>, <c>#pragma</c>, <c>#line</c>, <c>#extension</c>, <c>#version</c> and every other
/// directive are refused, and so is a <c>#</c> anywhere else, and C's digraphs and trigraphs (<c>%:</c>, <c>&lt;%</c>,
/// <c>??=</c> and the like). A constant does not follow a name directly (<c>h M</c> is refused: write <c>h(M)</c>).</para>
/// <para><b>Text.</b> Characters beyond ASCII only in comments; no backslash; white space is spaces and tabs; a line
/// ends with a line feed (or a carriage return and line feed); a <c>/* */</c> comment over several lines may not touch
/// a <c>#define</c> line. Brackets nest at most 64 deep. <c>main</c>, <c>uTexture0</c> to <c>uTexture7</c> and the
/// engine's other internal names (<c>uPassMap</c>, <c>uKeepAlpha</c>, <c>uTexture0BottomUp</c>, <c>vUv</c>,
/// <c>fragColor</c>) may not appear, and <c>out</c> and <c>inout</c> parameters are not allowed.</para>
/// <para><b>Not loaded.</b> A file that breaks a rule above, or is missing, unreadable, larger than 64 KB, not UTF-8 or
/// empty, or has no <c>effect</c> function, is not loaded: the error names the file and the line. A text the graphics
/// driver does not compile or link (a syntax error, a type error) is not loaded either: the error holds the driver's
/// log (its first 20 lines), whose line numbers are those of the file.</para>
/// <para><b>Loading</b> compiles the program at once on the current graphics device (so a window must be open), on the
/// graphics thread. Each load makes a new, independent effect, with its own parameter values. Parameter values are kept
/// by the effect and sent before every pass, so they survive a program compiled again (after
/// <see cref="Effect.ReleaseGraphics"/> or on another graphics device).</para>
/// <para><b>What the rules promise.</b> The checker refuses what it cannot prove bounded and reading the picture only
/// through the engine's helpers, and it has been attacked twice by reviewers looking for ways around it. It is a guard
/// against mistakes and against the known ways of hiding an endless loop, not a proof for every graphics driver: an
/// effect file is part of the program, and its author answers for it as for the program's own code.</para>
/// </remarks>
public sealed class CustomEffect : Effect
{
    /// <summary>The largest camera effect file or text, in bytes: 64 KB.</summary>
    public const int MaxFileSize = 64 * 1024;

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
        $"Camera effect file '{path}' is {length} bytes; a camera effect file may be at most {MaxFileSize} bytes (64 KB).";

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
            error = $"The camera effect text is {Encoding.UTF8.GetByteCount(glsl)} bytes; a camera effect may be at most {MaxFileSize} bytes (64 KB).";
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

    Parameter? Find(string name, bool texture)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return name is not null && _parameters.TryGetValue(name, out var p) && (p.Size == 0) == texture ? p : null;
    }

    /// <summary>Sets the <c>float</c> parameter <paramref name="name"/>.</summary>
    /// <returns>False, changing nothing, when the effect has no <c>float</c> parameter of that name (names are
    /// case-sensitive) or <paramref name="value"/> is NaN or infinite.</returns>
    /// <exception cref="ObjectDisposedException">The effect was disposed.</exception>
    public bool SetFloat(string name, float value) => Store(Find(name, false), 1, new Vector4(value, 0, 0, 0));

    /// <summary>Sets a <c>vec2</c>, <c>vec3</c> or <c>vec4</c> parameter to the first <paramref name="components"/>
    /// components of <paramref name="value"/>.</summary>
    /// <param name="name">The parameter.</param>
    /// <param name="value">The value; components beyond <paramref name="components"/> are not used.</param>
    /// <param name="components">2, 3 or 4: the size of the parameter's vector.</param>
    /// <returns>False, changing nothing, when the effect has no parameter of that name with that many components, or a
    /// component used is NaN or infinite.</returns>
    /// <exception cref="ObjectDisposedException">The effect was disposed.</exception>
    public bool SetVector(string name, Vector4 value, int components)
    {
        var p = Find(name, false);
        return components is >= 2 and <= 4 && Store(p, components, value);
    }

    /// <summary>Sets a <c>vec3</c> parameter to a colour's red, green and blue, or a <c>vec4</c> one to all four
    /// channels, each 0..1 (255 is 1).</summary>
    /// <returns>False, changing nothing, when the effect has no <c>vec3</c> or <c>vec4</c> parameter of that name.</returns>
    /// <exception cref="ObjectDisposedException">The effect was disposed.</exception>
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
    /// <exception cref="ObjectDisposedException">The effect was disposed.</exception>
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
