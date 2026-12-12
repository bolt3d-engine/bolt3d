using System.Globalization;
using Bolt.Blitz;

namespace Bolt.Cli;

public enum CliCommand { None, Run, Check, Help }

/// <summary>The command line of <c>bolt</c>, parsed. <see cref="Error"/> is set (and <see cref="Command"/> is None) when the
/// arguments are not valid; nothing here touches the file system.</summary>
public sealed record CliArguments
{
    public CliCommand Command { get; init; }
    public string? File { get; init; }
    public bool Release { get; init; }
    public bool NoWait { get; init; }

    /// <summary>--no-compat-3d: <see cref="Bolt.Blitz.BlitzRunOptions.Compatibility3D"/> off.</summary>
    public bool NoCompat3D { get; init; }

    /// <summary>--pixel-lighting: <see cref="Bolt.Blitz.BlitzRunOptions.PixelLighting"/> on.</summary>
    public bool PixelLighting { get; init; }

    /// <summary>--mute: <see cref="Bolt.Blitz.BlitzRunOptions.Mute"/> on.</summary>
    public bool Mute { get; init; }

    /// <summary>--fullscreen or --windowed: <see cref="Bolt.Blitz.BlitzRunOptions.Fullscreen"/>.</summary>
    public FullscreenChoice Fullscreen { get; init; }

    /// <summary>--net-host: StartNetGame hosts without searching.</summary>
    public bool NetHost { get; init; }

    /// <summary>The address given with --net-join (StartNetGame joins there without searching); null when not given.</summary>
    public string? NetJoin { get; init; }

    /// <summary>The port given with --net-port (the first port of the net game commands); null when not given.</summary>
    public int? NetPort { get; init; }

    /// <summary>The rate given with --refresh; null when not given.</summary>
    public int? Refresh { get; init; }

    /// <summary>What follows "--", joined by single spaces: the command line of the program.</summary>
    public string CommandLine { get; init; } = "";
    public string? Error { get; init; }

    public const int MaxRefresh = 1000, MaxPort = 65535;

    static CliArguments Fail(string message) => new() { Error = message };

    public static CliArguments Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 0) return Fail("no command given");
        if (IsHelp(args[0])) return new CliArguments { Command = CliCommand.Help };
        var command = args[0] switch
        {
            "run" => CliCommand.Run,
            "check" => CliCommand.Check,
            _ => CliCommand.None,
        };
        if (command == CliCommand.None) return Fail($"unknown command '{args[0]}'");

        string? file = null;
        bool release = false, noWait = false, noCompat3D = false, pixelLighting = false, mute = false, netHost = false, fullscreen = false, windowed = false;
        int? refresh = null, netPort = null;
        string? netJoin = null;
        var commandLine = "";
        for (var i = 1; i < args.Count; i++)
        {
            var arg = args[i];
            if (arg == "--")
            {
                if (command != CliCommand.Run) return Fail("'--' (the program's command line) is only for 'run'");
                commandLine = string.Join(' ', args.Skip(i + 1));
                break;
            }
            switch (arg)
            {
                case "--release": release = true; break;
                case "--no-wait" when command == CliCommand.Run: noWait = true; break;
                case "--no-compat-3d" when command == CliCommand.Run: noCompat3D = true; break;
                case "--pixel-lighting" when command == CliCommand.Run: pixelLighting = true; break;
                case "--mute" when command == CliCommand.Run: mute = true; break;
                case "--fullscreen" when command == CliCommand.Run: fullscreen = true; break;
                case "--windowed" when command == CliCommand.Run: windowed = true; break;
                case "--refresh" when command == CliCommand.Run:
                    if (i + 1 >= args.Count || !int.TryParse(args[i + 1], out var hz) || hz < 0 || hz > MaxRefresh)
                        return Fail($"--refresh needs a rate in Hz from 0 to {MaxRefresh} (0 follows the monitor)");
                    refresh = hz;
                    i++;
                    break;
                case "--net-host" when command == CliCommand.Run: netHost = true; break;
                case "--net-join" when command == CliCommand.Run:
                    if (i + 1 >= args.Count || args[i + 1].StartsWith('-') || string.IsNullOrWhiteSpace(args[i + 1]))
                        return Fail("--net-join needs an address");
                    netJoin = args[++i];
                    break;
                case "--net-port" when command == CliCommand.Run:
                    if (i + 1 >= args.Count || !int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out var port)
                        || port < 1 || port > MaxPort)
                        return Fail($"--net-port needs a port from 1 to {MaxPort}");
                    netPort = port;
                    i++;
                    break;
                default:
                    if (arg.StartsWith('-')) return Fail($"unknown option '{arg}' for '{args[0]}'");
                    if (file is not null) return Fail($"more than one file given ('{file}' and '{arg}')");
                    file = arg;
                    break;
            }
        }
        if (file is null) return Fail($"'{args[0]}' needs a .bb file");
        if (netHost && netJoin is not null) return Fail("--net-host and --net-join cannot be used together");
        if (fullscreen && windowed) return Fail("--fullscreen and --windowed cannot be used together");
        return new CliArguments
        {
            Fullscreen = fullscreen ? FullscreenChoice.Always : windowed ? FullscreenChoice.Never : FullscreenChoice.Program,
            Command = command, File = file, Release = release, NoWait = noWait, NoCompat3D = noCompat3D,
            PixelLighting = pixelLighting, Mute = mute, Refresh = refresh, CommandLine = commandLine,
            NetHost = netHost, NetJoin = netJoin, NetPort = netPort,
        };
    }

    static bool IsHelp(string arg) => arg is "--help" or "-h" or "help";
}
