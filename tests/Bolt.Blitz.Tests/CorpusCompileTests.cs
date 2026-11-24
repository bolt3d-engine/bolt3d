using System.Diagnostics;

namespace Bolt.Blitz.Tests;

/// <summary>Compiles every bundled program with <see cref="BlitzProgram.Load"/> (parse, bind, build every tree, emit the
/// storage types, compile every lambda) without running it, in debug and in release mode.</summary>
public static class CorpusCompile
{
    /// <summary>A body (the main program or a function) with its statement count, nested statements included.</summary>
    public sealed record Body(string File, string Name, int Statements);

    public sealed record Result(
        List<CorpusRun.Failure> Failures, List<(string file, double ms)> Timings, List<Body> Bodies,
        int Compiled, int LoadedDirectly, int CoveredThroughIncludes);

    /// <summary>The size above which a body is listed in the report as large.</summary>
    public const int LargeBody = 2000;

    static readonly Lazy<Result> result = new(Compute);

    /// <summary>Compiled once per test run, shared by the tests and the report.</summary>
    public static Result Run() => result.Value;

    static Result Compute()
    {
        var all = Corpus.BlitzFiles;
        var included = CorpusLoad.Included;
        var covered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var direct = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var failures = new List<CorpusRun.Failure>();
        var timings = new List<(string, double)>();
        var bodies = new List<Body>();
        var compiled = 0;

        void Try(string file)
        {
            direct.Add(file);
            var entry = CorpusLoad.Get(file);
            if (entry.Error is not null)
            {
                // A file that does not even load fails the same way here: no need to load it again.
                failures.Add(CorpusRun.FailureOf(file, entry.Error));
                timings.Add((file, entry.LoadMs));
                return;
            }
            var sw = Stopwatch.StartNew();
            try
            {
                BlitzProgram.Load(file);
                sw.Stop();
                // Release mode leaves out the debug checks, so it builds different trees: compile those too (untimed).
                BlitzProgram.Load(file, new BlitzRunOptions { Debug = false });
                compiled++;
                var parsed = entry.Program!;
                foreach (var f in parsed.Files) covered.Add(Path.GetFullPath(f));
                bodies.AddRange(BodiesOf(file, parsed));
            }
            catch (Exception ex)
            {
                sw.Stop();
                failures.Add(CorpusRun.FailureOf(file, ex));
            }
            timings.Add((file, sw.Elapsed.TotalMilliseconds));
        }

        // Warm up (JIT, first-use costs) on one program, untimed.
        try { BlitzProgram.Load(all.First(f => !included.Contains(f))); }
        catch (BlitzCompileException) { }

        foreach (var file in all.Where(f => !included.Contains(f))) Try(file);
        foreach (var file in all.Where(f => included.Contains(f) && !covered.Contains(f))) Try(file);

        var coveredCount = all.Count(f => included.Contains(f) && covered.Contains(f) && !direct.Contains(f));
        return new Result(failures, timings, bodies, compiled, direct.Count, coveredCount);
    }

    /// <summary>The main program and each function with its statement count (nested statements included).</summary>
    internal static IEnumerable<Body> BodiesOf(string file, ParsedProgram parsed)
    {
        static int Count(IEnumerable<Deferred> statements) =>
            statements.Sum(s => s.Declaration is FunctionDeclaration ? 0 : 1 + Count(s.Children));

        IEnumerable<FunctionDeclaration> Functions(IEnumerable<Deferred> statements) =>
            statements.SelectMany(s => s.Declaration is FunctionDeclaration f ? [f] : Functions(s.Children));

        var relative = CorpusRun.Relative(file);
        yield return new Body(relative, "(main program)", Count(parsed.Statements));
        foreach (var function in Functions(parsed.Statements))
            yield return new Body(relative, function.Name, Count(function.Body));
    }
}

public class CorpusCompileTests
{
    [Fact, Trait("Category", "Corpus")]
    public void Every_bundled_program_compiles_to_delegates()
    {
        var result = CorpusCompile.Run();
        CorpusCompileReport.Write(result);

        var known = CorpusParseReport.ReadKnownFailures(Path.Combine(AppContext.BaseDirectory, "corpus-known-failures.txt"));
        var allowed = known.Select(k => $"{k.Path} | {k.Line},{k.Column} | {k.Text}").Order(StringComparer.Ordinal).ToList();
        var actual = result.Failures.Select(f => $"{f.Path} | {f.Line},{f.Column} | {f.Text}").Order(StringComparer.Ordinal).ToList();
        // A new failure, a fixed file that is still listed, or a listed file failing at another place or for another
        // reason all fail the test.
        Assert.Equal(allowed, actual);
    }

    /// <summary>A load may only fail with a compile error: any other exception (an expression factory's ArgumentException
    /// or InvalidOperationException, InvalidProgramException from Compile) is a compiler bug.</summary>
    [Fact, Trait("Category", "Corpus")]
    public void Loading_a_bundled_program_only_ever_throws_compile_errors()
    {
        var other = CorpusCompile.Run().Failures.Where(f => !f.IsCompileError)
            .Select(f => $"{f.Path}: {f.Detail}").ToList();
        Assert.Empty(other);
    }
}
