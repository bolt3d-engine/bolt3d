using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Bolt.Blitz.Tests;

public static partial class CorpusRun
{
    [GeneratedRegex("(?<![A-Za-z0-9_])include[ \t]*\"([^\"\r\n]*)\"", RegexOptions.IgnoreCase)]
    private static partial Regex IncludePattern();

    public sealed record Result(
        List<string> Failures, List<(string file, double ms)> Timings,
        int LoadedDirectly, int CoveredThroughIncludes, int IncludedByOthers, HashSet<string> IncludedFiles);

    /// <summary>Files that some other corpus file includes (resolved against the including file's folder).</summary>
    static HashSet<string> IncludedFiles(IReadOnlyList<string> all)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var known = new HashSet<string>(all, StringComparer.OrdinalIgnoreCase);
        foreach (var file in all)
        {
            var text = Encoding.Latin1.GetString(File.ReadAllBytes(file));
            foreach (var raw in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                var line = raw;
                var semi = line.IndexOf(';');
                if (semi >= 0) line = line[..semi];
                foreach (Match m in IncludePattern().Matches(line))
                {
                    var path = m.Groups[1].Value.Replace(Path.DirectorySeparatorChar, '/');
                    var full = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, path));
                    if (known.Contains(full) && !full.Equals(file, StringComparison.OrdinalIgnoreCase)) set.Add(full);
                }
            }
        }
        return set;
    }

    public static Result Run()
    {
        var commands = RuntimeSymbolReader.ReadFrom(Path.Combine(Corpus.Root, "bbruntime"));
        var all = Corpus.BlitzFiles;
        var included = IncludedFiles(all);
        var covered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var failures = new List<string>();
        var timings = new List<(string, double)>();
        var direct = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Try(string file)
        {
            direct.Add(file);
            var sw = Stopwatch.StartNew();
            try
            {
                var parsed = ProgramLoader.Load(file);
                ProgramBinder.Bind(parsed, commands);
                foreach (var f in parsed.Files) covered.Add(Path.GetFullPath(f));
            }
            catch (Exception ex) { failures.Add($"{Path.GetRelativePath(Corpus.Root, file).Replace(Path.DirectorySeparatorChar, '/')}: {ex.Message.Replace(Corpus.Root + Path.DirectorySeparatorChar, "").Replace(Path.DirectorySeparatorChar, '/')}"); }
            timings.Add((file, sw.Elapsed.TotalMilliseconds));
        }

        foreach (var file in all.Where(f => !included.Contains(f))) Try(file);
        // Include-only files that no successfully bound program reached are loaded on their own.
        foreach (var file in all.Where(f => included.Contains(f) && !covered.Contains(f))) Try(file);

        var coveredCount = all.Count(f => included.Contains(f) && covered.Contains(f) && !direct.Contains(f));
        return new Result(failures, timings, direct.Count, coveredCount, included.Count, included);
    }
}

public class CorpusTests
{
    [Fact, Trait("Category", "Corpus")]
    public void Every_bundled_program_loads_and_binds()
    {
        var result = CorpusRun.Run();
        CorpusParseReport.Write(result);

        var listFile = Path.Combine(AppContext.BaseDirectory, "corpus-known-failures.txt");
        var allowed = File.ReadAllLines(listFile)
            .Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#'))
            .Select(l => l.Split(" | ")[0]).Order(StringComparer.Ordinal).ToList();
        var actual = result.Failures.Select(f => f.Split(": ", 2)[0]).Order(StringComparer.Ordinal).ToList();
        // A new failure, or a fixed file that is still listed, both fail the test.
        Assert.Equal(allowed, actual);
    }
}
