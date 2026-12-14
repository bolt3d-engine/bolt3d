using System.Globalization;
using Bolt.Blitz;

namespace Bolt.Cli;

public enum CliCommand { None, Run, Check, Help, New }

/// <summary>The command line of <c>bolt</c>, parsed. <see cref="Error"/> is set (and <see cref="Command"/> is None) when the
/// arguments are not valid; nothing here touches the file system.</summary>
public sealed record CliArguments
{
    public CliCommand Command { get; init; }
    public string? File { get; init; }

    /// <summary>bolt new game &lt;folder&gt; [--title &lt;text&gt;]: the game's title (null: made from the folder's name).</summary>
    public string? Title { get; init; }

    /// <summary>The word after <c>bolt help</c>: a command, a category, a language page or a guide; null for the usage.</summary>
    public string? HelpTopic { get; init; }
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

    /// <summary>--frames: end after this many Flips.</summary>
    public int? Frames { get; init; }

    /// <summary>--fixed-time: the virtual clock.</summary>
    public bool FixedTime { get; init; }

    /// <summary>--shot: the frames to save as PNG.</summary>
    public IReadOnlyList<int> Shots { get; init; } = [];

    /// <summary>--shot-dir: where shots go; null: the program's folder.</summary>
    public string? ShotDirectory { get; init; }

    /// <summary>--input: the file of scripted input.</summary>
    public string? InputFile { get; init; }

    /// <summary>--headless: no window on screen.</summary>
    public bool Headless { get; init; }

    /// <summary>--timeout: wall-clock seconds before the run is stopped.</summary>
    public double? Timeout { get; init; }

    /// <summary>--dump-scene: the frames after which the 3D scene is described.</summary>
    public IReadOnlyList<int> DumpScene { get; init; } = [];

    /// <summary>run --tweak name=value, in the order first given; a later value for a name (in any letter case) replaces the earlier.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Tweaks { get; init; } = [];

    /// <summary>run --tweaks &lt;file&gt;: files of name = value lines, in the order given.</summary>
    public IReadOnlyList<string> TweakFiles { get; init; } = [];

    /// <summary>check --tweaks: list the tweaks the source declares.</summary>
    public bool ListTweaks { get; init; }

    /// <summary>--json: one JSON object on standard output instead of text.</summary>
    public bool Json { get; init; }

    /// <summary>Any option for unattended runs: these imply --no-wait.</summary>
    public bool Unattended => Frames is not null || FixedTime || Shots.Count > 0 || InputFile is not null || Headless || Timeout is not null || Json || DumpScene.Count > 0;

    /// <summary>What follows "--", joined by single spaces: the command line of the program.</summary>
    public string CommandLine { get; init; } = "";
    public string? Error { get; init; }

    public const int MaxRefresh = 1000, MaxPort = 65535;

    static CliArguments Fail(string message) => new() { Error = message };

