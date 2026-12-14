using System.Diagnostics.CodeAnalysis;

namespace Bolt.Blitz;

/// <summary>A compiled Blitz program, ready to run.</summary>
public sealed class BlitzProgram
{
    readonly ProgramRunner runner;

    BlitzProgram(BlitzRunOptions options, CompiledProgram compiled, string mainFile, IReadOnlyCollection<string> used, IReadOnlyCollection<string> missing,
        IReadOnlyList<string> files)
    {
        SourceFiles = files;
        runner = new ProgramRunner(compiled, mainFile, options);
        CommandsUsed = used;
        CommandsMissing = missing;
    }

    /// <summary>Parses, binds and compiles a program given as text; throws <see cref="BlitzCompileException"/>.</summary>
    /// <param name="fileName">The name used in positions and error messages.</param>
    /// <param name="readInclude">Returns the text of an Include path, or null when there is none.</param>
    [RequiresDynamicCode(CompilingHalf.Message)]
    [RequiresUnreferencedCode(CompilingHalf.Message)]
    public static BlitzProgram LoadFromText(string fileName, string source, BlitzRunOptions? options = null, Func<string, string?>? readInclude = null) =>
        Compile(ProgramLoader.LoadFromText(fileName, source, readInclude), options ?? new BlitzRunOptions());

    /// <summary>Reads, parses, binds and compiles a program and its Include files; throws <see cref="BlitzCompileException"/>.</summary>
    [RequiresDynamicCode(CompilingHalf.Message)]
    [RequiresUnreferencedCode(CompilingHalf.Message)]
    public static BlitzProgram Load(string mainFile, BlitzRunOptions? options = null) =>
        Compile(ProgramLoader.Load(mainFile), options ?? new BlitzRunOptions());

    /// <summary>Compiles what <see cref="ProgramLoader.Load(string, Func{string, string?})"/> loads, with <paramref name="read"/>
    /// standing in for the disk; throws <see cref="BlitzCompileException"/> as <see cref="Load"/> does.</summary>
    [RequiresDynamicCode(CompilingHalf.Message)]
    [RequiresUnreferencedCode(CompilingHalf.Message)]
    internal static BlitzProgram LoadWith(string mainFile, Func<string, string?> read, BlitzRunOptions? options = null) =>
        Compile(ProgramLoader.Load(mainFile, read), options ?? new BlitzRunOptions());

    /// <summary>Every source file of the program, the main file first, then its Include files.</summary>
    public IReadOnlyList<string> SourceFiles { get; }

    /// <summary>The runtime commands the program calls (lower-cased).</summary>
    public IReadOnlyCollection<string> CommandsUsed { get; }

    /// <summary>The commands the program calls that Blitz3D has but this runtime does not implement yet (lower-cased);
    /// calling one is a runtime error.</summary>
    public IReadOnlyCollection<string> CommandsMissing { get; }

    /// <summary>Commands come from the options' classes, which may replace built-in commands of the same name, then the
    /// built-in ones; a name known only to Blitz3D's command table compiles to a call that fails. Two of the options'
    /// commands with one name are a compile error.</summary>
    [RequiresDynamicCode(CompilingHalf.Message)]
    [RequiresUnreferencedCode(CompilingHalf.Message)]
    static BlitzProgram Compile(ParsedProgram parsed, BlitzRunOptions options)
    {
        var bound = Bind(parsed, options);
        var compiled = Backend(bound);
        return new BlitzProgram(options, compiled, parsed.MainFile, bound.CommandsUsed, bound.Program.CommandsMissing.ToList(), parsed.Files);
    }

    /// <summary>The binding half of loading: merges the options' commands with the built-in ones and binds the program.
    /// Two of the options' commands with one name are a compile error.</summary>
    [RequiresDynamicCode(CompilingHalf.Message)]
    [RequiresUnreferencedCode(CompilingHalf.Message)]
    internal static BoundProgram Bind(ParsedProgram parsed, BlitzRunOptions options)
    {
        CommandRegistry own;
        try { own = new CommandRegistry(options.Commands.Distinct()); }
        catch (ArgumentException e) { throw new BlitzCompileException(e.Message, new SourcePosition(parsed.MainFile, 0, 0)); }
        var implementations = CommandRegistry.BuiltIn.With(own);
        var commands = CommandTable.Blitz3D.Merge(implementations.All.Select(c => c.Signature));
        return ProgramBinder.Bind(parsed, commands, implementations, options.Debug);
    }

    /// <summary>What turns a bound program into a <see cref="CompiledProgram"/> when a program is loaded: the expression
    /// compiler by default. Process-wide and for tests only (they swap it to run the suites through another back end and
    /// put it back); nothing in the product sets it. Tests that swap and restore it must not run beside each other
    /// (put them in a non-parallel collection); setting it once before any test runs is fine.</summary>
    internal static Func<BoundProgram, CompiledProgram> Backend
    {
        [RequiresDynamicCode(CompilingHalf.Message)]
        [RequiresUnreferencedCode(CompilingHalf.Message)]
        get => backend ??= ProgramCompiler.Compile;
        set => backend = value;
    }

    static Func<BoundProgram, CompiledProgram>? backend;

    /// <summary>Runs the program on the options' host until it ends; with no host, on a new <see cref="WindowHost"/> that is
    /// disposed (its window closed) when the run ends. On a WindowHost the run opens the window before the program starts,
    /// so Run must be called on the thread that owns the engine's windows. Every run
    /// starts clean: globals 0, 0.0 or "", no Gosub pending; the code itself was compiled once, when loaded. A runtime
    /// error is thrown as <see cref="BlitzRuntimeException"/> with the file and line of the failing statement; any other
    /// exception (a bug in a command or in the host) leaves Run as itself. The host's ProgramEnded is called once: with
    /// true when the End command stopped the program, with false when it ran to its end, failed, or the host ended it by
    /// throwing <see cref="BlitzEndException"/>; then the run's <see cref="BlitzRuntime"/> is disposed (open files and
    /// handles are released); neither replaces the program's own error. Only one Blitz program runs at a time per process;
    /// running a second while one runs throws <see cref="InvalidOperationException"/> (the process-wide slot is released
    /// before ProgramEnded is called, so the host may start another run from there). In debug mode the options'
    /// <see cref="BlitzRunOptions.Debugger"/> is called when the program pauses; an exception it throws ends the run like
    /// an error and leaves Run as itself (except <see cref="BlitzEndException"/>, which ends it as the host would). Every
    /// run starts unpaused.</summary>
    public void Run() => runner.Run();

    /// <summary>Asks the running program to pause at its next statement (as <see cref="BlitzRuntime.RequestPause"/>).
    /// Thread-safe. Does nothing when the program is not running, was compiled in release mode, or has no debugger.</summary>
    public void RequestPause() => runner.RequestPause();
}
