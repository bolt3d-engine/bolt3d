using System.Text;

namespace Bolt.Blitz.Tests;

/// <summary>Writes the corpus parse report: into docs/reports/corpus-parse.md in the repository when the environment variable
/// BOLT_WRITE_CORPUS_REPORT is 1, otherwise next to the test assembly, so an ordinary test run leaves the working tree alone.</summary>
public static class CorpusParseReport
{
    public const string WriteVariable = "BOLT_WRITE_CORPUS_REPORT";

    public static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Bolt.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Bolt.sln not found above " + AppContext.BaseDirectory);
    }

    public sealed record KnownFailure(string Path, string Kind, int Line, int Column, string Text, string Reason);

    /// <summary>Entries of corpus-known-failures.txt: "path | kind | line,col | message | reason"
    /// (kind: a = missing command, b = rejected by Blitz3D, compile = binds but Blitz3D rejects it when compiling).</summary>
    public static IReadOnlyList<KnownFailure> ReadKnownFailures(string file) =>
        File.ReadAllLines(file).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#'))
            .Select(l =>
            {
                var p = l.Split(" | ", 5);
                if (p.Length != 5) throw new FormatException($"{file}: expected 'path | kind | line,col | message | reason': {l}");
                var at = p[2].Split(',');
                return new KnownFailure(p[0], p[1], int.Parse(at[0]), int.Parse(at[1]), p[3], p[4]);
            })
            .ToList();

    public static void Write(CorpusRun.Result r)
    {
        var root = RepositoryRoot();
        var known = ReadKnownFailures(Path.Combine(root, "tests", "Bolt.Blitz.Tests", "corpus-known-failures.txt"));
        var total = r.Timings.Sum(t => t.ms);
        var sb = new StringBuilder();
        sb.AppendLine("# Corpus parse report").AppendLine();
        sb.AppendLine("\"Loads and binds\" means every statement parses and every name resolves. Field names after `\\` and the cast of an untagged `Const` are checked when the expression trees are built, which `corpus-compile.md` covers. "
            + "Times are indicative only: they are measured during a parallel test run, so they vary from run to run.").AppendLine();
        sb.AppendLine($"Blitz3D commit `{Corpus.Commit}`; {Corpus.BlitzFiles.Count} `.bb` files.").AppendLine();
        sb.AppendLine($"- Files loaded directly: {r.LoadedDirectly}");
        sb.AppendLine($"- Files covered through the includes of a bound program (not loaded on their own): {r.CoveredThroughIncludes}");
        sb.AppendLine($"- Files included by some other corpus file: {r.IncludedByOthers}");
        var alone = r.Timings.Select(t => t.file).Where(f => r.IncludedFiles.Contains(f)).ToList();
        sb.AppendLine($"- Included files that no bound program reached, so loaded on their own: {alone.Count}"
            + (alone.Count == 0 ? "" : " (" + string.Join(", ", alone.Select(CorpusRun.Relative)) + ")"));
        sb.AppendLine($"- Failures: {r.Failures.Count}");
        sb.AppendLine($"- Total time (load + bind of all direct loads, after an untimed warm-up): {total / 1000:F2} s").AppendLine();
        sb.AppendLine("## Five slowest files").AppendLine();
        sb.AppendLine("| File | Time (ms) | Size (bytes) |").AppendLine("|---|---:|---:|");
        foreach (var (file, ms) in r.Timings.OrderByDescending(t => t.ms).Take(5))
            sb.AppendLine($"| {CorpusRun.Relative(file)} | {ms:F0} | {new FileInfo(file).Length} |");
        sb.AppendLine();
        sb.AppendLine("## Remaining failures").AppendLine();
        if (r.Failures.Count == 0) sb.AppendLine("None.");
        foreach (var (kind, title) in new[] { ("a", "Command not in the runtime symbol table"), ("b", "File Blitz3D itself would reject"), ("?", "Unclassified (our bugs)") })
        {
            var group = r.Failures.Where(f => (known.FirstOrDefault(k => k.Path == f.Path)?.Kind ?? "?") == kind)
                .OrderBy(f => f.Path, StringComparer.Ordinal).ToList();
            if (group.Count == 0) continue;
            sb.AppendLine($"### {title}").AppendLine();
            foreach (var f in group)
            {
                var reason = known.FirstOrDefault(k => k.Path == f.Path)?.Reason;
                sb.AppendLine($"- `{f.Path}: {f.Message}`" + (string.IsNullOrEmpty(reason) ? "" : $"  \n  {reason}"));
            }
            sb.AppendLine();
        }
        sb.AppendLine("## Known limits").AppendLine();
        sb.AppendLine("What loading and binding alone does not check, so a program that \"loads and binds\" may still be one Blitz3D rejects:").AppendLine();
        sb.AppendLine("- Field names (`p\\nosuch`) and the value of an untagged `Const` (an int whatever its value, as in Blitz3D: `Const ratio = 3.5` is 4) are checked only when the trees are built (the compile test).");
        sb.AppendLine("- Nesting is limited by the stack and reported as a compile error (\"Expression too complex\", \"Statements nested too deeply\") instead of crashing. "
            + "Measured in a Debug build: about 400 nested parentheses or 1,150 nested blocks on the test runner's thread; 350 and 750 on a thread with a 1 MB stack.");
        var outFile = Environment.GetEnvironmentVariable(WriteVariable) == "1"
            ? Path.Combine(root, "docs", "reports", "corpus-parse.md")
            : Path.Combine(AppContext.BaseDirectory, "corpus-parse.md");
        Directory.CreateDirectory(Path.GetDirectoryName(outFile)!);
        File.WriteAllText(outFile, sb.ToString());
    }
}

