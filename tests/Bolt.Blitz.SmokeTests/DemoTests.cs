using System.Diagnostics;
using System.Runtime.CompilerServices;
using Bolt.SmokeTests;
using Xunit.Abstractions;
using Bolt.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The demo programs in samples/blitz and the IDE's tutorials in samples/blitz/tutorials, run as `bolt run` runs
/// them (in their own folder, in debug mode), with a script that moves the mouse, holds a key, and presses Esc a few
/// frames later (or, for a program that waits for a key, presses one when it waits). None may write to the debug log
/// (the engine warns there once when a command has no effect).</summary>
[Collection(WindowCollection.Name)]
public sealed class DemoTests(ITestOutputHelper log)
{
    const int Esc = 1, Space = 57, Right = 205, Key2 = 3;

    static string SamplesDir([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(RepositoryFolders.SourceFolder(thisFile), "..", "..", "samples", "blitz"));

    static string BaselinesDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(RepositoryFolders.SourceFolder(thisFile), "DemoBaselines");

    /// <summary>MilliSecs for the effect samples, in place of the host's clock: 16 ms for every frame presented so far.
    /// A sample moves by MilliSecs, so the frame it draws just before the tenth present is the same picture whether or
    /// not Graphics3D presented once more at the start (it does when the window takes long to open: the present rule of
    /// a pump point). RenderWorld's own clock (the wobble's) still follows the host; the test does not show the wobble.</summary>
    public static class TestClock
    {
        [BlitzCommand] public static int MilliSecs(BlitzRuntime runtime) => ((WindowHost)runtime.Host).Presents * 16;
    }

    /// <param name="file">Relative to samples/blitz; the program runs in its own folder.</param>
    /// <param name="atWaitKey">The picture is taken when the program waits for a key, and Space is pressed then.</param>
    /// <param name="expectedOutput">What the program prints (Print's lines, "\n" line ends).</param>
    /// <param name="mute">Run without sound, for a sample that plays music.</param>
    (WindowHost Host, (int Width, int Height, Color[] Pixels) Shot) RunDemo(string file, int key, bool testClock = false,
        bool atWaitKey = false, string expectedOutput = "", bool mute = false)
    {
        var path = Path.Combine(SamplesDir(), file);
        (int Width, int Height, Color[] Pixels)? shot = null;
        var watch = Stopwatch.StartNew();
        var debugLog = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(debugLog));
        WindowHost host;
        string output;
        try
        {
            (host, output) = GraphicsRun.RunWith(File.ReadAllText(path), o =>
            {
                o.WorkingDirectory = Path.GetDirectoryName(path)!;
                o.Mute = mute;
                if (testClock)
                    o.Commands.Add(typeof(TestClock));
            }, h =>
            {
                h.CountDrawCalls = true;
                if (atWaitKey)
                {
                    h.Script.When(HostActivity.WaitKey, x =>
                    {
                        shot = x.ReadDisplayForTests();
                        x.InjectKey(Space, true);
                        x.InjectKey(Space, false);
                    });
                    return;
                }
                h.Script
                    .When(() => h.Presents >= 3, x => { x.InjectMouseMove(200, 150); x.InjectKey(key, true); })
                    .When(() => h.Presents >= 10, x =>
                    {
                        shot = x.ReadDisplayForTests();
                        x.InjectKey(key, false);
                        x.InjectKey(Esc, true);
                        x.InjectKey(Esc, false);
                    });
            });
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        log.WriteLine($"{file}: {watch.ElapsedMilliseconds} ms, {host.Presents} presents, at most {host.MostDrawCallsInAPresent} draw calls a frame");
        Assert.Equal(expectedOutput, output);
        Assert.Equal("", debugLog.ToString());
        Assert.True(host.EndedByEnd);
        Assert.Null(host.OpenWindowForTests);
        return (host, shot!.Value);
    }

    /// <summary>The Milestone 5 samples, one idea each, and the Quake 3 level (level). Every one moves by MilliSecs, here the <see cref="TestClock"/>, so
    /// the picture at the tenth present is the same every run: compared with our own recorded picture
    /// <c>DemoBaselines/&lt;sample&gt;.png</c> by
    /// <see cref="PictureBaseline"/> (<c>BOLT_RECORD_BASELINES=1</c> records them again; look at every picture first).
    /// The key held: none for most; effects is given "2", which switches it from the glow to the blur.</summary>
    public static TheoryData<string, int> EffectSamples() => new()
    {
        { "monitor", 0 }, { "mirror", 0 }, { "lake", 0 }, { "bumps", 0 }, { "shadows", 0 }, { "effects", Key2 }, { "level", 0 },
    };

    [Theory]
    [Trait("Category", "Gpu")]
    [MemberData(nameof(EffectSamples))]
    public void Effect_sample_draws_its_scene_as_recorded_and_Esc_ends_it(string name, int key)
    {
        var source = File.ReadAllLines(Path.Combine(SamplesDir(), name, "main.bb"));
        Assert.True(source.Length < 80, $"{name}/main.bb has {source.Length} lines");
        Assert.Contains("Graphics3D 800,600,0,2", source.Select(l => l.Trim()));
        Assert.Contains(source, l => l.Contains("MilliSecs()"));
        var (_, shot) = RunDemo(name + "/main.bb", key, testClock: true);
        Assert.Equal((800, 600), (shot.Width, shot.Height));
        PictureBaseline.Check(name, shot.Pixels, shot.Width, shot.Height,
            BaselinesDir(), Path.Combine(AppContext.BaseDirectory, "BaselineFailures"),
            Environment.GetEnvironmentVariable(PictureBaseline.RecordVariable) == "1", sourceBaselines: null, PictureBaseline.PlatformVariant);
    }

    /// <summary>movie: the clip's own clock is the host's MilliSecs, so here it is replaced by one that moves 16 ms for
    /// every pass of the sample's loop, counted by the clock's own reads: OpenMovie reads it once and each pass reads it
    /// twice (two DrawMovie calls), so pass <c>i</c> draws the clip at <c>i * 16</c> ms however many presents the window
    /// made while it opened. The clip is three seconds long, so the movie ends at pass 188 (3008 ms) and the program ends
    /// by itself; Esc 400 presents after the open only guards against a movie that never ends. The picture is read at
    /// the pump point of the Flip that ends pass 55 (frame 22 at 880 ms): both DrawMovie calls and the text of that pass
    /// are drawn and presented, and the next pass has not begun. It is compared with <c>DemoBaselines/movie.png</c>. The
    /// run is muted.</summary>
    [Fact]
    [Trait("Category", "Gpu")]
    public void Movie_plays_to_its_end_by_itself_and_draws_the_clip_twice()
    {
        const int ShotPass = 55, LastPass = 188;
        var path = Path.Combine(SamplesDir(), "movie", "main.bb");
        (int Width, int Height, Color[] Pixels)? shot = null;
        var reads = 0;
        var presentsAtOpen = -1;
        int MovieClock(WindowHost x)
        {
            var n = reads++;
            if (n == 0)
            {
                presentsAtOpen = x.Presents;   // OpenMovie
                return 0;
            }
            return (n - 1) / 2 * 16;           // reads 2i+1 and 2i+2: the two DrawMovie calls of pass i
        }
        var debugLog = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(debugLog));
        WindowHost host;
        string output;
        try
        {
            (host, output) = GraphicsRun.RunWith(File.ReadAllText(path), o =>
            {
                o.WorkingDirectory = Path.GetDirectoryName(path)!;
                o.Mute = true;
            }, h =>
            {
                h.CountDrawCalls = true;
                h.Script
                    .When(() => true, x => BlitzMovies.Of(x.RuntimeForTests!).Clock = () => MovieClock(x))
                    // The second DrawMovie of pass 55 has read the clock; its own pump point runs this (Text not drawn
                    // yet), and the next pump point is the Flip's, just after the present.
                    .When(() => reads >= 2 * ShotPass + 3, _ => { })
                    .AfterPumps(1, x => shot = x.ReadDisplayForTests())
                    .When(() => h.Presents >= presentsAtOpen + 400, x => { x.InjectKey(Esc, true); x.InjectKey(Esc, false); });
            });
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        log.WriteLine($"movie.bb: {host.Presents} presents, {presentsAtOpen} before OpenMovie, {reads} clock reads");
        Assert.Equal("", output);
        Assert.Equal("", debugLog.ToString());
        Assert.True(host.EndedByEnd);
        Assert.Null(host.OpenWindowForTests);
        // Passes 0 to 187 draw and Flip; pass 188's first DrawMovie finds the end and the loop exits.
        Assert.Equal(1 + 2 * LastPass + 1, reads);
        // One present per Flip, plus the run's last. Each of a pass's two DrawMovie pump points presents too when 16 ms of
        // real time have passed since the last present (1 to 17 more were seen on a busy machine), so the count is only
        // bounded: at least one present per pass, at most three. The exact check is the clock reads above.
        Assert.InRange(host.Presents - presentsAtOpen, LastPass, 3 * LastPass + 2);
        var picture = shot!.Value;
        Assert.Equal((640, 480), (picture.Width, picture.Height));
        Assert.True(Count(picture, 20, 20, 160, 120, p => p != new Color(0, 0, 0)) > 10_000, "no clip at its own size");
        Assert.True(Count(picture, 200, 20, 320, 240, p => p != new Color(0, 0, 0)) > 40_000, "no stretched clip");
        Assert.True(Ink(picture, 20, 300, 300, 40) > 100, "no text");
        PictureBaseline.Check("movie", picture.Pixels, picture.Width, picture.Height,
            BaselinesDir(), Path.Combine(AppContext.BaseDirectory, "BaselineFailures"),
            Environment.GetEnvironmentVariable(PictureBaseline.RecordVariable) == "1", sourceBaselines: null, PictureBaseline.PlatformVariant);
    }

    [Fact]
    public void Bounce_draws_balls_and_the_frame_counter_and_Esc_ends_it()
    {
        var (_, shot) = RunDemo("bounce/main.bb", Space);
        Assert.Equal((640, 480), (shot.Width, shot.Height));
        Assert.True(Ink(shot, 10, 10, 60, 12) > 20, "no frame counter");
        Assert.True(Ink(shot, 0, 60, 640, 390) > 1000, "no balls");
    }

    /// <summary>shark: the OBJ shark (grey back, cream belly) dances to its music (muted here) above a floor of coloured
    /// tiles. It moves by MilliSecs, here the <see cref="TestClock"/>; the picture at the tenth present is checked for the shark above the
    /// floor's far edge and for the tiles below it.</summary>
    [Fact]
    [Trait("Category", "Gpu")]
    public void Shark_loads_its_obj_dances_and_Esc_ends_it()
    {
        var source = File.ReadAllLines(Path.Combine(SamplesDir(), "shark", "main.bb"));
        Assert.True(source.Length < 80, $"shark/main.bb has {source.Length} lines");
        var (_, shot) = RunDemo("shark/main.bb", 0, testClock: true, mute: true);
        Assert.Equal((800, 600), (shot.Width, shot.Height));
        static bool Pale(Color p) => Math.Min(p.R, Math.Min(p.G, p.B)) > 90;
        Assert.True(Count(shot, 0, 40, 800, 260, Pale) > 3000, "no shark above the floor");
        static bool Tile(Color p) => Math.Max(p.R, Math.Max(p.G, p.B)) - Math.Min(p.R, Math.Min(p.G, p.B)) > 100;
        Assert.True(Count(shot, 0, 420, 800, 180, Tile) > 100_000, "no coloured floor");
    }

    /// <summary>netgame hosts a game on loopback (a system-chosen port, so no firewall prompt); a runtime driven by the
    /// test joins it as the second machine, since only one compiled program can run per process. The sample must send its
    /// player and positions (Right held moves it) and draw the visitor's square where the visitor said it is. The visitor
    /// places its square far above or below the sample's own one (whose height is random), so neither covers the other.</summary>
    [Fact]
    public void Netgame_hosts_draws_a_visitor_and_Esc_ends_it()
    {
        var source = File.ReadAllLines(Path.Combine(SamplesDir(), "netgame", "main.bb"));
        Assert.True(source.Length < 120, $"netgame/main.bb has {source.Length} lines");
        var dir = Path.Combine(SamplesDir(), "netgame");
        static void Loopback(NetGameOptions o)
        {
            o.BindAddress = System.Net.IPAddress.Loopback;
            o.Port = 0;
            o.SearchTime = TimeSpan.FromMilliseconds(300);
            o.ConnectTimeout = TimeSpan.FromMilliseconds(2000);
        }
        var visitorOptions = new BlitzRunOptions();
        Loopback(visitorOptions.NetGame);
        using var visitor = new BlitzRuntime(new TestHost(), visitorOptions);
        int joined = -1, visitorId = 0, sent = 0, visitorY = 0;
        (int Width, int Height, Color[] Pixels)? shot = null;

        // What the visitor received: the sample's player first, then its positions, moving right. (The sample's end,
        // a host leaving, comes last as 101 and takes the player out of the table, so its name is read at its 100.)
        var player = 0;
        var name = "";
        var xs = new List<int>();
        var ys = new List<int>();
        void Receive()
        {
            while (NetGameCommands.RecvNetMsg(visitor) == 1)
            {
                if (NetGameCommands.NetMsgType(visitor) == 100 && player == 0)
                {
                    player = NetGameCommands.NetMsgFrom(visitor);
                    name = NetGameCommands.NetPlayerName(visitor, player);
                }
                else if (NetGameCommands.NetMsgType(visitor) == 1 && NetGameCommands.NetMsgFrom(visitor) == player)
                {
                    var position = NetGameCommands.NetMsgData(visitor).Split(',');
                    xs.Add(int.Parse(position[0], System.Globalization.CultureInfo.InvariantCulture));
                    ys.Add(int.Parse(position[1], System.Globalization.CultureInfo.InvariantCulture));
                }
            }
        }

        var (host, output) = GraphicsRun.RunWith(File.ReadAllText(Path.Combine(dir, "main.bb")), o =>
        {
            o.WorkingDirectory = dir;
            o.NetGame.Start = NetGameStart.Host;
            Loopback(o.NetGame);
        }, h => h.Script
            .When(() => h.RuntimeForTests is { } r && r.HasState<NetGameState>() && r.State<NetGameState>().Session is not null, x =>
            {
                var port = x.RuntimeForTests!.State<NetGameState>().Session!.Port;
                joined = NetGameCommands.JoinNetGame(visitor, "Bolt net game", $"127.0.0.1:{port}");
                visitorId = joined == 1 ? NetGameCommands.CreateNetPlayer(visitor, "visitor") : 0;
                x.InjectKey(Right, true);
            })
            .When(() => h.Presents >= 20, _ =>
            {
                // The sample's square stays at the height it started at (only Right is held): keep 140 pixels from it.
                Receive();
                visitorY = ys.Count > 0 && ys[^1] < 240 ? 400 : 100;
                sent = visitorId == 0 ? 0 : NetGameCommands.SendNetMsg(visitor, 1, $"300,{visitorY}", visitorId);
            })
            .When(() => h.Presents >= 60, x =>
            {
                shot = x.ReadDisplayForTests();
                x.InjectKey(Right, false);
                x.InjectKey(Esc, true);
                x.InjectKey(Esc, false);
            }));
        Assert.Equal("", output);
        Assert.True(host.EndedByEnd);
        Assert.Equal((1, 1), (joined, sent));

        Receive();
        log.WriteLine($"netgame.bb: {host.Presents} presents; the visitor got {xs.Count} positions, x from {xs.FirstOrDefault()} to {xs.LastOrDefault()}");
        Assert.NotEqual(0, player);
        Assert.StartsWith("Player ", name);
        Assert.True(xs.Count >= 2 && xs[^1] > xs[0], "the sample did not send its square moving right");

        var picture = shot!.Value;
        Assert.Equal((640, 480), (picture.Width, picture.Height));
        Assert.True(ys.Count > 0 && Math.Abs(ys[^1] - visitorY) >= 140, $"the visitor's square at {visitorY} is near the sample's");
        Assert.True(Count(picture, 300, visitorY, 20, 20, p => p == new Color(80, 160, 255)) > 300, $"no visitor's square at 300,{visitorY}");
        Assert.True(picture.Pixels.Count(p => p == new Color(80, 220, 120)) > 300, "no own square");
        Assert.True(Ink(picture, 300, visitorY - 14, 60, 12) > 20, "no visitor's name");
    }

    [Fact]
    public void Sprites_draws_the_scene_in_a_few_batches_and_Esc_ends_it()
    {
        var (host, shot) = RunDemo("sprites/main.bb", Right);
        Assert.Equal((640, 480), (shot.Width, shot.Height));
        Assert.True(shot.Pixels.Count(p => p == new Color(0x1C, 0x2A, 0x44)) > 50_000, "no tiled floor");
        Assert.Contains(shot.Pixels, p => p == new Color(0xF0, 0x80, 0x20));   // a ball
        Assert.Equal(new Color(0x80, 0x90, 0xA8), Pixel(shot, 200, 150 + 3));   // the ship's hull under the mouse
        Assert.InRange(host.MostDrawCallsInAPresent, 1, 40);
    }

    /// <summary>physics3d with no key pressed but J: the ball fires itself after 120 frames, so by frame 220 the wall
    /// has been hit. The picture just before the shot and the one at the end must differ a lot (the ball flew, crates
    /// fell). J is pressed twice, in two frames: the second press must not free the lamp's freed joint again (a runtime
    /// error).</summary>
    [Fact]
    public void Physics3d_fires_the_ball_by_itself_and_Esc_ends_it()
    {
        const int J = 36;
        var dir = Path.Combine(SamplesDir(), "physics3d");
        (int Width, int Height, Color[] Pixels)? before = null, after = null;
        var (host, output) = GraphicsRun.RunWith(File.ReadAllText(Path.Combine(dir, "main.bb")), o => o.WorkingDirectory = dir, h =>
            h.Script
                .When(() => h.Presents >= 110, x => before = x.ReadDisplayForTests())
                .When(() => h.Presents >= 200, x => { x.InjectKey(J, true); x.InjectKey(J, false); })
                .When(() => h.Presents >= 210, x => { x.InjectKey(J, true); x.InjectKey(J, false); })
                .When(() => h.Presents >= 240, x =>
                {
                    after = x.ReadDisplayForTests();
                    x.InjectKey(Esc, true);
                    x.InjectKey(Esc, false);
                }));
        Assert.Equal("", output);
        Assert.True(host.EndedByEnd);
        Assert.InRange(host.Presents, 240, 245);
        Assert.Equal((640, 480), (after!.Value.Width, after.Value.Height));
        Assert.True(Ink(after.Value, 10, 10, 400, 50) > 200, "no status text");
        // The crates are yellow to orange (red high, blue low); the ground is green, the platform blue, the ball red. Where
        // the wall stands (the middle of the picture) a crate pixel that is not one at the end, or the other way round,
        // is a crate that moved: with no physics none would.
        var moved = 0;
        for (var y = 150; y < 380; y++)
            for (var x = 150; x < 490; x++)
                if (IsCrate(Pixel(before!.Value, x, y)) != IsCrate(Pixel(after.Value, x, y))) moved++;
        log.WriteLine($"crate pixels that changed between frame 110 and the end: {moved}");
        Assert.True(moved > 1500, $"the ball did not knock the wall about: {moved} crate pixels changed");
        // The door (brown) hangs on a hinge right of the wall and is kicked open at frame 150: where it stood and where it
        // swung to, door-coloured pixels differ between the two pictures. A door that is not kicked changes none.
        // Measured: 3374 changed door pixels when kicked, 37 when not; the threshold 300 lies well between them.
        var doorMoved = 0;
        for (var y = 0; y < 480; y++)
            for (var x = 0; x < 640; x++)
                if (IsDoor(Pixel(before!.Value, x, y)) != IsDoor(Pixel(after.Value, x, y))) doorMoved++;
        log.WriteLine($"door pixels that changed between frame 110 and the end: {doorMoved}");
        Assert.True(doorMoved > 300, $"the door was not kicked open: {doorMoved} door pixels changed");
    }

    static bool IsCrate(Color p) => p.R > 150 && p.G > 100 && p.B < 110;

    static bool IsDoor(Color p) => p.R is >= 100 and <= 140 && p.G is >= 60 and <= 100 && p.B is >= 20 and <= 60;

    // ----- The IDE's eight tutorials (docs/help/tutorials): each opens its window, draws its scene, and ends by Esc (or, the
    // first, by a key). The picture at the end of the script is saved for looking at as
    // TutorialPictures/<name>.png in the test output folder. They move by frames, not by MilliSecs, and a 3D window
    // may present once more at its start, so the pictures are checked by their colours, not against a baseline.

    (WindowHost Host, (int Width, int Height, Color[] Pixels) Shot) RunTutorial(string name, int key, bool atWaitKey = false,
        string expectedOutput = "")
    {
        var (host, shot) = RunDemo($"tutorials/{name}/main.bb", key, atWaitKey: atWaitKey, expectedOutput: expectedOutput);
        var file = Path.Combine(AppContext.BaseDirectory, "TutorialPictures", name + ".png");
        PictureBaseline.WritePng(file, shot.Pixels, shot.Width, shot.Height);
        log.WriteLine($"picture: {file}");
        Assert.Equal((800, 600), (shot.Width, shot.Height));
        Assert.True(shot.Pixels.Distinct().Count() > 2, $"{name}: the picture is all one colour");
        return (host, shot);
    }

    [Fact]
    public void Tutorial_1_prints_its_lines_and_a_key_ends_it()
    {
        var (_, shot) = RunTutorial("01-first-window", 0, atWaitKey: true, expectedOutput:
            "Hello from Bolt!\nThis is my first window.\n\nCounting to five:\n1\n2\n3\n4\n5\n\n2 + 3 = 5\n\n"
            + "Press any key to close the window.\n");
        var background = new Color(0, 0, 40);
        Assert.True(shot.Pixels.Count(p => p == background) > 400_000, "no dark blue background");
        Assert.Contains(shot.Pixels, p => p == new Color(255, 200, 0));   // the first line, in yellow
        Assert.True(Count(shot, 0, 14, 300, 200, p => p == new Color(255, 255, 255)) > 200, "no white lines");
    }

    [Fact]
    public void Tutorial_2_draws_its_shapes_and_Esc_ends_it()
    {
        var (_, shot) = RunTutorial("02-drawing", 0);
        Assert.Equal(new Color(40, 60, 120), Pixel(shot, 400, 550));   // the band at the bottom
        Assert.Equal(new Color(255, 200, 0), Pixel(shot, 650, 90));    // the yellow circle
        Assert.Equal(new Color(255, 80, 80), Pixel(shot, 400, 200));   // the red line
        Assert.Equal(new Color(255, 255, 255), Pixel(shot, 150, 50));  // the outline of the rectangle
        Assert.Equal(new Color(0, 0, 0), Pixel(shot, 150, 100));       // inside it
        Assert.True(Count(shot, 0, 370, 800, 60, p => p == new Color(80, 220, 120)) > 1000, "no moving green circle");
    }

    [Fact]
    public void Tutorial_3_moves_the_square_with_the_arrows_and_the_circle_with_the_mouse()
    {
        var (_, shot) = RunTutorial("03-input", Right);
        var square = new Color(80, 160, 255);
        Assert.True(shot.Pixels.Count(p => p == square) > 1000, "no square");
        var left = Enumerable.Range(0, 800).First(x => Count(shot, x, 280, 1, 40, p => p == square) > 0);
        Assert.True(left > 380, $"the square's left edge is at {left}: Right did not move it");
        Assert.Equal(new Color(255, 255, 255), Pixel(shot, 200, 150));   // the circle, under the mouse, white
        Assert.True(Ink(shot, 10, 10, 300, 32) > 50, "no text");
    }

    [Fact]
    public void Tutorial_4_draws_the_rover_at_the_mouse_and_the_orb()
    {
        var (_, shot) = RunTutorial("04-images", 0);
        Assert.True(Ink(shot, 200 - 30, 150 - 30, 60, 60) > 200, "no rover at the mouse");
        Assert.True(Ink(shot, 0, 40, 800, 560) > Ink(shot, 200 - 30, 150 - 30, 60, 60) + 100, "no orb");
        Assert.True(Ink(shot, 10, 10, 300, 14) > 50, "no text");
    }

    [Fact]
    public void Tutorial_5_draws_the_textured_cube()
    {
        var (_, shot) = RunTutorial("05-first-3d", 0);
        var sky = new Color(20, 30, 60);
        Assert.Equal(sky, Pixel(shot, 20, 580));
        Assert.NotEqual(sky, Pixel(shot, 400, 300));   // the cube, in the middle
        Assert.True(Count(shot, 250, 150, 300, 300, p => p != sky) > 15_000, "no cube");
    }

    [Fact]
    public void Tutorial_6_draws_the_floor_the_cube_and_the_ball()
    {
        var (_, shot) = RunTutorial("06-shadows", 0);
        var sky = new Color(20, 30, 60);
        Assert.Equal(sky, Pixel(shot, 400, 20));                  // above the horizon
        Assert.NotEqual(sky, Pixel(shot, 400, 590));              // the floor
        Assert.True(shot.Pixels.Count(p => p.R > 150 && p.G > 120 && p.B < 90) > 300, "no yellow ball");
    }

    [Fact]
    public void Tutorial_7_draws_the_basket_the_star_and_the_score()
    {
        // The basket follows the mouse, which the harness puts in the window: where it is depends on that, not on keys.
        var (_, shot) = RunTutorial("07-your-game-as-an-app", Right);
        var basket = new Color(160, 100, 50);
        Assert.Equal(80 * 20, shot.Pixels.Count(p => p == basket));
        Assert.Equal(80 * 20, Count(shot, 0, 570, 800, 20, p => p == basket));    // on the bottom row
        Assert.True(shot.Pixels.Count(p => p == new Color(250, 220, 60)) > 200, "no falling star");
        Assert.True(Count(shot, 0, 0, 300, 30, p => p == new Color(255, 255, 255)) > 50, "no score line");
    }

    /// <summary>The menu in the tutorial's own theme (media/meadow/theme.txt): the meadow green around it, the panel's
    /// picture (its dark green frame), the green Play button and the brick-red Quit button. In the dark theme none of
    /// these colours is drawn, so a theme that failed to load or apply fails here.</summary>
    [Fact]
    public void Tutorial_8_draws_the_menu_in_its_own_theme()
    {
        var (_, shot) = RunTutorial("08-your-own-theme", 0);
        Assert.Equal(new Color(120, 170, 110), Pixel(shot, 20, 20));                                   // the meadow
        Assert.True(shot.Pixels.Count(p => p == new Color(47, 93, 58)) > 1000, "no green frame: the panel's picture");
        Assert.True(shot.Pixels.Count(p => p == new Color(62, 138, 79)) > 5000, "no green Play button");
        Assert.True(shot.Pixels.Count(p => p == new Color(181, 82, 59)) > 5000, "no brick-red Quit button");
    }

    static int Count((int Width, int Height, Color[] Pixels) shot, int x, int y, int width, int height, Func<Color, bool> match)
    {
        var count = 0;
        for (var py = Math.Max(0, y); py < Math.Min(shot.Height, y + height); py++)
            for (var px = Math.Max(0, x); px < Math.Min(shot.Width, x + width); px++)
                if (match(Pixel(shot, px, py)))
                    count++;
        return count;
    }

    static Color Pixel((int Width, int Height, Color[] Pixels) shot, int x, int y) => shot.Pixels[y * shot.Width + x];

    static int Ink((int Width, int Height, Color[] Pixels) shot, int x, int y, int width, int height)
    {
        var count = 0;
        for (var py = y; py < y + height; py++)
            for (var px = x; px < x + width; px++)
                if (Pixel(shot, px, py) is { R: > 0 } or { G: > 0 } or { B: > 0 })
                    count++;
        return count;
    }

    /// <summary>physics2d.bb with no key pressed: the ball throws itself after 120 frames, so by frame 240 it has hit the
    /// wall of crates. The picture just before the throw and the one at the end must differ a lot (crates fell).</summary>
    [Fact]
    public void Physics2d_throws_the_ball_by_itself_and_Esc_ends_it()
    {
        var dir = Path.Combine(SamplesDir(), "physics2d");
        (int Width, int Height, Color[] Pixels)? before = null, after = null;
        var (host, output) = GraphicsRun.RunWith(File.ReadAllText(Path.Combine(dir, "main.bb")), o => o.WorkingDirectory = dir, h =>
            h.Script
                .When(() => h.Presents >= 110, x => before = x.ReadDisplayForTests())
                .When(() => h.Presents >= 240, x =>
                {
                    after = x.ReadDisplayForTests();
                    x.InjectKey(Esc, true);
                    x.InjectKey(Esc, false);
                }));
        Assert.Equal("", output);
        Assert.True(host.EndedByEnd);
        Assert.InRange(host.Presents, 240, 245);
        Assert.Equal((640, 480), (after!.Value.Width, after.Value.Height));
        Assert.True(Ink(after.Value, 10, 10, 400, 50) > 200, "no status text");
        // The crates are orange (red high, blue low); the ground and walls are grey, the see-saw brown, the ball red.
        // Where the wall of crates stands (the right of the picture) a crate pixel that is not one at the end, or the
        // other way round, is a crate that moved: with no physics none would.
        var moved = 0;
        for (var y = 250; y < 440; y++)
            for (var x = 400; x < 638; x++)
                if (IsCrate(Pixel(before!.Value, x, y)) != IsCrate(Pixel(after.Value, x, y))) moved++;
        log.WriteLine($"crate pixels that changed between frame 110 and the end: {moved}");
        Assert.True(moved > 1500, $"the ball did not knock the wall about: {moved} crate pixels changed");
    }
}
