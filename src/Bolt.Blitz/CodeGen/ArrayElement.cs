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
        var converted = subscripts.Select(s => Conversions.To(s, TypeTag.Int, at, c)).ToList();
        var (need, order) = EvaluationOrder.Subscripts(converted, c.Debug);
        var (before, values) = Ordered(c, converted, order);

        // The flattened index: subscript 0 + subscript 1 * scale 0 + subscript 2 * scale 1 ...; in debug mode each partial
        // index is checked against its scale (the last one against the length, by the CLR).
        var storage = c.Storage;
        var index = values[0];
        for (var k = 1; k < values.Count; k++)
        {
            var scale = storage.ArrayScale(array, k - 1);
            if (c.Debug) index = Ex.Call(RuntimeMembers.ArrayIndex, index, scale);
            index = Ex.Add(index, Ex.Multiply(values[k], scale));
        }
        return Element(c, Ex.ArrayAccess(storage.Array(array), index), array.Tag, need, before, before.Count > 0);
    }

    /// <summary>An element of a Blitz array: <paramref name="vector"/> is the array (a variable of a Blitz array type, or
    /// a Blitz array field of an object). A base that is not a variable is evaluated before or after the subscript as
    /// Blitz3D does (<see cref="EvaluationOrder.VectorBaseFirst"/>); when that order can be observed, the one that runs
    /// first is stored first.</summary>
    public static Typed Vector(Context c, Typed vector, Typed subscript, SourcePosition at)
    {
        if (vector.Type.Vector is not { } shape) throw new BlitzCompileException("Variable must be a Blitz array", at);
        var index = Conversions.To(subscript, TypeTag.Int, at, c);
        var constant = index.Expression is ConstantExpression;
        if (index.Expression is ConstantExpression { Value: int k } && k >= shape.Length)
            throw new BlitzCompileException("Blitz array subscript out of range", at);
        var need = EvaluationOrder.VectorSubscript(index, vector, c.Debug);
        var baseIsVariable = EvaluationOrder.IsMemory(vector.Expression);
        var array = vector.Expression;
        IReadOnlyList<Ex> before;
        Ex i;
        if (!baseIsVariable && !constant && (index.Effects || vector.Effects) && EvaluationOrder.VectorBaseFirst(index, vector, c.Debug))
        {
            var stored = c.Temporary(array.Type);
            before = [Ex.Assign(stored, array)];
            array = stored;
            i = index.Expression;
        }
        else if (!baseIsVariable && !constant && (index.Effects || vector.Effects))
        {
            var stored = c.Temporary(typeof(int)); // the subscript runs first, the base is read after it
            before = [Ex.Assign(stored, index.Expression)];
            i = stored;
        }
        else
        {
            var (ordered, values) = Ordered(c, [index], [0]);
            before = ordered;
            i = values[0];
        }
        if (c.Debug && !constant) i = Ex.Call(RuntimeMembers.ArrayVectorIndex, i, Ex.Constant(shape.Length));
        return Element(c, Ex.ArrayAccess(array, i), shape.Element, need, before, before.Count > 0 || (!baseIsVariable && vector.Effects));
    }

    /// <summary>DimNode::translate: the array is emptied (__bbUndimArray), then the sizes are evaluated in order and the
    /// array made with size + 1 elements per dimension, all 0, 0.0, "" or Null (__bbDimArray).</summary>
    public static Typed Dimension(Context c, ArraySymbol array, IReadOnlyList<Typed> sizes, SourcePosition at)
    {
        var element = c.ClrType(array.Tag);
        var storage = c.Storage;
        var elements = storage.Array(array);
        var code = new List<Ex> { Ex.Assign(elements, Ex.Call(RuntimeMembers.EmptyArray(element))) };
        var n = sizes.Select(s => Conversions.To(s, TypeTag.Int, at, c).Expression).ToList();
        Ex length = Ex.Add(n[0], Ex.Constant(1));
        for (var k = 1; k < n.Count; k++)
        {
            var scale = storage.ArrayScale(array, k - 1);
            code.Add(Ex.Assign(scale, length));
            length = Ex.Multiply(scale, Ex.Add(n[k], Ex.Constant(1)));
        }
        code.Add(Ex.Assign(elements, Ex.Call(RuntimeMembers.NewArray(element), length)));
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

    /// <param name="addressEffects">Whether evaluating the element's address can be observed (subscripts or a base with
    /// effects), so that a value Blitz3D evaluates first must be stored first.</param>
    static Typed Element(Context c, IndexExpression access, TypeTag type, int need, IReadOnlyList<Ex> before, bool addressEffects)
    {
        Ex load = before.Count == 0 ? access : Ex.Block(before.Append(access));
        return new Typed(load, type) { Need = need, Effects = true, Store = value => Store(c, access, type, need, before, addressEffects, value) };
    }

    /// <summary>VarNode::store: the value (already converted to the element type) and the element's address in Blitz3D's
    /// order (<see cref="EvaluationOrder.ValueFirst"/>). The CLR evaluates the array, the index, then the value; when the
    /// value must come first and either side has effects, the value is stored in a temporary first.</summary>
    static Typed Store(Context c, IndexExpression access, TypeTag type, int need, IReadOnlyList<Ex> before, bool addressEffects, Typed value)
    {
        var code = new List<Ex>();
        var v = value.Expression;
        if (EvaluationOrder.ValueFirst(type.Kind, value.Need, need) && v is not ConstantExpression && (value.Effects || addressEffects))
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
