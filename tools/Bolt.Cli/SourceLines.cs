using System.Text;
using Bolt.Blitz;

namespace Bolt.Cli;

/// <summary>The text of the lines of a program's source files, for the debugger: files are read when first asked for (the
/// main file and its Include files, as the compiler reads them) and kept.</summary>
sealed class SourceLines(string mainDirectory)
{
    readonly Dictionary<string, string[]?> files = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The line of a position, or null when its file cannot be read or has no such line.</summary>
    public string? Line(SourcePosition position)
    {
        var lines = Lines(position.File);
        return lines is not null && position.Line >= 1 && position.Line <= lines.Length ? lines[position.Line - 1] : null;
    }

    string[]? Lines(string file)
    {
        if (files.TryGetValue(file, out var known)) return known;
        string[]? lines = null;
        try
        {
            var path = Path.GetFullPath(file, mainDirectory);
            if (File.Exists(path))
                lines = Encoding.Latin1.GetString(File.ReadAllBytes(path)).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }
        files[file] = lines;
        return lines;
    }
}
