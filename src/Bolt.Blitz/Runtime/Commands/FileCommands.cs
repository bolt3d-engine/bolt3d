using System.Security;

namespace Bolt.Blitz;

/// <summary>A file opened by ReadFile, WriteFile or OpenFile (bbfilesystem.cpp's bbFile).</summary>
public sealed class BlitzFile : BlitzStream, IDisposable
{
    readonly FileStream file;
    readonly bool canRead, canWrite;

    internal BlitzFile(FileStream file, bool canRead, bool canWrite)
    {
        this.file = file;
        this.canRead = canRead;
        this.canWrite = canWrite;
    }

    public long Position => file.Position;

    /// <summary>Always true for a file opened only for writing, as in Blitz3D (its end-of-file test is a failed read).</summary>
    public override bool Eof => !canRead || file.Position >= file.Length;

    public override long Remaining => canRead ? Math.Max(0, file.Length - file.Position) : 0;

    public override int Read(Span<byte> buffer)
    {
        if (!canRead)
            return 0;
        var total = 0;
        try
        {
            while (total < buffer.Length)
            {
                var n = file.Read(buffer[total..]);
                if (n == 0)
                    break;
                total += n;
            }
        }
        catch (Exception e) when (FileState.IsFileSystemFailure(e))
        {
        }
        return total;
    }

    public override int ReadByte()
    {
        try
        {
            return canRead ? file.ReadByte() : -1;
        }
        catch (Exception e) when (FileState.IsFileSystemFailure(e))
        {
            return -1;
        }
    }

    public override int Write(ReadOnlySpan<byte> bytes)
    {
        if (!canWrite)
            return 0;
        try
        {
            file.Write(bytes);
            return bytes.Length;
        }
        catch (Exception e) when (FileState.IsFileSystemFailure(e))
        {
            return 0;
        }
    }

    /// <summary>Moves to <paramref name="position"/> and returns it, or returns -1 and stays where it is.</summary>
    public int Seek(int position)
    {
        if (position < 0)
            return -1;
        try
        {
            file.Position = position;
            return position;
        }
        catch (Exception e) when (FileState.IsFileSystemFailure(e))
        {
            return -1;
        }
    }

    public void Dispose()
    {
        try
        {
            file.Dispose();
        }
        catch (Exception e) when (FileState.IsFileSystemFailure(e))
        {
        }
    }
}

/// <summary>A directory opened by ReadDir: its entries as they were when it was opened.</summary>
public sealed class BlitzDirectory
{
    readonly List<string> entries;
    int next;

    internal BlitzDirectory(List<string> entries) => this.entries = entries;

    public int Handle { get; internal set; }

    public string NextFile() => next < entries.Count ? entries[next++] : "";
}

/// <summary>The file system state of one run: its current directory, and (through the run's <see cref="HandleTable"/>) its open
/// files and directories. Hosting code calls <see cref="CloseAll"/> (or Dispose) when the run ends.</summary>
public sealed class FileState : IDisposable
{
    string? currentDirectory;
    HandleTable? handles;

    /// <summary>The run's current directory, with a trailing separator. Initially <see cref="BlitzRunOptions.WorkingDirectory"/>, or the process's
    /// current directory. ChangeDir moves this, never the process. (Reads through a command or <see cref="BlitzPath"/> first, so the
    /// option is honoured.)</summary>
    public string CurrentDirectory => currentDirectory ??= WithSeparator(Path.GetFullPath(Directory.GetCurrentDirectory()));

    internal void ChangeTo(string fullPath) => currentDirectory = WithSeparator(fullPath);

    /// <summary>The run's file state, set up from the run's options on first use.</summary>
    internal static FileState Of(BlitzRuntime runtime)
    {
        var state = runtime.State<FileState>();
        if (state.handles is null)
        {
            state.handles = runtime.State<HandleTable>();
            if (state.currentDirectory is null)
            {
                try
                {
                    var start = runtime.Options.WorkingDirectory;
                    state.currentDirectory = WithSeparator(Path.GetFullPath(string.IsNullOrEmpty(start) ? Directory.GetCurrentDirectory() : start));
                }
                catch (Exception e) when (IsFileSystemFailure(e))
                {
                }
            }
        }
        return state;
    }

