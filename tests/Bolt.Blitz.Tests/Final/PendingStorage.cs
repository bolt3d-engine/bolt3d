using System.Linq.Expressions;

namespace Bolt.Blitz.Tests;

/// <summary>The storage of a <see cref="Context"/> that tests make on their own (not through the binder): writable
/// placeholders that let binding and its type checks go on, never compiled. Objects are of the base class.</summary>
sealed class PendingStorage : IStorage
{
    readonly Dictionary<object, ParameterExpression> placeholders = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<(ArraySymbol, int), ParameterExpression> scales = [];

    /// <summary>A context for <paramref name="commands"/> with this storage.</summary>
    public static Context Context(CommandTable commands)
    {
        var context = new Context(commands);
        context.UseStorage(new PendingStorage());
        return context;
    }

    ParameterExpression Placeholder(object key, Type type, string name)
    {
        if (!placeholders.TryGetValue(key, out var placeholder))
            placeholders[key] = placeholder = Expression.Variable(type, name);
        return placeholder;
    }

    Type ClrType(TypeTag tag) => BlitzType.ClrType(tag, ObjectClass);

    public Type ObjectClass(string typeName) => typeof(BlitzObject);

    public Expression Global(VarSymbol global) => Placeholder(global, ClrType(global.Tag), global.Name);

    // Every object here is of the base class, so Expression.GetDelegateType is safe at any length.
    public Expression Function(FunctionSymbol function) => Placeholder(function,
        Expression.GetDelegateType([.. function.Parameters.Select(p => ClrType(Bolt.Blitz.Context.Normalize(p.Tag))),
            ClrType(Bolt.Blitz.Context.Normalize(function.ReturnTag))]), function.Name);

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
