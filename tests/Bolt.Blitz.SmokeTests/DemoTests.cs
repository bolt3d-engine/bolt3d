using System.Diagnostics;
using System.Runtime.CompilerServices;
using Bolt.SmokeTests;
using Xunit.Abstractions;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The demo programs in samples/blitz, run as `bolt run` runs them (in their own folder, in debug mode), with a
/// script that moves the mouse, holds a key, and presses Esc a few frames later. None may write to the debug log (the
/// engine warns there once when a command has no effect).</summary>
[Collection(WindowCollection.Name)]
public sealed class DemoTests(ITestOutputHelper log)
{
    const int Esc = 1, Space = 57, Right = 205, Key2 = 3;

    static string SamplesDir([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "samples", "blitz"));

    static string BaselinesDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "DemoBaselines");

    /// <summary>MilliSecs for the effect samples, in place of the host's clock: 16 ms for every frame presented so far.
    /// A sample moves by MilliSecs, so the frame it draws just before the tenth present is the same picture whether or
    /// not Graphics3D presented once more at the start (it does when the window takes long to open: the present rule of
    /// a pump point). RenderWorld's own clock (the wobble's) still follows the host; the test does not show the wobble.</summary>
    public static class TestClock
    {
        [BlitzCommand] public static int MilliSecs(BlitzRuntime runtime) => ((WindowHost)runtime.Host).Presents * 16;
    }

    (WindowHost Host, (int Width, int Height, Color[] Pixels) Shot) RunDemo(string file, int key, bool testClock = false)
    {
        var dir = SamplesDir();
        (int Width, int Height, Color[] Pixels)? shot = null;
        var watch = Stopwatch.StartNew();
        var debugLog = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(debugLog));
        WindowHost host;
        string output;
        try
        {
            (host, output) = GraphicsRun.RunWith(File.ReadAllText(Path.Combine(dir, file)), o =>
            {
                o.WorkingDirectory = dir;
                if (testClock)
                    o.Commands.Add(typeof(TestClock));
            }, h =>
            {
                h.CountDrawCalls = true;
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
        Assert.Equal("", output);
        Assert.Equal("", debugLog.ToString());
        Assert.True(host.EndedByEnd);
        Assert.Null(host.OpenWindowForTests);
        return (host, shot!.Value);
    }

    /// <summary>The Milestone 5 samples, one idea each. Every one moves by MilliSecs, here the <see cref="TestClock"/>, so
    /// the picture at the tenth present is the same every run: compared with our own recorded picture
    /// <c>DemoBaselines/&lt;sample&gt;.png</c> by
    /// <see cref="PictureBaseline"/> (<c>BOLT_RECORD_BASELINES=1</c> records them again; look at every picture first).
    /// The key held: none for most; effects.bb is given "2", which switches it from the glow to the blur.</summary>
    public static TheoryData<string, int> EffectSamples() => new()
    {
        { "monitor", 0 }, { "mirror", 0 }, { "lake", 0 }, { "bumps", 0 }, { "shadows", 0 }, { "effects", Key2 },
    };

    [Theory]
    [Trait("Category", "Gpu")]
    [MemberData(nameof(EffectSamples))]
    public void Effect_sample_draws_its_scene_as_recorded_and_Esc_ends_it(string name, int key)
    {
        var source = File.ReadAllLines(Path.Combine(SamplesDir(), name + ".bb"));
        Assert.True(source.Length < 80, $"{name}.bb has {source.Length} lines");
        Assert.Contains("Graphics3D 800,600,0,2", source.Select(l => l.Trim()));
        Assert.Contains(source, l => l.Contains("MilliSecs()"));
        var (_, shot) = RunDemo(name + ".bb", key, testClock: true);
        Assert.Equal((800, 600), (shot.Width, shot.Height));
        PictureBaseline.Check(name, shot.Pixels, shot.Width, shot.Height,
            BaselinesDir(), Path.Combine(AppContext.BaseDirectory, "BaselineFailures"),
            Environment.GetEnvironmentVariable(PictureBaseline.RecordVariable) == "1", sourceBaselines: null, PictureBaseline.PlatformVariant);
    }

    [Fact]
    public void Bounce_draws_balls_and_the_frame_counter_and_Esc_ends_it()
    {
        var (_, shot) = RunDemo("bounce.bb", Space);
        Assert.Equal((640, 480), (shot.Width, shot.Height));
        Assert.True(Ink(shot, 10, 10, 60, 12) > 20, "no frame counter");
        Assert.True(Ink(shot, 0, 60, 640, 390) > 1000, "no balls");
    }

    [Fact]
    public void Sprites_draws_the_scene_in_a_few_batches_and_Esc_ends_it()
    {
        var (host, shot) = RunDemo("sprites.bb", Right);
        Assert.Equal((640, 480), (shot.Width, shot.Height));
        Assert.True(shot.Pixels.Count(p => p == new Color(0x1C, 0x2A, 0x44)) > 50_000, "no tiled floor");
        Assert.Contains(shot.Pixels, p => p == new Color(0xF0, 0x80, 0x20));   // a ball
        Assert.Equal(new Color(0x80, 0x90, 0xA8), Pixel(shot, 200, 150 + 3));   // the ship's hull under the mouse
        Assert.InRange(host.MostDrawCallsInAPresent, 1, 40);
    }

    /// <summary>physics3d.bb with no key pressed but J: the ball fires itself after 120 frames, so by frame 220 the wall
    /// has been hit. The picture just before the shot and the one at the end must differ a lot (the ball flew, crates
    /// fell). J is pressed twice, in two frames: the second press must not free the lamp's freed joint again (a runtime
    /// error).</summary>
    [Fact]
    public void Physics3d_fires_the_ball_by_itself_and_Esc_ends_it()
    {
        const int J = 36;
        var dir = SamplesDir();
        (int Width, int Height, Color[] Pixels)? before = null, after = null;
        var (host, output) = GraphicsRun.RunWith(File.ReadAllText(Path.Combine(dir, "physics3d.bb")), o => o.WorkingDirectory = dir, h =>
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
        var dir = SamplesDir();
        (int Width, int Height, Color[] Pixels)? before = null, after = null;
        var (host, output) = GraphicsRun.RunWith(File.ReadAllText(Path.Combine(dir, "physics2d.bb")), o => o.WorkingDirectory = dir, h =>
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
