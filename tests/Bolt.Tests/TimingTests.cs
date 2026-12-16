using System.Diagnostics;

namespace Bolt.Tests;

/// <summary>A fact about waiting on the high-resolution timer (Windows 10 1803 or later) or nanosleep (macOS, Linux):
/// skipped, with the reason, where the system has neither; the Thread.Sleep fallback has its own test.</summary>
public sealed class HighResolutionTimerFactAttribute : FactAttribute
{
    public HighResolutionTimerFactAttribute()
    {
        if (!Timing.HasHighResolutionTimer)
            Skip = "no high-resolution timer on this system (Windows 10 1803 or later, macOS, Linux): waits use the Thread.Sleep fallback";
    }
}

/// <summary>A fact about the Windows waitable timer itself (thread priorities read through kernel32).</summary>
public sealed class WindowsTimerFactAttribute : FactAttribute
{
    public WindowsTimerFactAttribute()
    {
        if (!OperatingSystem.IsWindows() || !Timing.HasHighResolutionTimer)
            Skip = "about the Windows high-resolution waitable timer (Windows 10 1803 or later)";
    }
}

/// <summary>Timing's waits: they end no earlier than asked and spend their time blocked, not spinning. Asserted through
/// the wait accounting (how the waiting thread spent its time), not through processor-time percentages, which other
/// load on the machine skews. They run alone, after the other tests: a machine whose cores are all busy with tests
/// wakes every sleep late (Linux on six cores did), and the waits then learn to wake early and spin, by design.</summary>
[Collection(TimingCollection.Name)]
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

    [WindowsTimerFact]
    public void A_thread_is_raised_above_normal_while_it_sleeps_on_the_timer_and_put_back_when_it_wakes()
    {
        // Read from Windows itself: .NET's Thread.Priority only reports what was set through it.
        int before = 99, after = 99;
        uint id = 0;
        using var asleep = new ManualResetEventSlim();
        var waiter = new Thread(() =>
        {
            id = GetCurrentThreadId();
            before = GetThreadPriority(GetCurrentThread());
            asleep.Set();
            Timing.Wait(TimeSpan.FromMilliseconds(300));
            after = GetThreadPriority(GetCurrentThread());
        });
        waiter.Start();
        asleep.Wait();
        Thread.Sleep(100);
        var handle = OpenThread(0x0800 /* THREAD_QUERY_LIMITED_INFORMATION */, false, id);
        int during = GetThreadPriority(handle);
        CloseHandle(handle);
        waiter.Join();
        Assert.Equal(0, before);   // THREAD_PRIORITY_NORMAL
        Assert.Equal(1, during);   // THREAD_PRIORITY_ABOVE_NORMAL
        Assert.Equal(0, after);
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern nint GetCurrentThread();
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern int GetThreadPriority(nint thread);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern nint OpenThread(uint access, bool inherit, uint id);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool CloseHandle(nint handle);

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

    /// <summary>A minute of frames in a row stays asleep: no estimate of how long a sleep takes, raised by one late
    /// wake-up, may turn the following frames' waits into yielding (as it did on macOS and Linux, a whole core busy on
    /// macOS). One late wake-up costs a frame at most; it is the share of busy time over all frames that is asserted.
    /// A machine busy with other tests wakes sleeps late, and the wait then learns to wake up to
    /// 4 ms early (about a quarter of a frame awake, by design): so up to three tries, each on a new thread with a new
    /// sleeper, and one quiet second is enough. Waits that spin fail all three.</summary>
    [HighResolutionTimerFact]
    public void Sixty_frame_waits_are_spent_at_least_90_percent_blocked()
    {
        var tries = new List<string>();
        for (int attempt = 0; attempt < 3; attempt++)
        {
            (TimeSpan Blocked, TimeSpan Busy) spent = default;
            var thread = new Thread(() =>
            {
                Timing.ResetWaitAccounting();
                var start = Stopwatch.GetTimestamp();
                for (int i = 1; i <= 60; i++)
                    Timing.WaitUntil(start + Stopwatch.Frequency * i / 60);
                spent = Timing.WaitAccounting;
            });
            thread.Start();
            thread.Join();
            if (spent.Blocked.TotalMilliseconds >= 0.9 * (spent.Blocked + spent.Busy).TotalMilliseconds)
                return;
            tries.Add($"blocked {spent.Blocked.TotalMilliseconds:0.00} ms, busy {spent.Busy.TotalMilliseconds:0.00} ms");
        }
        Assert.Fail(string.Join("; ", tries));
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

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TimingCollection
{
    public const string Name = "Timing";
}
