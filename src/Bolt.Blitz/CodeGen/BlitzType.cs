using System.Diagnostics.CodeAnalysis;

namespace Bolt.Blitz;

/// <summary>How Blitz types appear in generated code.</summary>
static class BlitzType
{
    /// <summary>The type of <c>Null</c>: an object type with no name, which converts to every object type
    /// (compiler/type.cpp StructType::canCastTo).</summary>
    public static readonly TypeTag Null = new(BlitzKind.Object);

    /// <summary>An untagged declaration is an int.</summary>
    public static TypeTag Normalize(TypeTag tag) => tag.Kind == BlitzKind.Unspecified ? TypeTag.Int : tag;

    public static bool IsNull(TypeTag type) => type.Kind == BlitzKind.Object && type.TypeName is null;

    /// <summary>The CLR type that holds a value of the tag: int (also for an untagged declaration), float, string; for an
    /// object type the class <paramref name="objectClass"/> gives for its Type name (Null: the objects' base class); for a
    /// Blitz array an array of its element type. The one mapping from Blitz types to CLR types.</summary>
    [RequiresDynamicCode(CompilingHalf.Message)]
    [RequiresUnreferencedCode(CompilingHalf.Message)]
    public static Type ClrType(TypeTag tag, Func<string, Type> objectClass) => tag.Kind switch
    {
        BlitzKind.Float => typeof(float),
        BlitzKind.String => typeof(string),
        BlitzKind.Object => tag.TypeName is { } name ? objectClass(name) : typeof(BlitzObject),
        BlitzKind.Vector => ClrType(tag.Vector!.Element, objectClass).MakeArrayType(),
        _ => typeof(int),
    };

    /// <summary><see cref="ClrType(TypeTag, Func{string, Type})"/> where no Type's class is known: an object type of a
    /// named Type is an error.</summary>
    [RequiresDynamicCode(CompilingHalf.Message)]
    [RequiresUnreferencedCode(CompilingHalf.Message)]
    public static Type ClrType(TypeTag tag) =>
        ClrType(tag, name => throw new ArgumentException($"the class of Type '{name}' is not known here", nameof(tag)));
}
