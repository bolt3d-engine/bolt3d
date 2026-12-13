namespace Bolt.Blitz;

/// <summary>The state of one running Blitz program: its host, options and per-command-class state.</summary>
public sealed class BlitzRuntime : IDisposable
{
    static int nextSlot;

    // The slot of T in every runtime's states array; the first use of T takes the next number.
    static class Slot<T>
    {
        internal static readonly int Index = Interlocked.Increment(ref nextSlot) - 1;
    }

    readonly object gate = new();
    readonly List<object> created = new();       // states in creation order
    object?[] states = new object?[8];
    bool disposed;

    internal BlitzRuntime(IBlitzHost host, BlitzRunOptions options)
    {
        Host = host;
        Options = options;
        options.Control.ExitCode = null;   // each run asks for its own
        Debug = options.Debug;
        Handles = State<HandleTable>();
    }

    /// <summary>Whether the running program was compiled in debug mode (<see cref="BlitzProgram.Run"/> sets it from the
    /// compiled program; until then the options' <see cref="BlitzRunOptions.Debug"/>). Debug-only output, such as the
    /// "no effect" warnings, looks here.</summary>
    internal bool Debug { get; set; }

    public IBlitzHost Host { get; }
    public BlitzRunOptions Options { get; }

    /// <summary>The main file of the running program as it was loaded (<see cref="BlitzProgram.Run"/> sets it); null for a
    /// runtime without a program. StartNetGame names its game after it when the program has no AppTitle.</summary>
    internal string? ProgramFile { get; init; }

    /// <summary>The run's <see cref="HandleTable"/> (the same object as <c>State&lt;HandleTable&gt;()</c>).</summary>
    public HandleTable Handles { get; }

    BlitzGraphics? graphics;

    /// <summary>The run's graphics state, created on first use (a display host such as <see cref="WindowHost"/> creates it when the run starts).
    /// On a host without a window it throws <see cref="BlitzRuntimeException"/> "This command needs a window".</summary>
    public BlitzGraphics Graphics
    {
        get
        {
            if (graphics is not null)
                return graphics;
            ObjectDisposedException.ThrowIf(disposed, this);
            return graphics = Host is IDisplayHost display
                ? new BlitzGraphics(this, display)
                : throw new BlitzRuntimeException("This command needs a window");
        }
    }

    /// <summary>One instance of T per run, created on first use. Reading an existing state takes no lock.</summary>
    public T State<T>() where T : class, new()
    {
        var index = Slot<T>.Index;
        var current = Volatile.Read(ref states);
        if (index < current.Length && current[index] is T existing)
            return existing;
        return Create<T>(index);
    }

    /// <summary>Whether <c>State&lt;T&gt;()</c> was used in this run; creates nothing.</summary>
    internal bool HasState<T>() where T : class, new()
    {
        var index = Slot<T>.Index;
        var current = Volatile.Read(ref states);
        return index < current.Length && current[index] is T;
    }

    T Create<T>(int index) where T : class, new()
    {
        lock (gate)
        {
            if (index < states.Length && states[index] is T existing)
                return existing;
            var state = new T();                                  // may itself ask for other states, and so grow the array
            if (index >= states.Length)
            {
                var bigger = new object?[Math.Max(index + 1, states.Length * 2)];
                states.CopyTo(bigger, 0);
                Volatile.Write(ref states, bigger);
            }
            states[index] = state;
            created.Add(state);
            return state;
        }
    }

    /// <summary>Releases what the run still holds: the graphics (display, images, fonts), then every state that is
    /// <see cref="IDisposable"/>, last created first (so open files and directories, which live in <see cref="Handles"/>,
    /// are closed). One that throws (the graphics' display-closing hook, a state) does not stop the others: the first
    /// exception is raised after all of them were disposed. Does nothing the second time.</summary>
    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
                return;
            disposed = true;
            System.Runtime.ExceptionServices.ExceptionDispatchInfo? first = null;
            try
            {
                graphics?.Dispose();
            }
            catch (Exception e)
            {
                first = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e);
            }
            for (var i = created.Count - 1; i >= 0; i--)
            {
                if (created[i] is not IDisposable disposable)
                    continue;
                try
                {
                    disposable.Dispose();
                }
                catch (Exception e)
                {
                    first ??= System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e);
                }
            }
            first?.Throw();
        }
    }

    // The number of the run this runtime serves (DebugState.Begin), 0 before it starts and after it ends.
    volatile int run;

    /// <summary>Set by <see cref="BlitzProgram.Run"/>: the run's number once it starts, 0 once it ends.</summary>
    internal int Run
    {
        get => run;
        set => run = value;
    }

    /// <summary>Asks the running program to pause at its next statement, as Stop does (Ctrl+Break uses it). Thread-safe: may
    /// be called from any thread; the debugger is then called on the program's thread. Does nothing unless this runtime's
    /// run is in progress, was compiled in debug mode and has a debugger; a request that arrives after its run ended never
    /// pauses a later run.</summary>
    public void RequestPause()
    {
        if (run is var number and not 0) DebugState.RequestPause(number);
    }
}
