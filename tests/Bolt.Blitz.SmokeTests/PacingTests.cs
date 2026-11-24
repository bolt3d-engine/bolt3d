using System.Diagnostics;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Flip's pace and what it costs: waiting for the next tick sleeps instead of spinning.</summary>
[Collection(WindowCollection.Name)]
public class PacingTests
{
    /// <summary>Process CPU time over 300 paced frames, measured inside the program (window opening not counted).</summary>
    [Fact]
    public void Three_hundred_flips_take_five_seconds_and_little_processor_time()
    {
        var output = GraphicsRun.Run(
            "Graphics 640,480,0,2\nFlip\nc=ProbeCpu()\nct=ProbeThreadCpu()\nt=MilliSecs()\nFor i=1 To 300 : Cls : Flip : Next\nPrint MilliSecs()-t\nPrint ProbeCpu()-c\nPrint ProbeThreadCpu()-ct",
            null, typeof(CpuProbe)).Output.Split('\n');
        int ms = int.Parse(output[0]), cpu = int.Parse(output[1]), thread = int.Parse(output[2]);
        Console.WriteLine($"300 flips: {ms} ms, process CPU {cpu} ms ({100.0 * cpu / ms:0.0} % of one core), program thread {thread} ms");
        Assert.InRange(ms, 4900, 5100);
        Assert.True(thread < 0.10 * ms, $"{thread} ms of the program thread's processor time in {ms} ms");
        Assert.True(cpu < 0.20 * ms, $"{cpu} ms of processor time in {ms} ms");   // other threads of the test process too
    }
}

public static class CpuProbe
{
    /// <summary>The calling thread's processor time so far, in milliseconds.</summary>
    [BlitzCommand] public static int ProbeThreadCpu()
    {
        GetThreadTimes(GetCurrentThread(), out _, out _, out var kernel, out var user);
        return (int)((kernel + user) / 10_000);
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern nint GetCurrentThread();

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern bool GetThreadTimes(nint thread, out long creation, out long exit, out long kernel, out long user);

    /// <summary>The test process's processor time so far, in milliseconds.</summary>
    [BlitzCommand] public static int ProbeCpu() => (int)Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds;
}
