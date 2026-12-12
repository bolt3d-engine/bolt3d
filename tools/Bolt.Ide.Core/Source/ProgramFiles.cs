using Bolt.Blitz;

namespace Bolt.Ide.Core;

/// <summary>Which files make up a program, as the compiler finds them.</summary>
public static class ProgramFiles
{
    /// <summary>The main file a tab's file is edited as part of (design section 4): an open file that includes it, else a .bb
    /// in its folder that includes it (first by ordinal-ignore-case name), else one in the folder above (a program's
    /// <c>src</c> lies beside its <c>main.bb</c>), else itself.</summary>
    public static string MainFileFor(string file, IReadOnlyCollection<string> openFiles, Func<string, string?> readFile,
        Func<string, IEnumerable<string>> listFolderBbFiles)
    {
        var target = Path.GetFullPath(file);
        bool Includes(string includer)
        {
            if (Path.GetFullPath(includer).Equals(target, StringComparison.OrdinalIgnoreCase)) return false;
            var text = SafeRead(readFile, includer);
            return text is not null && ProgramLoader.IncludePaths(text).Any(path =>
                SafeCandidates(Path.GetDirectoryName(Path.GetFullPath(includer))!, includer, path)
                    .FirstOrDefault(c => c.Equals(target, StringComparison.OrdinalIgnoreCase) || SafeRead(readFile, c) is not null) is { } first
                && first.Equals(target, StringComparison.OrdinalIgnoreCase));
        }

        var open = openFiles.Order(StringComparer.OrdinalIgnoreCase).FirstOrDefault(Includes);
        if (open is not null) return open;
        var folder = Path.GetDirectoryName(target);
        foreach (var place in new[] { folder, Path.GetDirectoryName(folder) })
            if (place is not null && listFolderBbFiles(place).Order(StringComparer.OrdinalIgnoreCase).FirstOrDefault(Includes) is { } found)
                return found;
        return file;
    }

    /// <summary>The files an Include may name, in the order the compiler tries them: the main file's folder, then the
    /// including file's folder (as <c>ProgramLoader.Candidates</c>).</summary>
    public static IEnumerable<string> IncludeCandidates(string mainDir, string includingFile, string path) =>
        new[] { mainDir, Path.GetDirectoryName(includingFile)! }
            .Select(dir => Path.GetFullPath(Path.Combine(dir, FileNames.FromWindows(path.Replace('\\', '/')))))
            .Distinct(StringComparer.OrdinalIgnoreCase);

    /// <summary><see cref="IncludeCandidates"/>, or nothing for a path the file system rejects (a file that cannot be opened).</summary>
    internal static IReadOnlyList<string> SafeCandidates(string mainDir, string includingFile, string path)
    {
        try { return IncludeCandidates(mainDir, includingFile, path).ToList(); }
        catch (Exception e) when (IsBadPath(e)) { return []; }
    }

    /// <summary>The text of a file, or null when there is none or it cannot be read.</summary>
    internal static string? SafeRead(Func<string, string?> readFile, string file)
    {
        try { return readFile(file); }
        catch (Exception e) when (IsBadPath(e)) { return null; }
    }

    static bool IsBadPath(Exception e) =>
        e is ArgumentException or IOException or NotSupportedException or UnauthorizedAccessException or System.Security.SecurityException;
}
