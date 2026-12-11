using System.Globalization;

namespace Bolt.Ide.Core;

/// <summary>A file or folder of a project, as the project pane shows it.</summary>
public sealed record ProjectEntry(string Path, bool IsFolder)
{
    public string Name => System.IO.Path.GetFileName(Path);

    /// <summary>A program the editor opens.</summary>
    public bool IsScript => !IsFolder && ProjectFolder.IsScript(Path);
}

/// <summary>What a project's folder holds, what its files are and what they may be called.</summary>
public static class ProjectFolder
{
    const string NotNameCharacters = "/\\:*?\"<>|";

    static readonly Dictionary<string, string> kinds = Kinds(
        ("Blitz BASIC program", "bb"),
        ("Image", "png bmp jpg jpeg tga dds gif pcx"),
        ("Sound", "wav mp3 ogg"),
        ("3D model", "b3d x 3ds md2 obj gltf glb"),
        ("Level", "bsp"),
        ("Font", "ttf otf fon"),
        ("Text", "txt md ini json csv"));

    /// <summary>The starter program of a new script. Lines end in CR LF, as Blitz3D writes them.</summary>
    public static string StarterScript { get; } = """
        ; Press F5 to run. Esc ends the program.

        Graphics 800, 600
        SetBuffer BackBuffer()

        While Not KeyHit(1)
        	Cls
        	Text 400, 300, "Hello from Bolt!", True, True
        	Flip
        Wend

        End

        """.ReplaceLineEndings("\r\n");

    public static bool IsScript(string path) =>
        Path.GetExtension(path).Equals(".bb", StringComparison.OrdinalIgnoreCase);

    /// <summary>What is directly in the folder: folders first, then files, by name ignoring case. Hidden ones are left out
    /// (on macOS and Linux those are the names starting with a dot).</summary>
    /// <returns>Empty for a folder that is gone or may not be read.</returns>
    public static IReadOnlyList<ProjectEntry> List(string folder)
    {
        try
        {
            return new DirectoryInfo(folder).EnumerateFileSystemInfos("*", VisibleOnly)
                .Where(i => !i.Name.StartsWith('.'))
                .Select(i => new ProjectEntry(i.FullName, i is DirectoryInfo))
                .OrderByDescending(e => e.IsFolder).ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ThenBy(e => e.Name, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception e) when (IsFileError(e))
        {
            return [];
        }
    }

    internal static EnumerationOptions VisibleOnly { get; } = new()
    {
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
        IgnoreInaccessible = true,
        MatchType = MatchType.Simple,
    };

    /// <summary>"Image, 12.5 KB"; "" for a file that is gone.</summary>
    public static string Describe(ProjectEntry entry)
    {
        if (entry.IsFolder)
            return "Folder";
        var extension = Path.GetExtension(entry.Path).TrimStart('.');
        var kind = kinds.GetValueOrDefault(extension) ?? (extension.Length == 0 ? "File" : extension.ToUpperInvariant() + " file");
        try
        {
            var file = new FileInfo(entry.Path);
            return file.Exists ? $"{kind}, {SizeText(file.Length)}" : "";
        }
        catch (Exception e) when (IsFileError(e))
        {
            return kind;
        }
    }

    internal static string SizeText(long bytes) => bytes switch
    {
        1 => "1 byte",
        < 1024 => $"{bytes} bytes",
        < 1024 * 1024 => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024.0:0.#} KB"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{bytes / (1024.0 * 1024):0.#} MB"),
    };

    /// <summary>The name typed for a script, with <c>.bb</c> when it was left out.</summary>
    public static string ScriptName(string typed)
    {
        var name = typed.Trim();
        return name.Length == 0 || IsScript(name) ? name : name + ".bb";
    }

    /// <summary>Why the name cannot be used in the folder; null when it can. The rules are those of every system at once, so
    /// that a project made on one opens on the others.</summary>
    /// <param name="current">The name now, when renaming: it may be kept, or change its case only.</param>
    public static string? NameProblem(string folder, string name, string? current = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "Type a name.";
        if (name.StartsWith('.'))
            return "A name cannot start with a dot.";
        if (name.FirstOrDefault(c => NotNameCharacters.Contains(c)) is var bad and not '\0')
            return $"A name cannot have {bad} in it.";
        if (name.Any(char.IsControl))
            return "A name cannot have control characters in it.";
        if (name.EndsWith('.') || name.EndsWith(' ') || name.StartsWith(' '))
            return "A name cannot start with a space, or end with a space or a dot.";
        if (IsReservedOnWindows(name))
            return $"Windows keeps the name {name} for itself.";
        if (name.Length > 200)
            return "The name is too long.";
        // Any case: the project may be opened on a system where ship.png and Ship.png are one file.
        var clash = NamesIn(folder).FirstOrDefault(n => n != current && n.Equals(name, StringComparison.OrdinalIgnoreCase));
        return clash is null ? null : $"{clash} is already there.";
    }

    static IEnumerable<string> NamesIn(string folder)
    {
        try { return Directory.EnumerateFileSystemEntries(folder).Select(p => Path.GetFileName(p)).ToList(); }
        catch (Exception e) when (IsFileError(e)) { return []; }
    }

    static bool IsReservedOnWindows(string name)
    {
        var stem = name.Split('.')[0].TrimEnd().ToUpperInvariant();
        return stem is "CON" or "PRN" or "AUX" or "NUL"
            || (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal))
                && stem[3] is >= '1' and <= '9');
    }

    static Dictionary<string, string> Kinds(params (string Kind, string Extensions)[] groups) =>
        groups.SelectMany(g => g.Extensions.Split(' ').Select(e => (Extension: e, g.Kind)))
            .ToDictionary(p => p.Extension, p => p.Kind, StringComparer.OrdinalIgnoreCase);

    /// <summary>What file operations throw for reasons outside the program: told to the user, not a crash.</summary>
    public static bool IsFileError(Exception e) =>
        e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException;
}
