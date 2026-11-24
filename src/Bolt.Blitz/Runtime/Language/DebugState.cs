using System.Reflection;
using System.Runtime.CompilerServices;

namespace Bolt.Blitz;

/// <summary>A parameter or local of a compiled scope, as the debugger shows it.</summary>
sealed record DebugLocal(string Name, TypeTag Tag);

/// <summary>A global or Dim array of the program class: read by reflection when the program pauses, never on the hot path.</summary>
sealed record DebugGlobal(string Name, TypeTag Tag, FieldInfo Field);

/// <summary>What the debugger needs of a compiled program, built at compile time: the name of each compiled scope by index
/// (0 is the main program, ""), the parameters and locals of each scope in the order its snapshot array holds them, the
/// globals and Dim arrays, and the position of each statement id.</summary>
sealed record DebugTables(IReadOnlyList<string> ScopeNames, IReadOnlyList<IReadOnlyList<DebugLocal>> Locals,
    IReadOnlyList<DebugGlobal> Globals, IReadOnlyList<SourcePosition> Statements);

/// <summary>Wraps an exception thrown by <see cref="IBlitzDebugger.Paused"/>, so that the run does not take it for an
/// error of the program; <see cref="BlitzProgram.Run"/> throws the original.</summary>
sealed class DebuggerFailure(Exception inner) : Exception("The debugger failed", inner);

/// <summary>The debugger's side of a running program (one runs at a time per process, like <see cref="ProgramState"/>).
///
/// In debug mode every statement, after storing its id, calls <see cref="PauseRequested"/>: a read of a volatile field
/// through a C# helper, because a plain static field read from a tree can be hoisted out of a loop by the JIT, and a
/// request from another thread would then never be seen (docs/reports/expression-tree-spike.md Finding 8). Only when it
/// is set does the statement ask <see cref="Pausing"/> (is there a debugger, is the call depth one that stepping stops
/// at), and only then build its locals array and call <see cref="Pause"/>.
///
/// Each compiled function calls <see cref="Enter"/> on entry and <see cref="Leave"/> on its way out, which keeps the Blitz
/// call stack: per frame the scope it runs and the statement id of its call site. A runtime error, End or Quit unwinds
/// to <see cref="BlitzProgram.Run"/> without passing a Leave (Blitz code cannot catch anything), and Run empties the stack
/// (<see cref="Finish"/>); until then the stack still describes the place of the error.</summary>
static class DebugState
{
    // Set: some statement should ask Pausing. Written by any thread (RequestPause), read by the program's.
    static volatile int pauseRequested;

    // While pauseRequested is set, the program pauses only at a call depth up to this (StepOver: the depth it was at).
    static volatile int stepLevel = int.MaxValue;

    static IBlitzDebugger? debugger;
    static DebugTables? tables;

    // The call stack: depth 0 is the main program; frame d (from 1) is frames[d], the index of the scope it runs in the
    // high 32 bits and the statement id of its call site in the low 32. One array of packed pairs: measured 1.35 ns per
    // call against 2.0 ns for two int arrays.
    static int depth;
    static long[] frames = new long[InitialFrames];
    const int InitialFrames = 64;

    internal static readonly MethodInfo PauseRequestedMethod = Method(nameof(PauseRequested));
    internal static readonly MethodInfo PausingMethod = Method(nameof(Pausing));
    internal static readonly MethodInfo StoppingMethod = Method(nameof(Stopping));
    internal static readonly MethodInfo PauseMethod = Method(nameof(Pause));
    internal static readonly MethodInfo EnterMethod = Method(nameof(Enter));
    internal static readonly MethodInfo LeaveMethod = Method(nameof(Leave));

    /// <summary>Starts a run: no pause pending, the main program alone on the stack.</summary>
    internal static void Begin(DebugTables programTables, IBlitzDebugger? programDebugger)
    {
        tables = programTables;
        debugger = programDebugger;
        depth = 0;
        frames = new long[InitialFrames];
        stepLevel = int.MaxValue;
        pauseRequested = 0;
    }

