namespace Bolt.Blitz;

/// <summary>The objects a run hands out as integer handles (timers, and in later tracks files, banks and so on).
/// Handles count up from 1 and are never reused within a run; 0 means "none". Get one per run with
/// <c>runtime.State&lt;HandleTable&gt;()</c>.</summary>
public sealed class HandleTable
{
    readonly SortedDictionary<int, object> items = new();
    int last;

    public int Add(object item)
    {
        lock (items)
        {
            items[++last] = item;
            return last;
        }
    }

    /// <summary>The item, or a <see cref="BlitzRuntimeException"/> with <paramref name="missingMessage"/> when the handle
    /// was never issued, was removed, or belongs to an object of another type.</summary>
    public T Get<T>(int handle, string missingMessage) where T : class =>
        TryGet<T>(handle, out var item) ? item : throw new BlitzRuntimeException(missingMessage);

    public bool TryGet<T>(int handle, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out T? item) where T : class
    {
        lock (items)
        {
            item = items.TryGetValue(handle, out var value) ? value as T : null;
            return item is not null;
        }
    }

    public bool Remove(int handle)
    {
        lock (items)
            return items.Remove(handle);
    }

    /// <summary>The live items of type T, oldest first.</summary>
    public IEnumerable<T> All<T>() where T : class
    {
        lock (items)
            return items.Values.OfType<T>().ToList();
    }
}
