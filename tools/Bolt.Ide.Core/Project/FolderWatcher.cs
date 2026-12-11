namespace Bolt.Ide.Core;

/// <summary>Watches a folder and everything in it for files and folders that come, go or change name. A burst of changes
/// gives one <see cref="Changed"/>, on a worker thread, <c>delay</c> after the first of them.</summary>
public sealed class FolderWatcher : IDisposable
{
    readonly TimeSpan delay;
    readonly Timer timer;
    readonly FileSystemWatcher? watcher;
    int waiting;
    volatile bool disposed;

    public FolderWatcher(string folder, TimeSpan delay)
    {
        this.delay = delay;
        timer = new Timer(_ => Fire());
        try
        {
            watcher = new FileSystemWatcher(folder)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName,
            };
            watcher.Created += (_, _) => Notice();
            watcher.Deleted += (_, _) => Notice();
            watcher.Renamed += (_, _) => Notice();
            watcher.Error += (_, _) => Notice();    // events were lost: what is there must be read again
            watcher.EnableRaisingEvents = true;
        }
        catch (Exception e) when (ProjectFolder.IsFileError(e))
        {
            // The folder is gone, or the system has no watches left. The pane still reads it when the window is activated.
            watcher?.Dispose();
            watcher = null;
        }
    }

    public event Action? Changed;

    void Notice()
    {
        // Measured from the first change, not the last: a program that writes files without a pause is still shown.
        if (Interlocked.Exchange(ref waiting, 1) != 0)
            return;
        try { timer.Change(delay, Timeout.InfiniteTimeSpan); }
        catch (ObjectDisposedException) { }
    }

    void Fire()
    {
        Volatile.Write(ref waiting, 0);
        if (!disposed)
            Changed?.Invoke();
    }

    public void Dispose()
    {
        disposed = true;
        watcher?.Dispose();
        timer.Dispose();
    }
}
