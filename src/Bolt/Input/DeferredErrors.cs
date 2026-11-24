using System.Runtime.ExceptionServices;

namespace Bolt;

/// <summary>
/// Keeps the first exception thrown by an event handler so it can be rethrown on the caller's thread. Handlers run inside
/// the platform's native callbacks, and an exception unwinding through native frames is undefined behaviour on Windows and
/// ends the process elsewhere; so the raise sites catch, and the window rethrows from its pump.
/// </summary>
internal sealed class DeferredErrors
{
    private ExceptionDispatchInfo? _first;

    /// <summary>Calls every handler in turn; one that throws does not stop the others, and the first exception is kept.</summary>
    public void Raise<T>(Action<T>? handlers, T argument)
    {
        if (handlers == null) return;
        foreach (var handler in handlers.GetInvocationList())
        {
            try { ((Action<T>)handler)(argument); }
            catch (Exception e) { _first ??= ExceptionDispatchInfo.Capture(e); }
        }
    }

    /// <summary>The two-argument form of <see cref="Raise{T}"/>.</summary>
    public void Raise<T1, T2>(Action<T1, T2>? handlers, T1 first, T2 second)
    {
        if (handlers == null) return;
        foreach (var handler in handlers.GetInvocationList())
        {
            try { ((Action<T1, T2>)handler)(first, second); }
            catch (Exception e) { _first ??= ExceptionDispatchInfo.Capture(e); }
        }
    }

    /// <summary>Rethrows the kept exception (once), with its original stack trace; does nothing when there is none.</summary>
    public void ThrowIfAny()
    {
        var error = _first;
        _first = null;
        error?.Throw();
    }
}
