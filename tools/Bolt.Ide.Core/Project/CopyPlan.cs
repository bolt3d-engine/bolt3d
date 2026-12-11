namespace Bolt.Ide.Core;

/// <summary>One file a drop copies. <paramref name="Clash"/>: the target is there already (or an earlier file of the same
/// drop goes there).</summary>
public sealed record PlannedCopy(string Source, string Target, bool Clash);

/// <summary>What dropping files and folders on a folder would do. Nothing is written until <see cref="Copy"/>.</summary>
public sealed class CopyPlan
{
    CopyPlan(IReadOnlyList<PlannedCopy> files, IReadOnlyList<string> folders, IReadOnlyList<string> problems) =>
        (Files, Folders, Problems) = (files, folders, problems);

    public IReadOnlyList<PlannedCopy> Files { get; }

    /// <summary>The folders to make first, outer ones before inner ones.</summary>
    public IReadOnlyList<string> Folders { get; }

    /// <summary>What cannot be copied, and why.</summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>Folders are copied with all they hold, without hidden files and links to folders. A file dropped where it
    /// already is gives nothing to do.</summary>
    public static CopyPlan For(IEnumerable<string> sources, string targetFolder)
    {
        var files = new List<PlannedCopy>();
        var folders = new List<string>();
        var problems = new List<string>();
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        targetFolder = Path.GetFullPath(targetFolder);

        void AddFile(string source, string target)
        {
            if (Same(source, target))
                return;
            if (Directory.Exists(target))
                problems.Add($"{Path.GetFileName(target)} is a folder there, so the file was not copied.");
            else
                files.Add(new PlannedCopy(source, target, !targets.Add(target) || File.Exists(target)));
        }

        void AddFolder(string source, string target)
        {
            if (File.Exists(target))
            {
                problems.Add($"{Path.GetFileName(target)} is a file there, so the folder was not copied.");
                return;
            }
            if (!Directory.Exists(target) && !folders.Contains(target, StringComparer.OrdinalIgnoreCase))
                folders.Add(target);
            foreach (var info in new DirectoryInfo(source).EnumerateFileSystemInfos("*", ProjectFolder.VisibleOnly).OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase))
            {
                if (info.Name.StartsWith('.'))
                    continue;
                var inner = Path.Combine(target, info.Name);
                if (info is FileInfo)
                    AddFile(info.FullName, inner);
                else if (info.LinkTarget is null)     // a link to a folder could lead back here, without end
                    AddFolder(info.FullName, inner);
            }
        }

        foreach (var dropped in sources)
        {
            try
            {
                var source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dropped));
                var target = Path.Combine(targetFolder, Path.GetFileName(source));
                if (File.Exists(source))
                    AddFile(source, target);
                else if (!Directory.Exists(source))
                    problems.Add($"{Path.GetFileName(source)} was not found.");
                else if (Same(source, targetFolder) || IsInside(targetFolder, source))
                    problems.Add($"{Path.GetFileName(source)} cannot be copied into itself.");
                else if (!Same(source, target))
                    AddFolder(source, target);
            }
            catch (Exception e) when (ProjectFolder.IsFileError(e))
            {
                problems.Add(e.Message);
            }
        }
        return new CopyPlan(files, folders, problems);
    }

    /// <summary>Makes the folders and copies the files; one that fails does not stop the others.</summary>
    /// <param name="files">Those of <see cref="Files"/> to copy; a clash among them is replaced.</param>
    /// <returns>How many files were copied, and what failed.</returns>
    public (int Copied, IReadOnlyList<string> Failures) Copy(IReadOnlyCollection<PlannedCopy> files)
    {
        var copied = 0;
        var failures = new List<string>();
        bool Try(Action action)
        {
            try
            {
                action();
                return true;
            }
            catch (Exception e) when (ProjectFolder.IsFileError(e))
            {
                failures.Add(e.Message);
                return false;
            }
        }

        foreach (var folder in Folders)
            Try(() => Directory.CreateDirectory(folder));
        foreach (var file in files)
            if (Try(() => File.Copy(file.Source, file.Target, overwrite: file.Clash)))
                copied++;
        return (copied, failures);
    }

    static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    static bool IsInside(string path, string folder) =>
        path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
}
