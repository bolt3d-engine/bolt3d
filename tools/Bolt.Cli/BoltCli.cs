using Bolt.Blitz;
using Bolt.Blitz.NetGame;
using Bolt.Export;

namespace Bolt.Cli;

/// <summary>The <c>bolt</c> tool: <c>bolt run file.bb</c>, <c>bolt check file.bb</c>, <c>bolt export file.bb</c>, <c>bolt --help</c>. Everything it reads
/// and writes goes through the streams it is given, so that tests can run it without a process.</summary>
public static class BoltCli
{
    public const int ExitOk = 0, ExitCompileError = 1, ExitRuntimeError = 2, ExitInternalError = 70, ExitUsage = 64, ExitInterrupted = 130,
        ExitTimeout = 124;

    /// <summary>The usage text; the default port is the net game's own constant.</summary>
    public static readonly string Usage = $"""
        Usage:
          bolt run <file.bb> [--release] [--no-wait] [--refresh <hz>] [--no-compat-3d] [--pixel-lighting]
                   [--mute] [--fullscreen | --windowed] [--net-host | --net-join <address>] [--net-port <n>]
                   [--frames <n>] [--fixed-time] [--shot <frames>] [--shot-dir <folder>] [--input <script>]
                   [--headless] [--timeout <seconds>] [--dump-scene <frames>] [--json]
                   [--tweak <name>=<value>]... [--tweaks <file>]...
                   [-- <command line for the program>]
          bolt check <file.bb> [--release] [--tweaks] [--json]
        {ExportArguments.Usage}
          bolt new game <folder> [--title <text>]
          bolt help [<Command> | <category> | topics | agents | cli | differences | export]
          bolt --help

        run      Compiles the program and runs it in a window. Debug mode is the default: runtime errors show the
                 Blitz call stack, and Stop, Ctrl+C and Ctrl+Break pause the program at a debugger prompt on the console.
        check    Compiles only. Prints "ok", then "missing: <name>" for each command the program calls that is not
                 implemented yet, then "warning: file(line,col): text [code]" for likely mistakes (no WorldGravity,
                 no UpdateWorld, music played once...). A compile error may be followed by "hint: ...".
        new      Makes a new game from the template: a menu, settings saved to a file, credits, pause, a small 3D game
                 and an autotest that plays it (README.md in the new folder says how to check it).
        help     bolt help EntityBody prints a command's signature and its help page; bolt help physics-3d a category
                 and its commands; bolt help topics lists the rest (language pages, tutorials, the agents guide).
                 Graphics, Input, String and Text are commands and categories: bolt help category graphics.
        {ExportArguments.HelpText}

        Options of run and check:
          --release          No debug-mode checks and no debugger (faster). Stop does nothing; Ctrl+C ends the program.
          --no-wait          Close the window when the program ends without waiting for a key.
          --refresh <hz>     The rate Flip and VWait run at (default 60, at most 1000; 0 follows the monitor).
          --no-compat-3d     3D without Blitz3D's limits: textures keep their size (not stretched to powers of two)
                             and up to 32 lights count (not 8).
          --pixel-lighting   3D lighting computed per pixel instead of per vertex.
          --mute             No sound: sounds and music play silently (they still end on time).
          --fullscreen       Every Graphics covers the screen, whatever its mode. Alt+Enter switches to a window and back.
          --windowed         Every Graphics opens a window, also mode 1 (fullscreen). Alt+Enter is an ordinary key.
          --net-host         StartNetGame hosts a game without searching for one.
          --net-join <address>
                             StartNetGame joins the game at that address (ip or host name, with an optional :port)
                             without searching.
          --net-port <n>     The first port the net game commands use (default {NetLimits.DefaultPort}).
          -- <words...>      Everything after -- is the program's CommandLine(), joined by single spaces.

        Unattended runs (for tests and coding agents; each implies --no-wait). A frame is one Flip:
          --frames <n>       End the program (exit 0) right after frame n.
          --fixed-time       A virtual clock: MilliSecs, Delay, timers, Flip and VWait advance 1/60 s per frame
                             without waiting, so runs repeat exactly and go as fast as the machine allows.
          --shot <frames>    Save these frames as PNG: 60,300 or 10-20 or 0-600/60 (every 60th).
          --shot-dir <folder>
                             Where shots go (frame-000060.png...); default the program's folder.
          --input <script>   Keys and mouse by frame, one per line: "120 key space press", "+10 key esc down",
                             "300 mouse 320,240 click", "400 type hello", "500 close".
          --headless         Never show the window (drawing still happens, off screen).
          --dump-scene <frames>
                             After these frames, list every 3D entity: handle, class, name, position, rotation,
                             body velocity and mass, hidden, parent (in the JSON with --json).
          --timeout <s>      Stop the program after s seconds of real time (exit 124), printing where it was.
          --tweak <name>=<value>
                             Set a tweak (Tweak, TweakInt, TweakOn) for this run; give it as often as needed.
          --tweaks <file>    Read tweak values from a file of name = value lines (after --tweak, before tweaks.cfg).
                             With check: list every tweak in the program with its default, range and place.
          --json             (run and check) One JSON object on standard output: errors with file, line, column,
                             code and message (and hint or stack), warnings, missing commands, frames, shots,
                             what the program printed, and the standard error lines.

        Exit codes: 0 the program ended, 1 compile error or file not found, 2 runtime error, 3 (export) a tool is missing
        or failed, 64 bad usage, 69 no display to open a window on, 70 internal error, 124 --timeout, 130 ended by Ctrl+C.
        """;

