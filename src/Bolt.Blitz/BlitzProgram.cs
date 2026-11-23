namespace Bolt.Blitz;

/// <summary>A compiled Blitz program, ready to run.</summary>
public sealed class BlitzProgram
{
    readonly BlitzRunOptions options;
    readonly CompiledProgram compiled;

    BlitzProgram(BlitzRunOptions options, CompiledProgram compiled, IReadOnlyCollection<string> used, IReadOnlyCollection<string> missing)
    {
        this.options = options;
        this.compiled = compiled;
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

    /// <summary>The runtime commands the program calls (lower-cased).</summary>
    public IReadOnlyCollection<string> CommandsUsed { get; }

    /// <summary>The commands the program calls that Blitz3D has but this runtime does not implement yet (lower-cased);
    /// calling one is a runtime error.</summary>
    public IReadOnlyCollection<string> CommandsMissing { get; }

    /// <summary>Commands come from the options' classes and the built-in ones; a name known only to Blitz3D's command
    /// table compiles to a call that fails.</summary>
    static BlitzProgram Compile(ParsedProgram parsed, BlitzRunOptions options)
    {
        var implementations = new CommandRegistry(options.Commands.Concat(CommandRegistry.BuiltInClasses).Distinct());
        var commands = CommandTable.Blitz3D.Merge(implementations.All.Select(c => c.Signature));
        var bound = ProgramBinder.Bind(parsed, commands, implementations);
        var compiled = ProgramCompiler.Compile(bound);
        return new BlitzProgram(options, compiled, bound.CommandsUsed, bound.Program.CommandsMissing.ToList());
    }

    /// <summary>Runs the program on the options' host (a <see cref="ConsoleHost"/> when none) until it ends. A runtime
    /// error is thrown as <see cref="BlitzRuntimeException"/> with the file and line of the failing statement. The host's
    /// ProgramEnded is called once, also after an error. Only one Blitz program runs at a time per process; running a
    /// second while one runs throws <see cref="InvalidOperationException"/>.</summary>
    public void Run()
    {
        var host = options.Host ?? new ConsoleHost();
        var runtime = new BlitzRuntime(host, options);
        if (Interlocked.CompareExchange(ref ProgramState.Runtime, runtime, null) is not null)
            throw new InvalidOperationException("A Blitz program is already running in this process; only one runs at a time.");
        try
        {
            ProgramState.Statement = -1;
            using (BlitzRuntime.Enter(runtime))
                compiled.Main();
        }
        catch (BlitzRuntimeException e) when (e.Position is null)
        {
            e.Position = CurrentPosition();
            throw;
        }
        catch (Exception e) when (BlitzMessage(e) is { } message)
        {
            throw new BlitzRuntimeException(message, e) { Position = CurrentPosition() };
        }
        finally
        {
            ProgramState.Runtime = null;
            host.ProgramEnded(false);
        }
    }

    /// <summary>What Blitz3D reports for the CLR errors compiled code and commands can raise.</summary>
    static string? BlitzMessage(Exception e) => e switch
    {
        NullReferenceException => "Object does not exist",
        IndexOutOfRangeException => "Array index out of bounds",
        DivideByZeroException => "Integer divide by zero",
        _ => null,
    };

    SourcePosition? CurrentPosition()
    {
        var id = ProgramState.Statement;
        return id >= 0 && id < compiled.Statements.Count ? compiled.Statements[id] : null;
    }
}
