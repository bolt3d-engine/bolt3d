namespace Bolt.Blitz;

public enum BlitzKind { Unspecified, Int, Float, String, Object, Vector }

/// <summary>A Blitz type: none given, %, #, $ or .typename (type names are lower-cased), or a Blitz array type
/// (<see cref="BlitzKind.Vector"/>, with its <see cref="Vector"/> shape).</summary>
public readonly record struct TypeTag(BlitzKind Kind, string? TypeName = null)
{
    public static readonly TypeTag None = new(BlitzKind.Unspecified);
    public static readonly TypeTag Int = new(BlitzKind.Int);
    public static readonly TypeTag Float = new(BlitzKind.Float);
    public static readonly TypeTag String = new(BlitzKind.String);

    public static TypeTag Object(string typeName) => new(BlitzKind.Object, typeName.ToLowerInvariant());

    /// <summary>The type of a Blitz array (<c>Local a#[9]</c>): its element type and its number of elements. Two Blitz
    /// array types are the same type when both agree (type.cpp VectorType::canCastTo).</summary>
    public static TypeTag VectorOf(TypeTag element, int length) => new(BlitzKind.Vector) { Vector = new BlitzVector(element, length) };

    /// <summary>The shape of a Blitz array type; null for any other type.</summary>
    public BlitzVector? Vector { get; init; }

    public override string ToString() => Kind switch
    {
        BlitzKind.Int => "%",
        BlitzKind.Float => "#",
        BlitzKind.String => "$",
        BlitzKind.Object => "." + TypeName,
        BlitzKind.Vector => $"{Vector!.Element}[{Vector.Length - 1}]",
        _ => "",
    };
}

/// <summary>A Blitz array's element type and number of elements (its declared size + 1).</summary>
public sealed record BlitzVector(TypeTag Element, int Length);