/// <summary>Writes the corpus compile report: into docs/reports/corpus-compile.md in the repository when the environment
/// variable BOLT_WRITE_CORPUS_REPORT is 1, otherwise next to the test assembly.</summary>
public static class CorpusCompileReport
{
    public static void Write(CorpusCompile.Result r)
    {
        var root = CorpusParseReport.RepositoryRoot();
        var known = CorpusParseReport.ReadKnownFailures(Path.Combine(root, "tests", "Bolt.Blitz.Tests", "corpus-known-failures.txt"));
        var total = r.Timings.Sum(t => t.ms);
        var sb = new StringBuilder();
        sb.AppendLine("# Corpus compile report").AppendLine();
        sb.AppendLine("\"Compiles\" means `BlitzProgram.Load` succeeds: every file parses and binds, every statement's expression tree is built, "
            + "the storage types are emitted and the main program and every function are compiled to delegates. Nothing is run; "
            + "commands without an implementation compile to a call that fails at run time. "
            + "Times are indicative only: they are measured during a parallel test run, so they vary from run to run.").AppendLine();
        sb.AppendLine($"Blitz3D commit `{Corpus.Commit}`; {Corpus.BlitzFiles.Count} `.bb` files.").AppendLine();
        sb.AppendLine($"- Programs compiled: {r.Compiled} of {r.LoadedDirectly} loaded directly "
            + $"({r.CoveredThroughIncludes} more files compiled as Includes of those programs)");
        sb.AppendLine($"- Failures: {r.Failures.Count}");
        sb.AppendLine($"- Total compile time (all direct loads, after an untimed warm-up): {total / 1000:F2} s").AppendLine();
        sb.AppendLine("## Ten slowest programs").AppendLine();
        sb.AppendLine("| File | Time (ms) | Size (bytes) |").AppendLine("|---|---:|---:|");
        foreach (var (file, ms) in r.Timings.OrderByDescending(t => t.ms).Take(10))
            sb.AppendLine($"| {CorpusRun.Relative(file)} | {ms:F0} | {new FileInfo(file).Length} |");
        sb.AppendLine();
        sb.AppendLine($"## Bodies over {CorpusCompile.LargeBody:N0} statements").AppendLine();
        sb.AppendLine("Statements are counted with the ones nested in blocks; a function's statements do not count for the main program.").AppendLine();
        var large = r.Bodies.Where(b => b.Statements > CorpusCompile.LargeBody).OrderByDescending(b => b.Statements).ToList();
        if (large.Count == 0) sb.AppendLine("None. The five largest bodies:").AppendLine();
        sb.AppendLine("| File | Body | Statements |").AppendLine("|---|---|---:|");
        foreach (var b in large.Count > 0 ? large : r.Bodies.OrderByDescending(b => b.Statements).Take(5).ToList())
            sb.AppendLine($"| {b.File} | {b.Name} | {b.Statements} |");
        sb.AppendLine();
        sb.AppendLine("## Failures").AppendLine();
        if (r.Failures.Count == 0) sb.AppendLine("None.");
        foreach (var f in r.Failures.OrderBy(f => f.Path, StringComparer.Ordinal))
        {
            var entry = known.FirstOrDefault(k => k.Path == f.Path);
            sb.AppendLine($"- `{f.Path}: {f.Message}`" + (entry is null ? "  \n  Unclassified (a compiler bug)." : $"  \n  ({entry.Kind}) {entry.Reason}"));
        }
        var outFile = Environment.GetEnvironmentVariable(CorpusParseReport.WriteVariable) == "1"
            ? Path.Combine(root, "docs", "reports", "corpus-compile.md")
            : Path.Combine(AppContext.BaseDirectory, "corpus-compile.md");
        Directory.CreateDirectory(Path.GetDirectoryName(outFile)!);
        File.WriteAllText(outFile, sb.ToString());
    }
}
