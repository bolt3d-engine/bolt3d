using System.Diagnostics;
using System.Runtime.CompilerServices;
using Bolt.Audio;
using Xunit.Abstractions;
using Bolt.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Emberwall (samples/blitz/games/emberwall/main.bb), the tower-defence game, playing by itself: run as
/// <c>bolt run main.bb --mute -- autotest quick</c> runs it, in a temporary copy of its folder (the game writes
/// save.dat and its preferences, .prefs, beside itself, and a player's own must not be touched). <c>autotest</c> drives
/// every screen the way a player would (intro, author, loading, title, menu, settings, credits, a new campaign, the
/// shop, a battle with the pause menu, the level-won screen) and plays with the mage aiming by itself, unharmed;
/// <c>quick</c> goes from level 1 straight to level 10, the Witch King, then the ending and back to the menu, where the
/// game ends by End. Its debug log says how each level went: both levels must be started and won, and nothing else may
/// be logged.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class EmberwallTests(ITestOutputHelper log)
{
    static string Here([CallerFilePath] string thisFile = "") => RepositoryFolders.SourceFolder(thisFile);

    static string GameFolder() => Path.GetFullPath(Path.Combine(Here(), "..", "..", "samples", "blitz", "games", "emberwall"));

    static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from))
            if (Path.GetFileName(file) is not ("save.dat" or ".prefs" or "settings.cfg"))
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        foreach (var folder in Directory.EnumerateDirectories(from))
            if (Path.GetFileName(folder) != "shots")
                CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
    }

    [Fact]
    public void The_game_plays_its_first_and_last_level_and_the_ending_by_itself()
    {
        Assert.True(Environment.GetEnvironmentVariable("BOLT_AUDIO_TESTS") == "1" || !AudioDevice.Default.IsAvailable,
            "the game would be heard: the tests' sound device is not the silent one");
        var copy = Path.Combine(Path.GetTempPath(), "bolt-emberwall-" + Guid.NewGuid().ToString("N"));
        CopyFolder(GameFolder(), copy);
        var debugLog = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        var watch = Stopwatch.StartNew();
        WindowHost host;
        GraphicsRun.OnGpu(() => Console.SetError(debugLog));
        try
        {
            (host, _) = GraphicsRun.RunFile(Path.Combine(copy, "main.bb"),
                o =>
                {
                    o.WorkingDirectory = copy;
                    o.CommandLine = "autotest quick";
                    o.Mute = true;
                },
                null);
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
            try { Directory.Delete(copy, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        var lines = debugLog.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        log.WriteLine($"main.bb -- autotest quick: {watch.ElapsedMilliseconds} ms");
        foreach (var line in lines) log.WriteLine(line);
        Assert.True(host.EndedByEnd, "the game did not end by End");
        Assert.Collection(lines,
            l => Assert.StartsWith("LEVEL 1 START ", l),
            l => Assert.StartsWith("LEVEL WON ", l),
            l => Assert.StartsWith("LEVEL 10 START ", l),
            l => Assert.StartsWith("LEVEL WON ", l),
            l => Assert.StartsWith("AUTOTEST DONE ", l));
    }
}