    internal static string WithSeparator(string directory) =>
        directory.Length > 0 && directory[^1] != Path.DirectorySeparatorChar && directory[^1] != Path.AltDirectorySeparatorChar
            ? directory + Path.DirectorySeparatorChar
            : directory;

    /// <summary>Errors the file system can raise for any name or state: Blitz3D answers 0 or ignores them.</summary>
    internal static bool IsFileSystemFailure(Exception e) =>
        e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or SecurityException
            or InvalidOperationException or ObjectDisposedException;

    /// <summary>Closes every file and directory this run still has open.</summary>
    public void CloseAll()
    {
        if (handles is null)
            return;
        foreach (var file in handles.All<BlitzFile>())
        {
            handles.Remove(file.Handle);
            file.Dispose();
        }
        foreach (var directory in handles.All<BlitzDirectory>())
            handles.Remove(directory.Handle);
    }

    public void Dispose() => CloseAll();
}

/// <summary>The file and directory commands of bbfilesystem.cpp. Failures answer 0 or do nothing, as Blitz3D does.</summary>
[BlitzCommands]
public static class FileCommands
{
    const string NoFile = "File does not exist";
    const string NoDirectory = "Directory does not exist";

    static int Open(BlitzRuntime runtime, string name, FileMode mode, FileAccess access)
    {
        FileState.Of(runtime);                               // sets the run's directory up from its options
        if (name.Length == 0)
            return 0;
        try
        {
            // Other handles may read and write the file meanwhile (not delete it), as with the C library's fopen.
            var stream = new FileStream(BlitzPath.Resolve(runtime, name), mode, access, FileShare.ReadWrite);
            var file = new BlitzFile(stream, access.HasFlag(FileAccess.Read), access.HasFlag(FileAccess.Write));
            file.Handle = runtime.State<HandleTable>().Add(file);
            return file.Handle;
        }
        catch (Exception e) when (FileState.IsFileSystemFailure(e))
        {
            return 0;
        }
    }

    [BlitzCommand] public static int OpenFile(BlitzRuntime runtime, string filename) => Open(runtime, filename, FileMode.Open, FileAccess.ReadWrite);
    [BlitzCommand] public static int ReadFile(BlitzRuntime runtime, string filename) => Open(runtime, filename, FileMode.Open, FileAccess.Read);
    [BlitzCommand] public static int WriteFile(BlitzRuntime runtime, string filename) => Open(runtime, filename, FileMode.Create, FileAccess.Write);

    static BlitzFile GetFile(BlitzRuntime runtime, int handle) => runtime.State<HandleTable>().Get<BlitzFile>(handle, NoFile);

    [BlitzCommand] public static void CloseFile(BlitzRuntime runtime, int file_stream)
    {
        if (file_stream == 0)
            return;                                          // Blitz3D deletes a null pointer
        var file = GetFile(runtime, file_stream);
        runtime.State<HandleTable>().Remove(file_stream);
        file.Dispose();
    }

    [BlitzCommand] public static int FilePos(BlitzRuntime runtime, int file_stream) => (int)GetFile(runtime, file_stream).Position;
    [BlitzCommand] public static int SeekFile(BlitzRuntime runtime, int file_stream, int pos) => GetFile(runtime, file_stream).Seek(pos);

    // ---- directories ----

    [BlitzCommand] public static int ReadDir(BlitzRuntime runtime, string dirname)
    {
        var state = FileState.Of(runtime);
        // Blitz3D lists dirname + "\*": for "" that is the root of the current drive.
        var path = dirname.Length == 0 ? Path.GetPathRoot(state.CurrentDirectory) ?? "" : BlitzPath.Resolve(runtime, dirname);
        var entries = Entries(path);
        if (entries is null)
            return 0;
        var directory = new BlitzDirectory(entries);
        directory.Handle = runtime.State<HandleTable>().Add(directory);
        return directory.Handle;
    }

