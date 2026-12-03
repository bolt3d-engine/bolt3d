namespace Bolt;

/// <summary>
/// Component format of one vertex attribute (sizes: 4, 8, 12, 16, 4, 4 bytes). <see cref="Byte4Normalized"/> reaches the
/// shader as four floats 0..1 (byte / 255), <see cref="Byte4"/> as four floats 0..255 (the bytes' values, for example
/// indices).
/// </summary>
public enum VertexFormat { Float1, Float2, Float3, Float4, Byte4Normalized, Byte4 }

/// <summary>
/// One vertex attribute. Its position in the <see cref="VertexLayout"/> is what binds it: element i feeds the vertex
/// shader input declared with <c>layout(location = FirstLocation + i)</c>. <see cref="Name"/> is used only to check the shader: with
/// <see cref="Diagnostics.Enabled"/>, drawing throws if the shader has an input of that name at another location.
/// </summary>
public readonly record struct VertexElement(string Name, VertexFormat Format);

/// <summary>
/// Describes the packed layout of one vertex: attributes in order, no padding. Element i feeds attribute location
/// <see cref="FirstLocation"/> + i (0 + i unless given), so every vertex shader input needs <c>layout(location = ...)</c>;
/// without it the driver chooses the locations and the result differs between GPUs. Element names are only checked
/// against the shader (see <see cref="VertexElement"/>). A first location other than 0 is for the second stream of a
/// <see cref="Geometry"/>, whose attributes follow the first stream's, or for an <see cref="InstanceBuffer"/>, whose
/// attributes (one element per drawn copy) follow the geometry's.
/// </summary>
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

    /// <summary>The attribute location element 0 feeds (0 unless set); element i feeds this + i.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Set to a negative value.</exception>
    public int FirstLocation
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            field = value;
        }
    }

    /// <summary>Size in bytes of one vertex.</summary>
    public int Stride { get; }

    /// <summary>One past the last attribute location the layout feeds.</summary>
    internal int EndLocation => FirstLocation + Elements.Count;

    /// <summary>True when the two layouts feed at least one location in common.</summary>
    internal bool Overlaps(VertexLayout other) => other.FirstLocation < EndLocation && FirstLocation < other.EndLocation;

    /// <summary>Byte offset of the element at <paramref name="index"/>.</summary>
    public int OffsetOf(int index) => _offsets[index];

    internal static int SizeOf(VertexFormat format) => format switch
    {
        VertexFormat.Float1 => 4,
        VertexFormat.Float2 => 8,
        VertexFormat.Float3 => 12,
        VertexFormat.Float4 => 16,
        VertexFormat.Byte4Normalized => 4,
        VertexFormat.Byte4 => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };
}
