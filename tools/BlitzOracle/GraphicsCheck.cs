namespace Bolt.Blitz.Oracle;

/// <summary>Decides, from the source text alone, whether a program may be sent to real Blitz3D: every
/// <c>Graphics</c> and <c>Graphics3D</c> call, in the program and in every file it includes, must have the literal arguments
/// <c>w,h,0,2</c> (windowed) with w ≤ 640 and h ≤ 480 (picture mode), or the same with any literal depth (plain runs). Anything else may go fullscreen and change the owner's desktop
/// resolution, so it is refused before anything runs. A program with no such call at all draws on Blitz3D's default
/// 400x300 window and is allowed.</summary>
static class GraphicsCheck
{
    public const int MaxWidth = 640, MaxHeight = 480;

    /// <summary>Why the program is refused, or null when it may run.</summary>
    /// <param name="files">The folder of support files the run copies (null for none): the only place an Include may come from.</param>
    /// <param name="folder">The program's folder inside the run's directory, which Blitz3D resolves Include paths against.</param>
    /// <param name="anyDepth">True for plain runs: the depth argument may be any literal whole number (only the mode and the size
    /// decide whether the desktop could change). False for picture mode: the depth must be 0.</param>
    public static string? Refusal(string source, string? files, string folder, bool anyDepth = false)
    {
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return Check(source, "the program", files, folder, visited, anyDepth);
    }

    static string? Check(string source, string name, string? files, string folder, HashSet<string> visited, bool anyDepth)
    {
        var tokens = Tokenize(source);
        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
            if (token.Kind != Kind.Word) continue;
            if (token.Text.Equals("Graphics", StringComparison.OrdinalIgnoreCase)
                || token.Text.Equals("Graphics3D", StringComparison.OrdinalIgnoreCase))
            {
                if (GraphicsCallProblem(tokens, i, anyDepth) is { } problem)
                    return $"{name}, line {token.Line}: {token.Text} {problem}; only literal arguments w,{(anyDepth ? "h,depth" : "h,0")},2 (windowed) with " +
                        $"w <= {MaxWidth} and h <= {MaxHeight} are allowed";
            }
            else if (token.Text.Equals("Include", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= tokens.Count || tokens[i + 1].Kind != Kind.String)
                    return $"{name}, line {token.Line}: an Include whose file name is not a string literal cannot be checked";
                var included = tokens[i + 1].Text;
                var path = IncludedFile(included, files, folder);
                if (path is null)
                    return $"{name}, line {token.Line}: Include \"{included}\" is not among the supplied files, so its Graphics calls cannot be checked";
                if (!visited.Add(path)) continue; // Blitz3D includes a file once
                var text = File.ReadAllText(path, System.Text.Encoding.Latin1);
                if (Check(text, $"included file \"{included}\"", files, folder, visited, anyDepth) is { } refusal)
                    return refusal;
            }
        }
        return null;
    }

    /// <summary>The full path of an included file when it is inside the supplied files and exists; null otherwise.
    /// Blitz3D resolves Include paths against its current directory, which is the program's folder.</summary>
    static string? IncludedFile(string included, string? files, string folder)
    {
        if (files is null) return null;
        var root = Path.GetFullPath(files);
        if (!root.EndsWith(Path.DirectorySeparatorChar)) root += Path.DirectorySeparatorChar;
        string path;
        try
        {
            path = Path.GetFullPath(Path.Combine(root, folder, included));
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
        return path.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(path) ? path : null;
    }

    /// <summary>What is wrong with the call whose command word is at <paramref name="at"/>, or null when it is
    /// <c>w,h,0,2</c> with literal integers in range, with or without parentheses, ending the statement.</summary>
    static string? GraphicsCallProblem(List<Token> tokens, int at, bool anyDepth)
    {
        var i = at + 1;
        bool Is(char symbol) => i < tokens.Count && tokens[i].Kind == Kind.Symbol && tokens[i].Text[0] == symbol;

        var parenthesised = Is('(');
        if (parenthesised) i++;
        var values = new int[4];
        for (var n = 0; n < 4; n++)
        {
            if (n > 0)
            {
                if (!Is(',')) return "does not have four arguments";
                i++;
            }
            if (i >= tokens.Count || tokens[i].Kind != Kind.Integer || !int.TryParse(tokens[i].Text, out values[n]))
                return "has an argument that is not a literal whole number";
            i++;
        }
        if (parenthesised)
        {
            if (!Is(')')) return "has more than four arguments or an expression as an argument";
            i++;
        }
        var ends = i >= tokens.Count || tokens[i].Kind == Kind.LineEnd || Is(':');
        if (!ends) return "has more than four arguments or an expression as an argument";
        var (w, h, depth, mode) = (values[0], values[1], values[2], values[3]);
        if (mode != 2) return $"has mode {mode}, not 2 (windowed)";
        if (depth != 0 && !anyDepth) return $"has depth {depth}, not 0";
        if (w is < 1 or > MaxWidth || h is < 1 or > MaxHeight) return $"asks for {w}x{h}";
        return null;
    }

    enum Kind { Word, Integer, Number, String, Symbol, LineEnd }

    readonly record struct Token(Kind Kind, string Text, int Line);

    /// <summary>Splits Blitz source into tokens the way Blitz3D's toker does as far as this check needs: strings and comments
    /// end at a line feed, words start with a letter, numbers are digits with an optional fraction. Comments are dropped;
    /// a string token's text is its content without the quotes.</summary>
    static List<Token> Tokenize(string source)
    {
        var tokens = new List<Token>();
        var line = 1;
        var i = 0;
        while (i < source.Length)
        {
            var c = source[i];
            if (c == '\n')
            {
                tokens.Add(new Token(Kind.LineEnd, "\n", line++));
                i++;
            }
            else if (char.IsWhiteSpace(c)) i++;
            else if (c == ';')
            {
                while (i < source.Length && source[i] != '\n') i++;
            }
            else if (c == '"')
            {
                var end = i + 1;
                while (end < source.Length && source[end] != '"' && source[end] != '\n') end++;
                tokens.Add(new Token(Kind.String, source[(i + 1)..end], line));
                i = end < source.Length && source[end] == '"' ? end + 1 : end;
            }
            else if (char.IsAsciiLetter(c))
            {
                var end = i + 1;
                while (end < source.Length && (char.IsAsciiLetterOrDigit(source[end]) || source[end] == '_')) end++;
                tokens.Add(new Token(Kind.Word, source[i..end], line));
                i = end;
            }
            else if (char.IsAsciiDigit(c) || (c == '.' && i + 1 < source.Length && char.IsAsciiDigit(source[i + 1])))
            {
                var end = i;
                while (end < source.Length && char.IsAsciiDigit(source[end])) end++;
                var kind = Kind.Integer;
                if (end < source.Length && source[end] == '.')
                {
                    kind = Kind.Number;
                    end++;
                    while (end < source.Length && char.IsAsciiDigit(source[end])) end++;
                }
                tokens.Add(new Token(kind, source[i..end], line));
                i = end;
            }
            else
            {
                tokens.Add(new Token(Kind.Symbol, c.ToString(), line));
                i++;
            }
        }
        return tokens;
    }
}
