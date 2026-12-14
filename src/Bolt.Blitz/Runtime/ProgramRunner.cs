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

    /// <summary>One run of the program; the contract is that of <see cref="BlitzProgram.Run"/>.</summary>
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
        BlitzRuntimeException? error = null;   // the Blitz error the run fails with, for the host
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
        catch (BlitzRuntimeException e)
        {
            if (e.Position is null)
            {
                e.Position = CurrentPosition();
                e.BlitzStack = CurrentStack();
            }
            error = e;
            throw;
        }
        catch (IndexOutOfRangeException e)
        {
            // Release mode leaves the bounds check of a Dim array to the CLR; compiled code raises nothing else of the CLR's.
            throw error = new BlitzRuntimeException("Array index out of bounds", e) { Position = CurrentPosition(), BlitzStack = CurrentStack() };
        }
        catch (ShaderException e)
        {
            // The device could not compile or link one of the engine's shaders: nothing the program did, but no CLR
            // exception leaves a run for something that happens while a command works.
            throw error = new BlitzRuntimeException($"The graphics device could not build a shader: {e.Message}", e) { Position = CurrentPosition(), BlitzStack = CurrentStack() };
        }
        finally
        {
            Volatile.Write(ref running, null);
            runtime.Run = 0;
            DebugState.Finish();
            ProgramState.Program = null;
            ProgramState.ResetGosubs();
            Volatile.Write(ref ProgramState.Runtime, null); // the last write: from here another run may start
            try { End(host, runtime, failed, byEnd, error); }
            finally { if (ownHost) ((WindowHost)host).Dispose(); }
        }
    }

    /// <summary>Asks the running program to pause; the contract is that of <see cref="BlitzProgram.RequestPause"/>.</summary>
    public void RequestPause()
    {
        if (compiled.Debug) Volatile.Read(ref running)?.RequestPause();
    }

    /// <summary>The Blitz call stack at an error: debug mode keeps one, release mode none.</summary>
    IReadOnlyList<DebugFrame> CurrentStack() => compiled.Debug ? DebugState.Stack() : [];

    /// <summary>Tells the host and releases the run. After a failed run their own exceptions are dropped, so that the
    /// program's error is the one reported. <paramref name="error"/> is the Blitz error of a failed run, if it was one.</summary>
    static void End(IBlitzHost host, BlitzRuntime runtime, bool failed, bool byEnd, BlitzRuntimeException? error)
    {
        (host as IDisplayHost)?.RunFinishing(failed, error);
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
