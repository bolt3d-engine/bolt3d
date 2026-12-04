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
/// <para>Every function is checked completely, called or not, and no check stops because a count already passed its
/// cap (the counts saturate). Outside function bodies nothing is called: a global's value is worked out for every pixel
/// before <c>effect</c>, unchecked, so it may hold only numbers, operators, built-in constructors and constants.</para>
/// <para>Every scan is linear in the text, or linear times a small bound (16 nested loops), so any text of the largest
/// size (64 KB) is checked quickly.</para>
/// <para><b>Scope.</b> This is a guard against mistakes and against the known ways of hiding an unbounded loop or an
/// unclamped read (it has been attacked by two adversarial reviews), not a proof for every graphics driver: an effect
/// file is part of the program, and its author answers for it as for the program's own code.</para>
/// </remarks>
internal static partial class CustomEffectSource
{
    /// <summary>The largest bound of a <c>for</c> loop.</summary>
    public const int MaxLoopBound = 256;

    /// <summary>How many loop runs (and calls) one pixel may make in all.</summary>
    public const long MaxWork = 16384;

    /// <summary>How many texture reads one pixel may make in all (picture, sceneDepth, scratch and texture... calls,
    /// times the runs of their loops and through calls).</summary>
    public const long MaxReads = 4096;

    /// <summary>How many statements a text may have (each <c>;</c> outside round brackets).</summary>
    public const int MaxStatements = 2000;

    /// <summary>How many tokens one statement may have.</summary>
    public const int MaxStatementTokens = 2000;

    /// <summary>How deep <c>if</c>/<c>else</c> may nest without braces, and how many <c>else if</c> one chain may have.</summary>
    public const int MaxIfNesting = 64;

    /// <summary>The largest array, and the largest constant inside [ ]. 256, so that a table written out in full (256
    /// numbers and their commas) fits in one statement's 2000 tokens.</summary>
    public const int MaxArray = 256;

    /// <summary>The most numbers the arrays of a text may hold together: every array declaration's elements times the
    /// numbers of one element (a float 1, a vec4 4, a mat4 16, a struct what it holds), summed over the text. 16384 (64
    /// KB of floats), so that many arrays of the largest size cannot make the driver allocate and compile without end.</summary>
    public const int MaxArrayNumbers = 16384;

    /// <summary>How many statements a function may have once the driver unrolls its loops: the sum over its statements
    /// of the runs of the loops around each, through calls. Measured on NVIDIA: about 1.2 s of compiling per 100,000.</summary>
    public const long MaxUnrolled = 100_000;

    /// <summary>How many texture reads may be written in the whole text (each counted once, not times its runs): the
    /// driver's compile time grows faster than linearly with them (measured on NVIDIA: 1000 took 0.24 s, 2000 5.9 s).</summary>
    public const int MaxWrittenReads = 500;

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

    readonly record struct Cost(long Runs, long Reads, long Unrolled);

    static readonly HashSet<string> Precisions = ["highp", "mediump", "lowp"];

    static readonly HashSet<string> Constructors =
    [
        "float", "int", "uint", "bool", "vec2", "vec3", "vec4", "ivec2", "ivec3", "ivec4", "uvec2", "uvec3", "uvec4",
        "bvec2", "bvec3", "bvec4", "mat2", "mat3", "mat4", "mat2x2", "mat2x3", "mat2x4", "mat3x2", "mat3x3", "mat3x4",
        "mat4x2", "mat4x3", "mat4x4", "true", "false",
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

    /// <summary>C's digraphs and the start of every trigraph.</summary>
    static readonly string[] Digraphs = ["%:", "<:", ":>", "<%", "%>", "??"];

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
        $"Line {line}: this for loop cannot be proven to end: {why}. Write for (int i = A; i < B; i++) (or i <= B; ++i or i += C), " +
        $"where each of A, B and C is a whole number, a #define constant or a global const int; A may have a minus sign and lies " +
        $"from -{MaxLoopBound} to {MaxLoopBound}, B is at most {MaxLoopBound}, C at least 1; and leave i unchanged in the loop.");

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
        readonly Dictionary<string, Cost> _work = new(StringComparer.Ordinal);
        readonly Dictionary<string, int> _heights = new(StringComparer.Ordinal);   // the longest chain of calls from a function
        readonly HashSet<string> _busy = new(StringComparer.Ordinal);
        int[] _match = [];

        string At(int i) => i >= 0 && i < _tokens.Count ? _tokens[i].Text : "";

