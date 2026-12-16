using System.Diagnostics;
using System.Runtime.CompilerServices;
using Bolt.Audio;
using Xunit.Abstractions;
using Bolt.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The game Nimbus Roll (samples/blitz/games/nimbus-roll/main.bb) in its self-test mode, muted: <c>-- autotest</c> goes
/// through every screen by itself (logo, engine splash, loading, title, main menu, level select, settings, controls,
/// credits), plays levels with the autopilot (each level file carries the route it rolls along), shows the level
/// complete screen, the ending and the game over screen, prints one line per level and ends by End. The test checks
/// that it ran to its end without a runtime error, that nothing reached the debug log, and that every level did what
/// was asked of it. The self-test does not read or write the player's saved settings and progress.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class NimbusRollTests(ITestOutputHelper log)
{
    const int Levels = 10;

    static string Here([CallerFilePath] string thisFile = "") => RepositoryFolders.SourceFolder(thisFile);

    static string GameFolder() => Path.GetFullPath(Path.Combine(Here(), "..", "..", "samples", "blitz", "games", "nimbus-roll"));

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

    /// <summary>Every screen, and each of the ten levels built and played for three seconds.</summary>
    [Fact]
    public void Every_screen_shows_and_every_level_opens()
    {
        var output = Run("autotest brief fast");
        for (var n = 1; n <= Levels; n++)
            Assert.Contains($"level {n} opened: ", output);
        Assert.Contains($"autotest done: {Levels} of {Levels} levels opened", output);
    }

    /// <summary>The whole game: the autopilot finishes every level, from the first to the tenth, then the ending runs.
    /// Several minutes of simulated play, so it runs only with BOLT_LONG_TESTS=1.</summary>
    [LongFact]
    public void The_autopilot_finishes_all_ten_levels()
    {
        var output = Run("autotest fast");
        for (var n = 1; n <= Levels; n++)
            Assert.Contains($"level {n} finished: ", output);
        Assert.Contains($"autotest done: {Levels} of {Levels} levels finished", output);
    }
}

/// <summary>A fact that takes minutes: it runs only when BOLT_LONG_TESTS=1, reported as skipped otherwise.</summary>
public sealed class LongFactAttribute : FactAttribute
{
    public LongFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("BOLT_LONG_TESTS") != "1")
            Skip = "plays the whole game for minutes: set BOLT_LONG_TESTS=1 to run";
    }
}
