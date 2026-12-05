namespace Bolt;

/// <summary>File names written for Windows (any case, a drive letter) found on file systems where case counts and there
/// are no drives. The mapping is described in docs/blitz-differences.md ("File names on Linux and macOS").</summary>
public static class FileNames
{
    /// <summary>On Windows: <paramref name="fullPath"/> as it is. Elsewhere: the path with each directory and file name
    /// that does not exist as written, but does in another case, changed to the case it has (the first such entry in
    /// ordinal order of names, so the choice does not depend on the file system's listing order). The parts that do not
    /// exist in any case are left as they are. Never throws.</summary>
    public static string MatchExistingCase(string fullPath) =>
        OperatingSystem.IsWindows() ? fullPath : MatchExistingCaseOnAnySystem(fullPath);

    /// <summary><see cref="MatchExistingCase"/> without the test for Windows (tests run it everywhere).</summary>
    public static string MatchExistingCaseOnAnySystem(string fullPath)
    {
        if (fullPath.Length == 0 || Exists(fullPath))
            return fullPath;
        var root = Path.GetPathRoot(fullPath) ?? "";
        var separators = new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar };
        var parts = fullPath[root.Length..].Split(separators, StringSplitOptions.RemoveEmptyEntries);
        var trailing = fullPath.Length > root.Length && Array.IndexOf(separators, fullPath[^1]) >= 0 ? Path.DirectorySeparatorChar.ToString() : "";
        var current = root;
        var exists = true;                                   // whether 'current' exists: below a missing part nothing does
        foreach (var part in parts)
        {
            var next = Path.Join(current, part);
            if (exists && !Exists(next))
            {
                if (FindIgnoringCase(current, part) is { } found)
                    next = Path.Join(current, found);
                else
                    exists = false;
            }
            current = next;
        }
        return current + trailing;
    }

    /// <summary>A Windows path made usable where there are no drive letters: on Windows <paramref name="path"/> as it is;
    /// elsewhere backslashes become slashes and a leading drive letter is dropped, so <c>C:\games\a.png</c> is
    /// <c>/games/a.png</c> and <c>C:a.png</c> is <c>a.png</c>.</summary>
    public static string FromWindows(string path) => OperatingSystem.IsWindows() ? path : FromWindowsOnAnySystem(path, '/');

    /// <summary><see cref="FromWindows"/> without the test for Windows, with the separator to write.</summary>
    public static string FromWindowsOnAnySystem(string path, char separator)
    {
        var text = path.Replace('\\', separator);
        return text.Length >= 2 && text[1] == ':' && char.IsAsciiLetter(text[0]) ? text[2..] : text;
    }

    static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    static string? FindIgnoringCase(string directory, string name)
    {
        try
        {
            string? best = null;
            foreach (var entry in Directory.EnumerateFileSystemEntries(directory))
            {
                var found = Path.GetFileName(entry);
                if (string.Equals(found, name, StringComparison.OrdinalIgnoreCase) && (best is null || string.CompareOrdinal(found, best) < 0))
                    best = found;
            }
            return best;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException)
        {
            return null;
        }
    }
}
