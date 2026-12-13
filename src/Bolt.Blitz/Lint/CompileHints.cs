using System.Text.RegularExpressions;

namespace Bolt.Blitz;

/// <summary>A hint after a compile error whose message does not say what is wrong, for the mistakes coding agents made
/// most: Not right after And or Or, a reserved word used as a name, an array used before its Dim, exponent notation, a
/// function called as a statement with parentheses around several arguments. The error itself is Blitz3D's; the hint
/// is printed after it ("hint: ..."). Null when no hint applies.</summary>
public static partial class CompileHints
{
    static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "After", "And", "Before", "Case", "Const", "Data", "Default", "Delete", "Dim", "Each", "Else", "ElseIf", "End",
        "EndIf", "Exit", "False", "Field", "First", "Float", "For", "Forever", "Function", "Global", "Gosub", "Goto", "If",
        "Include", "Insert", "Int", "Last", "Local", "Mod", "New", "Next", "Not", "Null", "Or", "Pi", "Read", "Repeat",
        "Restore", "Return", "Sar", "Select", "Shl", "Shr", "Step", "Str", "Then", "To", "True", "Type", "Until", "Wend",
        "While", "Xor", "Handle", "Object",
    };

    /// <param name="read">Reads a source file of the program (null when it cannot).</param>
    /// <param name="files">Every source file of the program, for hints that look elsewhere (where an array is dimmed).</param>
    public static string? For(BlitzCompileException error, Func<string, string?> read, IEnumerable<string>? files = null)
    {
        var p = error.Position;
        var text = read(p.File);
        if (text is null || p.Line < 1) return null;
        var lines = text.Replace("\r\n", "\n").Split('\n');
        if (p.Line > lines.Length) return null;
        var line = StripComment(lines[p.Line - 1]);
        var message = error.Text;

        if (AndNot().Match(line) is { Success: true } andNot)
            return $"Blitz does not allow Not right after {andNot.Groups[1].Value}: write a {andNot.Groups[1].Value} (Not b).";

        if (FunctionNotFound().Match(message) is { Success: true } notFound)
        {
            var name = notFound.Groups[1].Value;
            if (Exponent().IsMatch(name) && Regex.IsMatch(line, $@"\d\.?{Regex.Escape(name)}\b", RegexOptions.IgnoreCase))
                return "Blitz has no exponent notation (1e9): write the number out, such as 1000000000.0.";
            var dim = new Regex($@"^\s*Dim\s+{Regex.Escape(name)}\s*[#$%]?\s*\(", RegexOptions.IgnoreCase | RegexOptions.Multiline);
            foreach (var file in files ?? [p.File])
                if (read(file) is { } source && dim.IsMatch(source))
                    return $"'{name}' is an array: its Dim must come before its first use in the program (an Include of the file " +
                        "with the Dim, or the Dim itself, must come earlier).";
        }

        // A reserved word where a name goes: "last = 3", "Local first", "Global field%", "x, step".
        foreach (Match word in Word().Matches(line))
        {
            if (!Reserved.Contains(word.Value)) continue;
            var before = line[..word.Index].TrimEnd();
            var after = line[(word.Index + word.Length)..].TrimStart('#', '$', '%').TrimStart();
            var asName = (after.StartsWith('=') && !after.StartsWith("==") && (before.Length == 0 || before.EndsWith(':') || before.EndsWith(',')))
                || Regex.IsMatch(before, @"\b(Local|Global|Const)\s*$|\b(Local|Global|Const|Dim)\s+[^:]*,\s*$", RegexOptions.IgnoreCase);
            if (asName && word.Index + 1 <= p.Column + 1)
                return $"'{word.Value}' is a reserved word in Blitz and cannot name a variable, array, function or field: rename it.";
        }

        if (message.StartsWith("Expecting ')'", StringComparison.Ordinal) && StatementCall().Match(line) is { Success: true } call)
            return $"A function called as a statement takes its arguments without parentheses: {call.Groups[1].Value} a, b. " +
                $"With parentheses, use its value: x = {call.Groups[1].Value}(a, b).";

        return null;
    }

    static string StripComment(string line)
    {
        var inString = false;
        for (var i = 0; i < line.Length; i++)
        {
            if (line[i] == '"') inString = !inString;
            else if (line[i] == ';' && !inString) return line[..i];
        }
        return line;
    }

    [GeneratedRegex(@"\b(And|Or|Xor)\s+Not\b", RegexOptions.IgnoreCase)]
    private static partial Regex AndNot();

    [GeneratedRegex(@"^Function '([^']+)' not found")]
    private static partial Regex FunctionNotFound();

    [GeneratedRegex(@"^e\d+$", RegexOptions.IgnoreCase)]
    private static partial Regex Exponent();

    [GeneratedRegex(@"[A-Za-z_][A-Za-z0-9_]*")]
    private static partial Regex Word();

    [GeneratedRegex(@"(?:^|:|\bThen|\bElse)\s*([A-Za-z_][A-Za-z0-9_]*)\s*\([^()]*,[^()]*\)", RegexOptions.IgnoreCase)]
    private static partial Regex StatementCall();
}
