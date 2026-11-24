using System.Diagnostics;

namespace Bolt.Blitz;

/// <summary>A monotonic clock of fixed ticks, independent of the monitor: Flip and VWait wait for its next tick.</summary>
internal sealed class PaceClock(int hertz)
{
    readonly long start = Stopwatch.GetTimestamp();
    readonly double period = 1.0 / Math.Max(1, hertz);

    /// <summary>The seconds of the next tick strictly after <paramref name="now"/>.</summary>
    internal double NextTick(double now) => (Math.Floor(now / period) + 1) * period;

    /// <summary>Waits (sleeping, see <see cref="Timing"/>) until the next tick.</summary>
    internal void WaitForNextTick()
    {
        var now = (Stopwatch.GetTimestamp() - start) / (double)Stopwatch.Frequency;
        Timing.WaitUntil(start + (long)(NextTick(now) * Stopwatch.Frequency));
    }
}
