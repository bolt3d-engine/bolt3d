using System.Text;

namespace Bolt.Blitz.Tests;

/// <summary>Writes docs/reports/corpus-parse.md in the repository.</summary>
public static class CorpusParseReport
{
    public static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Bolt.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Bolt.sln not found above " + AppContext.BaseDirectory);
    }

    /// <summary>Entries of corpus-known-failures.txt: "path | kind | reason" (kind: a = missing command, b = rejected by Blitz3D).</summary>
    public static IReadOnlyList<(string Path, string Kind, string Reason)> ReadKnownFailures(string file) =>
        File.ReadAllLines(file).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#'))
            .Select(l => l.Split(" | ", 3)).Select(p => (p[0], p.Length > 1 ? p[1] : "?", p.Length > 2 ? p[2] : "")).ToList();

    public static void Write(CorpusRun.Result r)
    {
        var root = RepositoryRoot();
        var known = ReadKnownFailures(Path.Combine(root, "tests", "Bolt.Blitz.Tests", "corpus-known-failures.txt"));
        var total = r.Timings.Sum(t => t.ms);
        var sb = new StringBuilder();
        sb.AppendLine("# Corpus parse report").AppendLine();
        sb.AppendLine($"Blitz3D commit `{Corpus.Commit}`; {Corpus.BlitzFiles.Count} `.bb` files.").AppendLine();
        sb.AppendLine($"- Files loaded directly: {r.LoadedDirectly}");
        sb.AppendLine($"- Files covered through the includes of a bound program (not loaded on their own): {r.CoveredThroughIncludes}");
        sb.AppendLine($"- Files included by some other corpus file: {r.IncludedByOthers}");
        var alone = r.Timings.Select(t => t.file).Where(f => r.IncludedFiles.Contains(f)).ToList();
        sb.AppendLine($"- Included files that no bound program reached, so loaded on their own: {alone.Count}"
            + (alone.Count == 0 ? "" : " (" + string.Join(", ", alone.Select(f => Path.GetRelativePath(Corpus.Root, f).Replace(Path.DirectorySeparatorChar, '/'))) + ")"));
        sb.AppendLine($"- Failures: {r.Failures.Count}");
        sb.AppendLine($"- Total time (load + bind of all direct loads): {total / 1000:F2} s").AppendLine();
        sb.AppendLine("## Five slowest files").AppendLine();
        sb.AppendLine("| File | Time (ms) | Size (bytes) |").AppendLine("|---|---:|---:|");
        foreach (var (file, ms) in r.Timings.OrderByDescending(t => t.ms).Take(5))
            sb.AppendLine($"| {Path.GetRelativePath(Corpus.Root, file).Replace(Path.DirectorySeparatorChar, '/')} | {ms:F0} | {new FileInfo(file).Length} |");
        sb.AppendLine();
        sb.AppendLine("## Remaining failures").AppendLine();
        if (r.Failures.Count == 0) sb.AppendLine("None.");
        foreach (var (kind, title) in new[] { ("a", "Command not in the runtime symbol table"), ("b", "File Blitz3D itself would reject"), ("?", "Unclassified (our bugs)") })
        {
            var group = r.Failures.Where(f =>
            {
                var k = known.FirstOrDefault(x => x.Path == f.Split(": ", 2)[0]).Kind ?? "?";
                return k == kind;
            }).Order(StringComparer.Ordinal).ToList();
            if (group.Count == 0) continue;
            sb.AppendLine($"### {title}").AppendLine();
            foreach (var f in group)
            {
                var path = f.Split(": ", 2)[0];
                var reason = known.FirstOrDefault(x => x.Path == path).Reason;
                sb.AppendLine($"- `{f}`" + (string.IsNullOrEmpty(reason) ? "" : $"  \n  {reason}"));
            }
            sb.AppendLine();
        }
        var outFile = Path.Combine(root, "docs", "reports", "corpus-parse.md");
        Directory.CreateDirectory(Path.GetDirectoryName(outFile)!);
        File.WriteAllText(outFile, sb.ToString());
    }
}
