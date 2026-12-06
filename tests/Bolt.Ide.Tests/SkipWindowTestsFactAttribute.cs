namespace Bolt.Ide.Tests;

/// <summary>A fact that is skipped when the environment variable <c>BOLT_NO_WINDOW_TESTS</c> is <c>1</c>: for the tests
/// that open a program window.</summary>
public sealed class SkipWindowTestsFactAttribute : FactAttribute
{
    public SkipWindowTestsFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("BOLT_NO_WINDOW_TESTS") == "1")
            Skip = "BOLT_NO_WINDOW_TESTS=1";
    }
}