    static List<string>? Entries(string path)
    {
        try
        {
            if (!Directory.Exists(path))
                return null;
            var names = Directory.EnumerateFileSystemEntries(path, "*", new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = true })
                .Select(entry => Path.GetFileName(entry))
                .Order(StringComparer.OrdinalIgnoreCase);
            var isRoot = Path.GetPathRoot(path) is { Length: > 0 } root && path.Length <= root.Length;
            return (isRoot ? Enumerable.Empty<string>() : [".", ".."]).Concat(names).ToList();
        }
        catch (Exception e) when (FileState.IsFileSystemFailure(e))
        {
            return null;
        }
    }

    [BlitzCommand] public static void CloseDir(BlitzRuntime runtime, int dir)
    {
        var handles = runtime.State<HandleTable>();
        if (handles.TryGet<BlitzDirectory>(dir, out _))
            handles.Remove(dir);                             // an unknown handle is ignored
    }

    [BlitzCommand] public static string NextFile(BlitzRuntime runtime, int dir) =>
        runtime.State<HandleTable>().Get<BlitzDirectory>(dir, NoDirectory).NextFile();

    [BlitzCommand] public static string CurrentDir(BlitzRuntime runtime) => FileState.Of(runtime).CurrentDirectory;

    [BlitzCommand] public static void ChangeDir(BlitzRuntime runtime, string dir)
    {
        var state = FileState.Of(runtime);
        if (dir.Length == 0)
            return;
        try
        {
            var path = BlitzPath.Resolve(runtime, dir);
            if (Directory.Exists(path))
                state.ChangeTo(path);
        }
        catch (Exception e) when (FileState.IsFileSystemFailure(e))
        {
        }
    }

    // ---- file system operations; each one quietly does nothing when the file system refuses ----

    static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e) when (FileState.IsFileSystemFailure(e))
        {
        }
    }

    [BlitzCommand] public static void CreateDir(BlitzRuntime runtime, string dir) => Try(() =>
    {
        if (dir.Length == 0)
            return;
        var path = Path.TrimEndingDirectorySeparator(BlitzPath.Resolve(runtime, dir));
        var parent = Path.GetDirectoryName(path);
        if (parent is null || Directory.Exists(parent))      // one level only, like CreateDirectory
            Directory.CreateDirectory(path);
    });

    [BlitzCommand] public static void DeleteDir(BlitzRuntime runtime, string dir) => Try(() =>
    {
        if (dir.Length > 0)
            Directory.Delete(BlitzPath.Resolve(runtime, dir), false);
    });

    [BlitzCommand] public static void DeleteFile(BlitzRuntime runtime, string file) => Try(() =>
    {
        if (file.Length > 0)
            System.IO.File.Delete(BlitzPath.Resolve(runtime, file));
    });

    [BlitzCommand] public static void CopyFile(BlitzRuntime runtime, string file, string to) => Try(() =>
    {
        if (file.Length > 0 && to.Length > 0)
            System.IO.File.Copy(BlitzPath.Resolve(runtime, file), BlitzPath.Resolve(runtime, to), true);
    });

    [BlitzCommand] public static int FileType(BlitzRuntime runtime, string file)
    {
        if (file.Length == 0)
            return 0;
        try
        {
            var path = BlitzPath.Resolve(runtime, file);
            return System.IO.File.Exists(path) ? 1 : Directory.Exists(path) ? 2 : 0;
        }
        catch (Exception e) when (FileState.IsFileSystemFailure(e))
        {
            return 0;
        }
    }

    [BlitzCommand] public static int FileSize(BlitzRuntime runtime, string file)
    {
        if (file.Length == 0)
            return 0;
        try
        {
            var path = BlitzPath.Resolve(runtime, file);
            var name = Path.GetFileName(path);
            if (name.AsSpan().IndexOfAny('*', '?') >= 0)
            {
                // FindFirstFile takes wildcards: the size of the first match, 0 for a directory.
                var directory = Path.GetDirectoryName(path);
                var first = directory is null ? null : Directory.EnumerateFileSystemEntries(directory, name)
                    .Order(StringComparer.OrdinalIgnoreCase).FirstOrDefault();
                path = first ?? "";
            }
            return System.IO.File.Exists(path) ? unchecked((int)new FileInfo(path).Length) : 0;
        }
        catch (Exception e) when (FileState.IsFileSystemFailure(e))
        {
            return 0;
        }
    }
}
