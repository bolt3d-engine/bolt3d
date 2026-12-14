using Bolt.Blitz;
using Bolt.Blitz.NetGame;
using Bolt.Export;

namespace Bolt.Cli;

/// <summary>The <c>bolt</c> tool: <c>bolt run file.bb</c>, <c>bolt check file.bb</c>, <c>bolt export file.bb</c>, <c>bolt --help</c>. Everything it reads
/// and writes goes through the streams it is given, so that tests can run it without a process.</summary>
public static class BoltCli
{
    public const int ExitOk = 0, ExitCompileError = 1, ExitRuntimeError = 2, ExitInternalError = 70, ExitUsage = 64, ExitInterrupted = 130;

    /// <summary>The usage text; the default port is the net game's own constant.</summary>
    public static readonly string Usage = $"""
        Usage:
          bolt run <file.bb> [--release] [--no-wait] [--refresh <hz>] [--no-compat-3d] [--pixel-lighting]
                   [--mute] [--fullscreen | --windowed] [--net-host | --net-join <address>] [--net-port <n>]
                   [-- <command line for the program>]
          bolt check <file.bb> [--release]
        {ExportArguments.Usage}
          bolt --help

        run      Compiles the program and runs it in a window. Debug mode is the default: runtime errors show the
                 Blitz call stack, and Stop, Ctrl+C and Ctrl+Break pause the program at a debugger prompt on the console.
        check    Compiles only. Prints "ok", then "missing: <name>" for each command the program calls that is not
                 implemented yet.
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

        Exit codes: 0 the program ended, 1 compile error or file not found, 2 runtime error, 3 (export) a tool is missing
        or failed, 64 bad usage, 70 internal error, 130 ended by Ctrl+C.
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
        try { return Execute(args, stdin, stdout, stderr, hostFactory); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // A bug in the tool, the engine or a host: one line, the trace only when asked for.
            stderr.WriteLine($"bolt: internal error: {e.GetType().Name}: {e.Message}");
            if ((environment ?? Environment.GetEnvironmentVariable)("BOLT_TRACE") == "1") stderr.WriteLine(e.ToString());
            else stderr.WriteLine("Set the environment variable BOLT_TRACE=1 to see the stack trace.");
            return ExitInternalError;
        }
    }

    static int Execute(string[] args, TextReader stdin, TextWriter stdout, TextWriter stderr, Func<BlitzRunOptions, IBlitzHost?>? hostFactory)
    {
        var arguments = CliArguments.Parse(args);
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

        var file = Path.GetFullPath(arguments.File!);
        if (!File.Exists(file))
        {
            stderr.WriteLine($"bolt: file not found: {file}");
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

        ConsoleDebugger? debugger = null;
        if (arguments.Command == CliCommand.Run && options.Debug)
            options.Debugger = debugger = new ConsoleDebugger(stdin, stdout, new SourceLines(directory).Line, f => ShortName(directory, f));

        try
        {
            BlitzProgram program;
            try { program = BlitzProgram.Load(file, options); }
            catch (BlitzCompileException e)
            {
                stderr.WriteLine(e.Message);
                return ExitCompileError;
            }
            return arguments.Command == CliCommand.Check ? Check(program, stdout) : RunProgram(program, options, arguments, debugger, stdout, stderr, hostFactory);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            stderr.WriteLine("bolt: " + e.Message);
            return ExitCompileError;
        }
    }

    /// <summary>A source file as the debugger names it: relative to the main file's folder when it is inside it.</summary>
    static string ShortName(string directory, string file)
    {
        var relative = Path.GetRelativePath(directory, file);
        return relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative) ? file : relative;
    }

    static int Check(BlitzProgram program, TextWriter stdout)
    {
        stdout.WriteLine("ok");
        foreach (var name in program.CommandsMissing.Select(ProperName).Order(StringComparer.OrdinalIgnoreCase))
            stdout.WriteLine("missing: " + name);
        return ExitOk;
    }

    /// <summary>A command name as Blitz3D's command table writes it (CreateCamera), whatever case the program used.</summary>
    static string ProperName(string name) => CommandTable.Blitz3D.TryGet(name, out var command) ? command.Name : name;

    static int RunProgram(BlitzProgram program, BlitzRunOptions options, CliArguments arguments, ConsoleDebugger? debugger,
        TextWriter stdout, TextWriter stderr, Func<BlitzRunOptions, IBlitzHost?>? hostFactory)
    {
        var host = hostFactory?.Invoke(options);
        WindowHost? ownWindow = null;
        if (host is null) host = ownWindow = new WindowHost(options) { Transcript = stdout };
        if (arguments.NoWait && host is WindowHost window) window.WaitAtEnd = false;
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
        try
        {
            program.Run();
            return interrupted ? ExitInterrupted : ExitOk;
        }
        catch (BlitzRuntimeException e)
        {
            stderr.WriteLine(e.Message);
            foreach (var frame in e.BlitzStack)
                stderr.WriteLine(frame.Function.Length == 0 ? "  at main program" : $"  at {frame.Function} ({frame.Position.File}({frame.Position.Line}))");
            return ExitRuntimeError;
        }
        finally
        {
            Console.CancelKeyPress -= onCancel;
            ownWindow?.Dispose();
            stdout.Flush();
        }
    }
}
