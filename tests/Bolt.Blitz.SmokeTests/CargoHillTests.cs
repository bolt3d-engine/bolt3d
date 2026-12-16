using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Bolt.Audio;
using Xunit.Abstractions;
using Bolt.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The 2D game Cargo Hill (samples/blitz/games/cargo-hill/main.bb) in its self-test mode, muted: <c>-- autotest</c> shows
/// every screen by itself (logo, author, loading, main menu, level select, garage, settings, credits, pause), then a
/// bot drives the cart through all eight levels with the real 2D physics (wheels pinned to swing arms, spring
/// suspension, loose cargo), shows the level complete or failed screen after each, the ending, and finally measures the
/// garage's upgrades on a test track. It prints one line per level and per upgrade step and ends by End. The test
/// checks that it ran to its end with no runtime error and nothing in the debug log, that every level was delivered,
/// and that each upgrade really changes the cart. The self-test never reads or writes the player's settings and
/// progress files.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class CargoHillTests(ITestOutputHelper log)
{
    const int Levels = 8;

    static string Here([CallerFilePath] string thisFile = "") => RepositoryFolders.SourceFolder(thisFile);

    static string GameFolder() => Path.GetFullPath(Path.Combine(Here(), "..", "..", "samples", "blitz", "games", "cargo-hill"));

    string Run(string words)
    {
        Assert.True(Environment.GetEnvironmentVariable("BOLT_AUDIO_TESTS") == "1" || !AudioDevice.Default.IsAvailable,
            "the game would be heard: the tests' sound device is not the silent one");
        var debugLog = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        var watch = Stopwatch.StartNew();
        WindowHost host;
        string output;
        GraphicsRun.OnGpu(() => Console.SetError(debugLog));
        try
        {
            (host, output) = GraphicsRun.RunFile(Path.Combine(GameFolder(), "main.bb"),
                o =>
                {
                    o.WorkingDirectory = GameFolder();
                    o.CommandLine = words;
                    o.Mute = true;
                },
                null);
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        log.WriteLine($"main.bb -- {words}: {watch.ElapsedMilliseconds} ms");
        log.WriteLine(output);
        Assert.Equal("", debugLog.ToString());
        Assert.True(host.EndedByEnd, "the game did not end by End");
        return output;
    }

    /// <summary>Every screen, and each of the eight levels built and driven for four seconds.</summary>
    [Fact]
    public void Every_screen_shows_and_every_level_opens()
    {
        var output = Run("autotest quick");
        for (var n = 1; n <= Levels; n++)
            Assert.Contains($"level {n} opened: ", output);
        Assert.Contains($"autotest done: {Levels} of {Levels} delivered", output);
    }

    /// <summary>The whole game: the bot delivers every level, then the upgrade bench shows that each upgrade changes the
    /// physics: the engine gives a higher top speed and a quicker drag strip, the wheels' grip climbs further up a
    /// steepening hill, and the suspension's damping makes the cart spring back up less after a drop.</summary>
    [Fact]
    public void The_bot_delivers_all_eight_levels_and_each_upgrade_changes_the_cart()
    {
        var output = Run("autotest");
        for (var n = 1; n <= Levels; n++)
            Assert.Matches($@"level {n} delivered: cargo [1-9]/\d", output);
        Assert.Contains($"autotest done: {Levels} of {Levels} delivered", output);

        var engine = Bench(output, "engine");
        var wheels = Bench(output, "wheels");
        var springs = Bench(output, "suspension");
        for (var u = 1; u <= 3; u++)
        {
            Assert.True(engine[u].Speed > engine[u - 1].Speed + 20, $"engine {u} is no faster than engine {u - 1}");
            Assert.True(engine[u].Drag < engine[u - 1].Drag, $"engine {u} does not cover the drag strip sooner");
            Assert.True(wheels[u].Climb >= wheels[u - 1].Climb, $"wheels {u} climb less far than wheels {u - 1}");
        }
        Assert.True(wheels[3].Climb > wheels[0].Climb + 100, "the best wheels climb hardly further than the first ones");
        Assert.True(springs[3].Rebound < springs[0].Rebound * 0.75, "the best suspension springs back as hard as the first one");
    }

    sealed record Step(double Drag, int Speed, int Climb, int Rebound);

    static Step[] Bench(string output, string kind)
    {
        var steps = new Step[4];
        for (var u = 0; u <= 3; u++)
        {
            var m = Regex.Match(output,
                $@"upgrade {kind} {u}: drag (\d+):(\d+\.\d), speed (-?\d+), climbs (\d+) px of 1200, drop: glass jolt \d+, rebound (\d+)");
            Assert.True(m.Success, $"no bench line for {kind} {u}");
            var drag = int.Parse(m.Groups[1].Value) * 60 + double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            steps[u] = new Step(drag, int.Parse(m.Groups[3].Value), int.Parse(m.Groups[4].Value), int.Parse(m.Groups[5].Value));
        }
        return steps;
    }
}
