namespace Bolt.SideBySide;

/// <summary>A time limit on one run in this process, from its making to its <see cref="Dispose"/>: when the limit passes
/// first, <c>expired</c> is called, once, from a timer thread. It is not called after <see cref="Dispose"/>.</summary>
sealed class RunLimit : IDisposable
{
    readonly object gate = new();
    readonly Timer timer;
    readonly Action expired;
    bool disposed;

    public RunLimit(TimeSpan limit, Action expired)
    {
        this.expired = expired;
        timer = new Timer(_ => Tick(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        timer.Change(limit, Timeout.InfiniteTimeSpan);
    }

    void Tick()
    {
        lock (gate)
            if (!disposed)
                expired();
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            timer.Dispose();
        }
    }
}
