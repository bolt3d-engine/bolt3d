namespace Bolt.Blitz;

/// <summary>File names as Blitz programs write them: either separator, any case, relative to the run's current directory.
/// <para>With a save folder (<see cref="BlitzRunOptions.SaveFolder"/>, an exported game) the program sees one folder, the
/// game folder it starts in: a name in it is read from the same place under the save folder when that exists there, else
/// from the game folder (<see cref="ResolveForReading"/>), and always written under the save folder
/// (<see cref="ResolveForWriting"/>). A full path outside the game folder, the save folder included, is used as it is.
/// Without a save folder both forms are <see cref="Resolve(BlitzRuntime, string)"/>.</para></summary>
public static class BlitzPath
{
    /// <summary>The file or directory a program reads by <paramref name="path"/>: <see cref="Resolve(BlitzRuntime, string)"/>,
    /// then, with a save folder, its copy in the save folder if there is one (a file or a directory), else the game folder's.
    /// Never throws.</summary>
    public static string ResolveForReading(BlitzRuntime runtime, string path)
    {
        var full = Resolve(runtime, path);
        return full.Length == 0 ? full : ForReading(FileState.Of(runtime), full);
    }

    /// <summary>Where a program writes <paramref name="path"/>: <see cref="Resolve(BlitzRuntime, string)"/>, or with a save
    /// folder the same place under the save folder. The folders it is in are made in the save folder when the game folder
    /// has them (so <c>WriteFile "saves/1.dat"</c> works when the game has a <c>saves</c> folder); a folder neither has is
    /// not made, and writing fails there as it does without a save folder. Never throws.</summary>
    public static string ResolveForWriting(BlitzRuntime runtime, string path)
    {
        var full = Resolve(runtime, path);
        if (full.Length == 0 || InSaveFolder(FileState.Of(runtime), full) is not { } saved)
            return full;
        MakeParent(saved, full);
        return saved;
    }

    /// <summary><see cref="ResolveForWriting"/> without making any folder: what DeleteFile and DeleteDir remove.</summary>
    internal static string ResolveInSaveFolder(BlitzRuntime runtime, string path)
    {
        var full = Resolve(runtime, path);
        return full.Length == 0 ? full : InSaveFolder(FileState.Of(runtime), full) ?? full;
    }

    /// <summary>The file OpenFile opens, to read and write: as <see cref="ResolveForWriting"/>, after copying the game
    /// folder's file to the save folder when the save folder has none, so that the game folder is never written.</summary>
    internal static string ResolveForUpdating(BlitzRuntime runtime, string path)
    {
        var full = Resolve(runtime, path);
        if (full.Length == 0 || InSaveFolder(FileState.Of(runtime), full) is not { } saved)
            return full;
        try
        {
            if (!File.Exists(saved) && !Directory.Exists(saved) && File.Exists(full))
            {
                MakeParent(saved, full);
                CopyIntoSaveFolder(full, saved);
            }
        }
        catch (Exception e) when (FileState.IsFileSystemFailure(e))
        {
        }
        return saved;
    }

    /// <summary>Whether <paramref name="fullPath"/> is in the run's save folder (false without one).</summary>
    internal static bool IsInSaveFolder(BlitzRuntime runtime, string fullPath) =>
        FileState.Of(runtime).SaveFolder is { } saves && Under(saves, fullPath) is not null;

    /// <summary>Copies a file into the save folder, writable by the player even when the game's copy is read-only (an
    /// installed app's files often are), so that the game can write to it later.</summary>
    internal static void CopyIntoSaveFolder(string from, string to)
    {
        File.Copy(from, to, true);
        if (OperatingSystem.IsWindows())
            File.SetAttributes(to, File.GetAttributes(to) & ~FileAttributes.ReadOnly);
        else
            File.SetUnixFileMode(to, File.GetUnixFileMode(to) | UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    /// <summary>Where a directory <paramref name="fullPath"/> of the game folder is looked in, in order: with a save folder,
    /// the same place under it first, then the path itself.</summary>
    internal static IEnumerable<string> DirectoriesToList(BlitzRuntime runtime, string fullPath)
    {
        if (InSaveFolder(FileState.Of(runtime), fullPath) is { } saved)
            yield return saved;
        yield return fullPath;
    }

    /// <summary>The lookup an exported game's 3D world reads the files that models name through
    /// (<see cref="Bolt.Scene.World.ModelFileLookup"/>); null without a save folder. A path in the game folder or in the
    /// save folder (a model read from the save folder names files beside it) is read by the reading rule.</summary>
    internal static Func<string, string>? ModelFileLookup(BlitzRuntime runtime)
    {
        var state = FileState.Of(runtime);
        if (state.SaveFolder is not { } saves)
            return null;
        return path =>
        {
            if (Under(saves, path) is { } inSaves)
                path = Path.Join(state.GameFolder, inSaves);
            return ForReading(state, FileNames.MatchExistingCase(path));
        };
    }

    static string ForReading(FileState state, string full)
    {
        if (InSaveFolder(state, full) is not { } saved)
            return full;
        try
        {
            return File.Exists(saved) || Directory.Exists(saved) ? saved : full;
        }
        catch (Exception e) when (FileState.IsFileSystemFailure(e))
        {
            return full;
        }
    }

    /// <summary>Where <paramref name="full"/> (a path in the game folder) is in the save folder, matched in any case; null
    /// without a save folder or for a path outside the game folder, or inside the save folder already.</summary>
    static string? InSaveFolder(FileState state, string full)
    {
        if (state.SaveFolder is not { } saves || Under(saves, full) is not null || Under(state.GameFolder, full) is not { } relative)
            return null;
        return FileNames.MatchExistingCase(Path.Join(saves, relative));
    }

    /// <summary><paramref name="full"/> relative to <paramref name="folder"/> (which ends in a separator): "" for the folder
    /// itself, null for a path outside it. Without regard to case on Windows and macOS, whose disks usually ignore it.</summary>
    static string? Under(string folder, string full)
    {
        var comparison = OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        if (full.StartsWith(folder, comparison))
            return full[folder.Length..];
        return Path.TrimEndingDirectorySeparator(folder).Equals(full, comparison) ? "" : null;
    }

    /// <summary>Makes the folder <paramref name="saved"/> is in, when the game folder has the folder
    /// <paramref name="full"/> is in (the save folder itself is always made). Failures are left to the write that follows.</summary>
    static void MakeParent(string saved, string full)
    {
        try
        {
            var savedParent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(saved));
            var gameParent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(full));
            if (savedParent is not null && gameParent is not null && !Directory.Exists(savedParent) && Directory.Exists(gameParent))
                Directory.CreateDirectory(savedParent);
        }
        catch (Exception e) when (FileState.IsFileSystemFailure(e))
        {
        }
    }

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
