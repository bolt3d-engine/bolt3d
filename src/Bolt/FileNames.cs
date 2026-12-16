namespace Bolt;

/// <summary>File names written for Windows (any case, a drive letter) found on file systems where case counts and there
/// are no drives. The mapping is described in docs/blitz-differences.md ("File names on Linux and macOS").</summary>
public static class FileNames
{
    /// <summary>On Windows: <paramref name="fullPath"/> as it is. Elsewhere: the path with each directory and file name
    /// that does not exist as written, but does in another case, changed to the case it has (the first such entry in
    /// ordinal order of names, so the choice does not depend on the file system's listing order). The parts that do not
    /// exist in any case are left as they are. Never throws.</summary>
    /// <param name="cache">Null: the disk is asked each time. Otherwise what the disk said is kept in it and asked first
    /// (see <see cref="FileNameCache"/>): for many lookups in the same folders, such as the files one model names.</param>
    public static string MatchExistingCase(string fullPath, FileNameCache? cache = null) =>
        OperatingSystem.IsWindows() ? fullPath : MatchExistingCaseOnAnySystem(fullPath, cache);

    /// <summary><see cref="MatchExistingCase"/> without the test for Windows (tests run it everywhere).</summary>
    public static string MatchExistingCaseOnAnySystem(string fullPath, FileNameCache? cache = null)
    {
        if (fullPath.Length == 0 || Exists(fullPath, cache))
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
            if (exists && !Exists(next, cache))
            {
                if (FindIgnoringCase(current, part, cache) is { } found)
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

    /// <summary>True when <paramref name="cache"/> has seen that <paramref name="path"/> does not exist: a file there need
    /// not be opened to learn that it is missing. False when it has not been asked, or exists.</summary>
    public static bool KnownMissing(string path, FileNameCache? cache) =>
        cache is not null && cache.Exists.TryGetValue(path, out var exists) && !exists;

    static bool Exists(string path, FileNameCache? cache)
    {
        if (cache is null) return Exists(path);
        if (!cache.Exists.TryGetValue(path, out var exists))
            cache.Exists.Add(path, exists = Exists(path));
        return exists;
    }

    static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    static string? FindIgnoringCase(string directory, string name, FileNameCache? cache)
    {
        if (cache is null)
            return Best(Entries(directory), name);
        if (!cache.Names.TryGetValue(directory, out var names))
        {
            // each name in any case, to the first of its spellings in ordinal order (as Best chooses)
            if (Entries(directory) is { } entries)
            {
                names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var found in entries)
                    if (!names.TryGetValue(found, out var best) || string.CompareOrdinal(found, best) < 0)
                        names[found] = found;
            }
            cache.Names.Add(directory, names);
        }
        return names is not null && names.TryGetValue(name, out var match) ? match : null;
    }

    /// <summary>The first of <paramref name="entries"/> equal to <paramref name="name"/> in any case, in ordinal order.</summary>
    static string? Best(List<string>? entries, string name)
    {
        string? best = null;
        foreach (var found in entries ?? [])
            if (string.Equals(found, name, StringComparison.OrdinalIgnoreCase) && (best is null || string.CompareOrdinal(found, best) < 0))
                best = found;
        return best;
    }

    /// <summary>The names in <paramref name="directory"/>; null when it cannot be listed.</summary>
    static List<string>? Entries(string directory)
    {
        try
        {
            return Directory.EnumerateFileSystemEntries(directory).Select(entry => Path.GetFileName(entry)).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException)
        {
            return null;
        }
    }
}

/// <summary>What <see cref="FileNames.MatchExistingCase"/> learned of the disk: which paths exist and the names in each
/// folder it listed, kept for a burst of lookups in the same folders (the files one model names), so that a thousand
/// missing names in one folder cost one listing of it rather than a thousand, and a walk from the root asks for each
/// folder on the way once. It holds what the disk said when first asked, so it is made for one burst and dropped:
/// files made or removed meanwhile are not seen. Not thread-safe.</summary>
public sealed class FileNameCache
{
    internal Dictionary<string, bool> Exists { get; } = new(StringComparer.Ordinal);

    /// <summary>A listed folder's names in any case, to the spelling a lookup takes; null for a folder that cannot be listed.</summary>
    internal Dictionary<string, Dictionary<string, string>?> Names { get; } = new(StringComparer.Ordinal);
}
