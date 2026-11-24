using System.Linq.Expressions;
using Ex = System.Linq.Expressions.Expression;

namespace Bolt.Blitz;

/// <summary>Builds Dim statements and the elements of Dim arrays and Blitz arrays (varnode.cpp ArrayVarNode,
/// VectorVarNode; stmtnode.cpp DimNode). An element is read and written as one CLR array access on the typed element
/// array: debug mode checks each Dim subscript as Blitz3D does (and each Blitz array subscript that is not a constant),
/// release mode leaves the check of the flattened index to the CLR; both raise "Array index out of bounds" for a Dim
/// array. An element is not a leaf for <see cref="EvaluationOrder"/>: it needs what its address needs, and it has
/// effects (it can fail). Subscripts that have effects are stored first, in Blitz3D's order, so that the array itself is
/// read after them as in Blitz3D.</summary>
static class ArrayElement
{
    /// <summary>An element of a Dim array, readable and (through <see cref="Typed.Store"/>) writable.</summary>
    public static Typed Dim(Context c, ArraySymbol array, IReadOnlyList<Typed> subscripts, SourcePosition at)
    {
        if (array.Tag.Kind == BlitzKind.Object)
        {
            c.NotImplemented("Object array", at);
            return Context.Placeholder(array.Tag);
        }
        var converted = subscripts.Select(s => Conversions.To(s, TypeTag.Int, at)).ToList();
        var (need, order) = EvaluationOrder.Subscripts(converted, c.Debug);
        var (before, values) = Ordered(c, converted, order);

        // The flattened index: subscript 0 + subscript 1 * scale 0 + subscript 2 * scale 1 ...; in debug mode each partial
        // index is checked against its scale (the last one against the length, by the CLR).
        var storage = c.Storage;
        var index = values[0];
        for (var k = 1; k < values.Count; k++)
        {
            var scale = storage.ArrayScale(array, k - 1);
            if (c.Debug) index = Ex.Call(BlitzArrays.IndexMethod, index, scale);
            index = Ex.Add(index, Ex.Multiply(values[k], scale));
        }
        return Element(c, Ex.ArrayAccess(storage.Array(array), index), array.Tag, need, before);
    }

    /// <summary>An element of a Blitz array: <paramref name="vector"/> is the array (a variable of a Blitz array type).</summary>
    public static Typed Vector(Context c, Typed vector, Typed subscript, SourcePosition at)
    {
        if (vector.Type.Vector is not { } shape) throw new BlitzCompileException("Variable must be a Blitz array", at);
        var index = Conversions.To(subscript, TypeTag.Int, at);
        var constant = index.Expression is ConstantExpression;
        if (index.Expression is ConstantExpression { Value: int k } && k >= shape.Length)
            throw new BlitzCompileException("Blitz array subscript out of range", at);
        var need = EvaluationOrder.VectorSubscript(index, vector, c.Debug);
        var (before, values) = Ordered(c, [index], [0]);
        var i = values[0];
        if (c.Debug && !constant) i = Ex.Call(BlitzArrays.VectorIndexMethod, i, Ex.Constant(shape.Length));
        return Element(c, Ex.ArrayAccess(vector.Expression, i), shape.Element, need, before);
    }

    /// <summary>DimNode::translate: the array is emptied (__bbUndimArray), then the sizes are evaluated in order and the
    /// array made with size + 1 elements per dimension, all 0, 0.0, "" or Null (__bbDimArray).</summary>
    public static Typed Dimension(Context c, ArraySymbol array, IReadOnlyList<Typed> sizes, SourcePosition at)
    {
        var element = Context.ClrType(array.Tag);
        var storage = c.Storage;
        var elements = storage.Array(array);
        var code = new List<Ex> { Ex.Assign(elements, Ex.Call(BlitzArrays.EmptyMethod(element))) };
        var n = sizes.Select(s => Conversions.To(s, TypeTag.Int, at).Expression).ToList();
        Ex length = Ex.Add(n[0], Ex.Constant(1));
        for (var k = 1; k < n.Count; k++)
        {
            var scale = storage.ArrayScale(array, k - 1);
            code.Add(Ex.Assign(scale, length));
            length = Ex.Multiply(scale, Ex.Add(n[k], Ex.Constant(1)));
        }
        code.Add(Ex.Assign(elements, Ex.Call(BlitzArrays.NewMethod(element), length)));
        return Typed.Statement(Ex.Block(typeof(void), code));
    }

    /// <summary>The subscripts to use, and the code that must run first: when any subscript has effects, every one that
    /// is not a constant is stored in a temporary, in Blitz3D's order.</summary>
    static (IReadOnlyList<Ex> Before, IReadOnlyList<Ex> Values) Ordered(Context c, IReadOnlyList<Typed> subscripts, IReadOnlyList<int> order)
    {
        var values = subscripts.Select(s => s.Expression).ToArray();
        if (!subscripts.Any(s => s.Effects && s.Expression is not ConstantExpression)) return ([], values);
        var before = new List<Ex>();
        foreach (var k in order)
        {
            if (values[k] is ConstantExpression) continue;
            var stored = c.Temporary(typeof(int));
            before.Add(Ex.Assign(stored, values[k]));
            values[k] = stored;
        }
        return (before, values);
    }

    static Typed Element(Context c, IndexExpression access, TypeTag type, int need, IReadOnlyList<Ex> before)
    {
        Ex load = before.Count == 0 ? access : Ex.Block(before.Append(access));
        return new Typed(load, type) { Need = need, Effects = true, Store = value => Store(c, access, type, need, before, value) };
    }

    /// <summary>VarNode::store: the value (already converted to the element type) and the element's address in Blitz3D's
    /// order (<see cref="EvaluationOrder.ValueFirst"/>). The CLR evaluates the array, the index, then the value; when the
    /// value must come first and either side has effects, the value is stored in a temporary first.</summary>
    static Typed Store(Context c, IndexExpression access, TypeTag type, int need, IReadOnlyList<Ex> before, Typed value)
    {
        var code = new List<Ex>();
        var v = value.Expression;
        if (EvaluationOrder.ValueFirst(type.Kind, value.Need, need) && v is not ConstantExpression && (value.Effects || before.Count > 0))
        {
            var stored = c.Temporary(v.Type);
            code.Add(Ex.Assign(stored, v));
            v = stored;
        }
        code.AddRange(before);
        code.Add(Ex.Assign(access, v));
        return Typed.Statement(Ex.Block(typeof(void), code));
    }
}
