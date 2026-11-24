using System.Diagnostics;
using System.Text;

namespace Bolt.Blitz.Tests;

public static class CorpusRun
{
    /// <summary>A file that does not load and bind: its path under the corpus root, the error's position (0,0 when the error is
    /// not a compile error), the error text and the whole message with corpus-relative paths.</summary>
    public sealed record Failure(string Path, int Line, int Column, string Text, string Message, bool IsCompileError = true)
    {
        /// <summary>For an exception other than a compile error, its whole text with the stack trace.</summary>
        public string? Detail { get; init; }
    }

    /// <summary>The failure an exception from loading <paramref name="file"/> stands for.</summary>
    public static Failure FailureOf(string file, Exception ex)
    {
        var message = ex.Message.Replace(Corpus.Root + Path.DirectorySeparatorChar, "").Replace(Path.DirectorySeparatorChar, '/');
        return ex is BlitzCompileException c
            ? new Failure(Relative(file), c.Position.Line, c.Position.Column, c.Text, message)
            : new Failure(Relative(file), 0, 0, ex.GetType().Name + ": " + ex.Message, message, false) { Detail = ex.ToString() };
    }

    public sealed record Result(
        List<Failure> Failures, List<(string file, double ms)> Timings,
        int LoadedDirectly, int CoveredThroughIncludes, int IncludedByOthers, HashSet<string> IncludedFiles);

    public static string Relative(string file) => Path.GetRelativePath(Corpus.Root, file).Replace(Path.DirectorySeparatorChar, '/');

    /// <summary>Files that some other corpus file includes (resolved by the loader).</summary>
    public static IReadOnlySet<string> IncludedFilesOf(IReadOnlyList<string> all) => ProgramLoader.IncludedFilesOf(all);

    /// <summary>Binds every program. The files are loaded by <see cref="CorpusLoad"/>, once for all corpus tests; a program's
    /// time is its load time plus the time to bind it.</summary>
    public static Result Run()
    {
        var commands = RuntimeSymbolReader.ReadFrom(Path.Combine(Corpus.Root, "bbruntime"));
        var all = Corpus.BlitzFiles;
        var included = CorpusLoad.Included;
        var covered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var failures = new List<Failure>();
        var timings = new List<(string, double)>();
        var direct = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Try(string file)
        {
            direct.Add(file);
            var entry = CorpusLoad.Get(file);
            var sw = Stopwatch.StartNew();
            if (entry.Error is not null)
                failures.Add(FailureOf(file, entry.Error));
            else
                try
                {
                    ProgramBinder.Bind(entry.Program!, commands);
                    foreach (var f in entry.Program!.Files) covered.Add(Path.GetFullPath(f));
                }
                catch (Exception ex)
                {
                    failures.Add(FailureOf(file, ex));
                }
            timings.Add((file, entry.LoadMs + sw.Elapsed.TotalMilliseconds));
        }

        foreach (var file in all.Where(f => !included.Contains(f))) Try(file);
        // Include-only files that no successfully bound program reached are loaded on their own.
        foreach (var file in all.Where(f => included.Contains(f) && !covered.Contains(f))) Try(file);

        var coveredCount = all.Count(f => included.Contains(f) && covered.Contains(f) && !direct.Contains(f));
        return new Result(failures, timings, direct.Count, coveredCount, included.Count, new HashSet<string>(included, StringComparer.OrdinalIgnoreCase));
    }
}

public class CorpusTests
{
    [Fact, Trait("Category", "Corpus")]
    public void Every_bundled_program_loads_and_binds()
    {
        var result = CorpusRun.Run();
        CorpusParseReport.Write(result);

        var known = CorpusParseReport.ReadKnownFailures(Path.Combine(AppContext.BaseDirectory, "corpus-known-failures.txt"));
        // Entries of kind "compile" fail only once the program is compiled (CorpusCompileTests).
        var allowed = known.Where(k => k.Kind != "compile").Select(k => $"{k.Path} | {k.Line},{k.Column} | {k.Text}").Order(StringComparer.Ordinal).ToList();
        var actual = result.Failures.Select(f => $"{f.Path} | {f.Line},{f.Column} | {f.Text}").Order(StringComparer.Ordinal).ToList();
        // A new failure, a fixed file that is still listed, or a listed file failing at another place or for another
        // reason all fail the test.
        Assert.Equal(allowed, actual);
    }
}
