using System.Linq.Expressions;

namespace Bolt.Blitz;

/// <summary>Where compiled code finds the program-wide state that outlives a function call: globals now, and later Dim
/// arrays, function delegates and the lists of Type objects. Nothing outside CodeGen knows how it is stored. The chosen
/// storage (docs/reports/m1-storage.md) is one emitted program class per program whose instance fields hold this state,
/// the instance reached through a plain C# static slot; a later task implements that behind this interface.</summary>
interface IStorage
{
    /// <summary>An assignable expression for the global variable.</summary>
    Expression Global(VarSymbol global);
}

/// <summary>The storage until program-wide state is generated: the main program needs none. A global declaration is
/// reported as "not implemented yet" when it is bound, so the placeholders handed out here are never compiled; they only
/// let binding (and its type checks) go on.</summary>
sealed class PendingStorage : IStorage
{
    readonly Dictionary<VarSymbol, ParameterExpression> globals = new(ReferenceEqualityComparer.Instance);

    public Expression Global(VarSymbol global)
    {
        if (!globals.TryGetValue(global, out var placeholder))
            globals[global] = placeholder = Expression.Variable(Context.ClrType(global.Tag), global.Name);
        return placeholder;
    }
}