        public Checked Run()
        {
            if (text.Length > 0 && text[0] == (char)0xFEFF) text = text[1..];
            if (text.Trim(' ', '\t', '\r', '\n').Length == 0)
                throw new Refusal("The camera effect is empty: it must define vec4 effect(vec2 uv).");
            var code = Blank(out var touched);

            var lines = code.Split('\n');
            for (var n = 0; n < lines.Length; n++)
                foreach (var pair in Digraphs)
                    if (lines[n].Contains(pair, StringComparison.Ordinal))   // C would read some as #, [ or {: GLSL has no use for them
                        throw new Refusal($"Line {n + 1}: '{pair}' is not allowed: a C preprocessor would read it as another sign.");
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
            Statements();
            Words();
            var uniforms = Outermost();
            Arrays();
            WrittenReads();
            foreach (var f in _order) Work(f.Name);   // every function, called or not, completely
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
            // one operand, so that replacing the name by the value can join no tokens and change no operator: a number,
            // an earlier constant, or a bracket or a constructor call that spans the whole value
            var first = tokens[0].Kind == Kind.Word && Constructors.Contains(tokens[0].Text) && tokens.Count > 1 ? 1 : 0;
            var whole = tokens.Count == 1 ? tokens[0].Kind == Kind.Number || _macros.ContainsKey(tokens[0].Text) : tokens[first].Text == "(" && Closes(tokens, first) == tokens.Count - 1;
            if (!whole)
                throw new Refusal($"Line {line}: #define {shown} must be one number, one earlier #define constant, or a value in brackets such as (2.0 * PI), (-1.0) or vec3(1.0, 0.5, 0.0).");
            // its value as a whole number, when it is one: a number or an earlier such constant, in brackets or not
            int lo = 0, hi = tokens.Count - 1;
            while (lo < hi && tokens[lo].Text == "(" && Closes(tokens, lo) == hi) (lo, hi) = (lo + 1, hi - 1);
            long? value = lo != hi ? null
                : tokens[lo].Kind == Kind.Number ? Integer(tokens[lo].Text, out var v) ? v : null
                : _macros.TryGetValue(tokens[lo].Text, out var earlier) ? earlier.Value : null;
            _macros[name] = new Macro(line, value);
        }

