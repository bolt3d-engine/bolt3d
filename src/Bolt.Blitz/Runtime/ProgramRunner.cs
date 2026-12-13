using System.Runtime.ExceptionServices;

namespace Bolt.Blitz;

/// <summary>Runs a <see cref="CompiledProgram"/>: the host, the run's <see cref="BlitzRuntime"/>, the process-wide slot,
/// the debugger, and the translation of failures into Blitz errors. It needs nothing from the parser, the binder or
/// expression trees, so a program that arrives already compiled runs through it too.
/// Before any compiled code runs, <see cref="Run"/> sets <c>ProgramState.Statement</c> to -1, resets the Gosub stack and
/// calls <c>DebugState.Begin</c>, in that order: those statics have no initialisers, so a run must set them itself.</summary>
internal sealed class ProgramRunner(CompiledProgram compiled, string mainFile, BlitzRunOptions options)
{
    // The runtime of this program's run in progress, for RequestPause; null when it is not running.
    BlitzRuntime? running;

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
    public void Run()
    {
        var ownHost = options.Host is null;
        var host = options.Host ?? new WindowHost(options);
        var runtime = new BlitzRuntime(host, options) { Debug = compiled.Debug, ProgramFile = mainFile };
        if (Interlocked.CompareExchange(ref ProgramState.Runtime, runtime, null) is not null)
        {
            runtime.Dispose();
            if (ownHost) ((WindowHost)host).Dispose();
            throw new InvalidOperationException("A Blitz program is already running in this process; only one runs at a time.");
        }
        var failed = true;
        var byEnd = false;
        try
        {
            ProgramState.Statement = -1;
            ProgramState.ResetGosubs();
            ProgramState.Program = compiled.NewProgram();
            runtime.Run = DebugState.Begin(compiled.DebugTables, compiled.Debug ? options.Debugger : null);
            Volatile.Write(ref running, runtime);
            (host as IDisplayHost)?.RunStarting(runtime);
            compiled.Main();
            failed = false;
        }
        catch (BlitzEndSignal)
        {
            byEnd = true;
            failed = false;
        }
        catch (BlitzEndException)
        {
            failed = false;
        }
        catch (DebuggerFailure f)
        {
            ExceptionDispatchInfo.Throw(f.InnerException!);
        }
        catch (BlitzRuntimeException e) when (e.Position is null)
        {
            e.Position = CurrentPosition();
            e.BlitzStack = CurrentStack();
            throw;
        }
        catch (IndexOutOfRangeException e)
        {
            // Release mode leaves the bounds check of a Dim array to the CLR; compiled code raises nothing else of the CLR's.
            throw new BlitzRuntimeException("Array index out of bounds", e) { Position = CurrentPosition(), BlitzStack = CurrentStack() };
        }
        catch (ShaderException e)
        {
            // The device could not compile or link one of the engine's shaders: nothing the program did, but no CLR
            // exception leaves a run for something that happens while a command works.
            throw new BlitzRuntimeException($"The graphics device could not build a shader: {e.Message}", e) { Position = CurrentPosition(), BlitzStack = CurrentStack() };
        }
        finally
        {
            Volatile.Write(ref running, null);
            runtime.Run = 0;
            DebugState.Finish();
            ProgramState.Program = null;
            ProgramState.ResetGosubs();
            Volatile.Write(ref ProgramState.Runtime, null); // the last write: from here another run may start
            try { End(host, runtime, failed, byEnd); }
            finally { if (ownHost) ((WindowHost)host).Dispose(); }
        }
    }

    /// <summary>Asks the running program to pause at its next statement (as <see cref="BlitzRuntime.RequestPause"/>).
    /// Thread-safe. Does nothing when the program is not running, was compiled in release mode, or has no debugger.</summary>
    public void RequestPause()
    {
        if (compiled.Debug) Volatile.Read(ref running)?.RequestPause();
    }

    /// <summary>The Blitz call stack at an error: debug mode keeps one, release mode none.</summary>
    IReadOnlyList<DebugFrame> CurrentStack() => compiled.Debug ? DebugState.Stack() : [];

    /// <summary>Tells the host and releases the run. After a failed run their own exceptions are dropped, so that the
    /// program's error is the one reported.</summary>
    static void End(IBlitzHost host, BlitzRuntime runtime, bool failed, bool byEnd)
    {
        (host as IDisplayHost)?.RunFinishing(failed);
        try { host.ProgramEnded(byEnd); }
        catch (BlitzEndException) { } // the program has ended already
        catch when (failed) { }
        finally
        {
            try { runtime.Dispose(); }
            catch when (failed) { }
        }
    }

    SourcePosition? CurrentPosition()
    {
        var id = ProgramState.Statement;
        return id >= 0 && id < compiled.Statements.Count ? compiled.Statements[id] : null;
    }
}