    /// <param name="hostFactory">Makes the host the program runs on from its options; null (or a factory returning null):
    /// a window.</param>
    /// <param name="environment">Reads an environment variable (BOLT_TRACE); null: the process's.</param>
    /// <param name="exportHost">What <c>bolt export</c> uses of the computer; null: the real one, asking questions only
    /// when standard input is not redirected.</param>
    /// <returns>The exit code.</returns>
    public static int Run(string[] args, TextReader stdin, TextWriter stdout, TextWriter stderr,
        Func<BlitzRunOptions, IBlitzHost?>? hostFactory = null, Func<string, string?>? environment = null, ExportHost? exportHost = null)
    {
        if (args.Length > 0 && args[0] == "export")
            return ExportCommand.Run(args[1..], stdin, stdout, stderr,
                exportHost ?? new ExportHost { Interactive = !Console.IsInputRedirected, Environment = environment ?? Environment.GetEnvironmentVariable });
        if (!WantsJson(args)) return RunReported(args, stdin, stdout, stderr, hostFactory, environment, null);

        // --json: the program's text and every line for standard error are kept, then printed inside one JSON object.
        var report = new RunReport { Command = args[0] };
        var output = new StringWriter { NewLine = "\n" };
        var log = new StringWriter { NewLine = "\n" };
        var savedError = Console.Error;
        Console.SetError(log);   // DebugLog and Bolt's own warnings write to Console.Error
        int exit;
        try { exit = RunReported(args, stdin, output, log, hostFactory, environment, report); }
        finally { Console.SetError(savedError); }
        var directory = report.File is { } f ? Path.GetDirectoryName(f)! : Directory.GetCurrentDirectory();
        stdout.WriteLine(report.ToJson(exit, output.ToString(), log.ToString(), name => ShortName(directory, name)));
        stdout.Flush();
        return exit;
    }

    /// <summary>Whether the arguments ask run or check for JSON (--json before any "--").</summary>
    static bool WantsJson(string[] args)
    {
        if (args.Length == 0 || args[0] is not ("run" or "check")) return false;
        foreach (var a in args.Skip(1))
        {
            if (a == "--") return false;
            if (a == "--json") return true;
        }
        return false;
    }

    static int RunReported(string[] args, TextReader stdin, TextWriter stdout, TextWriter stderr,
        Func<BlitzRunOptions, IBlitzHost?>? hostFactory, Func<string, string?>? environment, RunReport? report)
    {
        try { return Execute(args, stdin, stdout, stderr, hostFactory, environment ?? Environment.GetEnvironmentVariable, report); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // A bug in the tool, the engine or a host: one line, the trace only when asked for.
            stderr.WriteLine($"bolt: internal error: {e.GetType().Name}: {e.Message}");
            if ((environment ?? Environment.GetEnvironmentVariable)("BOLT_TRACE") == "1") stderr.WriteLine(e.ToString());
            else stderr.WriteLine("Set the environment variable BOLT_TRACE=1 to see the stack trace.");
            return ExitInternalError;
        }
    }

