namespace Bolt.Export.Packing;

/// <summary>Finds strings in a program's source that name a fixed path outside its folder: starting with <c>../</c>,
/// <c>/</c>, <c>\</c> or a drive (<c>C:</c>). Media there are not packed, so the export warns with file and line.</summary>
public static class FixedPaths
{
    /// <summary>One warning per string, as <c>file(line): text</c>.</summary>
    /// <param name="sources">Each source file: its full path and the name to show (relative to the program).</param>
    public static List<string> Find(IEnumerable<(string Path, string Name)> sources)
    {
        var warnings = new List<string>();
        foreach (var (path, name) in sources)
        {
            string[] lines;
            try { lines = File.ReadAllLines(path); }
            catch (IOException) { continue; }
            for (var i = 0; i < lines.Length; i++)
                foreach (var text in Strings(lines[i]))
                    if (IsFixed(text))
                        warnings.Add($"{name}({i + 1}): \"{text}\" is outside the program's folder: it is not packed, " +
                            "and the game will not find it on another computer.");
        }
        return warnings;
    }

    /// <summary>The string literals of one line of Blitz source, up to its comment.</summary>
    static IEnumerable<string> Strings(string line)
    {
        for (var i = 0; i < line.Length; i++)
        {
            if (line[i] == ';') yield break;
            if (line[i] != '"') continue;
            var end = line.IndexOf('"', i + 1);
            if (end < 0) yield break;
            yield return line[(i + 1)..end];
            i = end;
        }
    }

    /// <summary>Whether a string is a path above or outside the program's folder. A lone <c>/</c> or <c>..</c>, as
    /// programs join names with or skip in <c>ReadDir</c>, is not.</summary>
    internal static bool IsFixed(string text)
    {
        var drive = text.Length >= 3 && char.IsAsciiLetter(text[0]) && text[1] == ':' && text[2] is '/' or '\\';
        if (!(StartsOutside(text) || drive)) return false;
        // Text that cannot be a file name on Windows (a key row such as "\ZXCVBNM,./", a question) is not a path.
        return !CannotBeAPath(drive ? text[2..] : text);
    }

    static bool StartsOutside(string text)
    {
        if (text.StartsWith("../", StringComparison.Ordinal) || text.StartsWith("..\\", StringComparison.Ordinal)) return true;
        if (text.Length >= 2 && text[0] is '/' or '\\' && char.IsAsciiLetterOrDigit(text[1])) return true;
        return text.Length >= 2 && text[0] is '\\' && text[1] is '\\';
    }

    /// <summary>Whether the text has a character no file name has on Windows (<c>: &lt; &gt; " | ? *</c>, control
    /// characters) or a comma, which a path in a program hardly ever has.</summary>
    static bool CannotBeAPath(string text) => text.Any(c => c is ':' or '<' or '>' or '"' or '|' or '?' or '*' or ',' || char.IsControl(c));
}
