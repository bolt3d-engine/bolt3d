using System.Text.RegularExpressions;

namespace Bolt.Ide.Core;

/// <param name="Column">0 when the line gives none.</param>
public sealed record SourceLink(string File, int Line, int Column);

/// <summary>Finds the source position in a line of program output, so the output pane can make it clickable.</summary>
public static partial class OutputParser
{
    // "file.bb(12,5): text", "file.bb(12): text" or "  at fn (file.bb(12))". The file name may hold spaces and parentheses.
    [GeneratedRegex(@"^\s*(?:at\s+\S+\s+\()?(?<file>.+?\.bb)\((?<line>\d+)(?:,(?<column>\d+))?\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Position();

    /// <summary>A relative file is resolved against <paramref name="workingDirectory"/>.</summary>
    public static SourceLink? Find(string line, string workingDirectory)
    {
        var match = Position().Match(line);
        if (!match.Success || !int.TryParse(match.Groups["line"].Value, out var lineNumber))
            return null;
        _ = int.TryParse(match.Groups["column"].Value, out var column);
        try
        {
            var file = match.Groups["file"].Value;
            var full = Path.IsPathRooted(file) ? Path.GetFullPath(file) : Path.GetFullPath(Path.Combine(workingDirectory, file));
            return new SourceLink(full, lineNumber, column);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
