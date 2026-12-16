using System.Runtime.CompilerServices;
using Bolt.Audio;
using Xunit.Abstractions;
using Bolt.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>A theory that is skipped when <c>BOLT_NO_WINDOW_TESTS=1</c>: it opens a (small) program window.</summary>
public sealed class WindowTheoryAttribute : TheoryAttribute
{
    public WindowTheoryAttribute()
    {
        if (Environment.GetEnvironmentVariable("BOLT_NO_WINDOW_TESTS") == "1")
            Skip = "BOLT_NO_WINDOW_TESTS=1";
    }
}

/// <summary>A fact that is skipped when <c>BOLT_NO_WINDOW_TESTS=1</c>: it opens a (small) program window.</summary>
public sealed class WindowFactAttribute : FactAttribute
{
    public WindowFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("BOLT_NO_WINDOW_TESTS") == "1")
            Skip = "BOLT_NO_WINDOW_TESTS=1";
    }
}

/// <summary>One short muted run of an example program in samples/blitz, after the pattern of
/// <see cref="DemoTests"/>: compiled from disk, run in a window on the test assembly's silent sound device (and muted),
/// with the program's folder as its working directory, as <c>bolt run</c> does. <see cref="Run"/> lets it draw some
/// frames, sends the keys, then Esc, and fails on a runtime error, on anything in the debug log, when the program does
/// not end by itself after Esc, or when nothing was drawn. No pictures are compared.</summary>
[Collection(WindowCollection.Name)]
public sealed class ExampleRunTests(ITestOutputHelper log)
{
    const int Esc = 1, Space = 57, KeyA = 30, KeyS = 31, KeyI = 23;

    static string SamplesDir([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(RepositoryFolders.SourceFolder(thisFile), "..", "..", "samples", "blitz"));

    /// <summary>Runs the program under samples/blitz. It draws <paramref name="frames"/> frames; then each key of
    /// <paramref name="keysThenEsc"/> is pressed and released in a frame of its own, then Esc. Returns the host (for the
    /// caller's own checks) and what the program printed.</summary>
    /// <param name="relativePath">Relative to samples/blitz, with "/".</param>
    internal (WindowHost Host, string Output) Run(string relativePath, int frames, params int[] keysThenEsc)
    {
        Assert.True(Environment.GetEnvironmentVariable("BOLT_AUDIO_TESTS") == "1" || !AudioDevice.Default.IsAvailable,
            "the program would be heard: the tests' sound device is not the silent one");
        var path = Path.Combine(SamplesDir(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(path), path);
        var debugLog = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        GraphicsRun.OnGpu(() => Console.SetError(debugLog));
        WindowHost host;
        string output;
        try
        {
            (host, output) = GraphicsRun.RunFile(path, o =>
            {
                o.WorkingDirectory = Path.GetDirectoryName(path)!;
                o.Mute = true;
            }, h =>
            {
                h.CountDrawCalls = true;
                h.Script.When(() => h.Presents >= 3, x => x.InjectMouseMove(200, 150));
                var keys = keysThenEsc.Length > 0 && keysThenEsc[^1] == Esc ? keysThenEsc[..^1] : keysThenEsc;
                var at = frames;
                foreach (var key in keys)
                {
                    var (when, k) = (at++, key);
                    h.Script.When(() => h.Presents >= when, x => { x.InjectKey(k, true); x.InjectKey(k, false); });
                }
                var escAt = at;
                h.Script.When(() => h.Presents >= escAt, x => { x.InjectKey(Esc, true); x.InjectKey(Esc, false); });
            });
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        log.WriteLine($"{relativePath}: {watch.ElapsedMilliseconds} ms, {host.Presents} presents, at most {host.MostDrawCallsInAPresent} draw calls a frame");
        Assert.Equal("", debugLog.ToString());
        Assert.True(host.EndedByEnd, $"{relativePath} did not end by End");
        Assert.True(host.Presents >= frames, $"{relativePath} drew only {host.Presents} frames of {frames}");
        Assert.True(host.MostDrawCallsInAPresent > 0, $"{relativePath} drew nothing");
        return (host, output);
    }

    [WindowFact]
    [Trait("Category", "Gpu")]
    public void Bounce_draws_thirty_frames_and_Esc_ends_it()
    {
        var (host, output) = Run("bounce/main.bb", 30, Esc);
        Assert.Equal("", output);
        Assert.InRange(host.Presents, 30, 40);
    }

    // The topic examples: 40 frames each, then Esc. Some also press a key, so that the code behind it runs once.

    [WindowTheory]
    [Trait("Category", "Gpu")]
    [InlineData("input/main.bb", new[] { KeyA, Space })]
    [InlineData("text/main.bb", new int[0])]
    [InlineData("pixels/main.bb", new[] { KeyI })]
    [InlineData("timing/main.bb", new int[0])]
    [InlineData("easing/main.bb", new[] { 205, 205, 203 })]
    [InlineData("tweaks/main.bb", new[] { Space })]
    [InlineData("banks/main.bb", new[] { 4 })]
    [InlineData("entities/main.bb", new[] { 50 })]
    [InlineData("mesh/main.bb", new int[0])]
    [InlineData("camera/main.bb", new[] { 33 })]
    [InlineData("lights/main.bb", new[] { 3 })]
    [InlineData("collisions/main.bb", new[] { 200 })]
    [InlineData("picking/main.bb", new[] { Space })]
    [InlineData("sound/main.bb", new[] { 2, 3, 38, 50, 25, 200, 205, 17 })]
    [InlineData("sound3d/main.bb", new[] { 2, 3, 203 })]
    [InlineData("animation/main.bb", new[] { 3, 5, 50, 20, 200 })]
    [InlineData("particles/main.bb", new[] { Space, 3, 34, 48 })]
    [InlineData("textures/main.bb", new[] { 4, 46, KeyS, Space, 200 })]
    [InlineData("terrain/main.bb", new[] { 18, 16, 20, 38, 200 })]
    public void TopicExample_runs_forty_frames_and_Esc_ends_it(string program, int[] keys)
    {
        var (host, output) = Run(program, 40, [.. keys, Esc]);
        Assert.Equal("", output);
        Assert.InRange(host.Presents, 40, 60);
    }

    static string Written(string name) => Path.Combine(Path.GetTempPath(), "Bolt3D", name);

    [WindowFact]
    [Trait("Category", "Gpu")]
    public void Files_saves_the_table_in_the_Bolt3D_folder_of_the_temporary_folder()
    {
        File.Delete(Written("scores.dat"));
        File.Delete(Written("scores.txt"));
        try
        {
            Run("files/main.bb", 40, Space, Space, KeyS, Esc);
            Assert.True(File.Exists(Written("scores.dat")), "scores.dat was not written");
            var lines = File.ReadAllLines(Written("scores.txt"));
            Assert.Equal(2, lines.Length);
            Assert.Matches(@"^\w+: \d+$", lines[0]);
        }
        finally
        {
            File.Delete(Written("scores.dat"));
            File.Delete(Written("scores.txt"));
        }
    }
}
