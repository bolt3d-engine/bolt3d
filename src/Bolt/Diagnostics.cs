using System.Diagnostics;

namespace Bolt;

/// <summary>Opt-in checks and reports for development; on by default only while a debugger is attached.</summary>
public static class Diagnostics
{
    /// <summary>Enables thread checks and leak reports.</summary>
    public static bool Enabled { get; set; } = Debugger.IsAttached;

    /// <summary>Receives diagnostic messages. Defaults to standard error.</summary>
    public static Action<string> Log { get; set; } = DefaultLog;

    internal static void DefaultLog(string message) => Console.Error.WriteLine(message);
}
