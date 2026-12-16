using System.Diagnostics;
using System.Runtime.CompilerServices;
using Bolt.Audio;
using Xunit.Abstractions;
using Bolt.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The demo game TENSILE (samples/blitz/games/tensile/main.bb), run as <c>bolt run main.bb --mute -- autotest</c> runs it:
/// in its own folder, in debug mode, without sound and without touching the save file. In autotest mode the game shows
/// its intro screens briefly, opens the main menu, then plays all three chambers by its autopilot, through the same
/// input the player uses and with the real physics, sees the ending and the credits, and ends by End. A chamber the
/// autopilot cannot finish (a step that times out, a fall into a pit) stops the program with a runtime error naming the
/// chamber and the step, which fails the test. It takes about two minutes.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class TensileTests(ITestOutputHelper log)
{
    static string Here([CallerFilePath] string thisFile = "") => RepositoryFolders.SourceFolder(thisFile);

    static string GameFolder() => Path.GetFullPath(Path.Combine(Here(), "..", "..", "samples", "blitz", "games", "tensile"));

    [Fact]
    public void The_demo_boots_and_its_autopilot_finishes_all_three_chambers()
    {
        Assert.True(Environment.GetEnvironmentVariable("BOLT_AUDIO_TESTS") == "1" || !AudioDevice.Default.IsAvailable,
            "the game would be heard: the tests' sound device is not the silent one");
        var debugLog = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        var watch = Stopwatch.StartNew();
        WindowHost host;
        GraphicsRun.OnGpu(() => Console.SetError(debugLog));
        try
        {
            (host, _) = GraphicsRun.RunFile(Path.Combine(GameFolder(), "main.bb"),
                o =>
                {
                    o.WorkingDirectory = GameFolder();
                    o.CommandLine = "autotest";
                    o.Mute = true;
                },
                null);
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
            log.WriteLine($"tensile autotest: {watch.ElapsedMilliseconds} ms");
            log.WriteLine(debugLog.ToString());
        }
        var text = debugLog.ToString();
        Assert.DoesNotContain("FAILED", text);
        foreach (var chamber in new[] { 1, 2, 3 })
            Assert.Contains($"autopilot: chamber {chamber},", text);
        Assert.Contains("autotest: all chambers finished", text);
        Assert.True(host.EndedByEnd, "the game did not end by End");
    }
}
