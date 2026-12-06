using System.Text.RegularExpressions;

namespace Bolt.Ide.Core;

/// <param name="Group">"Tutorials", "Examples", "Games" or "Demos" (the pane shows them in that order).</param>
/// <param name="Path">Full path of the program.</param>
/// <param name="HelpPageId">The help page that goes with the entry; else null.</param>
public sealed record ExampleEntry(string Group, string Title, string Path, string Description, string? HelpPageId);

/// <summary>Reads <c>docs/help/examples.md</c>: a level-2 heading per group, then one list item per entry,
/// <c>- [Title](relative/path.bb): description</c> with an optional trailing <c>(help: page-id)</c>.</summary>
public static partial class ExamplesList
{
    [GeneratedRegex(@"^\s*[-*]\s+\[(?<title>[^\]]+)\]\((?<path>[^)\s]+)\)\s*:?\s*(?<rest>.*)$")]
    private static partial Regex EntryLine();

    [GeneratedRegex(@"\s*\(help:\s*(?<id>[^)]+?)\s*\)\s*$")]
    private static partial Regex HelpSuffix();

    /// <summary>Paths are relative to <paramref name="examplesFolder"/> (the folder of the list when null). A missing or
    /// malformed file gives what parses; never throws.</summary>
    public static IReadOnlyList<ExampleEntry> Load(string? examplesMdPath, string? examplesFolder)
    {
        var entries = new List<ExampleEntry>();
        string[] lines;
        try
        {
            if (examplesMdPath is null || !File.Exists(examplesMdPath))
                return entries;
            lines = File.ReadAllLines(examplesMdPath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return entries;
        }

        var folder = examplesFolder ?? Path.GetDirectoryName(Path.GetFullPath(examplesMdPath)) ?? "";
        string? group = null;
        foreach (var line in lines)
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                group = line[3..].Trim();
                continue;
            }
            var match = EntryLine().Match(line);
            if (group is null || !match.Success)
                continue;

            var description = match.Groups["rest"].Value.Trim();
            string? helpId = null;
            if (HelpSuffix().Match(description) is { Success: true } suffix)
            {
                helpId = suffix.Groups["id"].Value;
                description = description[..suffix.Index].TrimEnd();
            }
            string path;
            try
            {
                path = Path.GetFullPath(Path.Combine(folder, match.Groups["path"].Value.Replace('/', Path.DirectorySeparatorChar)));
            }
            catch (ArgumentException)
            {
                continue;
            }
            entries.Add(new ExampleEntry(group, match.Groups["title"].Value.Trim(), path, description, helpId));
        }
        return entries;
    }
}
