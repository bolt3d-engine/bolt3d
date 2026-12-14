namespace Bolt.Blitz;

/// <summary>A warning or hint about a program, with where it points (line and column from 1; 0 when it is about the
/// whole program).</summary>
public sealed record BlitzDiagnostic(string File, int Line, int Column, string Code, string Message)
{
    public override string ToString() => $"{File}({Line},{Column}): {Message} [{Code}]";
}

/// <summary>Static checks for mistakes that compile and run but do not do what the author meant: the pitfalls of Bolt's
/// own commands that coding agents hit (no gravity, no physics step, a body that is also a collision source, music
/// that plays once) and Blitz's own (And does not short-circuit). They are warnings, never errors, and are tuned not to
/// fire on Blitz3D's own samples and tutorials or on the games in samples/blitz/games.
///
/// They read the source text, not the compiled program (the compiler keeps no syntax tree), so they see every file the
/// program includes, ignore comments and strings, and are case-insensitive as Blitz is.</summary>
public static partial class BlitzLint
{
    public const string NoGravity = "BOLT101", NoUpdateWorld = "BOLT102", NoUpdateBodies = "BOLT103",
        NoBodyGravity = "BOLT104", BodyAndCollisions = "BOLT105", MusicOnce = "BOLT106", AndNoShortCircuit = "BOLT107";

    /// <summary>The warnings for a program made of these source files (the main file and its includes).</summary>
    public static IReadOnlyList<BlitzDiagnostic> Check(IEnumerable<string> files, Func<string, string?>? read = null)
    {
        read ??= f => File.Exists(f) ? File.ReadAllText(f) : null;
        var sources = new List<Source>();
        foreach (var file in files.Distinct(StringComparer.OrdinalIgnoreCase))
            if (read(file) is { } text)
                sources.Add(new Source(file, Tokenize(text)));
        return Check(sources);
    }

    /// <summary>The warnings for one program given as text (no includes).</summary>
    public static IReadOnlyList<BlitzDiagnostic> CheckText(string file, string text) => Check([new Source(file, Tokenize(text))]);

    static List<BlitzDiagnostic> Check(List<Source> sources)
    {
        var found = new List<BlitzDiagnostic>();
        var statements = sources.SelectMany(s => s.Statements.Select(st => (s.File, Tokens: st))).ToList();

        (string File, Token Token)? First(string command)
        {
            foreach (var (file, tokens) in statements)
                foreach (var t in tokens)
                    if (t.IsWord(command)) return (file, t);
            return null;
        }
        bool Uses(string command) => First(command) is not null;
        void Warn((string File, Token Token) at, string code, string message) =>
            found.Add(new BlitzDiagnostic(at.File, at.Token.Line, at.Token.Column, code, message));

        // 3D physics: bodies do nothing without UpdateWorld, and fall only with WorldGravity.
        if (First("EntityBody") is { } body)
        {
            if (!Uses("WorldGravity"))
                Warn(body, NoGravity, "EntityBody is used but WorldGravity never is: bodies have no gravity and float. " +
                    "Call WorldGravity 0,-10,0 (about 5 times the player's height, downwards) after Graphics3D, unless floating is meant.");
            if (!Uses("UpdateWorld"))
                Warn(body, NoUpdateWorld, "EntityBody is used but UpdateWorld never is: physics only moves when UpdateWorld is called, once a frame before RenderWorld.");
        }

        // 2D physics: the same two rules with UpdateBodies and BodyGravity.
        string[] bodies2D = ["CreateBody", "CreateBoxBody", "CreateCircleBody"];
        if (bodies2D.Select(First).FirstOrDefault(b => b is not null) is { } body2D)
        {
            if (!Uses("UpdateBodies"))
                Warn(body2D, NoUpdateBodies, $"{body2D.Token.Text} is used but UpdateBodies never is: 2D bodies only move when UpdateBodies is called, once a frame.");
            if (!Uses("BodyGravity"))
                Warn(body2D, NoBodyGravity, $"{body2D.Token.Text} is used but BodyGravity never is: 2D bodies have no gravity. Call BodyGravity 0,600 after Graphics, unless floating is meant.");
        }

        // A dynamic body is never a source of Blitz's collisions: the same entity given a body with mass and an EntityType.
        var dynamicBodies = new Dictionary<string, (string File, Token Token)>(StringComparer.OrdinalIgnoreCase);
        var typed = new List<(string Entity, string File, Token Token)>();
        foreach (var (file, tokens) in statements)
        {
            var b = tokens.FindIndex(t => t.IsWord("EntityBody"));
            if (b >= 0 && Arguments(tokens, b + 1) is [var entity, var mass, ..] && !IsZero(mass))
                dynamicBodies.TryAdd(Text(entity), (file, tokens[b]));
            var k = tokens.FindIndex(t => t.IsWord("EntityType"));
            if (k >= 0 && Arguments(tokens, k + 1) is [var e, ..])
                typed.Add((Text(e), file, tokens[k]));
        }
        foreach (var (entity, file, token) in typed)
            if (dynamicBodies.ContainsKey(entity))
            {
                Warn((file, token), BodyAndCollisions, $"'{entity}' gets a dynamic body (EntityBody with mass) and an EntityType: a body is never a source " +
                    "of Blitz's Collisions, so it is not stopped by them. Use either the body (it pushes and is pushed) or Blitz collisions, not both.");
                break;
            }

        // Streamed music plays once: PlayMusic of an OGG, MP3 or WAV file in a program that never asks ChannelPlaying.
        if (!Uses("ChannelPlaying"))
            foreach (var (file, tokens) in statements)
            {
                var i = tokens.FindIndex(t => t.IsWord("PlayMusic"));
                if (i < 0) continue;
                var name = tokens.Skip(i + 1).FirstOrDefault(t => t.Kind == TokenKind.String)?.Text ?? "";
                if (name.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)
                    || name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
                {
                    Warn((file, tokens[i]), MusicOnce, "PlayMusic plays the file once. To loop it, call PlayMusic again when ChannelPlaying(channel) gives 0.");
                    break;
                }
            }

        // And evaluates both sides: "x <> Null And x\field" reads the field of Null.
        foreach (var (file, tokens) in statements)
            for (var i = 0; i + 4 < tokens.Count; i++)
                if (tokens[i].Kind == TokenKind.Word && tokens[i + 1].Text == "<>" && tokens[i + 2].IsWord("Null") && tokens[i + 3].IsWord("And")
                    && tokens.Skip(i + 4).TakeWhile(t => !t.IsWord("Or") && !t.IsWord("Then")).Zip(tokens.Skip(i + 5), (a, b) => (a, b))
                        .Any(p => p.a.IsWord(tokens[i].Text) && p.b.Text == "\\"))
                {
                    Warn((file, tokens[i + 3]), AndNoShortCircuit, $"And evaluates both sides: when {tokens[i].Text} is Null, {tokens[i].Text}\\... is still read " +
                        "and stops the program (\"Object does not exist\"). Nest the test instead: If x <> Null Then If x\\field ...");
                    break;
                }

        found.AddRange(TweakWarnings(sources));
        return found;
    }

