using System.ComponentModel;

namespace Bolt.Blitz;

/// <summary>What a printed program's debugger shows, in the terms printed code can build: the name of each scope, the
/// parameters and locals of each in the order of its snapshot array, and the globals, each read through a delegate.
/// Only a program printed in debug mode (the test suites) has one; printed code only constructs it.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class PrintedDebug(string[] scopeNames, (string Name, TypeTag Tag)[][] locals, (string Name, TypeTag Tag, Func<object?> Read)[] globals)
{
    internal string[] ScopeNames { get; } = scopeNames;
    internal (string Name, TypeTag Tag)[][] Locals { get; } = locals;
    internal (string Name, TypeTag Tag, Func<object?> Read)[] Globals { get; } = globals;
}

/// <summary>What printed C# hands to the runtime: the main program, the function that readies a run's storage, the source
/// files and the position of each statement id, and whether it was printed in debug mode. <see cref="Run"/> runs it
/// through the same <c>ProgramRunner</c> as a program that is compiled, so the host, the errors and the debugger behave
/// the same.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class PrintedProgram
{
    readonly string mainFile;

    /// <param name="main">The main program.</param>
    /// <param name="newRun">Readies the program's storage for a run (printed storage is static): globals zeroed, arrays
    /// empty, lists and Data reader new.</param>
    /// <param name="files">The source files, relative to the main program's folder with <c>/</c>; the main one first.</param>
    /// <param name="positions">Three numbers per statement id: file index, line, column.</param>
    /// <param name="debug">Whether the code keeps the debug-mode checks and call stack.</param>
    /// <param name="tables">What the debugger shows; null gives an empty table.</param>
    public PrintedProgram(Action main, Action newRun, string[] files, ReadOnlySpan<int> positions, bool debug, PrintedDebug? tables = null)
    {
        mainFile = files[0];
        var statements = new SourcePosition[positions.Length / 3];
        for (var i = 0; i < statements.Length; i++)
            statements[i] = new SourcePosition(files[positions[i * 3]], positions[i * 3 + 1], positions[i * 3 + 2]);
        var debugTables = tables is null
            ? new DebugTables([], [], [], statements)
            : new DebugTables(tables.ScopeNames,
                tables.Locals.Select(scope => (IReadOnlyList<DebugLocal>)scope.Select(l => new DebugLocal(l.Name, l.Tag)).ToArray()).ToArray(),
                tables.Globals.Select(g => new DebugGlobal(g.Name, g.Tag, g.Read)).ToArray(),
                statements);
        Compiled = new CompiledProgram(main, statements, () => { newRun(); return new object(); }, debug, debugTables);
    }

    internal CompiledProgram Compiled { get; }

    /// <summary>Runs the program once, with the contract of <see cref="BlitzProgram.Run"/>.</summary>
    public void Run(BlitzRunOptions options) => new ProgramRunner(Compiled, mainFile, options).Run();
}
