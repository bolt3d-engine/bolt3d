using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Bolt;

/// <summary>
/// Waiting until a moment accurately without keeping a processor core busy, for frame pacing and similar waits.
/// On Windows 10 1803 and later the wait sleeps on a high-resolution waitable timer and spins only for its last fraction
/// of a millisecond. On macOS and Linux it sleeps with <c>nanosleep</c> in the same way. Elsewhere (older Windows) it
/// sleeps while more than the longest recent <see cref="Thread.Sleep(int)"/> remains (which can last a whole 15.6 ms
/// timer tick), then yields and spins.
/// <para>On macOS and Linux the wait used to be that Thread.Sleep fallback, and one Sleep(1) stretched by timer
/// coalescing (a locked screen, an app in the background) made every following frame yield instead of sleep: a whole
/// core busy on macOS. nanosleep is asked for the exact time left, so a late wake-up costs that frame some lateness, not
/// the following frames their sleep.</para>
/// <para>On Windows, while it waits on the timer (and spins its last fraction), the thread is raised to above-normal priority and
/// put back when the wait ends: the timer fires on time, but on a busy processor a normal-priority thread then waits a
/// whole scheduling quantum for a core. Measured on Windows 11 with every core busy: 16.7 ms frames took 23 to 29 ms on
/// average at normal priority. Only the wait is raised; the game's own work keeps its priority.</para>
/// </summary>
public static partial class Timing
{
    private const double SpinSeconds = 0.0005;   // what is left to yield and spin after the timer: its usual lateness

    [ThreadStatic] private static ISleeper? t_timer;
    [ThreadStatic] private static bool t_noTimer;
    private static double s_sleepGranularity;     // seconds the longest recent Thread.Sleep(1) took (no timer)

    // How this thread's waits were spent, in Stopwatch ticks (for tests): blocked in the timer or Thread.Sleep, or busy
    // yielding and spinning.
    [ThreadStatic] private static long t_blockedTicks, t_busyTicks;
    [ThreadStatic] private static bool t_forceSleep;

    /// <summary>Waits until <see cref="Stopwatch.GetTimestamp"/> reaches <paramref name="timestamp"/>; returns at once
    /// when it already has.</summary>
    public static void WaitUntil(long timestamp)
    {
        s_sleepGranularity *= 0.999;
        var timer = t_forceSleep ? null : Timer();
        if (timer == null)
        {
            WaitLoop(timestamp, null);
            return;
        }
        if (Stopwatch.GetTimestamp() >= timestamp) return;
        if (!OperatingSystem.IsWindows())
        {
            WaitLoop(timestamp, timer);
            return;
        }
        var raised = WaitTimer.Raise();
        try { WaitLoop(timestamp, timer); }
        finally { WaitTimer.Restore(raised); }
    }

    private static void WaitLoop(long timestamp, ISleeper? timer)
    {
        while (true)
        {
            long now = Stopwatch.GetTimestamp();
            double remaining = (timestamp - now) / (double)Stopwatch.Frequency;
            if (remaining <= 0) return;
            if (timer != null && remaining > SpinSeconds + timer.Lateness)
            {
                timer.Sleep(remaining - SpinSeconds - timer.Lateness);
                t_blockedTicks += Stopwatch.GetTimestamp() - now;
            }
            else if (timer == null && remaining > s_sleepGranularity + 0.0005)
            {
                Thread.Sleep(1);
                long took = Stopwatch.GetTimestamp() - now;
                t_blockedTicks += took;
                // The longest recent sleep, slowly forgotten in case the timer resolution is raised later.
                s_sleepGranularity = NextSleepGranularity(s_sleepGranularity, took / (double)Stopwatch.Frequency);
            }
            else
            {
                if (remaining > 0.0002) Thread.Yield();
                else Thread.SpinWait(64);
                t_busyTicks += Stopwatch.GetTimestamp() - now;
            }
        }
    }

    /// <summary>For tests: how this thread's waits since the last <see cref="ResetWaitAccounting"/> were spent, blocked
    /// (timer or Thread.Sleep) or busy (yielding and spinning).</summary>
    internal static (TimeSpan Blocked, TimeSpan Busy) WaitAccounting =>
        (Stopwatch.GetElapsedTime(0, t_blockedTicks), Stopwatch.GetElapsedTime(0, t_busyTicks));

    internal static void ResetWaitAccounting() => t_blockedTicks = t_busyTicks = 0;

    /// <summary>For tests: makes this thread's waits use the Thread.Sleep fallback, as where no high-resolution timer exists.</summary>
    internal static bool ForceSleepFallback
    {
        get => t_forceSleep;
        set => t_forceSleep = value;
    }

