namespace Bolt.Blitz;

/// <summary>The state of one running Blitz program: its host, options and per-command-class state.</summary>
public sealed class BlitzRuntime : IDisposable
{
    // AsyncLocal rather than a plain static so that programs running on different threads (parallel tests) do not collide,
    // while threads the running program starts still see its runtime.
    static readonly AsyncLocal<BlitzRuntime?> current = new();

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

    public BlitzRuntime(IBlitzHost host, BlitzRunOptions options)
    {
        Host = host;
        Options = options;
        Handles = State<HandleTable>();
    }

    public IBlitzHost Host { get; }
    public BlitzRunOptions Options { get; }

    /// <summary>The run's <see cref="HandleTable"/> (the same object as <c>State&lt;HandleTable&gt;()</c>).</summary>
    public HandleTable Handles { get; }

    /// <summary>One instance of T per run, created on first use. Reading an existing state takes no lock.</summary>
    public T State<T>() where T : class, new()
    {
        var index = Slot<T>.Index;
        var current = Volatile.Read(ref states);
        if (index < current.Length && current[index] is T existing)
            return existing;
        return Create<T>(index);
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

    /// <summary>Releases what the run still holds: disposes every state that is <see cref="IDisposable"/>, last created first
    /// (so open files and directories, which live in <see cref="Handles"/>, are closed). Does nothing the second time.</summary>
    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
                return;
            disposed = true;
            for (var i = created.Count - 1; i >= 0; i--)
                if (created[i] is IDisposable disposable)
                    disposable.Dispose();
        }
    }

    /// <summary>Asks the running program to pause at its next statement, as Stop does (Ctrl+Break uses it). Thread-safe: may
    /// be called from any thread; the debugger is then called on the program's thread. Does nothing unless this runtime's
    /// program runs, was compiled in debug mode and has a debugger.</summary>
    public void RequestPause()
    {
        if (ReferenceEquals(Volatile.Read(ref ProgramState.Runtime), this)) DebugState.RequestPause();
    }

    /// <summary>The running program's runtime.</summary>
    public static BlitzRuntime Current =>
        current.Value ?? throw new InvalidOperationException("No Blitz program is running.");

    /// <summary>Makes <paramref name="runtime"/> the current one until the result is disposed; only one program runs at a time.</summary>
    internal static IDisposable Enter(BlitzRuntime runtime)
    {
        if (current.Value is not null)
            throw new InvalidOperationException("A Blitz program is already running.");
        current.Value = runtime;
        return new Scope();
    }

    sealed class Scope : IDisposable
    {
        public void Dispose() => current.Value = null;
    }
}
