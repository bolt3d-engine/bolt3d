namespace Bolt.Blitz;

public sealed class BlitzRunOptions
{
    /// <summary>Debug-mode checks of the compiled program. The command-level checks (bad handles, bank bounds) are always on, whatever this says.</summary>
    public bool Debug { get; set; } = true;
    public string CommandLine { get; set; } = "";
    public IList<Type> Commands { get; } = new List<Type>();    // extra command classes
    public IBlitzHost? Host { get; set; }                       // null = ConsoleHost in this track
    public int RefreshRate { get; set; } = 60;
    public string? WorkingDirectory { get; set; }
}
