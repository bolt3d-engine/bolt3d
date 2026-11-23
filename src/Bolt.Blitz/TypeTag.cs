namespace Bolt.Blitz;

public enum BlitzKind { Unspecified, Int, Float, String, Object }

/// <summary>A Blitz type: none given, %, #, $ or .typename (type names are lower-cased).</summary>
public readonly record struct TypeTag(BlitzKind Kind, string? TypeName = null)
{
    public static readonly TypeTag None = new(BlitzKind.Unspecified);
    public static readonly TypeTag Int = new(BlitzKind.Int);
    public static readonly TypeTag Float = new(BlitzKind.Float);
    public static readonly TypeTag String = new(BlitzKind.String);

    public static TypeTag Object(string typeName) => new(BlitzKind.Object, typeName.ToLowerInvariant());

    public override string ToString() => Kind switch
    {
        BlitzKind.Int => "%",
        BlitzKind.Float => "#",
        BlitzKind.String => "$",
        BlitzKind.Object => "." + TypeName,
        _ => "",
    };
}
