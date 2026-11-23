namespace Bolt.Blitz;

/// <summary>File names as Blitz programs write them: either separator, any case, relative to the run's current directory.</summary>
public static class BlitzPath
{
    /// <summary>The full path of <paramref name="path"/>: backslashes are accepted on every platform, a relative path is taken
    /// from the run's current directory (see <see cref="FileState.CurrentDirectory"/>), "." and ".." are folded away, and a trailing
    /// separator is kept. On a case-sensitive file system, a name that does not exist as written is matched without regard to
    /// case. Returns "" for "". Never throws: a name that cannot be a path comes back as written, and the file system then
    /// refuses it.</summary>
    public static string Resolve(BlitzRuntime runtime, string path)
    {
        if (path.Length == 0)
            return "";
        return Resolve(FileState.Of(runtime).CurrentDirectory, path);
    }

    internal static string Resolve(string currentDirectory, string path)
    {
        var text = Path.DirectorySeparatorChar == '\\' ? path : path.Replace('\\', Path.DirectorySeparatorChar);
        string full;
        try
        {
            full = Path.GetFullPath(text, currentDirectory);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException)
        {
            return Path.Join(currentDirectory, text);
        }
        return OperatingSystem.IsWindows() ? full : MatchExistingCase(full);
    }

    /// <summary>On a case-sensitive file system: the path with each directory and file name that exists in a different case
    /// changed to the case it has. The parts that do not exist are left as they are.</summary>
    internal static string MatchExistingCase(string full)
    {
        if (Exists(full))
            return full;
        var root = Path.GetPathRoot(full) ?? "";
        var separators = new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar };
        var parts = full[root.Length..].Split(separators, StringSplitOptions.RemoveEmptyEntries);
        var trailing = full.Length > root.Length && Array.IndexOf(separators, full[^1]) >= 0 ? Path.DirectorySeparatorChar.ToString() : "";
        var current = root;
        for (var i = 0; i < parts.Length; i++)
        {
            var next = Path.Join(current, parts[i]);
            if (!Exists(next) && FindIgnoringCase(current, parts[i]) is { } found)
                next = Path.Join(current, found);
            current = next;
        }
        return current + trailing;
    }

    static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    static string? FindIgnoringCase(string directory, string name)
    {
        try
        {
            foreach (var entry in Directory.EnumerateFileSystemEntries(directory))
                if (string.Equals(Path.GetFileName(entry), name, StringComparison.OrdinalIgnoreCase))
                    return Path.GetFileName(entry);
        }
        catch (Exception e) when (FileState.IsFileSystemFailure(e))
        {
        }
        return null;
    }
}
