using System.Linq.Expressions;

namespace Bolt.Blitz;

/// <summary>A built expression and its Blitz type. <see cref="BlitzKind.Unspecified"/> means a statement, which has no value.</summary>
internal readonly record struct Typed(Expression Expression, TypeTag Type)
{
    readonly int? need;
    readonly bool? effects;

    public static Typed Statement(Expression e) => new(e, TypeTag.None);

    /// <summary>How many registers Blitz3D's code generator needs for this expression (the Sethi-Ullman label of its
    /// tiles, codegen_x86/tile.cpp Tile::label); it decides which operand Blitz3D evaluates first (see
    /// <see cref="EvaluationOrder"/>). A leaf (constant or variable) needs 1. Any other expression must be
    /// given its need by the builder that made it: reading it otherwise throws, so a forgotten need cannot silently change
    /// the order of evaluation.</summary>
    public int Need
    {
        get => need ?? (IsLeaf(Expression) ? 1
            : throw new InvalidOperationException($"internal: no evaluation need was given for the {Expression.NodeType} expression of type {Type}"));
        init => need = value;
    }

    /// <summary>True when evaluating the expression can be observed (it calls a command or function, writes something or
    /// can raise a runtime error), so that its order relative to other operands matters. Unless a builder states it, only
    /// a leaf is free of effects.</summary>
    public bool Effects
    {
        get => effects ?? !IsLeaf(Expression);
        init => effects = value;
    }

    /// <summary>For a place that a plain assignment of <see cref="Expression"/> cannot write in Blitz3D's order (an array
    /// element): builds the store of a value already converted to <see cref="Type"/>. Null for a variable.</summary>
    internal Func<Typed, Typed>? Store { get; init; }

    /// <summary>A constant or a variable (a local, parameter or global): nothing to evaluate, nothing observable. A field
    /// of a Blitz object is not a leaf (it can fail, and its builder states its need).</summary>
    internal static bool IsLeaf(Expression e) => e is ConstantExpression or DefaultExpression || EvaluationOrder.IsMemory(e);
}
