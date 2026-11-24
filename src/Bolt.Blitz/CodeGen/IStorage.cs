using System.Linq.Expressions;

namespace Bolt.Blitz;

/// <summary>Where compiled code finds the program-wide state that outlives a function call: globals, function delegates,
/// Dim arrays, the run's Data reader and the lists of Type objects, and the classes Type objects are made of. Nothing
/// outside CodeGen knows how it is stored. The program's storage is <see cref="ProgramStorage"/>
/// (docs/reports/m1-storage.md, Finding 1).</summary>
interface IStorage
{
    /// <summary>The CLR class of the Blitz Type's objects.</summary>
    Type ObjectClass(string typeName);

    /// <summary>An assignable expression for the global variable (for a Blitz array global, its element array).</summary>
    Expression Global(VarSymbol global);

    /// <summary>The function's delegate, to invoke with its arguments converted to the parameter types. Its type is the
    /// function's delegate type (parameters, then the result, as CLR types).</summary>
    Expression Function(FunctionSymbol function);

    /// <summary>An assignable expression for the Dim array's elements: a CLR array of the element type, flattened over
    /// the dimensions (the first subscript varies fastest). Before the first Dim it is empty.</summary>
    Expression Array(ArraySymbol array);

    /// <summary>An assignable int: the number of elements that subscripts 0..<paramref name="dimension"/> span, the
    /// product of the sizes (n + 1) of those dimensions (basic.cpp BBArray scales), for every dimension but the last
    /// (the last one's is the length of <see cref="Array"/>). 0 before the first Dim.</summary>
    Expression ArrayScale(ArraySymbol array, int dimension);

    /// <summary>The run's <see cref="BlitzData"/>: the program's Data values and the read position.</summary>
    Expression Data { get; }

    /// <summary>The run's <see cref="BlitzObjectList"/> of the Type.</summary>
    Expression TypeList(TypeSymbol type);

    /// <summary>The assignable field of <paramref name="obj"/>, an expression of the Type's class already checked.</summary>
    Expression ObjectField(Expression obj, TypeSymbol type, FieldSymbol field);

    /// <summary>A new object of the Type's class, its fields at their initial values, in no list yet.</summary>
    Expression NewObject(TypeSymbol type);
}

/// <summary>The storage of a <see cref="Context"/> that the binder did not make (a context used on its own): writable
/// placeholders that let binding and its type checks go on, never compiled. Objects are of the base class.</summary>
sealed class PendingStorage : IStorage
{
    readonly Dictionary<object, ParameterExpression> placeholders = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<(ArraySymbol, int), ParameterExpression> scales = [];

    ParameterExpression Placeholder(object key, Type type, string name)
    {
        if (!placeholders.TryGetValue(key, out var placeholder))
            placeholders[key] = placeholder = Expression.Variable(type, name);
        return placeholder;
    }

    Type ClrType(TypeTag tag) => Context.ClrType(tag, this);

    public Type ObjectClass(string typeName) => typeof(BlitzObject);

    public Expression Global(VarSymbol global) => Placeholder(global, ClrType(global.Tag), global.Name);

    public Expression Function(FunctionSymbol function) => Placeholder(function, ProgramStorage.DelegateType(function, ClrType), function.Name);

    public Expression Array(ArraySymbol array) => Placeholder(array, ClrType(array.Tag).MakeArrayType(), array.Name);

    public Expression ArrayScale(ArraySymbol array, int dimension)
    {
        if (!scales.TryGetValue((array, dimension), out var placeholder))
            scales[(array, dimension)] = placeholder = Expression.Variable(typeof(int), array.Name + "_" + dimension);
        return placeholder;
    }

    public Expression Data => Placeholder(typeof(BlitzData), typeof(BlitzData), "data");

    public Expression TypeList(TypeSymbol type) => Placeholder(type, typeof(BlitzObjectList), type.Name);

    public Expression ObjectField(Expression obj, TypeSymbol type, FieldSymbol field) =>
        Placeholder(field, ClrType(field.Tag), field.Name);

    public Expression NewObject(TypeSymbol type) => Expression.Variable(typeof(BlitzObject), "new " + type.Name);
}
