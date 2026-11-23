namespace Bolt;

/// <summary>Component format of one vertex attribute (sizes: 4, 8, 12, 16, 4 bytes).</summary>
public enum VertexFormat { Float1, Float2, Float3, Float4, Byte4Normalized }

public readonly record struct VertexElement(string Name, VertexFormat Format);

/// <summary>Describes the packed layout of one vertex: attributes in order, no padding.</summary>
public sealed class VertexLayout
{
    private readonly int[] _offsets;

    public VertexLayout(params VertexElement[] elements)
    {
        ArgumentNullException.ThrowIfNull(elements);
        Elements = Array.AsReadOnly((VertexElement[])elements.Clone());
        _offsets = new int[elements.Length];
        int offset = 0;
        for (int i = 0; i < elements.Length; i++)
        {
            _offsets[i] = offset;
            offset += SizeOf(elements[i].Format);
        }
        Stride = offset;
    }

    public IReadOnlyList<VertexElement> Elements { get; }

    /// <summary>Size in bytes of one vertex.</summary>
    public int Stride { get; }

    /// <summary>Byte offset of the element at <paramref name="index"/>.</summary>
    public int OffsetOf(int index) => _offsets[index];

    internal static int SizeOf(VertexFormat format) => format switch
    {
        VertexFormat.Float1 => 4,
        VertexFormat.Float2 => 8,
        VertexFormat.Float3 => 12,
        VertexFormat.Float4 => 16,
        VertexFormat.Byte4Normalized => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };
}