    /// <summary>Waits for <paramref name="duration"/> (nothing when it is zero or negative).</summary>
    public static void Wait(TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero) return;
        WaitUntil(Stopwatch.GetTimestamp() + (long)(duration.TotalSeconds * Stopwatch.Frequency));
    }

    /// <summary>The sleep estimate after a sleep that took <paramref name="took"/> seconds. One sleep stretched by the
    /// scheduler is capped at 20 ms (above the 15.6 ms default timer tick) so it cannot stand in for the timer.</summary>
    internal static double NextSleepGranularity(double current, double took) =>
        Math.Max(Math.Min(took, 0.020), current * 0.99);

    /// <summary>The wake-up lateness estimate after a nanosleep that woke <paramref name="late"/> seconds after it was due:
    /// the latest recent one, forgotten by 2 % a sleep, and capped at 4 ms. A system that coalesces timers (macOS with
    /// the screen locked: every wake-up about 2 ms late) is then asked to wake that much earlier, and the frame stays on
    /// time; a sleep delayed far more (a background process, 200 ms) is not chased with as long a spin.</summary>
    internal static double NextLateness(double current, double late) =>
        Math.Min(Math.Max(late, current * 0.98), MaxLateness);

    private const double MaxLateness = 0.004;

    /// <summary>For tests: whether this thread waits on a high-resolution timer or nanosleep (else on the Thread.Sleep
    /// fallback).</summary>
    internal static bool HasHighResolutionTimer => Timer() != null;

    /// <summary>This thread's high-resolution timer, or null where there is none.</summary>
    private static ISleeper? Timer()
    {
        if (t_timer != null || t_noTimer) return t_timer;
        t_timer = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17134) ? WaitTimer.Create()
            : OperatingSystem.IsMacOS() || OperatingSystem.IsLinux() ? NanoSleeper.Create()
            : null;
        t_noTimer = t_timer == null;
        return t_timer;
    }

    /// <summary>Sleeps the calling thread for about the time given, with sub-millisecond resolution.</summary>
    private interface ISleeper
    {
        void Sleep(double seconds);

        /// <summary>Seconds by which to wake before the moment asked for, to make up for how late wake-ups come.</summary>
        double Lateness { get; }
    }

    /// <summary>POSIX nanosleep (macOS and Linux): asked for the exact time left, it wakes within tens of microseconds
    /// when the system is not coalescing timers; when it is, <see cref="Lateness"/> learns by how much. An interrupted
    /// sleep returns early; the wait loop sleeps again.</summary>
    private sealed partial class NanoSleeper : ISleeper
    {
        public double Lateness { get; private set; }

        public static NanoSleeper? Create()
        {
            try
            {
                var sleeper = new NanoSleeper();
                sleeper.Sleep(0.000_001);   // binds the library now: a system without it keeps the Thread.Sleep fallback
                return sleeper;
            }
            catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { return null; }
        }

        public void Sleep(double seconds)
        {
            if (seconds <= 0) return;
            var request = new TimeSpec { Seconds = (nint)seconds, Nanoseconds = (nint)((seconds - Math.Floor(seconds)) * 1e9) };
            long start = Stopwatch.GetTimestamp();
            int result = OperatingSystem.IsMacOS() ? MacNanosleep(in request, 0) : LinuxNanosleep(in request, 0);
            if (result == 0)
                Lateness = NextLateness(Lateness, Stopwatch.GetElapsedTime(start).TotalSeconds - seconds);
        }

        private struct TimeSpec
        {
            public nint Seconds;
            public nint Nanoseconds;
        }

        [LibraryImport("libSystem.dylib", EntryPoint = "nanosleep")]
        private static partial int MacNanosleep(in TimeSpec request, nint remaining);

        [LibraryImport("libc.so.6", EntryPoint = "nanosleep")]
        private static partial int LinuxNanosleep(in TimeSpec request, nint remaining);
    }

    /// <summary>A Win32 high-resolution waitable timer; its handle closes when it is collected.</summary>
    private sealed partial class WaitTimer(SafeWaitHandle handle) : ISleeper
    {
        public double Lateness => 0;   // its lateness is what SpinSeconds covers

        private const uint CreateWaitableTimerHighResolution = 0x2;
        private const uint TimerAllAccess = 0x1F0003;

        public static WaitTimer? Create()
        {
            var handle = CreateWaitableTimerExW(0, 0, CreateWaitableTimerHighResolution, TimerAllAccess);
            if (!handle.IsInvalid) return new WaitTimer(handle);
            handle.Dispose();
            return null;
        }

        public void Sleep(double seconds)
        {
            long due = -(long)(seconds * 10_000_000);   // relative, in 100 ns units
            if (due >= 0) return;
            if (SetWaitableTimer(handle, ref due, 0, 0, 0, false))
                WaitForSingleObject(handle, uint.MaxValue);
            else
                Thread.Sleep(1);
        }

        /// <summary>Raises the calling thread to above normal if it is below; returns the priority to put back, or null
        /// when nothing was changed.</summary>
        public static int? Raise()
        {
            var thread = GetCurrentThread();
            int priority = GetThreadPriority(thread);
            if (priority == ThreadPriorityErrorReturn || priority >= ThreadPriorityAboveNormal) return null;
            return SetThreadPriority(thread, ThreadPriorityAboveNormal) ? priority : null;
        }

        public static void Restore(int? priority)
        {
            if (priority is int p) SetThreadPriority(GetCurrentThread(), p);
        }

        private const int ThreadPriorityAboveNormal = 1;
        private const int ThreadPriorityErrorReturn = 0x7FFFFFFF;

        [LibraryImport("kernel32.dll")]
        private static partial nint GetCurrentThread();

        [LibraryImport("kernel32.dll")]
        private static partial int GetThreadPriority(nint thread);

        [LibraryImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool SetThreadPriority(nint thread, int priority);

        [LibraryImport("kernel32.dll", SetLastError = true)]
        private static partial SafeWaitHandle CreateWaitableTimerExW(nint attributes, nint name, uint flags, uint access);

        [LibraryImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool SetWaitableTimer(SafeWaitHandle timer, ref long dueTime, int period, nint completion,
            nint argument, [MarshalAs(UnmanagedType.Bool)] bool resume);

        [LibraryImport("kernel32.dll", SetLastError = true)]
        private static partial uint WaitForSingleObject(SafeWaitHandle handle, uint milliseconds);
    }
}
