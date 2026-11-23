namespace Bolt.Blitz.Oracle;

/// <summary>Real Blitz3D could not run the program: a compile error, a runtime error dialog or a timeout.</summary>
public sealed class OracleException(string message) : Exception(message);
