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
            "Graphics 640,480,0,2\nFlip\nc=ProbeCpu()\nt=MilliSecs()\nFor i=1 To 300 : Cls : Flip : Next\nPrint MilliSecs()-t\nPrint ProbeCpu()-c",
            null, typeof(CpuProbe)).Output.Split('\n');
        int ms = int.Parse(output[0]), cpu = int.Parse(output[1]);
        Console.WriteLine($"300 flips: {ms} ms, process CPU {cpu} ms ({100.0 * cpu / ms:0.0} % of one core)");
        Assert.InRange(ms, 4900, 5100);
        Assert.True(cpu < 0.10 * ms, $"{cpu} ms of processor time in {ms} ms");
    }
}

public static class CpuProbe
{
    /// <summary>The test process's processor time so far, in milliseconds.</summary>
    [BlitzCommand] public static int ProbeCpu() => (int)Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds;
}
