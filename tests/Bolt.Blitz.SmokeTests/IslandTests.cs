using System.Diagnostics;
using System.Runtime.CompilerServices;
using Bolt.Audio;
using Bolt.SmokeTests;
using Xunit.Abstractions;
using Bolt.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The island demo (samples/blitz/island/main.bb), run as <c>bolt run main.bb --mute -- still small</c>
/// runs it: in its own folder, in debug mode, 640 x 360, without sound, plants and the underwater wobble standing
/// still (RenderWorld's own clock follows the host's real time, so swaying plants and the wobble would differ from run
/// to run; everything else moves by the program's MilliSecs, which is <see cref="TourClock"/> here). Nothing may reach
/// the debug log: the scene must not make the engine warn. The pictures at the tour's seven stops are compared with our
/// own recorded ones, <c>Island/Baselines/stop-N-name.png</c>, by <see cref="PictureBaseline"/>;
/// <c>BOLT_RECORD_BASELINES=1</c> records them again (look at every picture first; see docs/testing.md).</summary>
/// <remarks>Sound: the island plays sound. Every run here is muted (<see cref="BlitzRunOptions.Mute"/>) and on the
/// test assembly's silent sound device (<see cref="SilentAudio"/>); <see cref="Run"/> fails if that device is not the
/// silent one, unless BOLT_AUDIO_TESTS=1 asked for the real device, and then the run is still muted.</remarks>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class IslandTests(ITestOutputHelper log)
{
    const int Esc = 1, Space = 57, W = 17;

    static readonly string[] Stops = ["cave", "bottle", "exit", "forest", "shallows", "disco", "surface"];

    /// <summary>The tour's time at the middle of each stop's rest, in half seconds (tour.bb: stopTime), and its end.</summary>
    static readonly int[] StopHalfSeconds = [4, 21, 52, 79, 115, 148, 194];
    const int TourEndHalfSeconds = 198;

    static string Here([CallerFilePath] string thisFile = "") => RepositoryFolders.SourceFolder(thisFile);

    static string IslandFolder() => Path.GetFullPath(Path.Combine(Here(), "..", "..", "samples", "blitz", "island"));

    /// <summary>MilliSecs for the island, in place of the host's clock: the program asks once before its loop and then
    /// once a frame (island.bb says so), and frame n is told the time <see cref="TimeOfFrame"/> gives it (by default
    /// half a second after the frame before: the tour at 2 frames a second of its own time). Counting the calls, not
    /// the presents, keeps it exact whatever the host presents by itself. When frame n asks, the display still shows
    /// frame n - 1: that is where the test looks (<see cref="AtFrame"/>, on the program's thread).</summary>
    public static class TourClock
    {
        static int calls;

        /// <summary>The frame the program is about to draw (0 the first), -1 before its loop.</summary>
        internal static int Frame => calls - 2;

        /// <summary>Called as frame n asks for the time, before it draws: the display shows frame n - 1.</summary>
        internal static Action<WindowHost, int>? AtFrame;

        /// <summary>The time of frame n in milliseconds.</summary>
        internal static Func<int, int> TimeOfFrame = HalfSeconds;

        static int HalfSeconds(int frame) => frame * 500;

        internal static void Reset(Action<WindowHost, int>? atFrame, Func<int, int>? timeOfFrame = null)
        {
            calls = 0;
            AtFrame = atFrame;
            TimeOfFrame = timeOfFrame ?? HalfSeconds;
        }

        [BlitzCommand] public static int MilliSecs(BlitzRuntime runtime)
        {
            calls++;
            if (Frame >= 0) AtFrame?.Invoke((WindowHost)runtime.Host, Frame);
            return TimeOfFrame(Math.Max(Frame, 0));
        }
    }

    /// <summary>Runs the island with the command line <paramref name="words"/>, muted, with <paramref name="setup"/>
    /// for the host. Asserts the silence, an empty debug log, that the program ended by End, and (unless
    /// <paramref name="prints"/>) that it printed nothing; returns what it printed.</summary>
    (WindowHost Host, string Output) Run(string words, Action<WindowHost>? setup = null, bool prints = false)
    {
        Assert.True(Environment.GetEnvironmentVariable("BOLT_AUDIO_TESTS") == "1" || !AudioDevice.Default.IsAvailable,
            "the island would be heard: the tests' sound device is not the silent one");
        var debugLog = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        var watch = Stopwatch.StartNew();
        WindowHost host;
        string output;
        GraphicsRun.OnGpu(() => Console.SetError(debugLog));
        try
        {
            (host, output) = GraphicsRun.RunFile(Path.Combine(IslandFolder(), "main.bb"),
                o =>
                {
                    o.WorkingDirectory = IslandFolder();
                    o.CommandLine = words;
                    o.Mute = true;
                    o.Commands.Add(typeof(TourClock));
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
        Assert.Equal("", debugLog.ToString());
        if (!prints) Assert.Equal("", output);
        Assert.True(host.EndedByEnd, "the island did not end by End");
        return (host, output);
    }

    /// <summary>The tour from its start to its end on the test clock, 2 frames a second of tour time: it ends by itself
    /// after 99 seconds, resting at its last stop, and at each of its seven stops the picture is the recorded one.</summary>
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
        var (host, _) = Run("still small", h => h.CaptureDisplayAtEnd = true);
        log.WriteLine("draw calls at the stops: " + string.Join(", ", StopHalfSeconds.Select(t => drawCalls.GetValueOrDefault(t))));

        // the frame at 99 s is the last the program draws: it ends there by itself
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
                PictureBaseline.Check($"stop-{i + 1}-{Stops[i]}", pixels, width, height, baselines, failed, record, sourceBaselines: null, PictureBaseline.PlatformVariant);
            }
            catch (Xunit.Sdk.XunitException e)
            {
                failures.Add(e.Message);   // every stop is compared, so one run shows all that differ
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));

        // ... and it ended resting at the last stop: the display as the program ended is that stop's picture
        var end = host.DisplayAtEnd!.Value;
        PictureBaseline.Check("stop-7-surface", end.Pixels, end.Width, end.Height, baselines, failed, record: false, sourceBaselines: null, PictureBaseline.PlatformVariant);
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
        var (host, _) = Run("still small");
        Assert.True(host.IgnoreRealMouse);
        Assert.InRange(Differing(shots[1], shots[2]), 0, 200);            // the tour rests at its first stop (soft shadow edges may flicker by a few pixels)
        Assert.True(Differing(shots[5], shots[8]) > 640 * 360 / 10, "the camera did not move in free flight");
        Assert.True(Differing(shots[2], shots[8]) > 640 * 360 / 10, "free flight left the camera where the tour had it");
    }

    /// <summary>How many pixels differ by more than 8 in a channel.</summary>
    static int Differing((int Width, int Height, Color[] Pixels) a, (int Width, int Height, Color[] Pixels) b) =>
        a.Pixels.Zip(b.Pixels).Count(p => Math.Abs(p.First.R - p.Second.R) > 8 || Math.Abs(p.First.G - p.Second.G) > 8 || Math.Abs(p.First.B - p.Second.B) > 8);

    /// <summary>The most the mean brightness (0..255) of any of the 16 x 9 tiles of the picture may change between two
    /// neighbouring frames of the walk beyond what it changes two steps before and two after: the camera's own motion
    /// changes the tiles by about as much from one step to the next, a light that jumps does it in one step only.
    /// Measured against the steps two away: 19.4 at most with the fades; 28.1 and 70.4 when one or the other hall torch
    /// is switched instead of faded (the K4 report has the runs). The margin to the gold's torch is thin.</summary>
    const double MostTileJump = 24;

    /// <summary>Walking from the hall into the passage (ring 39 to ring 20 of the cave's axis, 0.1 rings or about 0.12 m
    /// a frame, the clock standing still), once looking out along the passage and once looking back into the hall, the
    /// lights change hands (torch by the gold, passage torch, torch by the pool, sun) and the ambient light rises. None
    /// of that may show as a jump anywhere in the picture: the picture is cut into 16 x 9 tiles, a step is the largest
    /// change of a tile's mean brightness between two frames, and no step may stand out from the larger of the
    /// steps two before and two after it by more than <see cref="MostTileJump"/>.</summary>
    [Fact]
    public void Walking_through_the_cave_the_light_changes_hands_without_a_jump_anywhere_in_the_picture()
    {
        const int frames = 191, passes = 2;
        var shots = new (int Width, int Height, Color[] Pixels)?[frames * passes];
        var next = 0;
        Run("sweep small", h =>
        {
            // the program waits a moment (Delay) after each frame's Flip: there the display is read
            for (var i = 0; i < frames * passes; i++)
                h.Script.When(HostActivity.Delay, x => shots[next++] = x.ReadDisplayForTests());
        });
        Assert.Equal(frames * passes, next);

        var tiles = shots.Select(s => Tiles(s!.Value)).ToArray();

        var failures = new List<string>();
        for (var pass = 0; pass < passes; pass++)
        {
            var steps = new double[frames - 1];
            for (var i = 1; i < frames; i++)
                steps[i - 1] = tiles[pass * frames + i].Zip(tiles[pass * frames + i - 1]).Max(p => Math.Abs(p.First - p.Second));
            var jumps = Jumps(steps);
            var looking = pass == 0 ? "out" : "back";
            log.WriteLine($"looking {looking}, steps: " + string.Join(" ", steps.Select(s => s.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))));
            log.WriteLine($"looking {looking}, largest jump {jumps.Max():0.0}, largest step {steps.Max():0.0}");
            var worst = Array.IndexOf(jumps, jumps.Max());
            if (jumps[worst] > MostTileJump)
                failures.Add($"looking {looking}, between frames {worst + 1} and {worst + 2} of the walk a tile's mean brightness jumps by {steps[worst]:0.0}, {jumps[worst]:0.0} more than in the steps two before and after");
        }
        Assert.True(failures.Count == 0, string.Join("; ", failures));
    }

    const int TilesAcross = 16, TilesDown = 9;

    /// <summary>The mean brightness (0..255) of each of the 16 x 9 tiles of a picture.</summary>
    static double[] Tiles((int Width, int Height, Color[] Pixels) shot)
    {
        var (width, height, pixels) = shot;
        var sums = new double[TilesAcross * TilesDown];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var p = pixels[y * width + x];
                sums[y * TilesDown / height * TilesAcross + x * TilesAcross / width] += (p.R + p.G + p.B) / 3.0;
            }
        return sums.Select(v => v / (width / TilesAcross * (height / TilesDown))).ToArray();
    }

    /// <summary>The largest change of a tile between two pictures' tiles.</summary>
    static double Step(double[] a, double[] b) => a.Zip(b).Max(p => Math.Abs(p.First - p.Second));

    /// <summary>For each step that has steps two before and two after it: how far it stands out from the larger of
    /// those two (0 for the first and last two steps). Two away, not beside it: a fault in a single frame makes two
    /// large steps side by side (into the frame and out of it), which would excuse each other.</summary>
    static double[] Jumps(double[] steps)
    {
        var jumps = new double[steps.Length];
        for (var i = 2; i < steps.Length - 2; i++)
            jumps[i] = steps[i] - Math.Max(steps[i - 2], steps[i + 2]);
        return jumps;
    }

    /// <summary>The stretches of the tour (milliseconds) and how often each is drawn by
    /// <see cref="Along_the_whole_tour_the_picture_never_jumps_and_never_stays_dark"/>: every 0.02 s where the camera
    /// goes through the sea's surface and where it passes the passage torch at arm's length (27 to 29 s: drawn coarsely,
    /// the flame sweeping through the picture looks like a jump; likewise 30.5 to 32 s, where the rim of the cave's mouth
    /// sweeps out of the picture), every 0.1 s elsewhere. <see cref="The_tours_camera_never_turns_faster_than_a_bound"/>
    /// checks that the crossings are where this says. One stretch is drawn but not checked for jumps (Blinding): 30.1 to
    /// 31.8 s, where the camera comes out of the cave's mouth and the day blinds it (story.bb: white within 0.15 s from
    /// 30.3 s, tour.bb's tourOutAt, easing back by 31.7 s); its frames still count for "never stays dark".</summary>
    static readonly (int From, int To, int Every, bool Blinding)[] Stretches =
        [(0, 27000, 100, false), (27000, 29000, 20, false), (29000, 30100, 100, false), (30100, 31800, 20, true), (31800, 32000, 20, false),
         (32000, 62500, 100, false), (62500, 64000, 20, false), (64000, 83000, 100, false), (83000, 84500, 20, false), (84500, 99000, 100, false)];

    /// <summary>The fastest the tour's camera may turn, in degrees a second (measured: 39, turning from the bottle to
    /// the passage over 5.5 s; 188 when that turn, then 4.5 s, was given 1.2 s).</summary>
    const double MostTurnRate = 90;

    /// <summary>The tour's camera never whips round: <c>path</c> prints its yaw, its pitch and islandWet every 0.1 s of
    /// the tour without drawing the picture, and between no two of those moments does it turn faster than
    /// <see cref="MostTurnRate"/>. The same list says when it goes through the sea's surface: there the other test must
    /// be looking closely.</summary>
    [Fact]
    public void The_tours_camera_never_turns_faster_than_a_bound()
    {
        var (_, output) = Run("path small", prints: true);
        var rows = output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Split(' ').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray()).ToArray();
        Assert.Equal(TourEndHalfSeconds * 5 + 1, rows.Length);
        var fastest = 0.0;
        var when = 0.0;
        for (var i = 1; i < rows.Length; i++)
        {
            var yaw = Math.IEEERemainder(rows[i][1] - rows[i - 1][1], 360);
            var pitch = rows[i][2] - rows[i - 1][2];
            var rate = Math.Sqrt(yaw * yaw + pitch * pitch) / (rows[i][0] - rows[i - 1][0]);
            if (rate > fastest) (fastest, when) = (rate, rows[i][0]);
        }
        log.WriteLine($"fastest turn: {fastest:0.0} degrees a second at {when:0.0} s");
        Assert.True(fastest <= MostTurnRate, $"at {when:0.0} s the tour's camera turns at {fastest:0.0} degrees a second");

        // where the camera goes through the sea's surface (islandWet changes between two moments): each such stretch
        // of a tenth of a second, with 0.3 s to either side, lies in a finely drawn stretch of the other test
        var crossings = new List<double>();
        for (var i = 1; i < rows.Length; i++)
            if (rows[i][3] != rows[i - 1][3]) crossings.Add(rows[i - 1][0]);
        log.WriteLine("through the surface at: " + string.Join(", ", crossings.Select(c => c.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))));
        Assert.True(crossings.Count >= 2, "the tour does not go under the sea and come up again");
        foreach (var c in crossings)
            Assert.True(Stretches.Any(s => s.Every < 100 && s.From >= 60000 && s.From <= (c - 0.3) * 1000 && (c + 0.4) * 1000 <= s.To),
                $"the tour goes through the sea's surface at {c:0.0} s, outside the stretches drawn finely");
    }

    /// <summary>The darkest the picture's mean brightness (0..255) may stay for longer than a second anywhere on the
    /// tour. Measured: 22 at the darkest moment (19 s, the bend of the cave); 2 to 11 for four seconds without the
    /// fill light and the later handover of the torches.</summary>
    const double LeastBrightness = 14;

    /// <summary>The most the picture may jump between two frames beyond the steps two before and two after. In the
    /// stretches drawn every 0.02 s (the two crossings of the sea's surface and two places where something near sweeps
    /// through the picture) it is the largest change of a tile, as in the walk through the cave. Measured: 50.5 and
    /// 44.1 at the crossings, where the picture under the water line turns blue-green within a tenth of a second (75
    /// and 115 with the fog's near end beyond its far end). In the stretches drawn every
    /// 0.1 s tiles cannot be used (a palm passing the camera changes one by 170 in a step): there it is the change of
    /// the whole picture's mean brightness, which a fault that fills the picture would move and a palm does not.</summary>
    const double MostCrossingJump = 62, MostTourJump = 8;

    /// <summary>The whole tour drawn every 0.1 s of its time, and every 0.02 s where it goes down through the sea's
    /// surface and comes up again: nowhere is the picture near black for more than a second, and nowhere does a part
    /// of it jump from one frame to the next (the water line is where fog, tint and wobble change hands, and where a
    /// fog range the wrong way round once turned the picture white).</summary>
    [Fact]
    public void Along_the_whole_tour_the_picture_never_jumps_and_never_stays_dark()
    {
        // the times of the frames, in milliseconds, and the stretches of even spacing they fall into
        var stretches = Stretches;
        var times = new List<int>();
        var stretchOf = new List<int>();
        for (var k = 0; k < stretches.Length; k++)
            for (var t = stretches[k].From; t < stretches[k].To; t += stretches[k].Every)
            {
                times.Add(t);
                stretchOf.Add(k);
            }
        times.Add(99000);
        stretchOf.Add(stretches.Length - 1);

        var tiles = new double[times.Count][];
        TourClock.Reset((h, frame) =>
        {
            if (frame > 0 && frame <= times.Count) tiles[frame - 1] = Tiles(h.ReadDisplayForTests());
        }, frame => frame < times.Count ? times[frame] : 99000 + (frame - times.Count + 1) * 100);
        Run("still small");
        Assert.DoesNotContain(tiles[..^1], t => t is null);   // the frame at 99 s is the last drawn: nothing asks after it

        var count = times.Count - 1;
        var brightness = tiles[..count].Select(t => t.Average()).ToArray();
        log.WriteLine("mean brightness every second: " + string.Join(" ", Enumerable.Range(0, 99).Select(sec =>
            brightness[times.FindIndex(t => t >= sec * 1000)].ToString("0", System.Globalization.CultureInfo.InvariantCulture))));

        // no stretch darker than the floor for more than a second
        var darkSince = -1;
        for (var i = 0; i < count; i++)
        {
            if (brightness[i] >= LeastBrightness) { darkSince = -1; continue; }
            if (darkSince < 0) darkSince = i;
            Assert.True(times[i] - times[darkSince] <= 1000,
                $"from {times[darkSince] / 1000.0:0.0} s to {times[i] / 1000.0:0.0} s the tour's picture is darker than {LeastBrightness} (mean {brightness[i]:0.0})");
        }
        log.WriteLine($"darkest frame: {brightness.Min():0.0} at {times[Array.IndexOf(brightness, brightness.Min())] / 1000.0:0.0} s");

        // no jump: within each stretch of even spacing, as in the walk through the cave
        var worst = double.MinValue;
        var worstAt = 0;
        for (var k = 0; k < stretches.Length; k++)
        {
            if (stretches[k].Blinding) continue;   // the white flash at the cave's mouth is meant to jump
            var frames = Enumerable.Range(0, count).Where(i => stretchOf[i] == k).ToArray();
            var steps = new double[frames.Length - 1];
            var fine = stretches[k].Every < 100;
            for (var i = 1; i < frames.Length; i++)
                steps[i - 1] = fine ? Step(tiles[frames[i]], tiles[frames[i - 1]]) : Math.Abs(brightness[frames[i]] - brightness[frames[i - 1]]);
            var jumps = Jumps(steps);
            var at = Array.IndexOf(jumps, jumps.Max());
            log.WriteLine($"{stretches[k].From / 1000.0:0.0} to {stretches[k].To / 1000.0:0.0} s: largest jump {jumps[at]:0.0} at {times[frames[at + 1]] / 1000.0:0.00} s, largest step {steps.Max():0.0}");
            var most = fine ? MostCrossingJump : MostTourJump;
            if (jumps[at] - most > worst) (worst, worstAt) = (jumps[at] - most, times[frames[at + 1]]);
        }
        Assert.True(worst <= 0, $"at {worstAt / 1000.0:0.00} s of the tour a tile's mean brightness jumps {worst:0.0} more than it may beyond the steps beside it");
    }
}
