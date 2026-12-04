using System.Diagnostics;
using System.Runtime.CompilerServices;
using Bolt.Audio;
using Bolt.SmokeTests;
using Xunit.Abstractions;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The island demo (samples/blitz/island/island.bb), run as <c>bolt run island.bb --mute -- still small</c>
/// runs it: in its own folder, in debug mode, 640 x 360, without sound, plants and the underwater wobble standing
/// still (RenderWorld's own clock follows the host's real time, so swaying plants and the wobble would differ from run
/// to run; everything else moves by the program's MilliSecs, which is <see cref="TourClock"/> here). Nothing may reach
/// the debug log: the scene must not make the engine warn. The pictures at the tour's seven stops are compared with our
/// own recorded ones, <c>Island/Baselines/stop-N-name.png</c>, by <see cref="PictureBaseline"/>;
/// <c>BOLT_RECORD_BASELINES=1</c> records them again (look at every picture first; see docs/testing.md).</summary>
/// <remarks>Sound: the island plays sound. Every run here is muted (<see cref="BlitzRunOptions.Mute"/>) and on the
/// test assembly's silent sound device (<see cref="SilentAudio"/>); <see cref="Run"/> fails if either is not so,
/// unless BOLT_AUDIO_TESTS=1 asked for the real device, and then the run is still muted.</remarks>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class IslandTests(ITestOutputHelper log)
{
    const int Esc = 1, Space = 57, W = 17;

    static readonly string[] Stops = ["cave", "bottle", "exit", "forest", "shallows", "dive", "surface"];

    /// <summary>The tour's time at the middle of each stop's rest, in half seconds (tour.bb: stopTime), and its end.</summary>
    static readonly int[] StopHalfSeconds = [4, 21, 52, 79, 115, 139, 176];
    const int TourEndHalfSeconds = 180;

    static string Here([CallerFilePath] string thisFile = "") => Path.GetDirectoryName(thisFile)!;

    static string IslandFolder() => Path.GetFullPath(Path.Combine(Here(), "..", "..", "samples", "blitz", "island"));

    /// <summary>MilliSecs for the island, in place of the host's clock: the program asks once before its loop and then
    /// once a frame (island.bb says so), and each frame is half a second after the one before: the tour at 2 frames a
    /// second of its own time. Counting the calls, not the presents, keeps it exact whatever the host presents by
    /// itself. When frame n asks, the display still shows frame n - 1: that is where the test looks
    /// (<see cref="AtFrame"/>, on the program's thread).</summary>
    public static class TourClock
    {
        static int calls;

        /// <summary>The frame the program is about to draw (0 the first), -1 before its loop.</summary>
        internal static int Frame => calls - 2;

        /// <summary>Called as frame n asks for the time, before it draws: the display shows frame n - 1.</summary>
        internal static Action<WindowHost, int>? AtFrame;

        internal static void Reset(Action<WindowHost, int>? atFrame)
        {
            calls = 0;
            AtFrame = atFrame;
        }

        [BlitzCommand] public static int MilliSecs(BlitzRuntime runtime)
        {
            calls++;
            if (Frame >= 0) AtFrame?.Invoke((WindowHost)runtime.Host, Frame);
            return Math.Max(Frame, 0) * 500;
        }
    }

    /// <summary>Runs the island with the command line <paramref name="words"/>, muted, with <paramref name="setup"/>
    /// for the host. Asserts the silence, an empty debug log, no output, and that the program ended by End.</summary>
    WindowHost Run(string words, Action<WindowHost>? setup = null)
    {
        Assert.True(Environment.GetEnvironmentVariable("BOLT_AUDIO_TESTS") == "1" || !AudioDevice.Default.IsAvailable,
            "the island would be heard: the tests' sound device is not the silent one");
        BlitzRunOptions? options = null;
        var debugLog = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        var watch = Stopwatch.StartNew();
        WindowHost host;
        string output;
        GraphicsRun.OnGpu(() => Console.SetError(debugLog));
        try
        {
            (host, output) = GraphicsRun.RunFile(Path.Combine(IslandFolder(), "island.bb"),
                o =>
                {
                    o.WorkingDirectory = IslandFolder();
                    o.CommandLine = words;
                    o.Mute = true;
                    o.Commands.Add(typeof(TourClock));
                    options = o;
                },
                h =>
                {
                    h.CountDrawCalls = true;
                    setup?.Invoke(h);
                });
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
            TourClock.Reset(null);
        }
        log.WriteLine($"island.bb -- {words}: {watch.ElapsedMilliseconds} ms, at most {host.MostDrawCallsInAPresent} draw calls a frame");
        Assert.True(options!.Mute, "the island ran unmuted");
        Assert.Equal("", debugLog.ToString());
        Assert.Equal("", output);
        Assert.True(host.EndedByEnd, "the island did not end by End");
        return host;
    }

    /// <summary>The tour from its start to its end on the test clock, 2 frames a second of tour time: it ends by itself
    /// after 90 seconds, resting at its last stop, and at each of its seven stops the picture is the recorded one.</summary>
    [Fact]
    public void The_tour_runs_to_its_end_showing_its_seven_stops_as_recorded()
    {
        var shots = new Dictionary<int, (int Width, int Height, Color[] Pixels)>();
        var drawCalls = new Dictionary<int, int>();
        var lastFrame = -1;
        TourClock.Reset((h, frame) =>
        {
            lastFrame = frame;
            if (frame > 0 && Array.IndexOf(StopHalfSeconds, frame - 1) >= 0)
            {
                shots[frame - 1] = h.ReadDisplayForTests();
                drawCalls[frame - 1] = h.DrawCallsInLastPresent;
            }
        });
        var host = Run("still small", h => h.CaptureDisplayAtEnd = true);
        log.WriteLine("draw calls at the stops: " + string.Join(", ", StopHalfSeconds.Select(t => drawCalls.GetValueOrDefault(t))));

        // the frame at 90 s is the last the program draws: it ends there by itself
        Assert.Equal(TourEndHalfSeconds, lastFrame);

        var record = Environment.GetEnvironmentVariable(PictureBaseline.RecordVariable) == "1";
        var baselines = Path.Combine(Here(), "Island", "Baselines");
        var failed = Path.Combine(AppContext.BaseDirectory, "BaselineFailures");
        var failures = new List<string>();
        for (var i = 0; i < Stops.Length; i++)
        {
            Assert.True(shots.ContainsKey(StopHalfSeconds[i]), $"stop {i + 1} was not drawn");
            var (width, height, pixels) = shots[StopHalfSeconds[i]];
            Assert.Equal((640, 360), (width, height));
            try
            {
                PictureBaseline.Check($"stop-{i + 1}-{Stops[i]}", pixels, width, height, baselines, failed, record, sourceBaselines: null);
            }
            catch (Xunit.Sdk.XunitException e)
            {
                failures.Add(e.Message);   // every stop is compared, so one run shows all that differ
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));

        // ... and it ended resting at the last stop: the display as the program ended is that stop's picture
        var end = host.DisplayAtEnd!.Value;
        PictureBaseline.Check("stop-7-surface", end.Pixels, end.Width, end.Height, baselines, failed, record: false, sourceBaselines: null);
    }

    /// <summary>Space takes the camera out of the tour: with W held it flies forward (the picture changes from frame to
    /// frame at the tour's first rest, where the tour itself stands still), and Esc ends the program. The keys are the
    /// host's simulated ones; the real mouse is ignored and not moved (<see cref="WindowHost.IgnoreRealMouse"/>).</summary>
    [Fact]
    public void Space_frees_the_camera_W_flies_it_forward_and_Esc_ends()
    {
        var shots = new Dictionary<int, (int Width, int Height, Color[] Pixels)>();
        TourClock.Reset((h, frame) =>
        {
            if (frame is 2 or 3 or 6 or 9) shots[frame - 1] = h.ReadDisplayForTests();
            if (frame == 3) { h.InjectKey(Space, true); h.InjectKey(Space, false); h.InjectKey(W, true); }
            if (frame == 9) { h.InjectKey(W, false); h.InjectKey(Esc, true); h.InjectKey(Esc, false); }
        });
        var host = Run("still small");
        Assert.True(host.IgnoreRealMouse);
        Assert.InRange(Differing(shots[1], shots[2]), 0, 200);            // the tour rests at its first stop (soft shadow edges may flicker by a few pixels)
        Assert.True(Differing(shots[5], shots[8]) > 640 * 360 / 10, "the camera did not move in free flight");
        Assert.True(Differing(shots[2], shots[8]) > 640 * 360 / 10, "free flight left the camera where the tour had it");
    }

    /// <summary>How many pixels differ by more than 8 in a channel.</summary>
    static int Differing((int Width, int Height, Color[] Pixels) a, (int Width, int Height, Color[] Pixels) b) =>
        a.Pixels.Zip(b.Pixels).Count(p => Math.Abs(p.First.R - p.Second.R) > 8 || Math.Abs(p.First.G - p.Second.G) > 8 || Math.Abs(p.First.B - p.Second.B) > 8);

    /// <summary>The most the mean brightness (0..255) of any of the 16 x 9 tiles of the picture may change between two
    /// neighbouring frames of the walk beyond what it changes in the steps before and after: the camera's own motion
    /// changes the tiles by about as much from one step to the next, a light that jumps does it in one step only.
    /// Measured: 6.0 at most with the fades; 39 and 63 when one or the other hall torch is switched instead of faded
    /// (the K4 report has the runs).</summary>
    const double MostTileJump = 12;

    /// <summary>Walking from the hall into the passage (ring 35 to ring 20 of the cave's axis, 0.2 rings or about 0.25 m
    /// a frame, the clock standing still), once looking out along the passage and once looking back into the hall, the
    /// lights change hands (torch by the gold, passage torch, torch by the pool, sun) and the ambient light rises. None
    /// of that may show as a jump anywhere in the picture: the picture is cut into 16 x 9 tiles, a step is the largest
    /// change of a tile's mean brightness between two frames, and no step may stand out from the larger of its two
    /// neighbouring steps by more than <see cref="MostTileJump"/>.</summary>
    [Fact]
    public void Walking_through_the_cave_the_light_changes_hands_without_a_jump_anywhere_in_the_picture()
    {
        const int frames = 76, passes = 2, across = 16, down = 9;
        var shots = new (int Width, int Height, Color[] Pixels)?[frames * passes];
        var next = 0;
        Run("sweep small", h =>
        {
            // the program waits a moment (Delay) after each frame's Flip: there the display is read
            for (var i = 0; i < frames * passes; i++)
                h.Script.When(HostActivity.Delay, x => shots[next++] = x.ReadDisplayForTests());
        });
        Assert.Equal(frames * passes, next);

        var tiles = shots.Select(s =>
        {
            var (width, height, pixels) = s!.Value;
            var sums = new double[across * down];
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                {
                    var p = pixels[y * width + x];
                    sums[y * down / height * across + x * across / width] += (p.R + p.G + p.B) / 3.0;
                }
            return sums.Select(v => v / (width / across * (height / down))).ToArray();
        }).ToArray();

        for (var pass = 0; pass < passes; pass++)
        {
            var steps = new double[frames - 1];
            for (var i = 1; i < frames; i++)
                steps[i - 1] = tiles[pass * frames + i].Zip(tiles[pass * frames + i - 1]).Max(p => Math.Abs(p.First - p.Second));
            var jumps = new double[steps.Length];
            for (var i = 0; i < steps.Length; i++)
                jumps[i] = steps[i] - Math.Max(steps[Math.Max(i - 1, 0)], steps[Math.Min(i + 1, steps.Length - 1)]);
            var looking = pass == 0 ? "out" : "back";
            log.WriteLine($"looking {looking}, steps: " + string.Join(" ", steps.Select(s => s.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))));
            log.WriteLine($"looking {looking}, largest jump {jumps.Max():0.0}, largest step {steps.Max():0.0}");
            var worst = Array.IndexOf(jumps, jumps.Max());
            Assert.True(jumps[worst] <= MostTileJump,
                $"looking {looking}, between frames {worst + 1} and {worst + 2} of the walk a tile's mean brightness jumps by {steps[worst]:0.0}, {jumps[worst]:0.0} more than in the steps beside it");
        }
    }
}
