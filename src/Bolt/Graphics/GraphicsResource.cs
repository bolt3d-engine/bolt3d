using Bolt.Graphics.Gpu;

namespace Bolt;

/// <summary>Base of every object that owns GPU memory. Dispose it when done; leaks are freed late and reported.</summary>
public abstract class GraphicsResource : IDisposable
{
    private static int _live;
    private int _disposed;

    private protected GraphicsResource() => Interlocked.Increment(ref _live);

    /// <summary>Resources created and not yet marked disposed (see <see cref="Diagnostics.LiveGraphicsResources"/>).</summary>
    internal static int LiveCount => Volatile.Read(ref _live);

    public bool IsDisposed => Volatile.Read(ref _disposed) != 0;

    /// <summary>
    /// Frees the GPU objects. On a thread other than the graphics thread the free is queued and done at the next frame
    /// boundary, because the graphics API may only be called from the graphics thread.
    /// </summary>
    public virtual void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        Interlocked.Decrement(ref _live);
        GC.SuppressFinalize(this);
        var device = GraphicsDevice.Current;
        if (device == null) return;
        if (GraphicsDevice.IsGraphicsThread) Free(device);
        else GraphicsDevice.EnqueueFree(() => Free(device));
    }

    /// <summary>Marks the resource as gone without freeing it, for when the device that owned it no longer exists.</summary>
    internal void Abandon()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0) Interlocked.Decrement(ref _live);
        GC.SuppressFinalize(this);
    }

    ~GraphicsResource()
    {
        if (IsDisposed) return;
        var device = GraphicsDevice.Current;
        if (device == null)
        {
            // nothing left to free it on: it is gone with its device
            if (Interlocked.Exchange(ref _disposed, 1) == 0) Interlocked.Decrement(ref _live);
            return;
        }
        GraphicsDevice.EnqueueLeak(() =>
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            Interlocked.Decrement(ref _live);
            Free(device);
        }, SafeDescribe());
    }

    /// <summary>Releases the GPU objects. Called at most once, on the graphics thread.</summary>
    private protected abstract void Free(IGpuDevice device);

    private string SafeDescribe()
    {
        try { return Describe(); }
        catch { return GetType().Name; }
    }

    /// <summary>Short description for leak reports, e.g. "Texture 4x4".</summary>
    private protected abstract string Describe();

    private protected void ThrowIfDisposed() =>
        ObjectDisposedException.ThrowIf(IsDisposed, this);
}
