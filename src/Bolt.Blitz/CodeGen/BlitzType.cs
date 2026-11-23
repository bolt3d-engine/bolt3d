namespace Bolt.Blitz;

/// <summary>How Blitz types appear in generated code.</summary>
static class BlitzType
{
    /// <summary>The type of <c>Null</c>: an object type with no name, which converts to every object type
    /// (compiler/type.cpp StructType::canCastTo).</summary>
    public static readonly TypeTag Null = new(BlitzKind.Object);

    public static bool IsNull(TypeTag type) => type.Kind == BlitzKind.Object && type.TypeName is null;

    /// <summary>The CLR type of an int, float or string value. Object types are classes emitted per program, so they
    /// are not known here.</summary>
    public static Type ClrType(TypeTag type) => type.Kind switch
    {
        BlitzKind.Int => typeof(int),
        BlitzKind.Float => typeof(float),
        BlitzKind.String => typeof(string),
        _ => throw new ArgumentException($"{type.Kind} has no fixed CLR type", nameof(type)),
    };
}
