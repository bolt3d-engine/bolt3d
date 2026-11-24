namespace Bolt.Blitz.Tests;

/// <summary>A fact that does something only on request (it writes a file into the repository): it runs when the named
/// environment variable is 1 and is reported as skipped, with the reason, otherwise (xUnit 2 has no Assert.Skip).</summary>
public sealed class EnvironmentFactAttribute : FactAttribute
{
    public EnvironmentFactAttribute(string variable)
    {
        if (Environment.GetEnvironmentVariable(variable) != "1")
            Skip = $"writes into the repository: set {variable}=1 to run";
    }
}
