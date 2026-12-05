using Bolt.Blitz;

namespace Bolt.Ide.Core;

/// <summary>Which files make up a program, as the compiler finds them.</summary>
public static class ProgramFiles
{
    /// <summary>The main file a tab's file is edited as part of (design section 4): an open file that includes it, else a .bb
    /// in its folder that includes it (first by ordinal-ignore-case name), else itself.</summary>
    public static string MainFileFor(string file, IReadOnlyCollection<string> openFiles, Func<string, string?> readFile,
        Func<string, IEnumerable<string>> listFolderBbFiles)
    {
        var target = Path.GetFullPath(file);
        bool Includes(string includer)
        {
            if (Path.GetFullPath(includer).Equals(target, StringComparison.OrdinalIgnoreCase)) return false;
            string? text;
            try { text = readFile(includer); }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            return text is not null && ProgramLoader.IncludePaths(text).Any(path =>
                IncludeCandidates(Path.GetDirectoryName(Path.GetFullPath(includer))!, includer, path)
                    .FirstOrDefault(c => c.Equals(target, StringComparison.OrdinalIgnoreCase) || Exists(c)) is { } first
                && first.Equals(target, StringComparison.OrdinalIgnoreCase));
        }
        bool Exists(string candidate)
        {
            try { return readFile(candidate) is not null; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        var open = openFiles.Order(StringComparer.OrdinalIgnoreCase).FirstOrDefault(Includes);
        if (open is not null) return open;
        var folder = Path.GetDirectoryName(target);
        if (folder is not null)
        {
            var sibling = listFolderBbFiles(folder).Order(StringComparer.OrdinalIgnoreCase).FirstOrDefault(Includes);
            if (sibling is not null) return sibling;
        }
        return file;
    }

    /// <summary>The files an Include may name, in the order the compiler tries them: the main file's folder, then the
    /// including file's folder (as <c>ProgramLoader.Candidates</c>).</summary>
    public static IEnumerable<string> IncludeCandidates(string mainDir, string includingFile, string path) =>
        new[] { mainDir, Path.GetDirectoryName(includingFile)! }
            .Select(dir => Path.GetFullPath(Path.Combine(dir, FileNames.FromWindows(path.Replace('\\', '/')))))
            .Distinct(StringComparer.OrdinalIgnoreCase);
}
