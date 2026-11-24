using System.Diagnostics;
using System.Runtime.CompilerServices;
using Xunit.Abstractions;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The demo programs in samples/blitz, run as `bolt run` runs them (in their own folder), with a script that
/// moves the mouse, holds a key, and presses Esc a few frames later.</summary>
[Collection(WindowCollection.Name)]
public sealed class DemoTests(ITestOutputHelper log)
{
    const int Esc = 1, Space = 57, Right = 205;

    static string SamplesDir([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "samples", "blitz"));

    (WindowHost Host, (int Width, int Height, Color[] Pixels) Shot) RunDemo(string file, int key)
    {
        var dir = SamplesDir();
        (int Width, int Height, Color[] Pixels)? shot = null;
        var watch = Stopwatch.StartNew();
        var (host, output) = GraphicsRun.RunWith(File.ReadAllText(Path.Combine(dir, file)), o => o.WorkingDirectory = dir, h =>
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
        log.WriteLine($"{file}: {watch.ElapsedMilliseconds} ms, {host.Presents} presents, at most {host.MostDrawCallsInAPresent} draw calls a frame");
        Assert.Equal("", output);
        Assert.True(host.EndedByEnd);
        Assert.Null(host.OpenWindowForTests);
        return (host, shot!.Value);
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
}
