using System.Diagnostics;

namespace Bolt.Tests;

public class TimingTests
{
    [Fact]
    public void A_moment_already_passed_returns_at_once()
    {
        var watch = Stopwatch.StartNew();
        Timing.WaitUntil(Stopwatch.GetTimestamp() - Stopwatch.Frequency);
        Timing.Wait(TimeSpan.FromMilliseconds(-5));
        Timing.Wait(TimeSpan.Zero);
        Assert.True(watch.ElapsedMilliseconds < 5, $"{watch.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Waits_end_on_time_and_mostly_sleep()
    {
        var thread = Process.GetCurrentProcess().Threads;   // warm up
        var cpuBefore = Process.GetCurrentProcess().TotalProcessorTime;
        var watch = Stopwatch.StartNew();
        var late = 0.0;
        for (int i = 0; i < 20; i++)
        {
            var due = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 100;   // 10 ms
            Timing.WaitUntil(due);
            var now = Stopwatch.GetTimestamp();
            Assert.True(now >= due);
            late = Math.Max(late, (now - due) * 1000.0 / Stopwatch.Frequency);
        }
        var elapsed = watch.Elapsed.TotalMilliseconds;
        var cpu = (Process.GetCurrentProcess().TotalProcessorTime - cpuBefore).TotalMilliseconds;
        Assert.InRange(elapsed, 199, 260);
        Assert.True(late < 3, $"up to {late:0.00} ms late");
        Assert.True(cpu < elapsed * 0.5, $"{cpu:0} ms of processor time in {elapsed:0} ms");
        GC.KeepAlive(thread);
    }
}
