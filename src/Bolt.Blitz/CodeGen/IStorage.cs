using System.Linq.Expressions;

namespace Bolt.Blitz;

/// <summary>Where compiled code finds the program-wide state that outlives a function call: globals and function delegates
/// now, Dim arrays and the lists of Type objects later. Nothing outside CodeGen knows how it is stored. The program's
/// storage is <see cref="ProgramStorage"/> (docs/reports/m1-storage.md, Finding 1).</summary>
interface IStorage
{
    /// <summary>An assignable expression for the global variable.</summary>
    Expression Global(VarSymbol global);

    /// <summary>The function's delegate, to invoke with its arguments converted to the parameter types. Its type is the
    /// function's delegate type (parameters, then the result, as CLR types).</summary>
    Expression Function(FunctionSymbol function);
}

/// <summary>The storage of a <see cref="Context"/> that the binder did not make (a context used on its own): writable
/// placeholders that let binding and its type checks go on, never compiled.</summary>
sealed class PendingStorage : IStorage
{
    readonly Dictionary<VarSymbol, ParameterExpression> globals = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<FunctionSymbol, ParameterExpression> functions = new(ReferenceEqualityComparer.Instance);

    public Expression Global(VarSymbol global)
    {
        if (!globals.TryGetValue(global, out var placeholder))
            globals[global] = placeholder = Expression.Variable(Context.ClrType(global.Tag), global.Name);
        return placeholder;
    }

    public Expression Function(FunctionSymbol function)
    {
        if (!functions.TryGetValue(function, out var placeholder))
            functions[function] = placeholder = Expression.Variable(ProgramStorage.DelegateType(function), function.Name);
        return placeholder;
    }
}
