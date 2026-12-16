using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Bolt.Tests;

/// <summary>The processor time the calling thread has used: how much work a piece of code does, whatever else the machine
/// runs. A clock on the wall counts the time a busy test node gives to other processes too: on a Mac running other jobs
/// at a load average of 20 to 30, one read took 9.5 s on the wall and 4.4 s of processor time.</summary>
public static class ThreadCpuClock
{
    /// <summary>The calling thread's processor time so far (user and system), or null.</summary>
    public static TimeSpan? Now()
    {
        try
        {
            if (OperatingSystem.IsWindows())
                return GetThreadTimes(GetCurrentThread(), out _, out _, out var kernel, out var user)
                    ? TimeSpan.FromTicks(kernel + user)   // FILETIME counts 100 ns, as a tick does
                    : null;
            if (OperatingSystem.IsMacOS() || OperatingSystem.IsLinux())
            {
                var clock = OperatingSystem.IsMacOS() ? MacThreadCpuClock : LinuxThreadCpuClock;
                return clock_gettime(clock, out var time) == 0 ? TimeSpan.FromTicks(time.Seconds * TimeSpan.TicksPerSecond + time.Nanoseconds / 100) : null;
            }
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
        }
        return null;
    }

    /// <summary>Runs <paramref name="action"/> and gives the wall time it took and the processor time the thread used
    /// (null where the system does not say).</summary>
    public static (TimeSpan Wall, TimeSpan? Cpu) Measure(Action action)
    {
        var cpu = Now();
        var wall = Stopwatch.StartNew();
        action();
        var took = wall.Elapsed;
        var cpuAfter = Now();
        return (took, cpu is { } before && cpuAfter is { } after ? after - before : null);
    }

    const int MacThreadCpuClock = 16, LinuxThreadCpuClock = 3;   // CLOCK_THREAD_CPUTIME_ID

    [StructLayout(LayoutKind.Sequential)]
    struct TimeSpec { public long Seconds, Nanoseconds; }

    [DllImport("libc", SetLastError = true)]
    static extern int clock_gettime(int clock, out TimeSpec time);

    [DllImport("kernel32.dll")]
    static extern nint GetCurrentThread();

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetThreadTimes(nint thread, out long creation, out long exit, out long kernel, out long user);
}
