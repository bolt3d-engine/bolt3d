using System.Collections.Concurrent;
using Bolt.Graphics.Gpu;

namespace Bolt;

/// <summary>Process-wide holder of the active GPU device.</summary>
internal static class GraphicsDevice
{
    private static readonly ConcurrentQueue<(Action Free, string? Description, IGpuDevice Device)> Leaks = new();
    private static volatile IGpuDevice? _current;
    private static int _graphicsThreadId;

    public static IGpuDevice? Current => _current;

    public static IGpuDevice Require() =>
        _current ?? throw new InvalidOperationException("Create a Window before creating graphics resources.");

    /// <summary>Installs (or clears) the device and records the calling thread as the graphics thread.</summary>
    public static void Set(IGpuDevice? device)
    {
        _graphicsThreadId = Environment.CurrentManagedThreadId;
        if (!ReferenceEquals(_current, device)) Leaks.Clear();   // queued frees belong to the old device
        _current = device;
    }

    /// <summary>True on the thread that installed the current device.</summary>
    public static bool IsGraphicsThread => Environment.CurrentManagedThreadId == _graphicsThreadId;

    /// <summary>With diagnostics on, throws when called from a thread other than the graphics thread.</summary>
    public static void CheckThread()
    {
        if (Diagnostics.Enabled && _current != null && Environment.CurrentManagedThreadId != _graphicsThreadId)
            throw new InvalidOperationException(
                "Graphics resources must be used on the thread that created the Window.");
    }

    /// <summary>
    /// Queues a free for a resource that was never disposed; safe from the finalizer thread. The entry is bound to the
    /// current device and dropped if that device is replaced before the next drain.
    /// </summary>
    public static void EnqueueLeak(Action free, string description)
    {
        var device = _current;
        if (device != null) Leaks.Enqueue((free, description, device));
    }

    /// <summary>
    /// Queues a free for a resource disposed deliberately on another thread. It runs at the next drain, bound to the
    /// current device like a leak, but is never reported.
    /// </summary>
    public static void EnqueueFree(Action free)
    {
        var device = _current;
        if (device != null) Leaks.Enqueue((free, null, device));
    }

    /// <summary>Runs queued frees on the calling (graphics) thread; reports each leak when diagnostics are on.</summary>
    public static void DrainLeaks()
    {
        while (Leaks.TryDequeue(out var leak))
        {
            if (!ReferenceEquals(leak.Device, _current)) continue;
            try
            {
                leak.Free();
            }
            finally
            {
                if (Diagnostics.Enabled && leak.Description != null)
                    Diagnostics.Log($"Bolt: {leak.Description} was garbage collected without Dispose(). Call Dispose() when you are done with it.");
            }
        }
    }
}

/// <summary>Thrown when a shader fails to compile or link; the message includes the compiler log.</summary>
public sealed class ShaderException(string message) : Exception(message);
