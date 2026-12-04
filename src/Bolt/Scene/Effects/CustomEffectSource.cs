using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Bolt.Scene;

/// <summary>
/// The checks of a <see cref="CustomEffect"/>'s text before it reaches the graphics driver (the remarks of
/// <see cref="CustomEffect"/> list them as a user reads them), and what the text declares.
/// </summary>
/// <remarks>
/// <para><b>Principle.</b> The checker and the driver must see the same program, and whatever the checker cannot
/// prove bounded (every loop ends, after a known number of runs) and clamped (the picture is read only through the
/// engine's helpers, every texture is one the effect binds) is refused, with its line. So the checker does not
/// interpret anything the driver might read differently: the only directive is <c>#define</c>, whose value is a
/// balanced constant defined before any use of its name (so replacing the name by its value changes neither the
/// brackets nor the words the checks look at); line ends and white space are those both agree on; and every limit
/// (sizes, depths, counts) is checked on everything, called or not.</para>
/// <para>Every scan is linear in the text, or linear times a small bound (16 nested loops), so any text of 256 KB is
/// checked quickly.</para>
/// </remarks>
internal static partial class CustomEffectSource
{
    /// <summary>The largest bound of a <c>for</c> loop.</summary>
    public const int MaxLoopBound = 256;

    /// <summary>How many loop runs (and calls) one pixel may make in all.</summary>
    public const long MaxWork = 16384;

    /// <summary>How deep loops may be nested.</summary>
    public const int MaxNesting = 16;

    /// <summary>How deep brackets <c>( [ {</c> may be nested.</summary>
    public const int MaxBracketDepth = 64;

    /// <summary>How deep functions may call each other.</summary>
    public const int MaxCallDepth = 64;

    /// <summary>How many functions (definitions) a text may have.</summary>
    public const int MaxFunctions = 256;

    /// <summary>How many uniforms (parameters) a text may declare.</summary>
    public const int MaxUniforms = 64;

    const int MaxShown = 40;

    /// <summary>A parameter: <see cref="Size"/> 1..4 components, or 0 for a texture.</summary>
    public sealed record Uniform(string Name, int Size);

    /// <summary>A text that passed: <see cref="Code"/> is what the driver gets (comments blanked line for line, line
    /// ends as line feeds).</summary>
    public sealed record Checked(string Code, IReadOnlyList<Uniform> Uniforms);

    enum Kind { Word, Number, Symbol }

    readonly record struct Token(Kind Kind, string Text, int Line);

    sealed class Refusal(string message) : Exception(message);

    sealed record Loop(int Line, long Count, int BodyStart, int BodyEnd);

    sealed record Macro(int Line, long? Value);

    sealed record Constant(int Count, int Index, long? Value);

    sealed record Function(string Name, int Line, int Start, int End);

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

    /// <summary>The helpers of <see cref="EffectShader.Header"/>.</summary>
    internal static readonly HashSet<string> HeaderFunctions = ["picture", "sceneDepth", "scratch", "scratchTexel", "topDown"];

    /// <summary>Inputs of <see cref="EffectShader.Header"/> an effect may read (never declare).</summary>
    internal static readonly HashSet<string> ReadableInputs =
        ["uPictureSize", "uTime", "uDepthRange", "uDepthScale", "uOrthographic", "uViewport", "uArea"];

    /// <summary>Names of the engine an effect may not even mention: the picture and depth (read through the clamped
    /// helpers), the textures bound behind the effect's own samplers, the chain's own inputs, and <c>main</c>.</summary>
    internal static readonly HashSet<string> Internal =
    [
        "uTexture0", "uTexture1", "uTexture2", "uTexture3", "uTexture4", "uTexture5", "uTexture6", "uTexture7",
        "uTexture0BottomUp", "uPassMap", "uKeepAlpha", "vUv", "fragColor", "main",
    ];

    /// <summary>Built-in functions the engine's helpers and <c>main</c> call (for the clamp and the kept alpha): a
    /// user declaration of that name could replace them.</summary>
    static readonly HashSet<string> EngineBuiltIns = ["texture", "textureLod", "textureSize", "clamp", "mix"];

    /// <summary>Built-in functions with an <c>out</c> parameter: a loop counter passed to one could be changed.</summary>
    static readonly HashSet<string> OutBuiltIns = ["frexp", "modf", "imulExtended", "umulExtended", "uaddCarry", "usubBorrow"];

