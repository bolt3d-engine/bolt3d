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
    /// <summary>Null: each run gets a new <see cref="WindowHost"/>, disposed when the run ends. <see cref="ConsoleHost"/>
    /// runs text-only programs without a window.</summary>
    public IBlitzHost? Host { get; set; }

    /// <summary>The ticks per second of the clock Flip and VWait wait for on a <see cref="WindowHost"/>; 0 follows the
    /// monitor (the window waits for vertical sync when it presents).</summary>
    public int RefreshRate { get; set; } = 60;

    /// <summary>Whether the program, or the one who runs it, decides between a window and the whole screen. Read when the
    /// <see cref="WindowHost"/> is made.</summary>
    public FullscreenChoice Fullscreen { get; set; }
    public string? WorkingDirectory { get; set; }

    /// <summary>The player's save folder of an exported game (<see cref="ExportedGame"/> sets it); null (the default) for <c>bolt run</c> and the IDE, where
    /// files are read and written beside the program as in Blitz3D. Set: the program sees one folder, its working folder
    /// (the packed game): names are read from the save folder first, then from the game folder, and always written to
    /// the save folder, which is made when first written to (<see cref="BlitzPath"/>; docs/blitz-differences.md, "How an
    /// exported game saves"). Read when the run first uses a file.</summary>
    public string? SaveFolder { get; init; }

    /// <summary>3D compatibility with Blitz3D (default on; <c>bolt run --no-compat-3d</c> turns it off): textures are
    /// stretched up to power-of-two sizes, as Blitz3D does, and at most 8 lights (the first 8) light the world. Off:
    /// textures keep their size and up to 32 lights count. Read when Graphics3D opens the world.</summary>
    public bool Compatibility3D { get; set; } = true;

    /// <summary>Lighting computed per pixel instead of per vertex (Blitz3D's way, the default), with the same formulas
    /// (<c>bolt run --pixel-lighting</c>). Read when Graphics3D opens the world.</summary>
    public bool PixelLighting { get; set; }

    /// <summary>Silence (<c>bolt run --mute</c>): the sound device is muted while the run uses sound, and put back as it was
    /// when the run ends. Sounds still load, play and end on time, so the program behaves the same.</summary>
    public bool Mute { get; set; }

    /// <summary>Called when a program compiled in debug mode pauses (Stop, <see cref="BlitzRuntime.RequestPause"/>,
    /// stepping). Null: Stop and pause requests do nothing. Ignored in release mode.</summary>
    public IBlitzDebugger? Debugger { get; set; }

    /// <summary>Options for unattended runs: frame limit, fixed time, shots, scripted input, scene dumps, headless (see
    /// <see cref="RunControl"/>). Read when the <see cref="WindowHost"/> is made.</summary>
    public RunControl Control { get; } = new();

    /// <summary>The tweaks of the run (Tweak, TweakInt, TweakOn, Watch): the sources set before it (<c>bolt run --tweak</c>
    /// and <c>--tweaks</c>, tweaks.cfg in <see cref="WorkingDirectory"/>), and what the program asked for, readable during
    /// and after it.</summary>
    public TweakTable Tweaks { get; } = new();

    /// <summary>Ports, addresses and timeouts of the net-game commands (<c>bolt run --net-host</c> and friends set it).</summary>
    public NetGameOptions NetGame { get; } = new();

    /// <summary>The address CreateTCPServer, CreateUDPStream and OpenTCPStream's local port bind to. Tests set
    /// <see cref="System.Net.IPAddress.Loopback"/>; nothing in the CLI or IDE sets it.</summary>
    public System.Net.IPAddress SocketBindAddress { get; set; } = System.Net.IPAddress.Any;
}
