using System.Diagnostics;

namespace Bolt.Blitz.SmokeTests;

/// <summary>A fact that measures performance (processor time): it runs only when BOLT_PERF_TESTS=1, since other load on
/// the machine can fail it; reported as skipped otherwise (xUnit 2 has no Assert.Skip).</summary>
public sealed class PerfFactAttribute : FactAttribute
{
    public PerfFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("BOLT_PERF_TESTS") != "1")
            Skip = "measures processor time: set BOLT_PERF_TESTS=1 to run";
    }
}

/// <summary>Flip's pace. That its waits block rather than spin is asserted on the engine's Timing (Bolt.Tests
/// TimingTests); here only a wide wall-clock band, and the processor time on request.</summary>
[Collection(WindowCollection.Name)]
public class PacingTests
{
    const string ThreeHundredFlips =
        "Graphics 640,480,0,2\nFlip\nc=ProbeCpu()\nt=MilliSecs()\nFor i=1 To 300 : Cls : Flip : Next\nPrint MilliSecs()-t\nPrint ProbeCpu()-c";

    [Fact]
    public void Three_hundred_flips_take_about_five_seconds()
    {
        var ms = int.Parse(GraphicsRun.Run(ThreeHundredFlips, null, typeof(CpuProbe)).Output.Split('\n')[0]);
        Assert.InRange(ms, 4500, 6000);
    }

    /// <summary>CPU time of the flipping thread over 300 paced frames, measured inside the program (window opening not counted).
    /// Measured alone on the development machine: about 8-9 % of one core.</summary>
    [PerfFact]
    public void Three_hundred_flips_use_under_a_tenth_of_a_core()
    {
        var output = GraphicsRun.Run(ThreeHundredFlips, null, typeof(CpuProbe)).Output.Split('\n');
        int ms = int.Parse(output[0]), cpu = int.Parse(output[1]);
        Console.WriteLine($"300 flips: {ms} ms, flipping thread CPU {cpu} ms ({100.0 * cpu / ms:0.0} % of one core)");
        Assert.True(cpu < 0.10 * ms, $"{cpu} ms of processor time of the flipping thread in {ms} ms");
    }
}

public static class CpuProbe
{
    /// <summary>The processor time of the calling thread (the one that flips) so far, in milliseconds. Not the whole
    /// process: the test host's other threads (the runner, the JIT and the collector, audio) would count against Flip.</summary>
    [BlitzCommand] public static int ProbeCpu() => (int)ThreadCpuMilliseconds();

    static double ThreadCpuMilliseconds()
    {
        if (OperatingSystem.IsWindows())
        {
            GetThreadTimes(GetCurrentThread(), out _, out _, out var kernel, out var user);
            return (kernel + user) / 10000.0;   // 100 ns units
        }
        // CLOCK_THREAD_CPUTIME_ID: 3 on Linux, 16 on macOS.
        clock_gettime(OperatingSystem.IsMacOS() ? 16 : 3, out var time);
        return time.Seconds * 1000.0 + time.Nanoseconds / 1e6;
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct TimeSpec { public long Seconds; public long Nanoseconds; }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern nint GetCurrentThread();

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern bool GetThreadTimes(nint thread, out long creation, out long exit, out long kernel, out long user);

    [System.Runtime.InteropServices.DllImport("libc")]
    static extern int clock_gettime(int clock, out TimeSpec time);
}
