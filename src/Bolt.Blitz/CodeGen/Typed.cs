using System.Linq.Expressions;

namespace Bolt.Blitz;

/// <summary>A built expression and its Blitz type. <see cref="BlitzKind.Unspecified"/> means a statement, which has no value.</summary>
public readonly record struct Typed(Expression Expression, TypeTag Type)
{
    public static Typed Statement(Expression e) => new(e, TypeTag.None);

    /// <summary>How many registers Blitz3D's code generator needs for this expression (the Sethi-Ullman label of its
    /// tiles, codegen_x86/tile.cpp Tile::label). It decides which operand Blitz3D evaluates first; see
    /// <see cref="EvaluationOrder"/>. A leaf (constant, variable) needs 1.</summary>
    public int Need { get; init; } = 1;

    /// <summary>True when evaluating the expression can be observed: it calls a command or can raise a runtime error.
    /// Only then does the order of evaluation matter.</summary>
    public bool Effects { get; init; }
}
