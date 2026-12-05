namespace Bolt.Blitz;

/// <summary>File names as Blitz programs write them: either separator, any case, relative to the run's current directory.</summary>
public static class BlitzPath
{
    /// <summary>The full path of <paramref name="path"/>: backslashes are accepted on every platform, a relative path is taken
    /// from the run's current directory (see <see cref="FileState.CurrentDirectory"/>), "." and ".." are folded away, and a trailing
    /// separator is kept. Off Windows, a drive letter is dropped (<c>C:\a\b</c> is <c>/a/b</c>) and a name that does not exist
    /// as written is matched without regard to case (<see cref="FileNames"/>). Returns "" for "". Never throws: a name that cannot be a path comes back as written, and the file system then
    /// refuses it.</summary>
    public static string Resolve(BlitzRuntime runtime, string path)
    {
        if (path.Length == 0)
            return "";
        return Resolve(FileState.Of(runtime).CurrentDirectory, path);
    }

    internal static string Resolve(string currentDirectory, string path)
    {
        var text = FileNames.FromWindows(path);
        string full;
        try
        {
            full = Path.GetFullPath(text, currentDirectory);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException)
        {
            return Path.Join(currentDirectory, text);
        }
        return FileNames.MatchExistingCase(full);
    }

    /// <summary>Whether <paramref name="name"/> holds a character no Windows file name can: a file or directory of that
    /// name is not made on any system, so that a program behaves the same everywhere.</summary>
    internal static bool HasCharacterWindowsRefuses(string name)
    {
        foreach (var c in name)
            if (c < ' ' || c is '*' or '?' or '"' or '<' or '>' or '|')
                return true;
        return false;
    }
}
