namespace Bolt.Blitz;

/// <summary>The objects a run hands out as integer handles (timers, files, banks and so on). Handles count up from 1 and are
/// never reused within a run; 0 means "none". Get one per run with <see cref="BlitzRuntime.Handles"/>. A run is single-threaded,
/// so the table takes no lock. Disposing it disposes the items it still holds (those that are <see cref="IDisposable"/>).</summary>
public sealed class HandleTable : IDisposable
{
    readonly Dictionary<int, object> items = new();
    int last;

    public int Add(object item)
    {
        items[++last] = item;
        return last;
    }

    /// <summary>The item, or a <see cref="BlitzRuntimeException"/> with <paramref name="missingMessage"/> when the handle
    /// was never issued, was removed, or belongs to an object of another type.</summary>
    public T Get<T>(int handle, string missingMessage) where T : class =>
        TryGet<T>(handle, out var item) ? item : throw new BlitzRuntimeException(missingMessage);

    public bool TryGet<T>(int handle, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out T? item) where T : class
    {
        item = items.TryGetValue(handle, out var value) ? value as T : null;
        return item is not null;
    }

    public bool Remove(int handle) => items.Remove(handle);

    /// <summary>The live items of type T, oldest first.</summary>
    public IEnumerable<T> All<T>() where T : class =>
        items.OrderBy(pair => pair.Key).Select(pair => pair.Value).OfType<T>().ToList();

    /// <summary>Disposes every item still held, newest first, and forgets them. An item that fails to dispose does not stop the
    /// others. Does nothing the second time.</summary>
    public void Dispose()
    {
        foreach (var pair in items.OrderByDescending(pair => pair.Key).ToList())
        {
            if (pair.Value is not IDisposable disposable)
                continue;
            try
            {
                disposable.Dispose();
            }
            catch (Exception)
            {
                // Closing is best effort: the run is over.
            }
        }
        items.Clear();
    }
}
