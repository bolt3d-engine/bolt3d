namespace Bolt.Blitz;

/// <summary>How a program is compiled and run. A <see cref="BlitzProgram"/> keeps the options object it was loaded with (a
/// reference, not a copy): <see cref="Debug"/> and <see cref="Commands"/> are read once, when the program is loaded, so
/// changing them later has no effect on it; <see cref="Host"/>, <see cref="Debugger"/> and <see cref="CommandLine"/> (and
/// what commands read through <see cref="BlitzRuntime.Options"/>) are read again at each <see cref="BlitzProgram.Run"/>,
/// so a change between runs applies to the next run.</summary>
public sealed class BlitzRunOptions
{
    /// <summary>Debug-mode checks of the compiled program. The command-level checks (bad handles, bank bounds) are always on, whatever this says.</summary>
    public bool Debug { get; set; } = true;
    public string CommandLine { get; set; } = "";
    public IList<Type> Commands { get; } = new List<Type>();    // extra command classes
    public IBlitzHost? Host { get; set; }                       // null = ConsoleHost in this track
    public int RefreshRate { get; set; } = 60;
    public string? WorkingDirectory { get; set; }

    /// <summary>Called when a program compiled in debug mode pauses (Stop, <see cref="BlitzRuntime.RequestPause"/>,
    /// stepping). Null: Stop and pause requests do nothing. Ignored in release mode.</summary>
    public IBlitzDebugger? Debugger { get; set; }
}
