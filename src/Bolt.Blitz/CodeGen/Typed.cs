using System.Linq.Expressions;

namespace Bolt.Blitz;

/// <summary>A built expression and its Blitz type. <see cref="BlitzKind.Unspecified"/> means a statement, which has no value.</summary>
public readonly record struct Typed(Expression Expression, TypeTag Type)
{
    public static Typed Statement(Expression e) => new(e, TypeTag.None);
}
