using System.Diagnostics;
using System.Runtime.CompilerServices;
using Bolt.SmokeTests;
using Xunit.Abstractions;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The island demo (samples/blitz/island/island.bb), run as <c>bolt run island.bb -- stops small</c> runs it:
/// in its own folder, in debug mode, 640 x 360. With <c>stops</c> the program draws one frame at each of its seven
/// stops with its clock standing still (plants and wobble too) and ends by itself. Each stop's picture is compared with
/// our own recorded one, <c>Island/Baselines/stop-N-name.png</c>, by <see cref="PictureBaseline"/>;
/// <c>BOLT_RECORD_BASELINES=1</c> records them again (look at every picture first; see docs/testing.md). With
/// <c>sweep</c> it walks out of the cave in 40 still frames. Nothing may reach the debug log: the scene must not make
/// the engine warn.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class IslandTests(ITestOutputHelper log)
{
    static readonly string[] Stops = ["cave", "bottle", "exit", "forest", "shallows", "dive", "surface"];

    static string Here([CallerFilePath] string thisFile = "") => Path.GetDirectoryName(thisFile)!;

    static string IslandFolder() => Path.GetFullPath(Path.Combine(Here(), "..", "..", "samples", "blitz", "island"));

    /// <summary>Runs the island with the command line <paramref name="words"/> and returns the display as it was in each
    /// of its <paramref name="frames"/> frames, with that frame's draw calls. The program waits a moment (Delay) after
    /// each frame's Flip: the first pump point of that wait is where the display is read. Asserts an empty debug log,
    /// no output, and that the program ended by End.</summary>
    ((int Width, int Height, Color[] Pixels)[] Shots, int[] DrawCalls) Run(string words, int frames)
    {
        var shots = new (int Width, int Height, Color[] Pixels)?[frames];
        var drawCalls = new int[frames];
        var debugLog = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        var watch = Stopwatch.StartNew();
        WindowHost host;
        string output;
        GraphicsRun.OnGpu(() => Console.SetError(debugLog));
        try
        {
            (host, output) = GraphicsRun.RunFile(Path.Combine(IslandFolder(), "island.bb"),
                o => { o.WorkingDirectory = IslandFolder(); o.CommandLine = words; },
                h =>
                {
                    h.CountDrawCalls = true;
                    for (var i = 0; i < frames; i++)
                    {
                        var frame = i;
                        h.Script.When(HostActivity.Delay, x =>
                        {
                            shots[frame] = x.ReadDisplayForTests();
                            drawCalls[frame] = x.DrawCallsInLastPresent;
                        });
                    }
                });
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        log.WriteLine($"island.bb -- {words}: {watch.ElapsedMilliseconds} ms; draw calls a frame: {string.Join(", ", drawCalls)}");

        Assert.Equal("", debugLog.ToString());
        Assert.Equal("", output);
        Assert.True(host.EndedByEnd, "the island did not end by End");
        for (var i = 0; i < frames; i++)
        {
            Assert.True(shots[i].HasValue, $"frame {i + 1} was not drawn");
            Assert.Equal((640, 360), (shots[i]!.Value.Width, shots[i]!.Value.Height));
        }
        return (shots.Select(s => s!.Value).ToArray(), drawCalls);
    }

    [Fact]
    public void The_island_draws_its_seven_stops_as_recorded_without_warnings_and_ends()
    {
        var (shots, _) = Run("stops small", Stops.Length);
        var record = Environment.GetEnvironmentVariable(PictureBaseline.RecordVariable) == "1";
        var failures = new List<string>();
        for (var i = 0; i < Stops.Length; i++)
        {
            var (width, height, pixels) = shots[i];
            try
            {
                PictureBaseline.Check($"stop-{i + 1}-{Stops[i]}", pixels, width, height, Path.Combine(Here(), "Island", "Baselines"),
                    Path.Combine(AppContext.BaseDirectory, "BaselineFailures"), record, sourceBaselines: null);
            }
            catch (Xunit.Sdk.XunitException e)
            {
                failures.Add(e.Message);   // every stop is compared, so one run shows all that differ
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    /// <summary>The most the mean brightness (0..255) of two neighbouring frames of the walk may differ. The frames are
    /// a ring of the cave apart (about 1.2 m, some fifty times a walking step between two frames at 60 a second) and
    /// the view turns with the passage, so the picture itself changes: the largest step measured is 9.4 (the
    /// camera passing the passage torch). With the lights switched instead of faded the largest step is 22.5 (see the
    /// K3 report).</summary>
    const double MostBrightnessStep = 12;

    /// <summary>Walking from the hall out through the cave's mouth (40 still frames along the cave's axis), the lights
    /// change hands (hall torches, passage torch, sun) and the ambient light rises: none of that may show as a jump.</summary>
    [Fact]
    public void Walking_out_of_the_cave_the_light_changes_without_a_jump()
    {
        var (shots, _) = Run("sweep small", 40);
        var brightness = shots.Select(s => s.Pixels.Average(p => (p.R + p.G + p.B) / 3.0)).ToArray();
        log.WriteLine("mean brightness: " + string.Join(" ", brightness.Select(b => b.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))));
        Assert.True(brightness[0] < brightness[^1], "the hall is not darker than the day outside");
        for (var i = 1; i < brightness.Length; i++)
            Assert.True(Math.Abs(brightness[i] - brightness[i - 1]) <= MostBrightnessStep,
                $"between frames {i} and {i + 1} of the walk the mean brightness jumps from {brightness[i - 1]:0.0} to {brightness[i]:0.0}");
    }
}
