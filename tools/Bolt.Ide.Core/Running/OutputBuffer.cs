using System.Collections;

namespace Bolt.Ide.Core;

/// <summary>The output pane's lines: the last <see cref="MaxLines"/> are kept, the older ones counted in
/// <see cref="Dropped"/>. Not thread-safe: the owner adds and reads on one thread.</summary>
public sealed class OutputBuffer
{
    public const int MaxLines = 5000;

    readonly (string Text, bool IsError)[] ring = new (string, bool)[MaxLines];
    int head;
    int count;

    public int Dropped { get; private set; }

    /// <summary>A live view, oldest line first.</summary>
    public IReadOnlyList<(string Text, bool IsError)> Lines => new View(this);

    public void Add(string line, bool isError)
    {
        ring[(head + count) % MaxLines] = (line, isError);
        if (count < MaxLines)
        {
            count++;
        }
        else
        {
            head = (head + 1) % MaxLines;
            Dropped++;
        }
    }

    sealed class View(OutputBuffer owner) : IReadOnlyList<(string Text, bool IsError)>
    {
        public int Count => owner.count;

        public (string Text, bool IsError) this[int index] =>
            (uint)index < (uint)owner.count ? owner.ring[(owner.head + index) % MaxLines] : throw new ArgumentOutOfRangeException(nameof(index));

        public IEnumerator<(string Text, bool IsError)> GetEnumerator()
        {
            for (var i = 0; i < Count; i++)
                yield return this[i];
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
