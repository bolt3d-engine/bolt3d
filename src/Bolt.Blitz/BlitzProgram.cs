namespace Bolt.Blitz;

/// <summary>A compiled Blitz program, ready to run.</summary>
public sealed class BlitzProgram
{
    readonly ProgramRunner runner;

    BlitzProgram(BlitzRunOptions options, CompiledProgram compiled, string mainFile, IReadOnlyCollection<string> used, IReadOnlyCollection<string> missing)
    {
        runner = new ProgramRunner(compiled, mainFile, options);
        CommandsUsed = used;
        CommandsMissing = missing;
    }

    /// <summary>Parses, binds and compiles a program given as text; throws <see cref="BlitzCompileException"/>.</summary>
    /// <param name="fileName">The name used in positions and error messages.</param>
    /// <param name="readInclude">Returns the text of an Include path, or null when there is none.</param>
    public static BlitzProgram LoadFromText(string fileName, string source, BlitzRunOptions? options = null, Func<string, string?>? readInclude = null) =>
        Compile(ProgramLoader.LoadFromText(fileName, source, readInclude), options ?? new BlitzRunOptions());

    /// <summary>Reads, parses, binds and compiles a program and its Include files; throws <see cref="BlitzCompileException"/>.</summary>
    public static BlitzProgram Load(string mainFile, BlitzRunOptions? options = null) =>
        Compile(ProgramLoader.Load(mainFile), options ?? new BlitzRunOptions());

    /// <summary>Compiles what <see cref="ProgramLoader.Load(string, Func{string, string?})"/> loads, with <paramref name="read"/>
    /// standing in for the disk; throws <see cref="BlitzCompileException"/> as <see cref="Load"/> does.</summary>
    internal static BlitzProgram LoadWith(string mainFile, Func<string, string?> read, BlitzRunOptions? options = null) =>
        Compile(ProgramLoader.Load(mainFile, read), options ?? new BlitzRunOptions());

    /// <summary>The runtime commands the program calls (lower-cased).</summary>
    public IReadOnlyCollection<string> CommandsUsed { get; }

    /// <summary>The commands the program calls that Blitz3D has but this runtime does not implement yet (lower-cased);
    /// calling one is a runtime error.</summary>
    public IReadOnlyCollection<string> CommandsMissing { get; }

    static readonly Lazy<CommandRegistry> builtIn = new(() => new CommandRegistry(CommandRegistry.BuiltInClasses));

    /// <summary>Commands come from the options' classes, which may replace built-in commands of the same name, then the
    /// built-in ones; a name known only to Blitz3D's command table compiles to a call that fails. Two of the options'
    /// commands with one name are a compile error.</summary>
    static BlitzProgram Compile(ParsedProgram parsed, BlitzRunOptions options)
    {
        CommandRegistry own;
        try { own = new CommandRegistry(options.Commands.Distinct()); }
        catch (ArgumentException e) { throw new BlitzCompileException(e.Message, new SourcePosition(parsed.MainFile, 0, 0)); }
        var implementations = builtIn.Value.With(own);
        var commands = CommandTable.Blitz3D.Merge(implementations.All.Select(c => c.Signature));
        var bound = ProgramBinder.Bind(parsed, commands, implementations, options.Debug);
        var compiled = ProgramCompiler.Compile(bound);
        return new BlitzProgram(options, compiled, parsed.MainFile, bound.CommandsUsed, bound.Program.CommandsMissing.ToList());
    }

    /// <summary>Runs the program on the options' host until it ends; see <see cref="ProgramRunner.Run"/> for the whole
    /// contract. A runtime error is thrown as <see cref="BlitzRuntimeException"/> with the file and line of the failing
    /// statement; only one Blitz program runs at a time per process.</summary>
    public void Run() => runner.Run();

    /// <summary>Asks the running program to pause at its next statement (as <see cref="BlitzRuntime.RequestPause"/>).
    /// Thread-safe. Does nothing when the program is not running, was compiled in release mode, or has no debugger.</summary>
    public void RequestPause() => runner.RequestPause();
}
