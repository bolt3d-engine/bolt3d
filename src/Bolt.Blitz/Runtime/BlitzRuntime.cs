namespace Bolt.Blitz;

/// <summary>The state of one running Blitz program: its host, options and per-command-class state.</summary>
public sealed class BlitzRuntime
{
    // AsyncLocal rather than a plain static so that programs running on different threads (parallel tests) do not collide,
    // while threads the running program starts still see its runtime.
    static readonly AsyncLocal<BlitzRuntime?> current = new();

    readonly Dictionary<Type, object> states = new();

    public BlitzRuntime(IBlitzHost host, BlitzRunOptions options)
    {
        Host = host;
        Options = options;
    }

    public IBlitzHost Host { get; }
    public BlitzRunOptions Options { get; }

    /// <summary>One instance of T per run, created on first use.</summary>
    public T State<T>() where T : class, new()
    {
        lock (states)
        {
            if (!states.TryGetValue(typeof(T), out var state))
                states[typeof(T)] = state = new T();
            return (T)state;
        }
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
