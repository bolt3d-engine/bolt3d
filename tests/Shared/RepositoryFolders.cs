using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Bolt.Testing;

// Linked into the test projects that read files of the repository (expected outputs, baselines, samples, sources).

/// <summary>The repository's folders as the tests find them on this machine. A test's own source path
/// (<see cref="CallerFilePathAttribute"/>) is not a folder here when the build maps source paths, as
/// ContinuousIntegrationBuild does with CI=true (GitHub Actions, daleq): it reads <c>/_/tests/...</c>. So the root is
/// found by walking up from the test assembly's folder to the one holding <c>Bolt.sln</c>, and a source path gives
/// only its place inside the repository.</summary>
static partial class RepositoryFolders
{
    /// <summary>The repository's root: the nearest folder above the test assembly that holds <c>Bolt.sln</c>.</summary>
    public static string Root { get; } = FindRoot(AppContext.BaseDirectory);

    internal static string FindRoot(string start)
    {
        for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "Bolt.sln")) && File.Exists(Path.Combine(dir.FullName, "Directory.Build.props")))
                return dir.FullName;
        throw new InvalidOperationException("Bolt.sln not found above " + start);
    }

    /// <summary>The folder on this machine of the source file that calls (or of <paramref name="sourceFile"/>, a path
    /// given by <see cref="CallerFilePathAttribute"/>), whether or not the build mapped source paths.</summary>
    public static string SourceFolder([CallerFilePath] string sourceFile = "") =>
        Path.GetDirectoryName(SourceFile(sourceFile, Root))!;

    /// <summary>A source path as the compiler wrote it, made a path under <paramref name="root"/>: unchanged when it
    /// already lies there; else with a mapped prefix (<c>/_/</c>, <c>/_1/</c>...) taken for the root.</summary>
    internal static string SourceFile(string sourceFile, string root)
    {
        var full = Path.TrimEndingDirectorySeparator(root);
        var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (Path.IsPathFullyQualified(sourceFile) && sourceFile.StartsWith(full + Path.DirectorySeparatorChar, comparison))
            return sourceFile;
        var mapped = MappedPrefix().Match(sourceFile);
        if (!mapped.Success)
            throw new InvalidOperationException($"The source path {sourceFile} is neither under {full} nor mapped (/_/...).");
        var parts = sourceFile[mapped.Length..].Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        return Path.Combine([full, .. parts]);
    }

    [GeneratedRegex(@"^/_\d*/")]
    private static partial Regex MappedPrefix();
}