    static readonly HashSet<string> AssignOps = ["=", "+=", "-=", "*=", "/=", "%=", "<<=", ">>=", "&=", "|=", "^=", "++", "--"];

    static readonly HashSet<string> Symbols3 = ["<<=", ">>="];

    static readonly HashSet<string> Symbols2 = ["++", "--", "+=", "-=", "*=", "/=", "%=", "<=", ">=", "==", "!=", "&&", "||", "^^", "<<", ">>", "&=", "|=", "^="];

    /// <summary>Checks <paramref name="text"/>; null and an error when it is refused. Never throws.</summary>
    public static Checked? Check(string text, out string? error)
    {
        try
        {
            error = null;
            return new Scan(text).Run();
        }
        catch (Refusal r)
        {
            error = r.Message;
            return null;
        }
    }

    /// <summary>A name or word of the file as it appears in an error: at most 40 characters.</summary>
    static string Show(string text) => text.Length <= MaxShown ? text : text[..MaxShown] + "...";

    static string CodePoint(string text, int i) =>
        char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])
            ? $"U+{char.ConvertToUtf32(text[i], text[i + 1]):X4}"
            : $"U+{(int)text[i]:X4}";

    /// <summary>A GLSL 3.30 integer (decimal, octal, hex, optional u) or floating-point literal (optional f).</summary>
    [GeneratedRegex(@"^(?:(?:[0-9]+\.[0-9]*|\.[0-9]+)(?:[eE][+-]?[0-9]+)?[fF]?|[0-9]+[eE][+-]?[0-9]+[fF]?|0[xX][0-9a-fA-F]+[uU]?|[0-9]+[uU]?)$")]
    private static partial Regex NumberLiteral();

    static bool IsWordChar(char c) => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_';

    static bool IsWordStart(char c) => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or '_';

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

    /// <summary>The tokens of one line (no line ends in <paramref name="text"/>). Numbers are read as C's
    /// preprocessing numbers (letters, digits, dots and a sign after <c>e</c>), as the driver's preprocessor reads them.</summary>
    static void Tokenize(string text, int line, List<Token> tokens)
    {
        var n = text.Length;
        for (var i = 0; i < n;)
        {
            var c = text[i];
            if (c is ' ' or '\t') { i++; continue; }
            var start = i;
            if (IsWordStart(c))
            {
                while (i < n && IsWordChar(text[i])) i++;
                tokens.Add(new Token(Kind.Word, text[start..i], line));
            }
            else if (c is >= '0' and <= '9' || (c == '.' && i + 1 < n && text[i + 1] is >= '0' and <= '9'))
            {
                i++;
                while (i < n)
                {
                    if (IsWordChar(text[i]) || text[i] == '.') i++;
                    else if (text[i] is '+' or '-' && text[i - 1] is 'e' or 'E') i++;
                    else break;
                }
                var number = text[start..i];
                if (!NumberLiteral().IsMatch(number))   // a driver might read it as several words
                    throw new Refusal($"Line {line}: '{Show(number)}' is not a GLSL number (a number is read the same way by every driver only when it is well formed).");
                tokens.Add(new Token(Kind.Number, number, line));
            }
            else
            {
                var length = 1;
                if (i + 3 <= n && Symbols3.Contains(text.Substring(i, 3))) length = 3;
                else if (i + 2 <= n && Symbols2.Contains(text.Substring(i, 2))) length = 2;
                i += length;
                tokens.Add(new Token(Kind.Symbol, text[start..i], line));
            }
        }
    }

    static Refusal LoopRefusal(int line, string why) => new(
        $"Line {line}: this for loop cannot be proven to end: {why}. Write for (int i = A; i < B; i++) (or ++i, or i += C) " +
        $"with whole numbers or #define constants A, B and C, B at most {MaxLoopBound} and C at least 1, and leave i unchanged in the loop.");

    /// <summary>One check of one text.</summary>
    sealed class Scan(string text)
    {
        readonly List<Token> _tokens = [];
        readonly Dictionary<string, Macro> _macros = new(StringComparer.Ordinal);
        readonly Dictionary<string, int> _firstUse = new(StringComparer.Ordinal);    // word -> line of its first use in code
        readonly Dictionary<string, int> _declared = new(StringComparer.Ordinal);    // word -> how often it is declared
        readonly Dictionary<string, Constant> _constants = new(StringComparer.Ordinal);
        readonly Dictionary<string, List<Function>> _functions = new(StringComparer.Ordinal);
        readonly List<Function> _order = [];
        readonly Dictionary<int, int> _ends = [];
        readonly Dictionary<int, Loop> _loops = [];
        readonly Dictionary<string, long> _work = new(StringComparer.Ordinal);
        readonly Dictionary<string, int> _heights = new(StringComparer.Ordinal);   // the longest chain of calls from a function
        readonly HashSet<string> _busy = new(StringComparer.Ordinal);
        int[] _match = [];

        string At(int i) => i >= 0 && i < _tokens.Count ? _tokens[i].Text : "";

        public Checked Run()
        {
            if (text.Length > 0 && text[0] == '﻿') text = text[1..];
            if (text.Trim(' ', '\t', '\r', '\n').Length == 0)
                throw new Refusal("The camera effect is empty: it must define vec4 effect(vec2 uv).");
            var code = Blank(out var touched);

            var lines = code.Split('\n');
            for (var n = 0; n < lines.Length; n++)
            {
                var trimmed = lines[n].TrimStart(' ', '\t');
                if (trimmed.StartsWith('#'))
                {
                    if (touched.Contains(n + 1))
                        throw new Refusal($"Line {n + 1}: a /* comment that runs over several lines may not touch a #define line.");
                    Directive(trimmed[1..], n + 1);
                    continue;
                }
                var from = _tokens.Count;
                Tokenize(lines[n], n + 1, _tokens);
                for (var k = from; k < _tokens.Count; k++)
                {
                    var t = _tokens[k];
                    if (t.Text == "#") throw new Refusal($"Line {t.Line}: # is allowed only at the start of a #define line.");
                    if (t.Kind == Kind.Word) _firstUse.TryAdd(t.Text, t.Line);
                }
            }

            _match = Match();
            Words();
            var uniforms = Outermost();
            foreach (var f in _order) Work(f.Name);
            if (Work("effect") > MaxWork)
                throw new Refusal($"The camera effect's loops and calls run more than {MaxWork} times for one pixel; at most {MaxWork} are allowed (as two loops of 128, one inside the other).");
            return new Checked(code, uniforms);
        }

        /// <summary>The text with comments turned into spaces (line ends kept, so lines stay where they were) and every
        /// carriage return + line feed as a line feed. Refuses control characters, lone carriage returns, vertical tabs
        /// and form feeds anywhere, and characters beyond ASCII and backslashes outside comments.
        /// <paramref name="touched"/>: the lines a comment over several lines touches.</summary>
        string Blank(out HashSet<int> touched)
        {
            var line = 1;
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c == '\n') line++;
                else if (c == '\r')
                {
                    if (i + 1 >= text.Length || text[i + 1] != '\n')
                        throw new Refusal($"Line {line}: a carriage return (U+000D) must be followed by a line feed: GLSL would end a line there.");
                }
                else if ((c < 0x20 && c != '\t') || c == 0x7F)
                    throw new Refusal($"Line {line}: the control character U+{(int)c:X4} is not allowed: this is not text (only spaces, tabs and line ends may separate words).");
            }
            var source = text.Replace("\r\n", "\n", StringComparison.Ordinal);
            touched = [];
            var result = new StringBuilder(source.Length);
            line = 1;
            var n = source.Length;
            for (var i = 0; i < n;)
            {
                var c = source[i];
                var next = i + 1 < n ? source[i + 1] : '\0';
                if (c == '/' && next == '/')
                {
                    while (i < n && source[i] != '\n')
                    {
                        result.Append(' ');
                        i++;
                    }
                }
                else if (c == '/' && next == '*')
                {
                    var start = line;
                    result.Append("  ");
                    i += 2;
                    while (i < n && !(source[i] == '*' && i + 1 < n && source[i + 1] == '/'))
                    {
                        if (source[i] == '\n') line++;
                        result.Append(source[i] == '\n' ? '\n' : ' ');
                        i++;
                    }
                    if (i >= n) throw new Refusal($"Line {start}: a /* comment is not closed.");
                    result.Append("  ");
                    i += 2;
                    if (line > start)
                        for (var l = start; l <= line; l++) touched.Add(l);
                }
                else
                {
                    if (c == '\n') line++;
                    else if (c > 127) throw new Refusal($"Line {line}: the character {CodePoint(source, i)} is allowed only in comments.");
                    else if (c == '\\') throw new Refusal($"Line {line}: a backslash is not allowed (GLSL has no use for one outside comments).");
                    result.Append(c);
                    i++;
                }
            }
            return result.ToString();
        }

        /// <summary>A preprocessor line, <paramref name="rest"/> following its <c>#</c>: only <c>#define</c> of a constant.</summary>
        void Directive(string rest, int line)
        {
            rest = rest.TrimStart(' ', '\t');
            var word = new string([.. rest.TakeWhile(IsWordChar)]);
            if (word.Length == 0)
                throw new Refusal($"Line {line}: # is allowed only as #define at the start of a line.");
            if (word != "define")
                throw new Refusal(word is "version" ? $"Line {line}: #version is not allowed: the engine supplies the version line."
                    : $"Line {line}: #{Show(word)} is not allowed: the only directive a camera effect may use is #define (of a constant).");
            rest = rest[word.Length..];
            if (!rest.StartsWith(' ') && !rest.StartsWith('\t'))
                throw new Refusal($"Line {line}: #define needs a name.");
            rest = rest.TrimStart(' ', '\t');
            var name = new string([.. rest.TakeWhile(IsWordChar)]);
            if (name.Length == 0 || !IsWordStart(name[0]))
                throw new Refusal($"Line {line}: #define needs a name.");
            var shown = Show(name);
            var body = rest[name.Length..];
            if (body.StartsWith('('))
                throw new Refusal($"Line {line}: #define {shown}( with parameters is not allowed: a #define may only name a constant.");
            if (Internal.Contains(name) || HeaderFunctions.Contains(name) || ReadableInputs.Contains(name) || EngineBuiltIns.Contains(name) || name == "effect")
                throw new Refusal($"Line {line}: #define {shown} is not allowed: {shown} is one of the engine's own names (a helper, an input or a built-in function the engine's code relies on, or effect).");
            if (Keywords.Contains(name) || Constructors.Contains(name))
                throw new Refusal($"Line {line}: #define {shown} is not allowed: {shown} is a word of GLSL itself.");
            if (_macros.ContainsKey(name))
                throw new Refusal($"Line {line}: #define {shown} is defined more than once.");
            if (_firstUse.TryGetValue(name, out var used))
                throw new Refusal($"Line {line}: #define {shown} comes after {shown} is used on line {used}: a #define must come before every use of its name.");

            var tokens = new List<Token>();
            Tokenize(body, line, tokens);
            if (tokens.Count == 0) throw new Refusal($"Line {line}: #define {shown} has no value: a #define must name a constant.");
            var depth = 0;
            foreach (var t in tokens)
            {
                string? wrong = null;
                switch (t.Kind)
                {
                    case Kind.Number: break;
                    case Kind.Word:
                        if (!Constructors.Contains(t.Text) && !_macros.ContainsKey(t.Text)) wrong = t.Text;
                        break;
                    default:
                        if (t.Text == "(") depth++;
                        else if (t.Text == ")") { if (--depth < 0) wrong = ")"; }
                        else if (t.Text == ",") { if (depth == 0) wrong = ","; }
                        else if (t.Text is not ("+" or "-" or "*" or "/" or "%")) wrong = t.Text;
                        break;
                }
                if (wrong is not null)
                    throw new Refusal($"Line {line}: #define {shown} must be a constant (numbers, + - * / %, balanced ( ), vector constructors and earlier #define constants), but it holds '{Show(wrong)}'.");
            }
            if (depth != 0)
                throw new Refusal($"Line {line}: #define {shown} must be a constant, but its ( is not closed: the brackets of a #define must balance.");
            _macros[name] = new Macro(line, tokens.Count == 1 && Integer(tokens[0].Text, out var v) ? v : null);
        }

        /// <summary>For every bracket, the index of its partner (-1 for other tokens); refuses unbalanced brackets and
        /// brackets nested more than 64 deep.</summary>
        int[] Match()
        {
            var match = new int[_tokens.Count];
            Array.Fill(match, -1);
            var open = new Stack<int>();
            for (var i = 0; i < _tokens.Count; i++)
            {
                if (_tokens[i].Kind != Kind.Symbol) continue;
                var t = _tokens[i].Text;
                if (t is "(" or "[" or "{")
                {
                    if (t == "{" && open.Count > 0)
                    {
                        // a block inside a function body, or the body of if / for / switch; never braces inside ( ) or [ ],
                        // nor a function defined inside another (both would hide a function from the checks)
                        var outer = _tokens[open.Peek()].Text;
                        if (outer != "{")
                            throw new Refusal($"Line {_tokens[i].Line}: braces {{ }} inside {outer} {(outer == "(" ? ")" : "]")} are not allowed.");
                        if (At(i - 1) == ")" && match[i - 1] >= 1 && At(match[i - 1] - 1) is not ("if" or "for" or "switch" or "while"))
                            throw new Refusal($"Line {_tokens[i].Line}: a function may be defined only at the outermost level, not inside another.");
                    }
                    open.Push(i);
                    if (open.Count > MaxBracketDepth)
                        throw new Refusal($"Line {_tokens[i].Line}: brackets are nested more than {MaxBracketDepth} deep.");
                }
                else if (t is ")" or "]" or "}")
                {
                    var opening = t == ")" ? "(" : t == "]" ? "[" : "{";
                    if (open.Count == 0) throw new Refusal($"Line {_tokens[i].Line}: this {t} has no {opening} before it.");
                    var o = open.Pop();
                    if (_tokens[o].Text != opening) throw new Refusal($"Line {_tokens[o].Line}: this {_tokens[o].Text} is not closed.");
                    (match[o], match[i]) = (i, o);
                }
            }
            if (open.Count > 0)
            {
                var o = open.Pop();
                throw new Refusal($"Line {_tokens[o].Line}: this {_tokens[o].Text} is not closed.");
            }
            return match;
        }

        /// <summary>Whether the word at <paramref name="k"/> is being declared (a variable, parameter, function, struct
        /// or field): it follows another word (a type), or a comma outside round brackets (a declaration list).</summary>
        bool IsDeclared(int k, int roundDepth)
        {
            if (k == 0) return false;
            var before = _tokens[k - 1];
            return before.Kind == Kind.Word ? before.Text is not ("return" or "case" or "else") : before.Text == "," && roundDepth == 0;
        }

        /// <summary>Words that are refused wherever they are, and names that may not be declared.</summary>
        void Words()
        {
            var round = 0;
            for (var k = 0; k < _tokens.Count; k++)
            {
                var t = _tokens[k];
                if (t.Text == "(") round++;
                else if (t.Text == ")") round--;
                if (t.Kind != Kind.Word) continue;
                var name = t.Text;
                switch (name)
                {
                    case "while" or "do":
                        throw new Refusal($"Line {t.Line}: {name} loops are not allowed: use a for loop with an int counter and a bound of at most {MaxLoopBound}.");
                    case "discard":
                        throw new Refusal($"Line {t.Line}: discard is not allowed: a camera effect returns a colour for every pixel.");
                    case "main":
                        throw new Refusal($"Line {t.Line}: main is not allowed: the engine supplies main; define vec4 effect(vec2 uv) instead.");
                    case "uTexture0" or "uTexture1":
                        throw new Refusal($"Line {t.Line}: {name} is not allowed: read the picture with picture(uv) and its depth with sceneDepth(uv).");
                    case "out" or "inout":
                        throw new Refusal($"Line {t.Line}: {name} parameters are not allowed (a function could change a loop counter through one).");
                }
                if (Internal.Contains(name))
                    throw new Refusal(name.StartsWith("uTexture", StringComparison.Ordinal) && name.Length == 9
                        ? $"Line {t.Line}: {name} is not allowed: declare a uniform sampler2D of your own and set it with SetTexture."
                        : $"Line {t.Line}: {name} is not allowed: it belongs to the engine's own code.");
                if (!IsDeclared(k, round)) continue;
                _declared[name] = _declared.GetValueOrDefault(name) + 1;
                if (EngineBuiltIns.Contains(name))
                    throw new Refusal($"Line {t.Line}: {name} may not be declared: it would replace the built-in {name} that the engine's own code relies on.");
                if (HeaderFunctions.Contains(name) || ReadableInputs.Contains(name))
                    throw new Refusal($"Line {t.Line}: {name} may not be declared: it is one of the engine's own names (a helper or an input every camera effect can use).");
                if (_macros.ContainsKey(name))
                    throw new Refusal($"Line {t.Line}: {Show(name)} is a #define constant and cannot be declared.");
            }
        }

        /// <summary>What the outermost level declares: uniforms, global constants, functions; refuses loops outside
        /// functions, too many uniforms or functions, too many textures and a missing <c>effect</c>.</summary>
        List<Uniform> Outermost()
        {
            var uniforms = new List<Uniform>();
            var names = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < _tokens.Count; i++)
            {
                var t = _tokens[i];
                if (t.Kind == Kind.Word && t.Text == "uniform") i = Declaration(i, uniforms, names);
                else if (t.Kind == Kind.Word && t.Text == "const" && At(i + 1) == "int" && i + 5 < _tokens.Count
                         && _tokens[i + 2].Kind == Kind.Word && At(i + 3) == "=" && At(i + 5) == ";")
                {
                    var name = _tokens[i + 2].Text;
                    long? value = Integer(At(i + 4), out var v) ? v : null;
                    _constants[name] = _constants.TryGetValue(name, out var known) ? known with { Count = known.Count + 1 } : new Constant(1, i + 2, value);
                }
                else if (t.Text == "{")
                {
                    if (i >= 2 && At(i - 1) == ")" && _match[i - 1] >= 1 && _tokens[_match[i - 1] - 1] is { Kind: Kind.Word } name)
                    {
                        if (_order.Count == MaxFunctions)
                            throw new Refusal($"Line {name.Line}: more than {MaxFunctions} functions: a camera effect may define at most {MaxFunctions}.");
                        var f = new Function(name.Text, name.Line, i + 1, _match[i]);
                        _order.Add(f);
                        if (!_functions.TryGetValue(name.Text, out var bodies)) _functions[name.Text] = bodies = [];
                        bodies.Add(f);
                    }
                    i = _match[i];
                }
                else if (t.Text is "(" or "[") i = _match[i];
                else if (t.Kind == Kind.Word && t.Text == "for")
                    throw new Refusal($"Line {t.Line}: a for loop outside a function is not allowed.");
            }
            // every loop is inside a function body (those at the outermost level were refused above; those inside other
            // braces, such as a struct's, are refused here)
            var f2 = 0;
            for (var i = 0; i < _tokens.Count; i++)
            {
                if (_tokens[i] is not { Kind: Kind.Word, Text: "for" }) continue;
                while (f2 < _order.Count && _order[f2].End < i) f2++;
                if (f2 == _order.Count || _order[f2].Start > i)
                    throw new Refusal($"Line {_tokens[i].Line}: a for loop outside a function is not allowed.");
            }
            var textures = uniforms.Count(u => u.Size == 0);
            if (textures > CustomEffect.MaxTextures)
                throw new Refusal($"The camera effect declares {textures} textures (uniform sampler2D); at most {CustomEffect.MaxTextures} are allowed.");
            if (!_functions.ContainsKey("effect"))
                throw new Refusal("There is no function vec4 effect(vec2 uv): a camera effect must define it.");
            return uniforms;
        }

        /// <summary>A uniform declaration at <paramref name="i"/>; returns the index of its <c>;</c>.</summary>
        int Declaration(int i, List<Uniform> uniforms, HashSet<string> names)
        {
            var line = _tokens[i].Line;
            var j = i + 1;
            if (Precisions.Contains(At(j))) j++;
            var type = At(j);
            var size = type switch { "float" => 1, "vec2" => 2, "vec3" => 3, "vec4" => 4, "sampler2D" => 0, _ => -1 };
            j++;
            while (true)
            {
                var name = j < _tokens.Count ? _tokens[j] : default;
                var after = At(j + 1);
                if (size < 0 || name.Kind != Kind.Word || after is not (";" or "," or "="))
                {
                    var shown = string.Join(" ", _tokens.Skip(i).Take(Math.Min(6, Math.Max(2, j + 2 - i))).Select(t => t.Text).TakeWhile(t => t is not (";" or "{")));
                    throw new Refusal($"Line {line}: '{Show(shown)}' is not allowed: camera effect parameters are uniforms of type float, vec2, vec3, vec4 or sampler2D, one value each (no arrays, structs or blocks).");
                }
                if (names.Add(name.Text))
                {
                    uniforms.Add(new Uniform(name.Text, size));
                    if (uniforms.Count > MaxUniforms)
                        throw new Refusal($"Line {name.Line}: more than {MaxUniforms} uniforms: a camera effect may declare at most {MaxUniforms} parameters.");
                }
                j++;
                if (At(j) == "=")   // a starting value, up to the next , or ;
                {
                    j++;
                    while (j < _tokens.Count && At(j) is not ("," or ";"))
                        j = _match[j] > j ? _match[j] + 1 : j + 1;
                }
                if (At(j) == ",") { j++; continue; }
                return j;   // the ; (or the end: the driver says what is wrong)
            }
        }

        /// <summary>How many loop runs and calls function <paramref name="name"/> makes, at most (saturating above
        /// <see cref="MaxWork"/>); checks its loops on the way. Refuses recursion and calls nested too deep.</summary>
        long Work(string name)
        {
            if (_work.TryGetValue(name, out var w)) return w;
            if (!_functions.TryGetValue(name, out var bodies)) return 1;
            if (_busy.Contains(name))
                throw new Refusal($"Line {bodies[0].Line}: the function {Show(name)} calls itself (directly or through other functions; overloads of one name count as one function): recursion is not allowed.");
            _busy.Add(name);
            long most = 1;
            var height = 0;
            foreach (var f in bodies) most = Math.Max(most, Range(f.Start, f.End, 0, ref height));
            _busy.Remove(name);
            if (height > MaxCallDepth)
                throw new Refusal($"Line {bodies[0].Line}: functions call each other more than {MaxCallDepth} deep (from {Show(name)}).");
            _heights[name] = height;
            return _work[name] = most;
        }

        /// <summary>The work of the tokens from <paramref name="start"/> to <paramref name="end"/>;
        /// <paramref name="height"/> grows to the longest chain of calls they start.</summary>
        long Range(int start, int end, int nesting, ref int height)
        {
            long sum = 0;
            for (var k = start; k < end;)
            {
                var t = _tokens[k];
                if (t.Kind == Kind.Word && t.Text == "for")
                {
                    if (nesting + 1 > MaxNesting) throw new Refusal($"Line {t.Line}: loops are nested more than {MaxNesting} deep.");
                    if (!_loops.TryGetValue(k, out var loop)) _loops[k] = loop = ParseLoop(k);
                    var inner = loop.Count * Range(loop.BodyStart, loop.BodyEnd, nesting + 1, ref height);
                    if (inner > MaxWork)
                        throw new Refusal($"Line {loop.Line}: the loops here run more than {MaxWork} times in all for one pixel (counting loops inside loops and in the functions called); at most {MaxWork} are allowed, as two loops of 128 one inside the other.");
                    sum += inner;
                    k = Math.Max(loop.BodyEnd, k + 1);
                }
                else
                {
                    if (t.Kind == Kind.Word && At(k + 1) == "(" && _functions.ContainsKey(t.Text))
                    {
                        sum += Work(t.Text);
                        height = Math.Max(height, _heights[t.Text] + 1);
                    }
                    k++;
                }
                if (sum > MaxWork) return MaxWork + 1;
            }
            return Math.Max(1, sum);
        }

        /// <summary>Checks the <c>for</c> loop at <paramref name="i"/>: its count of runs and its body.</summary>
        Loop ParseLoop(int i)
        {
            var line = _tokens[i].Line;
            if (At(i + 1) != "(") throw LoopRefusal(line, "for must be followed by (");
            var close = _match[i + 1];
            var parts = new List<List<Token>> { new() };
            for (var k = i + 2; k < close; k++)
            {
                if (_tokens[k].Text == ";") { parts.Add([]); continue; }
                if (_match[k] > k)   // a bracket inside the header: keep it whole
                {
                    for (var m = k; m <= _match[k]; m++) parts[^1].Add(_tokens[m]);
                    k = _match[k];
                }
                else parts[^1].Add(_tokens[k]);
            }
            if (parts.Count != 3) throw LoopRefusal(line, "its header must have three parts separated by ;");

            var init = parts[0];
            var s = init.Count > 0 && Precisions.Contains(init[0].Text) ? 1 : 0;
            if (init.Count - s != 4 || init[s].Text != "int" || init[s + 1].Kind != Kind.Word || init[s + 2].Text != "=")
                throw LoopRefusal(line, "the counter must be declared as int i = A");
            var counter = init[s + 1].Text;
            var from = Value(init[s + 3], "start", i, line);

            var cond = parts[1];
            if (cond.Count != 3 || cond[0].Text != counter || cond[1].Text is not ("<" or "<="))
                throw LoopRefusal(line, $"the condition must be {Show(counter)} < B or {Show(counter)} <= B");
            var bound = Value(cond[2], "bound", i, line);
            if (bound > MaxLoopBound)
                throw LoopRefusal(line, cond[2].Text == bound.ToString(CultureInfo.InvariantCulture)
                    ? $"its bound {bound} is more than {MaxLoopBound}"
                    : $"its bound {Show(cond[2].Text)} ({bound}) is more than {MaxLoopBound}");

            var incr = parts[2];
            long step;
            if (incr.Count == 2 && ((incr[0].Text == counter && incr[1].Text == "++") || (incr[0].Text == "++" && incr[1].Text == counter))) step = 1;
            else if (incr.Count == 3 && incr[0].Text == counter && incr[1].Text == "+=")
            {
                step = Value(incr[2], "step", i, line);
                if (step < 1) throw LoopRefusal(line, $"its step {Show(counter)} += {Show(incr[2].Text)} must be at least 1");
            }
            else throw LoopRefusal(line, $"the step must be {Show(counter)}++, ++{Show(counter)} or {Show(counter)} += C");

            var span = bound - from + (cond[1].Text == "<=" ? 1 : 0);
            var count = span <= 0 ? 0 : (span + step - 1) / step;

            var bodyStart = close + 1;
            var bodyEnd = StatementEnd(bodyStart, line);
            Unchanged(counter, bodyStart, bodyEnd, line);
            return new Loop(line, count, bodyStart, bodyEnd);
        }

        /// <summary>The value of a loop's start, bound or step: a whole number, a <c>#define</c> of one (defined before
        /// any use, so before this loop), or a global <c>const int</c> of one declared once, before the loop, and its name
        /// declared nowhere else (so no local can hide it).</summary>
        long Value(Token t, string what, int use, int line)
        {
            if (t.Kind == Kind.Number)
                return Integer(t.Text, out var v) ? v : throw LoopRefusal(line, $"its {what} {Show(t.Text)} is not a whole number written in decimal");
            if (t.Kind == Kind.Word && _macros.TryGetValue(t.Text, out var m))
                return m.Value ?? throw LoopRefusal(line, $"its {what} {Show(t.Text)} is not defined as a whole number");
            if (t.Kind == Kind.Word && _constants.TryGetValue(t.Text, out var c)
                && c.Count == 1 && c.Index < use && c.Value is { } value && _declared.GetValueOrDefault(t.Text) == 1)
                return value;
            throw LoopRefusal(line, $"its {what} {Show(t.Text)} is not a whole number, a #define constant or a global const int declared once before the loop and nowhere else (use a #define)");
        }

        /// <summary>Refuses a loop body that changes <paramref name="counter"/>: an assignment or <c>++</c>/<c>--</c>
        /// on it (in brackets or not), or passing it to a built-in function with an <c>out</c> parameter.</summary>
        void Unchanged(string counter, int start, int end, int line)
        {
            for (var k = start; k < end; k++)
            {
                var t = _tokens[k];
                if (t.Kind != Kind.Word) continue;
                if (OutBuiltIns.Contains(t.Text) && At(k + 1) == "(")
                {
                    for (var a = k + 2; a < _match[k + 1]; a++)
                        if (_tokens[a].Kind == Kind.Word && _tokens[a].Text == counter)
                            throw LoopRefusal(line, $"the loop changes {Show(counter)} (it is passed to {t.Text}, which writes an argument)");
                    continue;
                }
                if (t.Text != counter) continue;
                var after = k + 1;
                while (At(after) == ")") after++;
                var before = k - 1;
                while (At(before) == "(") before--;
                if (AssignOps.Contains(At(after)) || At(before) is "++" or "--")
                    throw LoopRefusal(line, $"the loop changes {Show(counter)}");
            }
        }

        /// <summary>Where the loop body that starts at <paramref name="start"/> ends (the index after it): a block, a
        /// chain of loops ending in one, or one simple statement up to its <c>;</c>.</summary>
        int StatementEnd(int start, int line)
        {
            if (_ends.TryGetValue(start, out var known)) return known;
            var chain = new List<int>();
            var k = start;
            while (At(k) == "for" && At(k + 1) == "(" && !_ends.ContainsKey(k))
            {
                chain.Add(k);
                k = _match[k + 1] + 1;
            }
            int end;
            if (_ends.TryGetValue(k, out var e)) end = e;
            else if (At(k) == "{") end = _match[k] + 1;
            else
            {
                end = k;
                while (end < _tokens.Count && _tokens[end].Text != ";")
                {
                    if (_tokens[end].Text is "{" or "}" or "if" or "else" or "switch")
                        throw LoopRefusal(line, "its body must be in braces { } unless it is one simple statement ending in ;");
                    end = _match[end] > end ? _match[end] + 1 : end + 1;
                }
                if (end >= _tokens.Count) throw LoopRefusal(line, "its body has no ; at its end");
                end++;
            }
            _ends[k] = end;
            foreach (var c in chain) _ends[c] = end;
            _ends[start] = end;
            return end;
        }
    }
}
