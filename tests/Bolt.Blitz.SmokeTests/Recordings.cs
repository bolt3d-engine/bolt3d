using System.Globalization;
using Bolt.Blitz.Oracle;

namespace Bolt.Blitz.SmokeTests;

/// <summary>
/// The Blitz programs the scene-layer tasks ran on real Blitz3D 1.98, with what it printed: <c>Oracle/anim-*.bb/.txt</c>
/// (animation) and the loader probes (<c>Oracle/*.bb</c>, <c>x-*.txt</c>, <c>3ds-*.txt</c>, <c>b3d-probe.txt</c>) of
/// tests/Bolt.Tests/Scene, linked into this project (one copy of the recordings) under <c>Recordings/Animation</c> and
/// <c>Recordings/Loading</c>. <see cref="Check"/> runs such a program unchanged through Bolt's commands, in a folder
/// holding the files it loads, and compares what it prints with the recording; with BOLT_ORACLE=1 the program runs on real
/// Blitz3D again in the same kind of folder and must print the recording.
/// </summary>
/// <remarks>Comparison, line by line and word by word: a word must print exactly as recorded, except a recorded
/// <c>~v</c> (a value the scene task already found to differ in the last digits from Blitz3D's x87 arithmetic), which
/// may differ within 1e-4 relative, and a number within 2e-5 relative (absolute below 1) of the recorded one, which is
/// "loose": the test names every loose value it expects (owner's ruling: last-digit differences are listed), and any other
/// loose value fails.</remarks>
static class Recordings
{
    public static string Animation(string file) => Path.Combine(AppContext.BaseDirectory, "Recordings", "Animation", file);

    public static string Loading(string file) => Path.Combine(AppContext.BaseDirectory, "Recordings", "Loading", file);

    /// <summary>A program file as text, with "\n" line ends.</summary>
    public static string Program(string path) => File.ReadAllText(path, System.Text.Encoding.Latin1).ReplaceLineEndings("\n");

    /// <summary>The recorded lines: comment lines (#) and empty lines left out.</summary>
    public static string[] Expected(string path) =>
        File.ReadAllLines(path).Where(l => !l.StartsWith('#') && l.Trim().Length > 0).ToArray();

