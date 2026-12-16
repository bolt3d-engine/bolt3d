using System.Runtime.CompilerServices;
using Bolt.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The sound effects example (samples/blitz/soundfx) in its autotest mode, muted: it goes through a few rooms
/// and filter settings by itself, prints each, and ends.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class SoundFxTests
{
    static string Here([CallerFilePath] string thisFile = "") => RepositoryFolders.SourceFolder(thisFile);

    [Fact]
    public void The_sample_goes_through_its_rooms_and_filters()
    {
        var folder = Path.GetFullPath(Path.Combine(Here(), "..", "..", "samples", "blitz", "soundfx"));
        var (host, output) = GraphicsRun.RunFile(Path.Combine(folder, "main.bb"),
            o =>
            {
                o.WorkingDirectory = folder;
                o.CommandLine = "autotest";
                o.Mute = true;
            },
            null);

        Assert.True(host.EndedByEnd, "the sample did not end by End");
        Assert.Contains("room none  mix 100  muffle 0  thin 0  dry 0", output);
        Assert.Contains("room cave  mix 100  muffle 0  thin 0  dry 0", output);
        Assert.Contains("room underwater  mix 100  muffle 90  thin 0  dry 0", output);
        Assert.Contains("room underwater  mix 50  muffle 90  thin 50  dry 1", output);
    }
}