    static bool IsZero(List<Token> arg) => arg.Count == 1 && arg[0].Kind == TokenKind.Number && double.TryParse(arg[0].Text,
        System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) && v == 0;

    static string Text(List<Token> arg) => string.Concat(arg.Select(t => t.Text)).ToLowerInvariant();

    /// <summary>The comma-separated arguments of a command statement starting at <paramref name="from"/> (with or without
    /// parentheses around them all).</summary>
    static List<List<Token>> Arguments(List<Token> tokens, int from)
    {
        var args = new List<List<Token>>();
        var current = new List<Token>();
        var depth = 0;
        for (var i = from; i < tokens.Count; i++)
        {
            var t = tokens[i];
            if (t.Text == "(") depth++;
            if (t.Text == ")") depth--;
            if (t.Text == "," && depth == 0)
            {
                args.Add(current);
                current = [];
                continue;
            }
            current.Add(t);
        }
        if (current.Count > 0) args.Add(current);
        return args;
    }

    // ----- tokens -----

    enum TokenKind { Word, Number, String, Symbol }

    sealed record Token(TokenKind Kind, string Text, int Line, int Column)
    {
        public bool IsWord(string word) => Kind == TokenKind.Word && string.Equals(TrimTag(Text), word, StringComparison.OrdinalIgnoreCase);
        static string TrimTag(string s) => s.TrimEnd('#', '$', '%');
    }

    sealed record Source(string File, List<List<Token>> Statements);

    /// <summary>The statements of a source text (split at line ends and colons outside strings), each a list of tokens;
    /// comments (from ;) are dropped.</summary>
    static List<List<Token>> Tokenize(string text)
    {
        var statements = new List<List<Token>>();
        var lines = text.Replace("\r\n", "\n").Split('\n');
        for (var l = 0; l < lines.Length; l++)
        {
            var line = lines[l];
            var current = new List<Token>();
            var i = 0;
            while (i < line.Length)
            {
                var c = line[i];
                if (c == ';') break;
                if (char.IsWhiteSpace(c)) { i++; continue; }
                var start = i;
                if (c == '"')
                {
                    var end = line.IndexOf('"', i + 1);
                    if (end < 0) end = line.Length;
                    current.Add(new Token(TokenKind.String, line[(i + 1)..end], l + 1, start + 1));
                    i = end + 1;
                }
                else if (char.IsLetter(c) || c == '_')
                {
                    while (i < line.Length && (char.IsLetterOrDigit(line[i]) || line[i] == '_')) i++;
                    if (i < line.Length && line[i] is '#' or '$' or '%') i++;
                    current.Add(new Token(TokenKind.Word, line[start..i], l + 1, start + 1));
                }
                else if (char.IsDigit(c) || (c == '.' && i + 1 < line.Length && char.IsDigit(line[i + 1])))
                {
                    while (i < line.Length && (char.IsDigit(line[i]) || line[i] == '.')) i++;
                    current.Add(new Token(TokenKind.Number, line[start..i], l + 1, start + 1));
                }
                else if (c == ':')
                {
                    if (current.Count > 0) statements.Add(current);
                    current = [];
                    i++;
                }
                else
                {
                    var two = i + 1 < line.Length ? line.Substring(i, 2) : "";
                    var symbol = two is "<>" or "<=" or ">=" or "=<" or "=>" ? two : c.ToString();
                    current.Add(new Token(TokenKind.Symbol, symbol, l + 1, start + 1));
                    i += symbol.Length;
                }
            }
            if (current.Count > 0) statements.Add(current);
        }
        return statements;
    }
}
