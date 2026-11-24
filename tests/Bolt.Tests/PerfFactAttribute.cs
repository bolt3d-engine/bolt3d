namespace Bolt.Tests;

/// <summary>Wall-clock measurements. They depend on how busy the machine is, so they run only when BOLT_PERF_TESTS=1.</summary>
public static class PerfTests
{
    public static bool Enabled => Environment.GetEnvironmentVariable("BOLT_PERF_TESTS") == "1";

    public const string SkipReason = "measures wall-clock time: set BOLT_PERF_TESTS=1 to run";
}

/// <summary>A fact that asserts on wall-clock time: skipped unless BOLT_PERF_TESTS=1.</summary>
public sealed class PerfFactAttribute : FactAttribute
{
    public PerfFactAttribute()
    {
        if (!PerfTests.Enabled) Skip = PerfTests.SkipReason;
    }
}