    static int Execute(string[] args, TextReader stdin, TextWriter stdout, TextWriter stderr, Func<BlitzRunOptions, IBlitzHost?>? hostFactory,
        Func<string, string?> environment, RunReport? report)
    {
        var arguments = CliArguments.Parse(args);
        if (arguments is { Command: CliCommand.Help, HelpTopic: { } topic })
            return CliHelp.Write(topic, stdout, stderr, environment);
        if (arguments.Command == CliCommand.New)
            return GameTemplate.Create(arguments.File!, arguments.Title, stdout, stderr);
        if (arguments.Command == CliCommand.Help)
        {
            stdout.WriteLine(Usage);
            return ExitOk;
        }
        if (arguments.Error is { } error)
        {
            stderr.WriteLine("bolt: " + error);
            stderr.WriteLine(Usage);
            return ExitUsage;
        }

        if (arguments is { Command: CliCommand.Run, Headless: true } && hostFactory is null)
        {
            switch (HeadlessLauncher.Decide(OperatingSystem.IsLinux(), Environment.GetEnvironmentVariable, HeadlessLauncher.FindOnPath))
            {
                case HeadlessLauncher.Plan.UseXvfb:
                    stdout.Flush();
                    return HeadlessLauncher.RunUnderXvfb(HeadlessLauncher.FindOnPath("xvfb-run")!, args);
                case HeadlessLauncher.Plan.NoDisplay:
                    stderr.WriteLine("bolt: " + HeadlessLauncher.NoDisplayMessage);
                    return HeadlessLauncher.ExitNoDisplay;
            }
        }

        var file = Path.GetFullPath(arguments.File!);
        if (report is not null) report.File = file;
        if (!File.Exists(file))
        {
            stderr.WriteLine($"bolt: file not found: {file}");
            report?.Errors.Add(new(file, 0, 0, "file-not-found", "file not found"));
            return ExitCompileError;
        }
        var directory = Path.GetDirectoryName(file)!;
        var options = new BlitzRunOptions
        {
            Debug = !arguments.Release,
            CommandLine = arguments.CommandLine,
            WorkingDirectory = directory,
        };
        if (arguments.Refresh is { } hz) options.RefreshRate = hz;
        options.Compatibility3D = !arguments.NoCompat3D;
        options.PixelLighting = arguments.PixelLighting;
        options.Mute = arguments.Mute;
        options.Fullscreen = arguments.Fullscreen;
        if (arguments.NetHost) options.NetGame.Start = NetGameStart.Host;
        if (arguments.NetJoin is { } address)
        {
            options.NetGame.Start = NetGameStart.Join;
            options.NetGame.JoinAddress = address;
        }
        if (arguments.NetPort is { } port) options.NetGame.Port = port;
        foreach (var (name, value) in arguments.Tweaks) options.Tweaks.Overrides[name] = value;
        foreach (var tweakFile in arguments.TweakFiles)
        {
            var full = Path.GetFullPath(tweakFile);
            if (!File.Exists(full))
            {
                stderr.WriteLine($"bolt: --tweaks: file not found: {full}");
                return ExitUsage;
            }
            options.Tweaks.Files.Add(full);
        }
        if (report is not null) report.Tweaks = options.Tweaks;
        if (ConfigureControl(arguments, options, stderr) is { } bad) return bad;
        options.Control.Report = report is not null ? report.Scenes : stdout;

        ConsoleDebugger? debugger = null;
        if (arguments.Command == CliCommand.Run && options.Debug)
            options.Debugger = debugger = new ConsoleDebugger(stdin, stdout, new SourceLines(directory).Line, f => ShortName(directory, f));
        if (arguments.Command == CliCommand.Run && arguments.Timeout is not null && options.Debug)
            options.Debugger = new TimeoutDebugger(options.Debugger, stderr);

        try
        {
            BlitzProgram program;
            try { program = BlitzProgram.Load(file, options); }
            catch (BlitzCompileException e)
            {
                stderr.WriteLine(e.Message);
                var hint = HintFor(e, directory);
                if (hint is not null) stderr.WriteLine("hint: " + hint);
                report?.Errors.Add(new(e.Position.File, e.Position.Line, e.Position.Column, "compile", e.Text, hint));
                return ExitCompileError;
            }
            return arguments.Command == CliCommand.Check ? Check(program, stdout, directory, report, arguments.ListTweaks)
                : RunProgram(program, options, arguments, debugger, stdout, stderr, hostFactory, report);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            stderr.WriteLine("bolt: " + e.Message);
            return ExitCompileError;
        }
    }

