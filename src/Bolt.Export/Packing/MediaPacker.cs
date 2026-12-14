using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Bolt.Export.Packaging;

namespace Bolt.Export.Packing;

/// <summary>One file to pack: where it is and the name it gets in the app (relative to the program's folder, with
/// <c>/</c>).</summary>
public sealed record PackedFile(string Source, string Name, long Size);

/// <summary>What packing found: the files, sorted by name, their total size, and warnings to show the maker.</summary>
public sealed record PackResult(IReadOnlyList<PackedFile> Files, long Size, IReadOnlyList<string> Warnings);

/// <summary>What to leave out and how much to allow.</summary>
public sealed record PackOptions
{
    /// <summary><c>exclude</c> from <c>export.json</c>: names relative to the program's folder, with <c>*</c>.</summary>
    public IReadOnlyList<string> Exclude { get; init; } = [];

    /// <summary>More folders to leave out, full paths (the <c>--out</c> folder when it is inside the program's folder).</summary>
    public IReadOnlyList<string> ExcludeFolders { get; init; } = [];

    /// <summary><c>--allow-large</c>.</summary>
    public bool AllowLarge { get; init; }

    public int MaxFiles { get; init; } = 20_000;
    public long MaxBytes { get; init; } = 1L << 30;

    /// <summary>The maker's home folder, which is never packed whole; null: the user's.</summary>
    public string? HomeFolder { get; init; }

    /// <summary>Whether to ask git which files it ignores.</summary>
    public bool AskGit { get; init; } = true;
}

/// <summary>Packing: everything in the program's folder and below, except <c>.bb</c> files, hidden files,
/// <c>export.json</c>, the <c>export</c> folder and what <c>exclude</c> names. Links are packed only if they lead inside
/// the folder. Names that look private or like saves, and files git ignores, are named in warnings.</summary>
public static class MediaPacker
{
    /// <summary>The names that look private or like the maker's own saves.</summary>
    public static readonly string[] PrivatePatterns = ["save*", "*.sav", "progress*", "settings*", "*score*", "*.key", "*.pem"];

    static readonly Regex[] privateNames = PrivatePatterns.Select(p => Pattern(p)).ToArray();

    /// <summary>Finds the files to pack in <paramref name="folder"/>. Throws <see cref="ExportException"/> for a home
    /// folder or the root of a disk, and past the limits without <see cref="PackOptions.AllowLarge"/>.</summary>
    public static PackResult Collect(string folder, PackOptions options)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        var real = RealPath(full);
        var home = Path.TrimEndingDirectorySeparator(Path.GetFullPath(options.HomeFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
        if (Path.GetPathRoot(full) is { } root && Path.TrimEndingDirectorySeparator(root).Length == full.Length
            || Same(full, home) || Same(real, RealPath(home)) || IsInside(home, full) || IsInside(RealPath(home), real))
            throw new ExportException(
                $"The program is in {(Same(full, home) || Same(real, RealPath(home)) ? "your home folder" : "the root of a disk or above your home folder")}, " +
                $"so everything there would be packed into the game ({full}). Move the program into a folder of its own.",
                ExportException.ProgramProblem);

        var walk = new Walk(full, real, options);
        walk.Folder(full, real, "");
        var files = walk.Files.OrderBy(f => f.Name, StringComparer.Ordinal).ToList();
        var warnings = new List<string>(walk.Warnings);

        var looksPrivate = files.Where(f => privateNames.Any(p => p.IsMatch(Path.GetFileName(f.Name)))).Select(f => f.Name).ToList();
        if (looksPrivate.Count > 0)
            warnings.Add($"These look private or like your own saves, and will be packed: {Names(looksPrivate)}. " +
                $"To leave them out, list them in \"exclude\" in {ExportJson.FileName}.");
        if (options.AskGit)
        {
            var ignored = GitIgnored(full, files.Select(f => f.Name).ToList());
            if (ignored.Count > 0)
                warnings.Add($"Git ignores these, and they will be packed: {Names(ignored)}. " +
                    $"To leave them out, list them in \"exclude\" in {ExportJson.FileName}.");
        }
        return new PackResult(files, files.Sum(f => f.Size), warnings);
    }

    /// <summary>Copies the packed files into <paramref name="target"/>, each under its name.</summary>
    public static void CopyTo(PackResult pack, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var file in pack.Files)
        {
            var destination = Path.Combine(target, file.Name.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file.Source, destination, overwrite: true);
        }
    }