    /// <summary>Ends a run, however it ended.</summary>
    internal static void Finish()
    {
        pauseRequested = 0;
        stepLevel = int.MaxValue;
        debugger = null;
        tables = null;
        depth = 0;
    }

    /// <summary>Pause at the next statement, at any depth (Stop, Ctrl+Break). Thread-safe.</summary>
    internal static void RequestPause()
    {
        stepLevel = int.MaxValue;
        pauseRequested = 1;
    }

    /// <summary>The per-statement check: one volatile read.</summary>
    internal static bool PauseRequested() => pauseRequested != 0;

    /// <summary>A pause is requested: whether this statement pauses. Without a debugger the request is dropped; while
    /// stepping over, a deeper statement runs on (and the request stays).</summary>
    internal static bool Pausing()
    {
        if (debugger is null)
        {
            pauseRequested = 0;
            return false;
        }
        return depth <= stepLevel;
    }

    /// <summary>Stop: pauses whenever a debugger is set.</summary>
    internal static bool Stopping() => debugger is not null;

    /// <summary>The pause itself: shows the debugger where the program is and goes on as it says. Never inlined, so the
    /// statements that call it stay small.</summary>
    /// <param name="locals">The values of the scope's parameters and locals, in the order of its table.</param>
    /// <param name="scope">The index of the compiled scope (the function) that pauses.</param>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Pause(object[] locals, int scope)
    {
        var current = debugger;
        var table = tables;
        if (current is null || table is null) return;
        pauseRequested = 0;
        var names = table.Locals[scope];
        var pause = new DebugPause(Position(table, ProgramState.Statement), Stack(),
            names.Select((local, k) => new DebugVariable(local.Name, local.Tag, locals[k])).ToArray(),
            table.Globals.Select(g => new DebugVariable(g.Name, g.Tag, g.Field.GetValue(ProgramState.Program))).ToArray());
        DebugAction action;
        try { action = current.Paused(pause); }
        catch (Exception e) { throw new DebuggerFailure(e); }
        switch (action)
        {
            case DebugAction.Step:
                stepLevel = int.MaxValue;
                pauseRequested = 1;
                break;
            case DebugAction.StepOver:
                stepLevel = depth;
                pauseRequested = 1;
                break;
            case DebugAction.Quit:
                throw new BlitzEndSignal();
            // Continue: run on (a request made meanwhile from another thread still stands).
        }
    }

    /// <summary>A function starts: it runs <paramref name="scope"/>, called from the statement running now.</summary>
    internal static void Enter(int scope)
    {
        var d = ++depth;
        var stack = frames;
        if ((uint)d >= (uint)stack.Length) stack = Grow();
        stack[d] = ((long)scope << 32) | (uint)ProgramState.Statement;
    }

    /// <summary>A function returns.</summary>
    internal static void Leave() => depth--;

    [MethodImpl(MethodImplOptions.NoInlining)]
    static long[] Grow()
    {
        Array.Resize(ref frames, frames.Length * 2);
        return frames;
    }

    /// <summary>The call stack now, innermost first: each frame's function and the statement it is at (the current one
    /// for the innermost, its call site for the others).</summary>
    internal static IReadOnlyList<DebugFrame> Stack()
    {
        if (tables is not { } table) return [];
        var stack = new DebugFrame[depth + 1];
        var at = ProgramState.Statement;
        for (var d = depth; d >= 0; d--)
        {
            var scope = d == 0 ? 0 : (int)(frames[d] >> 32);
            stack[depth - d] = new DebugFrame(table.ScopeNames[scope], Position(table, at));
            at = (int)frames[d];
        }
        return stack;
    }

    static SourcePosition Position(DebugTables table, int statement) =>
        statement >= 0 && statement < table.Statements.Count ? table.Statements[statement] : default;

    static MethodInfo Method(string name) =>
        typeof(DebugState).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException($"DebugState.{name} not found");
}
