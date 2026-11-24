namespace Bolt.Blitz.Oracle;

/// <summary>Real Blitz3D could not run the program: a compile error, a runtime error dialog or a timeout.</summary>
public sealed class OracleException(string message, int processId = 0) : Exception(message)
{
    /// <summary>Id of the blitzcc process this run started (0 when none was started); the oracle kills only that process and its descendants.</summary>
    public int ProcessId { get; } = processId;
}

/// <summary>What a successful oracle run returned.</summary>
/// <param name="Output">What the program printed, with "\n" line ends.</param>
/// <param name="ProcessId">Id of the blitzcc process the run started (tests use it to check that it is gone).</param>
public sealed record OracleResult(string Output, int ProcessId);
