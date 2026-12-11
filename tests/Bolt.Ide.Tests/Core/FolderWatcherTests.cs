using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

public class FolderWatcherTests
{
    [Fact]
    public async Task ABurstOfChanges_InAnyFolder_GivesOneEvent()
    {
        using var t = new TempFolder();
        t.Folder("media");
        using var watcher = new FolderWatcher(t.Root, TimeSpan.FromMilliseconds(500));
        var count = 0;
        var seen = new SemaphoreSlim(0);
        // macOS may still report what was made just before the watch began: let that pass first.
        await Task.Delay(1000);
        watcher.Changed += () => { Interlocked.Increment(ref count); seen.Release(); };

        for (var i = 0; i < 20; i++)
            t.File($"media/{i}.png");

        Assert.True(await seen.WaitAsync(TimeSpan.FromSeconds(20)));
        Assert.InRange(count, 1, 2);    // two when the system delivers the burst in two parts
    }

    [Fact]
    public void AFolderThatIsGone_IsNoError()
    {
        using var t = new TempFolder();
        using var watcher = new FolderWatcher(t.P("gone"), TimeSpan.Zero);
    }
}
