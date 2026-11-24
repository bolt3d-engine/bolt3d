using System.Collections.Concurrent;
using System.Diagnostics;

namespace Bolt.Blitz.Tests;

/// <summary>The bundled programs, each loaded (read, parsed, Includes spliced in) at most once per test run and shared by
/// every corpus test: the parse and bind test, the compile test and the reports. A load that fails keeps its exception.</summary>
internal static class CorpusLoad
{
    /// <summary>What loading <see cref="File"/> gave: the program or the error, and how long the (first) load took.</summary>
    public sealed record Entry(string File, ParsedProgram? Program, Exception? Error, double LoadMs);

    static readonly Lazy<IReadOnlySet<string>> included = new(() => ProgramLoader.IncludedFilesOf(Corpus.BlitzFiles));
    static readonly ConcurrentDictionary<string, Lazy<Entry>> entries = new(StringComparer.OrdinalIgnoreCase);
    static readonly Lazy<bool> warm = new(() =>
    {
        // JIT and first-use costs are paid on one program, untimed, so the first timed file is not charged for them.
        try { ProgramLoader.Load(Corpus.BlitzFiles.First(f => !included.Value.Contains(f))); }
        catch (BlitzCompileException) { }
        return true;
    });

    /// <summary>Files that some other corpus file includes (resolved by the loader).</summary>
    public static IReadOnlySet<string> Included => included.Value;

    public static Entry Get(string file)
    {
        _ = warm.Value;
        return entries.GetOrAdd(file, f => new Lazy<Entry>(() => Load(f))).Value;
    }

    static Entry Load(string file)
    {
        var watch = Stopwatch.StartNew();
        try
        {
            var parsed = ProgramLoader.Load(file);
            return new Entry(file, parsed, null, watch.Elapsed.TotalMilliseconds);
        }
        catch (Exception ex)
        {
            return new Entry(file, null, ex, watch.Elapsed.TotalMilliseconds);
        }
    }
}