    /// <summary>The Blitz3D corpus's sample programs folder (_release/samples), read-only; null when the corpus is absent.</summary>
    public static string? Samples
    {
        get
        {
            try
            {
                var samples = Path.Combine(Bolt.Blitz.Tests.Corpus.Root, "_release", "samples");
                return Directory.Exists(samples) ? samples : null;
            }
            catch (Exception e) when (e is InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }

    /// <summary>Blitz3D's 3d_examples media folder (BOLT_BLITZ3D or Original/Blitz3D upward), read-only; null when absent.</summary>
    public static string? Media
    {
        get
        {
            static string? In(string blitz)
            {
                var media = Path.Combine(blitz, "help", "commands", "3d_examples", "media");
                return Directory.Exists(media) ? media : null;
            }
            var configured = Environment.GetEnvironmentVariable("BOLT_BLITZ3D");
            if (!string.IsNullOrWhiteSpace(configured))
                return In(configured);
            for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
                if (In(Path.Combine(dir.FullName, "Original", "Blitz3D")) is { } found)
                    return found;
            return null;
        }
    }

    /// <summary>Copies the files of <paramref name="source"/> (subfolders included) into <paramref name="target"/>; with
    /// <paramref name="only"/>, just the files of those names (any case).</summary>
    public static void CopyFolder(string source, string target, params string[] only)
    {
        foreach (var path in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            if (only.Length > 0 && !only.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase))
                continue;
            var copy = Path.Combine(target, Path.GetRelativePath(source, path));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(path, copy, overwrite: true);
        }
    }

    /// <summary>True on Windows x64, where the recordings were checked value by value against real Blitz3D.</summary>
    public static bool ReferenceMaths { get; } = OperatingSystem.IsWindows()
        && System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture == System.Runtime.InteropServices.Architecture.X64;

    /// <summary>Runs <paramref name="source"/> through Bolt with <paramref name="folder"/> as its current directory and
    /// compares what it prints with <paramref name="expected"/>; the loose values found must be exactly
    /// <paramref name="knownLoose"/> (each written "line N: blitz -> bolt"). With BOLT_ORACLE=1 the program also runs on
    /// real Blitz3D with a copy of <paramref name="folder"/> and must print the recording (the <c>~</c> marks aside).</summary>
    public static void Check(string source, string folder, string[] expected, string name, params string[] knownLoose) =>
        Check(source, folder, expected, name, knownLoose, lines => lines);

    /// <summary><see cref="Check(string, string, string[], string, string[])"/> with both texts passed through
    /// <paramref name="normalize"/> first (line numbers of loose values count in the normalized text).</summary>
    public static void Check(string source, string folder, string[] expected, string name, string[] knownLoose,
        Func<string[], string[]> normalize)
    {
        var bolt = GraphicsRun.RunWith(source, o => o.WorkingDirectory = folder, null).Output;
        var loose = Compare(normalize(expected), Join(normalize(Lines(bolt))), name, "Bolt");
        // Which values are only loosely Blitz3D's is fixed on Windows x64, where the recordings were checked. Elsewhere the
        // C library's sines and ARM64's vector instructions round other values in the last digit (docs/testing.md); every
        // value is still within the loose tolerance there, or Compare has failed already.
        Assert.True(!ReferenceMaths || loose.SequenceEqual(knownLoose),
            $"{name}: the values matching Blitz3D only loosely are not the ones listed:\n" + string.Join("\n", loose));
        if (Environment.GetEnvironmentVariable("BOLT_ORACLE") == "1")
        {
            Assert.True(Blitz3DOracle.IsAvailable, "BOLT_ORACLE=1 but real Blitz3D was not found.");
            var blitz = Blitz3DOracle.Run(source, files: folder);
            var again = Compare(normalize(expected.Select(l => l.Replace("~", "")).ToArray()), Join(normalize(Lines(blitz))), name,
                "Blitz3D");
            Assert.True(again.Count == 0, $"{name}: real Blitz3D printed other values than recorded:\n" + string.Join("\n", again));
        }
    }

    static string[] Lines(string output) =>
        output.ReplaceLineEndings("\n").Split('\n').Where(l => l.Trim().Length > 0).ToArray();

    static string Join(string[] lines) => string.Join("\n", lines);

    /// <summary>The surface lines of an <c>xloader-probe.bb</c> output with the surfaces of each surface list sorted
    /// by their header (counts and texture name), renumbered, each followed by its own vertex and triangle lines: for
    /// models whose surface order real Blitz3D takes from texture heap addresses (X2 report, concern 1). Everything
    /// else stays in place and is compared as printed.</summary>
    public static string[] SurfacesSorted(string[] lines)
    {
        var result = new List<string>();
        var block = new List<List<string>>();
        void Flush()
        {
            var n = 1;
            foreach (var b in block.OrderBy(b => b[0][(b[0].IndexOf(' ', 2) + 1)..], StringComparer.Ordinal))
            {
                var head = b[0];
                result.Add($" s{n++}{head[head.IndexOf(' ', 2)..]}");
                result.AddRange(b.Skip(1));
            }
            block.Clear();
        }
        foreach (var line in lines)
        {
            if (line.StartsWith(" s", StringComparison.Ordinal) && line.Length > 2 && char.IsDigit(line[2]))
                block.Add([line]);
            else if (block.Count > 0 && (line.StartsWith("  v", StringComparison.Ordinal) || line.StartsWith("  t", StringComparison.Ordinal)))
                block[^1].Add(line);
            else
            {
                Flush();
                result.Add(line);
            }
        }
        Flush();
        return result.ToArray();
    }

    /// <summary>Compares line by line (see the remarks); fails on any difference beyond the tolerances and returns the
    /// loose values.</summary>
    public static List<string> Compare(string[] expected, string actual, string name, string who)
    {
        var lines = actual.ReplaceLineEndings("\n").Split('\n').Where(l => l.Trim().Length > 0).ToArray();
        var loose = new List<string>();
        var wrong = new List<string>();
        for (var i = 0; i < Math.Max(expected.Length, lines.Length); i++)
        {
            var el = i < expected.Length ? expected[i] : "<none>";
            var al = i < lines.Length ? lines[i] : "<none>";
            var e = el.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var a = al.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var same = e.Length == a.Length;
            var found = new List<string>();
            for (var k = 0; same && k < e.Length; k++)
            {
                switch (Word(e[k], a[k]))
                {
                    case Match.Different: same = false; break;
                    case Match.Loose: found.Add($"line {i + 1}: {e[k]} -> {a[k]}"); break;
                }
            }
            if (same) loose.AddRange(found);
            else wrong.Add($"line {i + 1}:\n  Blitz3D: {el}\n  {who}: {al}");
        }
        Assert.True(wrong.Count == 0, $"{name}: {wrong.Count} lines differ:\n" + string.Join("\n", wrong.Take(20)));
        return loose;
    }

    enum Match { Exact, Marked, Loose, Different }

    static Match Word(string expected, string actual)
    {
        if (expected == actual) return Match.Exact;
        var marked = expected.StartsWith('~');
        var e = marked ? expected[1..] : expected;
        if (e == actual) return Match.Marked;
        if (!double.TryParse(e, NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
            || !double.TryParse(actual, NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
            || !double.IsFinite(x) || !double.IsFinite(y))
            return Match.Different;
        var scale = Math.Max(1, Math.Max(Math.Abs(x), Math.Abs(y)));
        if (marked) return Math.Abs(x - y) <= 1e-4 * scale ? Match.Marked : Match.Different;
        return Math.Abs(x - y) <= 2e-5 * scale ? Match.Loose : Match.Different;
    }
}

/// <summary>A temporary folder, deleted on dispose.</summary>
sealed class TempFolder : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bolt-recordings-" + Guid.NewGuid().ToString("N"));

    public TempFolder() => Directory.CreateDirectory(Path);

    public string this[string relative] => System.IO.Path.Combine(Path, relative);

    public void Dispose()
    {
        try { Directory.Delete(Path, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

/// <summary>A fact needing the Blitz3D corpus's sample models: skipped, with the reason, when the corpus is absent.</summary>
public sealed class SamplesFactAttribute : FactAttribute
{
    public SamplesFactAttribute()
    {
        if (Recordings.Samples is null) Skip = "the Blitz3D corpus (_release/samples) is neither cached nor downloadable";
    }
}

/// <summary>A theory needing the Blitz3D corpus's sample models: skipped when the corpus is absent.</summary>
public sealed class SamplesTheoryAttribute : TheoryAttribute
{
    public SamplesTheoryAttribute()
    {
        if (Recordings.Samples is null) Skip = "the Blitz3D corpus (_release/samples) is neither cached nor downloadable";
    }
}

/// <summary>A fact needing Blitz3D's 3d_examples media: skipped when the installation is absent.</summary>
public sealed class MediaFactAttribute : FactAttribute
{
    public MediaFactAttribute()
    {
        if (Recordings.Media is null) Skip = "Blitz3D's 3d_examples media (BOLT_BLITZ3D or Original/Blitz3D) was not found";
    }
}
