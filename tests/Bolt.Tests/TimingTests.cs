using System.Diagnostics;

namespace Bolt.Tests;

/// <summary>A fact about waiting on the high-resolution timer: skipped, with the reason, where the system has none
/// (before Windows 10 1803, or not Windows); the Thread.Sleep fallback has its own test.</summary>
public sealed class HighResolutionTimerFactAttribute : FactAttribute
{
    public HighResolutionTimerFactAttribute()
    {
        if (!Timing.HasHighResolutionTimer)
            Skip = "no high-resolution waitable timer on this system (Windows 10 1803 or later): waits use the Thread.Sleep fallback";
    }
}

/// <summary>Timing's waits: they end no earlier than asked and spend their time blocked, not spinning. Asserted through
/// the wait accounting (how the waiting thread spent its time), not through processor-time percentages, which other
/// load on the machine skews.</summary>
public class TimingTests
{
    [Fact]
    public void A_moment_already_passed_returns_at_once()
    {
        Timing.ResetWaitAccounting();
        Timing.WaitUntil(Stopwatch.GetTimestamp() - Stopwatch.Frequency);
        Timing.Wait(TimeSpan.FromMilliseconds(-5));
        Timing.Wait(TimeSpan.Zero);
        Assert.Equal((TimeSpan.Zero, TimeSpan.Zero), Timing.WaitAccounting);
    }

    [HighResolutionTimerFact]
    public void A_15_ms_wait_is_spent_at_least_90_percent_blocked()
    {
        Timing.ResetWaitAccounting();
        var due = Stopwatch.GetTimestamp() + Stopwatch.Frequency * 15 / 1000;
        Timing.WaitUntil(due);
        Assert.True(Stopwatch.GetTimestamp() >= due);
        var (blocked, busy) = Timing.WaitAccounting;
        Assert.True(blocked.TotalMilliseconds >= 0.9 * (blocked + busy).TotalMilliseconds,
            $"blocked {blocked.TotalMilliseconds:0.00} ms, busy {busy.TotalMilliseconds:0.00} ms");
    }

    [PerfFact]
    public void Repeated_waits_keep_time()
    {
        var watch = Stopwatch.StartNew();
        var start = Stopwatch.GetTimestamp();
        for (int i = 1; i <= 20; i++)
            Timing.WaitUntil(start + Stopwatch.Frequency * i / 100);   // every 10 ms from the start: no drift
        Assert.InRange(watch.Elapsed.TotalMilliseconds, 199, 400);
    }

    /// <summary>Where there is no high-resolution timer: Thread.Sleep while more than the sleep granularity remains, then
    /// yield and spin. A 60 ms wait sleeps through most of it even at a 15.6 ms timer tick.</summary>
    [Fact]
    public void The_sleep_fallback_sleeps_and_ends_on_time()
    {
        Timing.ForceSleepFallback = true;
        try
        {
            Timing.ResetWaitAccounting();
            var due = Stopwatch.GetTimestamp() + Stopwatch.Frequency * 60 / 1000;
            Timing.WaitUntil(due);
            Assert.True(Stopwatch.GetTimestamp() >= due);
            var (blocked, busy) = Timing.WaitAccounting;
            Assert.True(blocked > busy, $"blocked {blocked.TotalMilliseconds:0.00} ms, busy {busy.TotalMilliseconds:0.00} ms");
        }
        finally { Timing.ForceSleepFallback = false; }
    }
}
