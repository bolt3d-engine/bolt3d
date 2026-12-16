using System.Diagnostics;
using System.Runtime.CompilerServices;
using Bolt.Audio;
using Xunit.Abstractions;
using Bolt.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Dustline (samples/blitz/games/dustline/main.bb), the colony-economy game: its self-test, its bots (<c>-- autotest</c>:
/// a careful, a greedy and an idle player run headless through the same build and take functions a person uses), every
/// screen shown once (<c>autotest quick</c>), and the real menus driven by keys. Each run is in a temporary copy of the
/// game's folder (the game writes screenshots and its preferences, <c>.prefs</c>, beside itself).</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class DustlineTests(ITestOutputHelper log)
{
    const int Esc = 1, Enter = 28, Up = 200, Down = 208;

    static string Here([CallerFilePath] string thisFile = "") => RepositoryFolders.SourceFolder(thisFile);

    static string GameFolder() => Path.GetFullPath(Path.Combine(Here(), "..", "..", "samples", "blitz", "games", "dustline"));

    static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from))
            if (Path.GetFileName(file) != ".prefs")
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        foreach (var folder in Directory.EnumerateDirectories(from))
            if (Path.GetFileName(folder) != "shots")
                CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
    }

    string Run(string words, Action<WindowHost>? script = null)
    {
        Assert.True(Environment.GetEnvironmentVariable("BOLT_AUDIO_TESTS") == "1" || !AudioDevice.Default.IsAvailable,
            "the game would be heard: the tests' sound device is not the silent one");
        var copy = Path.Combine(Path.GetTempPath(), "bolt-dustline-" + Guid.NewGuid().ToString("N"));
        CopyFolder(GameFolder(), copy);
        var debugLog = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        var watch = Stopwatch.StartNew();
        WindowHost host;
        string output;
        GraphicsRun.OnGpu(() => Console.SetError(debugLog));
        try
        {
            (host, output) = GraphicsRun.RunFile(Path.Combine(copy, "main.bb"),
                o =>
                {
                    o.WorkingDirectory = copy;
                    o.CommandLine = words;
                    o.Mute = true;
                },
                script);
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
            try { Directory.Delete(copy, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        log.WriteLine($"main.bb -- {words}: {watch.ElapsedMilliseconds} ms");
        log.WriteLine(output);
        Assert.Equal("", debugLog.ToString());
        Assert.True(host.EndedByEnd, "the game did not end by End; it printed:\n" + output);
        return output;
    }

    [Fact]
    public void Selftest_passes()
    {
        var output = Run("selftest");
        Assert.Contains("selftest: ", output);
        Assert.Contains(", 0 failed", output);
    }

    /// <summary>The menu, settings, credits, pause, win and lose screens drawn once, and two days of the careful bot.</summary>
    [Fact]
    public void Every_screen_shows()
    {
        var output = Run("autotest quick");
        Assert.Contains("bot careful seed 1: stopped day 3", output);
        Assert.Contains("autotest done", output);
    }

    /// <summary>The balance: a careful player wins between day 20 and 28 on every map, one who takes every colonist
    /// with no plan ends in debt, and one who does nothing runs out of days.</summary>
    [Fact]
    public void Balance()
    {
        var output = Run("autotest");
        for (var seed = 1; seed <= 5; seed++)
        {
            var line = output.Split('\n').Single(l => l.StartsWith($"bot careful seed {seed}: "));
            Assert.Contains(": won day ", line);
            var day = int.Parse(line[(line.LastIndexOf(' ') + 1)..]);
            Assert.InRange(day, 20, 28);
        }
        for (var seed = 1; seed <= 3; seed++)
            Assert.Contains($"bot greedy seed {seed}: lost day ", output.Split('\n').Single(l => l.StartsWith($"bot greedy seed {seed}: ")));
        foreach (var l in output.Split('\n').Where(l => l.StartsWith("bot greedy")))
            Assert.EndsWith(": Two paydays in debt", l);
        Assert.Contains("bot idle seed 1: lost day 30: Day 30 passed", output);
        Assert.Contains("autotest done", output);
    }

    /// <summary>The real game, steered by keys only: menu, New game, the rocket panel, play for a few seconds, Esc for the
    /// pause menu, Quit to menu, Quit. The game prints each change of screen (and what the rocket panel took) when given
    /// the word <c>trace</c>; each key is pressed a few frames after its line appears. The menus are Bolt's GUI, where each
    /// menu opens with its first button focused: Enter alone takes it, Down goes to the next, Up wraps to the last.</summary>
    [Fact]
    public void The_menus_work_by_keyboard()
    {
        var mark = 0;
        var output = Run("seed 1 trace", host =>
        {
            int Count(string text) => (host.Transcript?.ToString() ?? "").Split((char)10).Count(l => l == text);
            // Waits for the game to print a line (the count-th time), then presses the keys one frame-gap apart: a menu
            // reads one key a frame, however many were pressed.
            void Step(string line, int count, int frames, params int[] keys)
            {
                host.Script!.When(() => Count(line) >= count, x => mark = x.Presents);
                foreach (var key in keys)
                {
                    host.Script!.When(() => host.Presents >= mark + frames, h =>
                    {
                        h.InjectKey(key, true);
                        h.InjectKey(key, false);
                        mark = h.Presents;
                    });
                    frames = 5;
                }
            }
            // a stuck run must fail, not hang: the window is closed after 40 seconds
            _ = Task.Delay(TimeSpan.FromSeconds(40)).ContinueWith(_ => host.InjectClose());
            Step("state 1", 1, 5, Enter);                                  // main menu: New game, the first
            Step("state 4", 1, 5, Enter);                                  // play: the rocket panel, take them
            Step("took 4", 1, 240, Esc);                                   // four seconds of play, then pause
            Step("state 5", 1, 5, Down, Down, Enter);                      // pause menu: Quit to menu, the third
            Step("state 1", 2, 5, Up, Enter);                              // main menu: Quit, the last
        });
        Assert.Equal(["state 1", "state 4", "took 4", "state 5", "state 1"],
            output.Split('\n', StringSplitOptions.RemoveEmptyEntries));
    }
}