    sealed class Walk(string top, string realTop, PackOptions options)
    {
        public readonly List<PackedFile> Files = [];
        public readonly List<string> Warnings = [];
        readonly Regex[] exclude = options.Exclude.Select(p => Pattern(p.Replace('\\', '/').Trim().Trim('/').TrimStart('.', '/'))).ToArray();
        readonly string[] excludeFolders = options.ExcludeFolders.Select(f => Path.TrimEndingDirectorySeparator(Path.GetFullPath(f))).ToArray();
        readonly HashSet<string> onTheWay = new(StringComparer.Ordinal);
        long size;

        public void Folder(string path, string realPath, string name)
        {
            onTheWay.Add(realPath);
            IEnumerable<FileSystemInfo> entries;
            try { entries = new DirectoryInfo(path).EnumerateFileSystemInfos().OrderBy(e => e.Name, StringComparer.Ordinal).ToList(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Warnings.Add($"Not packed: the folder {Show(name)} cannot be read ({e.Message}).");
                onTheWay.Remove(realPath);
                return;
            }
            foreach (var entry in entries)
            {
                var relative = name.Length == 0 ? entry.Name : name + "/" + entry.Name;
                if (Hidden(entry) || Excluded(relative)) continue;
                var isFolder = entry is DirectoryInfo;
                var target = entry.FullName;
                if (entry.LinkTarget is not null)
                {
                    var final = SafeResolve(entry);
                    if (final is null || !final.Exists)
                    {
                        Warnings.Add($"Not packed: the link {relative} leads nowhere.");
                        continue;
                    }
                    var finalReal = RealPath(final.FullName);
                    if (!IsInside(finalReal, realTop) && !Same(finalReal, realTop))
                    {
                        Warnings.Add($"Not packed: the link {relative} leads outside the program's folder.");
                        continue;
                    }
                    isFolder = final is DirectoryInfo;
                    target = final.FullName;
                }
                if (isFolder)
                {
                    var realChild = RealPath(target);
                    if (onTheWay.Contains(realChild))
                    {
                        Warnings.Add($"Not packed: the link {relative} leads back into a folder that holds it.");
                        continue;
                    }
                    if (excludeFolders.Any(f => Same(f, Path.GetFullPath(target)) || Same(f, realChild))) continue;
                    if (name.Length == 0 && string.Equals(entry.Name, "export", StringComparison.OrdinalIgnoreCase)) continue;
                    Folder(target, realChild, relative);
                    continue;
                }
                if (entry.Name.EndsWith(".bb", StringComparison.OrdinalIgnoreCase)) continue;
                if (name.Length == 0 && string.Equals(entry.Name, ExportJson.FileName, StringComparison.OrdinalIgnoreCase)) continue;
                var length = new FileInfo(target).Length;
                Files.Add(new PackedFile(target, relative, length));
                size += length;
                if (!options.AllowLarge && (Files.Count > options.MaxFiles || size > options.MaxBytes))
                    throw new ExportException(
                        $"The program's folder has more than {(Files.Count > options.MaxFiles ? $"{options.MaxFiles:N0} files" : Sizes.Format(options.MaxBytes))} " +
                        $"to pack ({top}). Is the program in a folder of its own? Leave files out with \"exclude\" in {ExportJson.FileName}, " +
                        "or give --allow-large to pack them all.",
                        ExportException.ProgramProblem);
            }
            onTheWay.Remove(realPath);
        }

        bool Excluded(string relative)
        {
            foreach (var pattern in exclude)
            {
                if (pattern.IsMatch(relative)) return true;
                for (var slash = relative.IndexOf('/'); slash >= 0; slash = relative.IndexOf('/', slash + 1))
                    if (pattern.IsMatch(relative[..slash])) return true;
            }
            return false;
        }

        static FileSystemInfo? SafeResolve(FileSystemInfo entry)
        {
            try { return entry.ResolveLinkTarget(returnFinalTarget: true); }
            catch (IOException) { return null; }
        }
    }