    /// <summary>The options for unattended runs (frames, time, shots, input, headless, timeout); an exit code when they
    /// cannot be used (an input script that does not read).</summary>
    static int? ConfigureControl(CliArguments arguments, BlitzRunOptions options, TextWriter stderr)
    {
        var control = options.Control;
        control.FrameLimit = arguments.Frames;
        control.FixedTime = arguments.FixedTime;
        control.Headless = arguments.Headless;
        foreach (var f in arguments.Shots) control.ShotFrames.Add(f);
        foreach (var f in arguments.DumpScene) control.DumpSceneFrames.Add(f);
        control.DumpJson = arguments.Json;
        if (arguments.ShotDirectory is { } dir) control.ShotDirectory = Path.GetFullPath(dir);
        control.Notes = stderr;
        if (arguments.Headless) options.Fullscreen = FullscreenChoice.Never;
        if (arguments.InputFile is { } inputFile)
        {
            var path = Path.GetFullPath(inputFile);
            if (!File.Exists(path))
            {
                stderr.WriteLine($"bolt: input script not found: {path}");
                return ExitUsage;
            }
            try { control.Input = InputScript.Parse(File.ReadAllText(path), Path.GetFileName(path)); }
            catch (FormatException e)
            {
                stderr.WriteLine("bolt: " + e.Message);
                return ExitUsage;
            }
        }
        return null;
    }

    /// <summary>The hint after a compile error (see <see cref="CompileHints"/>), looking for arrays' Dims in the .bb files
    /// beside the program.</summary>
    internal static string? HintFor(BlitzCompileException e, string directory)
    {
        static string? Read(string f) { try { return File.Exists(f) ? File.ReadAllText(f) : null; } catch (IOException) { return null; } }
        var files = Directory.EnumerateFiles(directory, "*.bb", SearchOption.AllDirectories).Take(200).Prepend(e.Position.File);
        return CompileHints.For(e, Read, files);
    }

