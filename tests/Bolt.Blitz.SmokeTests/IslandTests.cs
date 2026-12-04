using System.Diagnostics;
using System.Runtime.CompilerServices;
using Bolt.SmokeTests;
using Xunit.Abstractions;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The island demo (samples/blitz/island/island.bb), run as <c>bolt run island.bb -- stops small</c> runs it:
/// in its own folder, in debug mode, 640 x 360. With <c>stops</c> the program draws one frame at each of its seven
/// stops with its clock standing still (plants and wobble too) and ends by itself. Each stop's picture is compared with
/// our own recorded one, <c>Island/Baselines/stop-N-name.png</c>, by <see cref="PictureBaseline"/>;
/// <c>BOLT_RECORD_BASELINES=1</c> records them again (look at every picture first; see docs/testing.md). Nothing may
/// reach the debug log: the scene must not make the engine warn.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class IslandTests(ITestOutputHelper log)
{
    static readonly string[] Stops = ["cave", "bottle", "exit", "forest", "shallows", "dive", "surface"];

    static string Here([CallerFilePath] string thisFile = "") => Path.GetDirectoryName(thisFile)!;

    static string IslandFolder() => Path.GetFullPath(Path.Combine(Here(), "..", "..", "samples", "blitz", "island"));

    [Fact]
    public void The_island_draws_its_seven_stops_as_recorded_without_warnings_and_ends()
    {
        var shots = new (int Width, int Height, Color[] Pixels)?[Stops.Length];
        var drawCalls = new int[Stops.Length];
        var debugLog = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        var watch = Stopwatch.StartNew();
        WindowHost host;
        string output;
        GraphicsRun.OnGpu(() => Console.SetError(debugLog));
        try
        {
            (host, output) = GraphicsRun.RunFile(Path.Combine(IslandFolder(), "island.bb"),
                o => { o.WorkingDirectory = IslandFolder(); o.CommandLine = "stops small"; },
                h =>
                {
                    h.CountDrawCalls = true;
                    // the program waits a moment (Delay) after each stop's Flip, with that stop's frame on the display
                    for (var i = 0; i < Stops.Length; i++)
                    {
                        var stop = i;
                        h.Script.When(HostActivity.Delay, x =>
                        {
                            shots[stop] = x.ReadDisplayForTests();
                            drawCalls[stop] = x.DrawCallsInLastPresent;
                        });
                    }
                });
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        log.WriteLine($"island.bb: {watch.ElapsedMilliseconds} ms; draw calls a stop: {string.Join(", ", drawCalls)}");

        Assert.Equal("", debugLog.ToString());
        Assert.Equal("", output);
        Assert.True(host.EndedByEnd, "the island did not end by End");

        var record = Environment.GetEnvironmentVariable(PictureBaseline.RecordVariable) == "1";
        var failures = new List<string>();
        for (var i = 0; i < Stops.Length; i++)
        {
            Assert.True(shots[i].HasValue, $"stop {i + 1} was not drawn");
            var (width, height, pixels) = shots[i]!.Value;
            Assert.Equal((640, 360), (width, height));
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
}