    static bool Hidden(FileSystemInfo entry) =>
        entry.Name.StartsWith('.') || OperatingSystem.IsWindows() && entry.Attributes.HasFlag(FileAttributes.Hidden);

    /// <summary>A name pattern with <c>*</c> (any characters but <c>/</c>) as a regular expression for the whole name,
    /// in any case (Bolt finds files in any case).</summary>
    static Regex Pattern(string pattern) =>
        new("^" + string.Join("[^/]*", pattern.Split('*').Select(Regex.Escape)) + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static string Names(List<string> names) =>
        names.Count <= 8 ? string.Join(", ", names) : string.Join(", ", names.Take(8)) + $" and {names.Count - 8} more";

    static string Show(string name) => name.Length == 0 ? "of the program" : name;

    static bool Comparison => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS();

    static bool Same(string a, string b) =>
        string.Equals(Path.TrimEndingDirectorySeparator(a), Path.TrimEndingDirectorySeparator(b),
            Comparison ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    /// <summary>Whether <paramref name="path"/> is below <paramref name="folder"/> (not the folder itself).</summary>
    internal static bool IsInside(string path, string folder)
    {
        var withSeparator = Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar;
        return path.StartsWith(withSeparator, Comparison ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    /// <summary>A full path with every link in it followed (<c>/tmp</c> is <c>/private/tmp</c> on macOS); parts that do
    /// not exist are kept as they are.</summary>
    internal static string RealPath(string path)
    {
        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full)!;
        var parts = full[root.Length..].Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        var current = root;
        for (var i = 0; i < parts.Length; i++)
        {
            var next = Path.Combine(current, parts[i]);
            FileSystemInfo info = Directory.Exists(next) ? new DirectoryInfo(next) : new FileInfo(next);
            if (info.LinkTarget is not null)
            {
                FileSystemInfo? final = null;
                try { final = info.ResolveLinkTarget(returnFinalTarget: true); }
                catch (IOException) { }
                if (final is not null && final.LinkTarget is null) next = RealPath(final.FullName);
            }
            current = next;
        }
        return Path.TrimEndingDirectorySeparator(current).Length == 0 ? root : current;
    }

    /// <summary>The packed names git ignores in <paramref name="folder"/>'s repository; none when there is no git or no
    /// repository.</summary>
    static List<string> GitIgnored(string folder, List<string> names)
    {
        if (names.Count == 0) return [];
        try
        {
            using var git = new Process
            {
                StartInfo = new ProcessStartInfo("git")
                {
                    WorkingDirectory = folder,
                    RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    UseShellExecute = false, StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8,
                    ArgumentList = { "-c", "core.quotepath=off", "check-ignore", "--no-index", "--stdin", "-z" },
                },
            };
            if (!git.Start()) return [];
            var output = git.StandardOutput.ReadToEndAsync();
            _ = git.StandardError.ReadToEndAsync();
            foreach (var name in names) git.StandardInput.Write(name + "\0");
            git.StandardInput.Close();
            if (!git.WaitForExit(30_000))
            {
                git.Kill();
                return [];
            }
            if (git.ExitCode is not (0 or 1)) return [];
            var ignored = output.Result.Split('\0', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
            return names.Where(ignored.Contains).ToList();
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            return [];
        }
    }
}

/// <summary>Sizes as the export shows them: "820 bytes", "12 KB", "8.6 MB", "1.2 GB".</summary>
public static class Sizes
{
    public static string Format(long bytes) => bytes switch
    {
        < 1024 => bytes == 1 ? "1 byte" : $"{bytes} bytes",
        < 1024 * 1024 => $"{Math.Max(1, (bytes + 512) / 1024)} KB",
        < 1024L * 1024 * 1024 => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{bytes / (1024.0 * 1024):0.0} MB"),
        _ => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{bytes / (1024.0 * 1024 * 1024):0.0} GB"),
    };
}