    /// <summary>A source file as the debugger names it: relative to the main file's folder when it is inside it.</summary>
    static string ShortName(string directory, string file)
    {
        var relative = Path.GetRelativePath(directory, file);
        return relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative) ? file : relative;
    }

    static int Check(BlitzProgram program, TextWriter stdout, string directory, RunReport? report, bool listTweaks = false)
    {
        stdout.WriteLine("ok");
        foreach (var name in program.CommandsMissing.Select(ProperName).Order(StringComparer.OrdinalIgnoreCase))
        {
            stdout.WriteLine("missing: " + name);
            report?.Missing.Add(name);
        }
        foreach (var warning in BlitzLint.Check(program.SourceFiles))
        {
            stdout.WriteLine("warning: " + (warning with { File = ShortName(directory, warning.File) }));
            report?.Warnings.Add(warning);
        }
        if (listTweaks)
        {
            var sites = BlitzLint.Tweaks(program.SourceFiles);
            foreach (var site in sites)
            {
                var range = site.Kind == TweakKind.Switch ? "on or off" : $"{site.Low} to {site.High}";
                stdout.WriteLine($"tweak: {site.Name ?? "?"} = {site.Default} ({range}) {ShortName(directory, site.File)}({site.Line},{site.Column})");
            }
            if (report is not null) report.TweakSites = [.. sites];
        }
        if (report is not null) report.Result = "ok";
        return ExitOk;
    }

    /// <summary>A command name as Blitz3D's command table writes it (CreateCamera), whatever case the program used.</summary>
    static string ProperName(string name) => CommandTable.Blitz3D.TryGet(name, out var command) ? command.Name : name;

    static int RunProgram(BlitzProgram program, BlitzRunOptions options, CliArguments arguments, ConsoleDebugger? debugger,
        TextWriter stdout, TextWriter stderr, Func<BlitzRunOptions, IBlitzHost?>? hostFactory, RunReport? report)
    {
        if (report is not null)
            report.Warnings.AddRange(BlitzLint.Check(program.SourceFiles));
        var host = hostFactory?.Invoke(options);
        WindowHost? ownWindow = null;
        if (host is null) host = ownWindow = new WindowHost(options) { Transcript = stdout };
        if ((arguments.NoWait || arguments.Unattended) && host is WindowHost window) window.WaitAtEnd = false;
        options.Host = host;

        // Ctrl+C and Ctrl+Break: see CancelPolicy. Ending the program means closing its window as if the user had; if
        // that does not end it (a host without a window, a program not asking the window for events) the process leaves
        // after a few seconds.
        var policy = new CancelPolicy(debugger is not null, () => Environment.TickCount64);
        var interrupted = false;
        ConsoleCancelEventHandler onCancel = (_, e) =>
        {
            e.Cancel = true;
            switch (policy.OnCancel(debugger?.IsPaused ?? false, debugger?.PauseCount ?? 0))
            {
                case CancelAction.RequestPause:
                    program.RequestPause();
                    break;
                case CancelAction.EndProgram:
                    interrupted = true;
                    (host as WindowHost)?.InjectForcedClose();   // no AppTitle close prompt: Ctrl+C is the answer
                    _ = Task.Delay(TimeSpan.FromSeconds(3)).ContinueWith(_ => Environment.Exit(ExitInterrupted));
                    break;
                default:
                    Environment.Exit(ExitInterrupted);
                    break;
            }
        };
        Console.CancelKeyPress += onCancel;
        var timedOut = false;
        var finished = false;
        using var timer = arguments.Timeout is { } seconds ? new Timer(_ =>
        {
            timedOut = true;
            if (options.Debugger is TimeoutDebugger watch) watch.Expire(seconds);
            if (options.Debug) program.RequestPause();
            // Not at a statement (waiting in WaitKey, Delay...), or release mode: end it as Ctrl+C would.
            _ = Task.Delay(options.Debug ? 1000 : 0).ContinueWith(_ =>
            {
                if (Volatile.Read(ref finished)) return;
                stderr.WriteLine($"bolt: timed out after {seconds.ToString(System.Globalization.CultureInfo.InvariantCulture)} s (--timeout)");
                stderr.Flush();
                (host as WindowHost)?.InjectForcedClose();
            });
            _ = Task.Delay(TimeSpan.FromSeconds(options.Debug ? 5 : 4)).ContinueWith(_ => { if (!Volatile.Read(ref finished)) Environment.Exit(ExitTimeout); });
        }, null, TimeSpan.FromSeconds(seconds), Timeout.InfiniteTimeSpan) : null;
        try
        {
            program.Run();
            if (report is not null && options.Control.FrameLimitReached && !timedOut) report.Result = "frame-limit";
            return timedOut ? ExitTimeout : interrupted ? ExitInterrupted : options.Control.ExitCode ?? ExitOk;
        }
        catch (BlitzRuntimeException e)
        {
            report?.Errors.Add(new(e.Position?.File ?? program.SourceFiles[0], e.Position?.Line ?? 0, 0, "runtime", e.BlitzMessage,
                Stack: e.BlitzStack));
            stderr.WriteLine(e.Message);
            foreach (var frame in e.BlitzStack)
                stderr.WriteLine(frame.Function.Length == 0 ? "  at main program" : $"  at {frame.Function} ({frame.Position.File}({frame.Position.Line}))");
            return ExitRuntimeError;
        }
        catch (Exception e) when (ownWindow is not null && HeadlessLauncher.MeansNoDisplay(e))
        {
            stderr.WriteLine("bolt: " + HeadlessLauncher.NoDisplayMessage);
            stderr.WriteLine("  (" + e.Message + ")");
            return HeadlessLauncher.ExitNoDisplay;
        }
        finally
        {
            Volatile.Write(ref finished, true);
            foreach (var name in options.Tweaks.UnusedOverrides)
                stderr.WriteLine($"bolt: --tweak {name}: the program never asked for this tweak");
            if (report is not null && host is WindowHost)
            {
                report.Frames = options.Control.Frames;
                report.Shots.AddRange(options.Control.ShotsSaved);
            }
            Console.CancelKeyPress -= onCancel;
            ownWindow?.Dispose();
            stdout.Flush();
        }
    }
}