    public static CliArguments Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 0) return Fail("no command given");
        if (IsHelp(args[0]))
        {
            // "bolt help category graphics": the category, for the four that share a command's name.
            if (args.Count == 3 && args[1] == "category")
                return new CliArguments { Command = CliCommand.Help, HelpTopic = "category:" + args[2] };
            if (args.Count > 2) return Fail("help takes one topic: bolt help <Command>");
            return new CliArguments { Command = CliCommand.Help, HelpTopic = args.Count == 2 ? args[1] : null };
        }
        if (args[0] == "new") return ParseNew(args);
        var command = args[0] switch
        {
            "run" => CliCommand.Run,
            "check" => CliCommand.Check,
            _ => CliCommand.None,
        };
        if (command == CliCommand.None) return Fail($"unknown command '{args[0]}'");

        string? file = null;
        bool release = false, noWait = false, noCompat3D = false, pixelLighting = false, mute = false, netHost = false, fullscreen = false, windowed = false;
        int? refresh = null, netPort = null, frames = null;
        bool fixedTime = false, headless = false, json = false, listTweaks = false;
        var tweaks = new List<KeyValuePair<string, string>>();
        var tweakFiles = new List<string>();
        var shots = new List<int>();
        var dumps = new List<int>();
        string? shotDir = null, inputFile = null;
        double? timeout = null;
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
                case "--json": json = true; break;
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
                case "--tweak" when command == CliCommand.Run:
                {
                    var equals = i + 1 < args.Count ? args[i + 1].IndexOf('=') : -1;
                    var name = equals > 0 ? args[i + 1][..equals].Trim() : "";
                    if (name.Length == 0) return Fail("--tweak needs name=value: --tweak player/jump=9");
                    var value = args[++i][(equals + 1)..].Trim();
                    var at = tweaks.FindIndex(t => string.Equals(t.Key, name, StringComparison.OrdinalIgnoreCase));
                    if (at >= 0) tweaks[at] = new(tweaks[at].Key, value);
                    else tweaks.Add(new(name, value));
                    break;
                }
                case "--tweaks" when command == CliCommand.Run:
                    if (i + 1 >= args.Count || args[i + 1].StartsWith('-') || string.IsNullOrWhiteSpace(args[i + 1]))
                        return Fail("--tweaks needs a file of name = value lines");
                    tweakFiles.Add(args[++i]);
                    break;
                case "--tweaks" when command == CliCommand.Check: listTweaks = true; break;
                case "--fixed-time" when command == CliCommand.Run: fixedTime = true; break;
                case "--headless" when command == CliCommand.Run: headless = true; break;
                case "--frames" when command == CliCommand.Run:
                    if (i + 1 >= args.Count || !int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n < 1)
                        return Fail("--frames needs a number of frames, at least 1");
                    frames = n;
                    i++;
                    break;
                case "--shot" when command == CliCommand.Run:
                    if (i + 1 >= args.Count) return Fail("--shot needs frames: --shot 60,300 or --shot 0-600/60");
                    try { shots.AddRange(Bolt.Blitz.RunControl.ParseFrames(args[++i])); }
                    catch (FormatException e) { return Fail("--shot: " + e.Message); }
                    if (shots.Count == 0) return Fail("--shot needs frames: --shot 60,300 or --shot 0-600/60");
                    break;
                case "--dump-scene" when command == CliCommand.Run:
                    if (i + 1 >= args.Count) return Fail("--dump-scene needs frames: --dump-scene 60 or --dump-scene 0-600/120");
                    try { dumps.AddRange(Bolt.Blitz.RunControl.ParseFrames(args[++i])); }
                    catch (FormatException e) { return Fail("--dump-scene: " + e.Message); }
                    if (dumps.Count == 0) return Fail("--dump-scene needs frames: --dump-scene 60 or --dump-scene 0-600/120");
                    break;
                case "--shot-dir" when command == CliCommand.Run:
                    if (i + 1 >= args.Count || string.IsNullOrWhiteSpace(args[i + 1])) return Fail("--shot-dir needs a folder");
                    shotDir = args[++i];
                    break;
                case "--input" when command == CliCommand.Run:
                    if (i + 1 >= args.Count || string.IsNullOrWhiteSpace(args[i + 1])) return Fail("--input needs a script file");
                    inputFile = args[++i];
                    break;
                case "--timeout" when command == CliCommand.Run:
                    if (i + 1 >= args.Count || !double.TryParse(args[i + 1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var t) || t <= 0 || t > 86400)
                        return Fail("--timeout needs seconds, above 0 and at most 86400");
                    timeout = t;
                    i++;
                    break;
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
        if (fullscreen && headless) return Fail("--fullscreen and --headless cannot be used together");
        return new CliArguments
        {
            Fullscreen = fullscreen ? FullscreenChoice.Always : windowed ? FullscreenChoice.Never : FullscreenChoice.Program,
            Command = command, File = file, Release = release, NoWait = noWait, NoCompat3D = noCompat3D,
            PixelLighting = pixelLighting, Mute = mute, Refresh = refresh, CommandLine = commandLine,
            NetHost = netHost, NetJoin = netJoin, NetPort = netPort,
            Frames = frames, FixedTime = fixedTime, Shots = shots, ShotDirectory = shotDir, InputFile = inputFile,
            Headless = headless, Timeout = timeout, Json = json, DumpScene = dumps,
            Tweaks = tweaks, TweakFiles = tweakFiles, ListTweaks = listTweaks,
        };
    }

    /// <summary>bolt new game &lt;folder&gt; [--title &lt;text&gt;]. "game" is the only template so far.</summary>
    static CliArguments ParseNew(IReadOnlyList<string> args)
    {
        if (args.Count < 2 || args[1] != "game") return Fail("bolt new makes a game: bolt new game <folder> [--title <text>]");
        string? folder = null, title = null;
        for (var i = 2; i < args.Count; i++)
        {
            if (args[i] == "--title")
            {
                if (i + 1 >= args.Count || args[i + 1].Trim().Length == 0) return Fail("--title needs a text");
                title = args[++i].Trim();
            }
            else if (args[i].StartsWith('-')) return Fail($"unknown option '{args[i]}' for 'new'");
            else if (folder is not null) return Fail($"more than one folder given ('{folder}' and '{args[i]}')");
            else folder = args[i];
        }
        if (folder is null) return Fail("'new game' needs a folder name");
        if (title is not null && (title.Contains('"') || title.Contains('\n'))) return Fail("--title cannot hold a quote or a line break");
        return new CliArguments { Command = CliCommand.New, File = folder, Title = title };
    }

    static bool IsHelp(string arg) => arg is "--help" or "-h" or "help";
}
