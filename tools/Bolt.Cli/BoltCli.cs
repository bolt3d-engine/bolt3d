using Bolt.Blitz;

namespace Bolt.Cli;

/// <summary>The <c>bolt</c> tool: <c>bolt run file.bb</c>, <c>bolt check file.bb</c>, <c>bolt --help</c>. Everything it reads
/// and writes goes through the streams it is given, so that tests can run it without a process.</summary>
public static class BoltCli
{
    public const int ExitOk = 0, ExitCompileError = 1, ExitRuntimeError = 2, ExitInternalError = 70, ExitUsage = 64;

    public const string Usage = """
        Usage:
          bolt run <file.bb> [--release] [--no-wait] [--refresh <hz>] [-- <command line for the program>]
          bolt check <file.bb> [--release]
          bolt --help

        run      Compiles the program and runs it in a window. Debug mode is the default: runtime errors show the
                 Blitz call stack, and Stop, Ctrl+C and Ctrl+Break pause the program at a debugger prompt on the console.
        check    Compiles only. Prints "ok", then "missing: <name>" for each command the program calls that is not
                 implemented yet.

        Options:
          --release          No debug-mode checks and no debugger (faster). Stop does nothing; Ctrl+C ends the program.
          --no-wait          Close the window when the program ends without waiting for a key.
          --refresh <hz>     The rate Flip and VWait run at (default 60; 0 follows the monitor).
          -- <words...>      Everything after -- is the program's CommandLine(), joined by single spaces.

        Exit codes: 0 the program ended, 1 compile error or file not found, 2 runtime error, 64 bad usage.
        """;

    /// <param name="hostFactory">Makes the host the program runs on from its options; null (or a factory returning null):
    /// a window.</param>
    /// <returns>The exit code.</returns>
    public static int Run(string[] args, TextReader stdin, TextWriter stdout, TextWriter stderr,
        Func<BlitzRunOptions, IBlitzHost?>? hostFactory = null)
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
        foreach (var name in program.CommandsMissing.Order(StringComparer.Ordinal)) stdout.WriteLine("missing: " + name);
        return ExitOk;
    }

    static int RunProgram(BlitzProgram program, BlitzRunOptions options, CliArguments arguments, ConsoleDebugger? debugger,
        TextWriter stdout, TextWriter stderr, Func<BlitzRunOptions, IBlitzHost?>? hostFactory)
    {
        var host = hostFactory?.Invoke(options);
        WindowHost? ownWindow = null;
        if (host is null) host = ownWindow = new WindowHost(options) { Transcript = stdout };
        if (arguments.NoWait && host is WindowHost window) window.WaitAtEnd = false;
        options.Host = host;

        // In debug mode Ctrl+C and Ctrl+Break pause the program; while it is paused (or in release mode) they end the
        // process as usual: the window goes with it, without "Program has ended" and without closing the program's files.
        ConsoleCancelEventHandler? onCancel = null;
        if (debugger is not null)
        {
            onCancel = (_, e) =>
            {
                if (debugger.IsPaused) return;
                e.Cancel = true;
                program.RequestPause();
            };
            Console.CancelKeyPress += onCancel;
        }
        try
        {
            program.Run();
            return ExitOk;
        }
        catch (BlitzRuntimeException e)
        {
            stderr.WriteLine(e.Message);
            foreach (var frame in e.BlitzStack)
                stderr.WriteLine(frame.Function.Length == 0 ? "  at main program" : $"  at {frame.Function} ({frame.Position.File}({frame.Position.Line}))");
            return ExitRuntimeError;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            stderr.WriteLine("bolt: internal error: " + e);
            return ExitInternalError;
        }
        finally
        {
            if (onCancel is not null) Console.CancelKeyPress -= onCancel;
            ownWindow?.Dispose();
            stdout.Flush();
        }
    }
}