        /// <summary>The index of the <c>)</c> that closes the <c>(</c> at <paramref name="open"/> in a balanced list.</summary>
        static int Closes(List<Token> tokens, int open)
        {
            var depth = 0;
            for (var k = open; k < tokens.Count; k++)
            {
                if (tokens[k].Text == "(") depth++;
                else if (tokens[k].Text == ")" && --depth == 0) return k;
            }
            return -1;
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
        /// or field): it follows another word (a type), a <c>]</c> (an array type) or a <c>}</c> (a struct type, or a
        /// statement after a block: counted too, to be safe), or a comma outside round brackets (a declaration list).</summary>
        bool IsDeclared(int k, int roundDepth)
        {
            if (k == 0) return false;
            var before = _tokens[k - 1];
            return before.Kind == Kind.Word
                ? before.Text is not ("return" or "case" or "else")
                : before.Text is "]" or "}" || (before.Text == "," && roundDepth == 0);
        }

        /// <summary>Statements: at most 2000 (each <c>;</c> outside round brackets), each of at most 2000 tokens; and
        /// <c>if</c>/<c>else</c> nested at most 64 deep without braces, with at most 64 <c>else if</c> in one chain. These
        /// bound the driver's work on nestings the brackets do not show.</summary>
        void Statements()
        {
            var statements = 0;
            var since = 0;          // tokens since the last ; { } outside round brackets
            var bare = 0;           // if / else without braces around the current statement
            var depth = 0;          // braces
            var chains = new int[MaxBracketDepth + 2];   // else if in the current chain, by brace depth
            var round = 0;
            for (var k = 0; k < _tokens.Count; k++)
            {
                var t = _tokens[k];
                switch (t.Text)
                {
                    case "(" or "[": round++; break;
                    case ")" or "]": round--; break;
                    case "{":
                        (since, bare) = (0, 0);
                        chains[++depth] = 0;
                        continue;
                    case "}":
                        (since, bare) = (0, 0);
                        depth--;
                        continue;
                    case ";" when round == 0:
                        if (++statements > MaxStatements)
                            throw new Refusal($"Line {t.Line}: more than {MaxStatements} statements: a camera effect may have at most {MaxStatements} (each ; outside a for loop's brackets counts).");
                        since = 0;
                        if (At(k + 1) != "else") bare = 0;
                        continue;
                }
                if (++since > MaxStatementTokens)
                    throw new Refusal($"Line {t.Line}: a statement of more than {MaxStatementTokens} words and signs: split it.");
                if (t.Kind != Kind.Word) continue;
                if (t.Text == "if" && At(k + 1) == "(")
                {
                    if (At(k - 1) != "else") chains[depth] = 0;
                    if (At(_match[k + 1] + 1) != "{") bare++;
                }
                else if (t.Text == "else")
                {
                    if (At(k + 1) == "if")
                    {
                        if (++chains[depth] > MaxIfNesting)
                            throw new Refusal($"Line {t.Line}: more than {MaxIfNesting} else if in one chain: split the chain.");
                    }
                    else if (At(k + 1) != "{") bare++;
                }
                if (bare > MaxIfNesting)
                    throw new Refusal($"Line {t.Line}: if and else are nested more than {MaxIfNesting} deep without braces.");
            }
        }

        /// <summary>Words that are refused wherever they are, and names that may not be declared.</summary>
        void Words()
        {
            var round = 0;
            var braces = 0;
            for (var k = 0; k < _tokens.Count; k++)
            {
                var t = _tokens[k];
                if (t.Text == "(") round++;
                else if (t.Text == ")") round--;
                else if (t.Text == "{") braces++;
                else if (t.Text == "}") braces--;
                if (t.Kind != Kind.Word) continue;
                var name = t.Text;
                switch (name)
                {
                    case "gl_FragDepth" or "gl_FragData" or "gl_SampleMask":
                        throw new Refusal($"Line {t.Line}: {name} is not allowed: a camera effect changes only the colour of the picture.");
                    case "layout":
                        throw new Refusal($"Line {t.Line}: layout is not allowed: the engine binds the textures and the inputs.");
                    case "in" when round == 0 && braces == 0:
                        throw new Refusal($"Line {t.Line}: a global in is not allowed: the engine's inputs are the helpers and uniforms it supplies.");
                    case "uniform" when braces > 0:
                        throw new Refusal($"Line {t.Line}: a uniform is declared only at the outermost level, outside functions and structs.");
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
                if (_macros.ContainsKey(name) && At(k - 1) is not ("]" or "}" or ",") && _tokens[k - 1].Kind == Kind.Word && !Constructors.Contains(At(k - 1))
                    && !Keywords.Contains(At(k - 1)))
                    throw new Refusal($"Line {t.Line}: {Show(name)} is a #define constant and cannot follow a name (as the arguments of a call or a declaration).");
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
                else if (t.Text == "{" && At(i - 1) == ")" && _match[i - 1] >= 1 && _tokens[_match[i - 1] - 1] is { Kind: Kind.Word } name)
                {
                    if (_order.Count == MaxFunctions)
                        throw new Refusal($"Line {name.Line}: more than {MaxFunctions} functions: a camera effect may define at most {MaxFunctions}.");
                    var f = new Function(name.Text, name.Line, i + 1, _match[i]);
                    _order.Add(f);
                    if (!_functions.TryGetValue(name.Text, out var bodies)) _functions[name.Text] = bodies = [];
                    bodies.Add(f);
                    i = _match[i];   // the body: checked by Work
                }
                else if (t.Text == "}" && _tokens.ElementAtOrDefault(i + 1).Kind == Kind.Word && At(i + 2) == "(")
                    throw new Refusal($"Line {t.Line}: a struct definition may not be a function's return type: define the struct first, then the function.");
                else if (t.Kind == Kind.Word && t.Text == "for")
                    throw new Refusal($"Line {t.Line}: a for loop outside a function is not allowed.");
                else if (t.Kind == Kind.Word && At(i + 1) == "(" && !Constructors.Contains(t.Text)
                         && !(At(i - 1) is "]" or "}" || (i > 0 && _tokens[i - 1].Kind == Kind.Word)))
                    // not a function's name in its definition or declaration: a call, which a global's value would make
                    // for every pixel before effect, unchecked
                    throw new Refusal($"Line {t.Line}: {Show(t.Text)}( outside a function is not allowed: a global's value may hold only numbers, operators, constructors of built-in types and constants.");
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

        /// <summary>Arrays and structs. A struct holds at most 256 numbers (<see cref="StructSize"/>). One declaration
        /// holds at most 256 elements in all: its sizes multiplied (those after the type and those after the name), times
        /// the numbers its struct holds when it is an array of structs. Every size is a whole number, a <c>#define</c>
        /// of one or a global <c>const int</c>; or empty, when it is the only one: then the values written for it are
        /// counted. An index is anything; one that is such a constant is at most 256. All the declarations of the text
        /// together hold at most <see cref="MaxArrayNumbers"/> numbers: each name declared with a type that has sizes is
        /// counted, with or without sizes of its own, at the type's elements times its own sizes times the numbers of one
        /// element; an array constructor of a sized type counts once.</summary>
        /// <remarks>
        /// <c>[</c> opens a size (not an index) where a declaration can be: after a type (built-in, or a struct's name),
        /// before a name (<c>S[2] s</c>), or after a name that is being declared: one that follows a type, a <c>]</c>,
        /// the <c>}</c> of a struct, or a comma of a declaration statement outside all brackets. A comma inside the
        /// brackets of a call or in a statement that declares nothing, and the <c>}</c> of a block, start no declaration.
        /// A struct's name that is also declared as something else (a variable hides it) is a type only before a name,
        /// before <c>(</c> or among a function's parameters.
        /// </remarks>
        void Arrays()
        {
            var structs = new Dictionary<string, long>(StringComparer.Ordinal);   // a struct's name -> the numbers it holds
            var bodies = new Dictionary<int, long>();     // the { of a struct -> the numbers it holds
            var typeSizes = new Dictionary<int, long>();  // the last ] of the sizes after a type -> the numbers of that type (0: empty)
            var typeNumbersOf = new Dictionary<int, long>();   // the same ] -> the numbers one element of the type holds (mat4: 16)
            var open = new Stack<int>();   // the ( and [ around the token
            var declaring = false;    // inside a declaration statement, after its type
            long typeElements = 1;    // the product of the sizes after that type (0: empty), times typeWeight when it has sizes
            long typeWeight = 1;      // the numbers one value of that type holds, when it is a struct without sizes
            long typeNumbers = 1;     // the numbers one element of that type holds, when it is a built-in type (vec4: 4)
            var typeSized = false;    // that type has sizes: every name declared with it is an array, brackets or not
            long allNumbers = 0;      // what the arrays declared so far hold, at most MaxArrayNumbers + 1
            var outside = new Stack<(bool Declaring, long TypeElements, long TypeWeight, long TypeNumbers, bool TypeSized)>();   // the same, around each {

            // adds what one declared array holds to the total of the text, refused past MaxArrayNumbers
            void Count(int line, long numbers)
            {
                allNumbers = Math.Min(allNumbers + numbers, MaxArrayNumbers + 1);
                if (allNumbers > MaxArrayNumbers)
                    throw new Refusal($"Line {line}: the arrays of the text hold more than {MaxArrayNumbers} numbers together: at most {MaxArrayNumbers} are allowed (each array counts its elements times the numbers of one, a vec4 4, a mat4 16; every name declared with a type that has sizes is such an array).");
            }

            var none = new Token(Kind.Symbol, "", 0);   // before the first token
            for (var k = 0; k < _tokens.Count; k++)
            {
                var t = _tokens[k];
                var before = k > 0 ? _tokens[k - 1] : none;
                if (t.Kind == Kind.Word)
                {
                    if (t.Text == "struct")
                    {
                        var body = At(k + 1) == "{" ? k + 1 : At(k + 2) == "{" ? k + 2 : -1;
                        if (body > 0)
                        {
                            var size = StructSize(body, body == k + 2 ? At(k + 1) : "", t.Line, structs);
                            bodies[body] = size;
                            if (body == k + 2) structs[At(k + 1)] = Math.Max(size, structs.GetValueOrDefault(At(k + 1)));
                        }
                    }
                    // a name right after a sized type (float[5] w, a parameter mat4[4] m, a return type vec2[3] f()) is an
                    // array of that type; one with brackets of its own is counted at them
                    if (before.Text == "]" && typeSizes.TryGetValue(k - 1, out var sizedType) && At(k + 1) != "[")
                        Count(t.Line, sizedType * typeNumbersOf[k - 1]);
                    if (open.Count != 0) continue;
                    // the start of a declaration statement: a name after its type
                    if (before.Kind == Kind.Word)
                    {
                        if (before.Text is not ("return" or "case" or "else"))
                            (declaring, typeElements, typeWeight, typeNumbers, typeSized) = (true, 1, structs.GetValueOrDefault(before.Text, 1), BuiltIn(before.Text), false);
                    }
                    else if (before.Text == "]")
                        (declaring, typeElements, typeWeight, typeNumbers, typeSized) = typeSizes.TryGetValue(k - 1, out var elements)
                            ? (true, elements, 1, typeNumbersOf[k - 1], true)
                            : (true, 1, 1, 1, false);
                    else if (before.Text == "}" && bodies.TryGetValue(_match[k - 1], out var held))
                        (declaring, typeElements, typeWeight, typeNumbers, typeSized) = (true, 1, held, 1, false);
                    // a further name of a statement whose type has sizes (mat4[4] a, b): as big as the first
                    else if (before.Text == "," && declaring && typeSized && At(k + 1) != "[")
                        Count(t.Line, typeElements * typeNumbers);
                    continue;
                }
                switch (t.Text)
                {
                    case "(": open.Push(k); continue;
                    case ")" or "]": open.Pop(); continue;
                    case ";":
                        if (open.Count == 0) declaring = false;
                        continue;
                    case "{":
                        outside.Push((declaring, typeElements, typeWeight, typeNumbers, typeSized));
                        declaring = false;
                        continue;
                    case "}":
                        // after a list of values in braces (a newer GLSL's, which a driver may allow) the declaration goes on
                        var was = outside.Pop();
                        if (At(_match[k] - 1) == "=") (declaring, typeElements, typeWeight, typeNumbers, typeSized) = was;
                        else declaring = false;
                        continue;
                    case "[": break;
                    default: continue;
                }
                // among a function's parameters: in f( of "float f(" or "S[2] f("
                var parameters = open.TryPeek(out var around) && At(around) == "(" && around >= 2 && _tokens[around - 1].Kind == Kind.Word
                                 && (_tokens[around - 2].Kind == Kind.Word ? _tokens[around - 2].Text is not ("return" or "case" or "else") : At(around - 2) == "]");
                var depth = open.Count;
                open.Push(k);
                if (before.Text == "]") continue;   // a further size or index: read with the first

                // the sizes (or indexes) that start here, one after another
                var line = t.Line;
                var count = 0;
                var empty = false;
                var unknown = false;
                long product = 1;
                var end = k;
                for (; At(end) == "["; end = _match[end] + 1)
                {
                    count++;
                    var close = _match[end];
                    if (close == end + 1) empty = true;
                    else if (close == end + 2 && Whole(_tokens[end + 1]) is { } n) product = Math.Min(product * Math.Max(n, 1), MaxArray + 1);
                    else unknown = true;
                }

                var declaration = false;
                var type = false;     // the sizes follow a type, not a name
                long outer = 1;       // the numbers of the type of this declaration, when that type has sizes
                long weight = 1;      // the numbers one element holds, when it is a struct
                long numbers = 1;     // the numbers one element holds, when it is of a built-in type
                var named = false;    // sizes after a type that a name follows: the name is counted, not the type
                if (before.Kind == Kind.Word)
                {
                    var prev = k > 1 ? _tokens[k - 2] : none;
                    named = _tokens.ElementAtOrDefault(end).Kind == Kind.Word;
                    var isStruct = structs.ContainsKey(before.Text)
                                   && (_declared.GetValueOrDefault(before.Text) <= 1 || named || At(end) == "(" || parameters);
                    if (Constructors.Contains(before.Text) || isStruct || named)
                        // sizes after a type: float[3], S[2], or anything before a name
                        (declaration, type, weight, numbers) = (true, true, structs.GetValueOrDefault(before.Text, 1), BuiltIn(before.Text));
                    else if (prev.Kind == Kind.Word)
                    {
                        if (prev.Text is not ("return" or "case" or "else"))
                            (declaration, weight, numbers) = (true, structs.GetValueOrDefault(prev.Text, 1), BuiltIn(prev.Text));
                    }
                    else if (prev.Text == "]") (declaration, outer, numbers) = (true, typeSizes.GetValueOrDefault(k - 2, 1), typeNumbersOf.GetValueOrDefault(k - 2, 1));
                    else if (prev.Text == ",") (declaration, outer, weight, numbers) = (depth == 0 && declaring, typeElements, typeWeight, typeNumbers);
                    else if (prev.Text == "}" && bodies.TryGetValue(_match[k - 2], out var held)) (declaration, weight) = (true, held);
                }

                if (!declaration)
                {
                    for (var o = k; o < end; o = _match[o] + 1)
                        if (_match[o] == o + 2 && Whole(_tokens[o + 1]) > MaxArray)
                            throw new Refusal($"Line {line}: an index over {MaxArray} is not allowed ({Show(_tokens[o + 1].Text)}): an array holds at most {MaxArray} elements.");
                    continue;
                }
                if (unknown || (empty && (count > 1 || outer != 1)) || outer == 0)
                    throw new Refusal($"Line {line}: an array size must be a whole number, a #define constant or a global const int, of at most {MaxArray} (only an array of one dimension may leave its size to its value).");
                if (empty)
                {
                    // the size comes from the values: the arguments of T[]( ), or a list in braces after =
                    var values = type && At(end) == "(" ? end : At(type ? end + 1 : end) == "=" && At(type ? end + 2 : end + 1) == "{" ? (type ? end + 2 : end + 1) : -1;
                    if (values > 0) product = Math.Min(Values(values), MaxArray + 1);
                }
                if (type)
                {
                    typeSizes[end - 1] = empty ? 0 : Math.Min(product * weight, MaxArray + 1);
                    typeNumbersOf[end - 1] = numbers;
                }
                if (product * outer * weight > MaxArray)
                    throw new Refusal(
                        weight > 1 ? $"Line {line}: an array of structs that holds more than {MaxArray} numbers in all is not allowed (each of its structs holds {weight})."
                        : count == 1 && outer == 1 && !empty ? $"Line {line}: an array of more than {MaxArray} elements is not allowed ({Show(_tokens[k + 1].Text)})."
                        : $"Line {line}: an array of more than {MaxArray} elements in all is not allowed (the sizes of one declaration are multiplied; without a size, its values are counted).");
                if (!(type && named)) Count(line, product * outer * weight * numbers);   // a sized type's names count themselves
            }
        }

        /// <summary>The numbers one value of a built-in type holds (<see cref="Numbers"/>), 1 for any other word.</summary>
        static long BuiltIn(string type) => Math.Max(1, Numbers(type));

        /// <summary>How many values the brackets at <paramref name="open"/> list: those separated by commas outside
        /// further brackets.</summary>
        long Values(int open)
        {
            var close = _match[open];
            if (close == open + 1) return 0;
            long values = 1;
            for (var m = open + 1; m < close; m++)
            {
                if (_match[m] > m) m = _match[m];
                else if (_tokens[m].Text == ",") values++;
            }
            return values;
        }

        /// <summary>The numbers one value of a built-in type holds (float 1, vec3 3, mat4 16, mat2x3 6); 0 for any
        /// other word.</summary>
        static int Numbers(string type)
        {
            if (type is "float" or "int" or "uint" or "bool") return 1;
            var vec = type.StartsWith("vec", StringComparison.Ordinal) ? 3 : type.Length > 1 && type[0] is 'b' or 'i' or 'u' && type.AsSpan(1).StartsWith("vec") ? 4 : -1;
            if (vec > 0 && type.Length == vec + 1 && type[vec] is >= '2' and <= '4') return type[vec] - '0';
            if (!type.StartsWith("mat", StringComparison.Ordinal) || type.Length is not (4 or 6) || type[3] is < '2' or > '4') return 0;
            if (type.Length == 4) return (type[3] - '0') * (type[3] - '0');
            return type[4] == 'x' && type[5] is >= '2' and <= '4' ? (type[3] - '0') * (type[5] - '0') : 0;
        }

        /// <summary>The numbers the struct whose body opens at <paramref name="open"/> holds, at most 256: the sum over
        /// its fields of the numbers of the field's type (a struct's, or <see cref="Numbers"/>) times its sizes.</summary>
        /// <remarks>Read so that no way of writing a field counts less than it holds: in each statement the type is the
        /// largest type named, and every further word that is not a keyword is a field (a type's own name too, when it
        /// is not the first word).</remarks>
        long StructSize(int open, string name, int line, Dictionary<string, long> structs)
        {
            long total = 0;
            long type = 1, typeSizes = 1, fields = 0;   // of the statement: its type's numbers, the sizes after the type, its fields' elements
            var first = true;
            for (var m = open + 1; m <= _match[open]; m++)
            {
                var t = _tokens[m];
                if (t.Text is ";" or "}")
                {
                    total = Math.Min(total + type * typeSizes * fields, MaxArray + 1);
                    (type, typeSizes, fields, first) = (1, 1, 0, true);
                }
                else if (t.Text == "{")
                    throw new Refusal($"Line {t.Line}: braces {{ }} inside a struct are not allowed: define each struct on its own, outside the others.");
                else if (t.Text == "(") m = _match[m];
                else if (t.Kind == Kind.Word && !Keywords.Contains(t.Text))
                {
                    long sizes = 1;
                    var o = m + 1;
                    for (; At(o) == "["; o = _match[o] + 1)
                    {
                        if (_match[o] != o + 2 || Whole(_tokens[o + 1]) is not { } n)
                            throw new Refusal($"Line {_tokens[o].Line}: an array size must be a whole number, a #define constant or a global const int, of at most {MaxArray} (in a struct, every size is given).");
                        sizes = Math.Min(sizes * Math.Max(n, 1), MaxArray + 1);
                    }
                    m = o - 1;
                    type = Math.Max(type, Math.Max(Numbers(t.Text), structs.GetValueOrDefault(t.Text)));
                    if (first) typeSizes = sizes;
                    else fields = Math.Min(fields + sizes, MaxArray + 1);
                    first = false;
                }
            }
            if (total > MaxArray)
                throw new Refusal($"Line {line}: {(name.Length == 0 ? "this struct" : "the struct " + Show(name))} holds more than {MaxArray} numbers: a struct may hold at most {MaxArray} (a float, int or bool counts 1, a vec3 3, a mat4 16, an array its elements, a struct what that struct holds).");
            return Math.Max(total, 1);
        }

        /// <summary>The value of a whole number, a <c>#define</c> of one or a global <c>const int</c> of one that no
        /// local can hide (declared once, as for loop bounds); null for anything else.</summary>
        long? Whole(Token t) =>
            t.Kind == Kind.Number ? Integer(t.Text, out var v) ? v : null
            : _macros.TryGetValue(t.Text, out var m) ? m.Value
            : _constants.TryGetValue(t.Text, out var c) && c.Count == 1 && _declared.GetValueOrDefault(t.Text) == 1 ? c.Value
            : null;

        /// <summary>Texture reads written in the text, each counted once: at most 500.</summary>
        void WrittenReads()
        {
            var written = 0;
            for (var k = 0; k + 1 < _tokens.Count; k++)
                if (_tokens[k].Kind == Kind.Word && _tokens[k + 1].Text == "(" && !_functions.ContainsKey(_tokens[k].Text) && IsLookup(_tokens[k].Text)
                    && ++written > MaxWrittenReads)
                    throw new Refusal($"Line {_tokens[k].Line}: more than {MaxWrittenReads} texture reads are written in the camera effect (picture, sceneDepth, scratch and texture... calls, each counted once): the driver's compile time grows fast with them; use a loop.");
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

        /// <summary>What function <paramref name="name"/> costs one pixel at most: loop runs (and calls) and texture
        /// reads, each saturating just above its cap. Checks the whole function, called or not, whatever the counts so
        /// far; refuses a function over either cap where it is defined, recursion, and calls nested too deep.</summary>
        Cost Work(string name)
        {
            if (_work.TryGetValue(name, out var w)) return w;
            if (!_functions.TryGetValue(name, out var bodies)) return new Cost(1, 0, 0);
            if (_busy.Contains(name))
                throw new Refusal($"Line {bodies[0].Line}: the function {Show(name)} calls itself (directly or through other functions; overloads of one name count as one function): recursion is not allowed.");
            _busy.Add(name);
            var most = new Cost(1, 0, 0);
            var height = 0;
            foreach (var f in bodies)
            {
                var c = Range(f.Start, f.End, 0, ref height);
                most = new Cost(Math.Max(most.Runs, c.Runs), Math.Max(most.Reads, c.Reads), Math.Max(most.Unrolled, c.Unrolled));
            }
            _busy.Remove(name);
            if (height > MaxCallDepth)
                throw new Refusal($"Line {bodies[0].Line}: functions call each other more than {MaxCallDepth} deep (from {Show(name)}).");
            if (most.Runs > MaxWork)
                throw new Refusal($"Line {bodies[0].Line}: the function {Show(name)} runs its loops more than {MaxWork} times for one pixel (counting loops inside loops and in the functions it calls); at most {MaxWork} are allowed, as two loops of 128 one inside the other.");
            if (most.Reads > MaxReads)
                throw new Refusal($"Line {bodies[0].Line}: the function {Show(name)} reads textures more than {MaxReads} times for one pixel (picture, sceneDepth, scratch and texture... calls, times the runs of their loops, and in the functions it calls); at most {MaxReads} are allowed, as a kernel of 64x64.");
            if (most.Unrolled > MaxUnrolled)
                throw new Refusal($"Line {bodies[0].Line}: the function {Show(name)} would be more than {MaxUnrolled} statements once the driver unrolls its loops (each statement counted once per run of the loops around it, and through calls); the driver's compile time grows with it.");
            _heights[name] = height;
            return _work[name] = most;
        }

        /// <summary>The cost of the tokens from <paramref name="start"/> to <paramref name="end"/>: runs at least 1,
        /// reads as counted; <paramref name="height"/> grows to the longest chain of calls they start. Never stops early:
        /// every token is checked even when a count is already over its cap (the counts saturate).</summary>
        Cost Range(int start, int end, int nesting, ref int height)
        {
            long runs = 0, reads = 0, unrolled = 0;
            for (var k = start; k < end;)
            {
                var t = _tokens[k];
                if (t.Kind == Kind.Word && t.Text == "for")
                {
                    if (nesting + 1 > MaxNesting) throw new Refusal($"Line {t.Line}: loops are nested more than {MaxNesting} deep.");
                    if (!_loops.TryGetValue(k, out var loop)) _loops[k] = loop = ParseLoop(k);
                    var body = Range(loop.BodyStart, loop.BodyEnd, nesting + 1, ref height);   // checked even when it runs 0 times
                    long innerRuns = loop.Count * body.Runs, innerReads = loop.Count * body.Reads;
                    unrolled += Math.Max(1, loop.Count) * body.Unrolled;   // a body that runs 0 times is still compiled once
                    if (innerRuns > MaxWork)
                        throw new Refusal($"Line {loop.Line}: the loops here run more than {MaxWork} times in all for one pixel (counting loops inside loops and in the functions called); at most {MaxWork} are allowed, as two loops of 128 one inside the other.");
                    if (innerReads > MaxReads)
                        throw new Refusal($"Line {loop.Line}: the loops here read textures more than {MaxReads} times for one pixel (picture, sceneDepth, scratch and texture... calls, times the runs of their loops, and in the functions called); at most {MaxReads} are allowed, as a kernel of 64x64.");
                    runs += innerRuns;
                    reads += innerReads;
                    k = Math.Max(loop.BodyEnd, k + 1);
                }
                else
                {
                    if (t.Kind == Kind.Word && At(k + 1) == "(")
                    {
                        if (_functions.ContainsKey(t.Text))
                        {
                            var c = Work(t.Text);
                            runs += c.Runs;
                            reads += c.Reads;
                            unrolled += c.Unrolled;
                            height = Math.Max(height, _heights[t.Text] + 1);
                        }
                        else if (IsLookup(t.Text)) reads++;
                    }
                    else if (t.Text == ";") unrolled++;   // a statement (a for loop's header is skipped with the loop)
                    k++;
                }
                runs = Math.Min(runs, MaxWork + 1);
                reads = Math.Min(reads, MaxReads + 1);
                unrolled = Math.Min(unrolled, MaxUnrolled + 1);
            }
            return new Cost(Math.Max(1, runs), reads, unrolled);
        }

        /// <summary>Whether a call of <paramref name="name"/> (not a user function) reads a texture: the header's
        /// picture, sceneDepth and scratch, and every texture... and texelFetch... built-in.</summary>
        static bool IsLookup(string name) =>
            name is "picture" or "sceneDepth" or "scratch"
            || name.StartsWith("texture", StringComparison.Ordinal) || name.StartsWith("texelFetch", StringComparison.Ordinal);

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
            var minus = init.Count - s == 5 && init[s + 3].Text == "-" ? 1 : 0;   // int i = -A
            if (init.Count - s != 4 + minus || init[s].Text != "int" || init[s + 1].Kind != Kind.Word || init[s + 2].Text != "=")
                throw LoopRefusal(line, "the counter must be declared as int i = A or int i = -A");
            var counter = init[s + 1].Text;
            var from = Value(init[s + 3 + minus], "start", i, line) * (minus == 1 ? -1 : 1);
            if (from is < -MaxLoopBound or > MaxLoopBound)
                throw LoopRefusal(line, $"its start {from} is outside -{MaxLoopBound} to {MaxLoopBound}");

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
                // a swizzle or an index on an int is not GLSL 3.30, but a driver that allows it could write the counter
                if (AssignOps.Contains(At(after)) || At(before) is "++" or "--" || At(k + 1) is "." or "[")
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
