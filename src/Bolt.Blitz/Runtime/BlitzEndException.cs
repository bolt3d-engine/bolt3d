namespace Bolt.Blitz;

/// <summary>Thrown by a host to end the running program: from any <see cref="IBlitzHost"/> member (or from
/// <see cref="IBlitzDebugger.Paused"/>), for example when the user closes the program's window. <see cref="BlitzProgram.Run"/>
/// ends the run normally, as for the End command, but calls <see cref="IBlitzHost.ProgramEnded"/> with false: the host
/// closed the program, the program did not end itself. Thrown from ProgramEnded itself, it is ignored.</summary>
public sealed class BlitzEndException : Exception
{
    public BlitzEndException() : base("The host ended the Blitz program.") { }

    public BlitzEndException(string message) : base(message) { }
}
