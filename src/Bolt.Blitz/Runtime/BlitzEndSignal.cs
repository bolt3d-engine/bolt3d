namespace Bolt.Blitz;

/// <summary>Thrown by the End command to unwind the running program to <see cref="BlitzProgram.Run"/>, which ends the run
/// normally with ProgramEnded(true) (bbruntime.cpp bbEnd: RTEX( 0 ), an exception without a message).</summary>
sealed class BlitzEndSignal : Exception
{
    public BlitzEndSignal() : base("End") { }
}
