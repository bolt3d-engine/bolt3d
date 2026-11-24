using System.Linq.Expressions;
using Ex = System.Linq.Expressions.Expression;

namespace Bolt.Blitz;

/// <summary>The order in which Blitz3D evaluates operands and arguments, and when the tree must store one first so that it
/// runs in that order.
///
/// Rules for builders (later tasks):
/// - Build operators only through <see cref="Conversions"/> (Binary needs a temporary factory, <c>Context.Temporary</c>),
///   and call lists only through <see cref="Arguments"/>. Nothing else may order operands.
/// - A <see cref="Typed"/> that is not a leaf (constant, variable) must say its <see cref="Typed.Need"/>
///   (reading a missing one throws) and, if it is pure, <c>Effects = false</c> (by default it has effects). A call of a
///   command or a Blitz function needs what its argument sequence needs (<see cref="Arguments"/>) and has effects.
///
/// The model (all of it measured on Blitz3D 1.98 with Input in the operands, and explained by the source): Blitz3D's x86
/// code generator labels each tile with the registers it needs (Sethi-Ullman, codegen_x86/tile.cpp Tile::label: a leaf
/// needs 1; two children needing the same need one more, else the larger) and evaluates the child that needs more first,
/// the left one on a tie, the right one when both need all six registers (Tile::eval). Which nodes are tiles with two
/// children follows codegen_x86.cpp: int + and * fold a variable or constant operand on either side into the
/// instruction, - folds only a right one, / only a constant power of two, shifts only a constant count, And/Or/Xor fold
/// nothing, compares fold as genCompare does; float operations fold nothing; runtime calls (string concatenation and
/// comparison, Mod, ^) take their arguments as a left-nested pair. A command's arguments are a right-nested sequence
/// (exprnode.cpp ExprSeqNode::translate), each argument a tile over its value.
///
/// A field of a Blitz object (varnode.cpp FieldVarNode) is mem(add(mem(object), offset)): never folded memory, a chain of
/// one-child tiles over the object expression, so it needs what the object expression needs (1 for a variable) and, as it
/// can fail, has effects. Blitz3D's debug build adds only one-child jumpf tiles around it (and around After, Before and
/// Insert), so the order is the same in both builds. Field stores follow <see cref="ValueFirst"/>.
///
/// Where Blitz3D runs an operand earlier than the tree would, and either side has effects (so one can change what the
/// other reads), the earlier one is stored in a lambda-level temporary first. Constants are never stored.</summary>
static class EvaluationOrder
{
    /// <summary>tile.cpp NUM_REGS.</summary>
    internal const int Registers = 6;

    static int Pair(int left, int right) => left == right ? left + 1 : Math.Max(left, right);

    /// <summary>Tile::eval: whether the right child of a two-child tile is evaluated before the left one.</summary>
    internal static bool RightFirst(int left, int right) => (left >= Registers && right >= Registers) || right > left;

    /// <summary>matchMEM: a variable read (a local, a parameter, a field of the program's storage, which is a static field
    /// read or a field of the program instance read from one). A field of a Blitz object is not: Blitz3D loads it through
    /// the object pointer (varnode.cpp FieldVarNode, mem(add(mem(object), offset))), which no instruction folds.</summary>
    internal static bool IsMemory(Expression e) => e is ParameterExpression
        or MemberExpression { Expression: null or UnaryExpression { NodeType: ExpressionType.Convert, Operand: MemberExpression { Expression: null } } };

    static bool IsConstant(Expression e) => e is ConstantExpression;

    static bool IsMemoryOrConstant(Expression e) => IsMemory(e) || IsConstant(e);

    /// <summary>The need of a binary operator's tile over operands already converted to <paramref name="kind"/> (null for
    /// object operands), and whether Blitz3D evaluates the right operand before it takes the left one's value.</summary>
    internal static (int Need, bool RightFirst) Plan(string op, BlitzKind? kind, Typed a, Typed b)
    {
        (int, bool) Both() => (Pair(a.Need, b.Need), RightFirst(a.Need, b.Need));
        (int, bool) LeftOnly() => (a.Need, false);    // the right operand is part of the instruction, read after the left
        (int, bool) RightOnly() => (b.Need, true);    // the left operand is part of the instruction, read after the right

        if (kind != BlitzKind.Int) return Both();     // floats, strings and objects (runtime calls) fold nothing
        var bFolds = IsMemoryOrConstant(b.Expression);
        var aFolds = IsMemoryOrConstant(a.Expression);
        switch (op)
        {
            case "+" or "*":
                return bFolds ? LeftOnly() : aFolds ? RightOnly() : Both();
            case "-":
                return bFolds ? LeftOnly() : Both();
            case "/":
                return b.Expression is ConstantExpression { Value: int d } && Conversions.IsPowerOfTwo(d) ? LeftOnly() : Both();
            case "shl" or "shr" or "sar":
                return IsConstant(b.Expression) ? LeftOnly() : Both();
            case "=" or "<>" or "<" or ">" or "<=" or ">=":
                // genCompare: cmp [mem],const has no children; cmp [mem],reg evaluates only the right; cmp reg,[mem]|const only the left.
                if (IsMemory(a.Expression)) return IsConstant(b.Expression) ? (1, false) : RightOnly();
                return bFolds ? LeftOnly() : Both();
            default: // mod (__bbMod), and, or, xor
                return Both();
        }
    }

    /// <summary>True when the right operand must be stored before the left one is evaluated: Blitz3D evaluates it first,
    /// either side has effects, and neither is a constant.</summary>
    internal static bool MustStoreRightFirst(bool rightFirst, Typed a, Typed b) =>
        rightFirst && (a.Effects || b.Effects) && !IsConstant(a.Expression) && !IsConstant(b.Expression);

    /// <summary>The need of a call's argument sequence, and the order in which Blitz3D evaluates the arguments: a
    /// right-nested sequence seq(a0, seq(a1, ... seq(an-1))). An empty list needs 1 (the call tile is a leaf).</summary>
    internal static (int Need, IReadOnlyList<int> Order) Order(IReadOnlyList<Typed> arguments)
    {
        var n = arguments.Count;
        if (n == 0) return (1, []);
        var order = new List<int> { n - 1 };
        var rest = arguments[n - 1].Need;
        for (var k = n - 2; k >= 0; k--)
        {
            var need = arguments[k].Need;
            if (RightFirst(need, rest)) order.Add(k);
            else order.Insert(0, k);
            rest = Pair(need, rest);
        }
        return (rest, order);
    }

    /// <summary>True when Blitz3D runs some argument before one written left of it, either of the two has effects, and
    /// neither is a constant.</summary>
    static bool Reordered(IReadOnlyList<int> order, IReadOnlyList<Typed> arguments)
    {
        for (var i = 0; i < order.Count; i++)
            for (var j = i + 1; j < order.Count; j++)
            {
                Typed first = arguments[order[i]], second = arguments[order[j]];
                if (order[i] > order[j] && (first.Effects || second.Effects)
                    && !IsConstant(first.Expression) && !IsConstant(second.Expression))
                    return true;
            }
        return false;
    }

    // A tile while modelling an element address: its need, and the subscripts it evaluates, in order.
    readonly record struct Tile(int Need, IReadOnlyList<int> Order)
    {
        public static readonly Tile Header = new(1, []); // a read of the array's own storage (data pointer, scale, bound)

        public static Tile Of(int need, params int[] order) => new(need, order);

        /// <summary>A tile with two children (Tile::label and Tile::eval).</summary>
        public static Tile Two(Tile left, Tile right) => new(Pair(left.Need, right.Need),
            RightFirst(left.Need, right.Need) ? [.. right.Order, .. left.Order] : [.. left.Order, .. right.Order]);

        /// <summary>A tile with one child and an operand folded into its instruction (a variable or constant), which is
        /// read when the instruction runs, after the child.</summary>
        public static Tile Folding(Tile child, int folded) => child with { Order = [.. child.Order, folded] };
    }

    /// <summary>The need of a Dim array element's address and the order in which Blitz3D evaluates its subscripts
    /// (already converted to int), from varnode.cpp ArrayVarNode::translate and codegen_x86.cpp: the address is
    /// add(mem(_a), mul(t, 4)), which needs what t needs; t is the first subscript, then add(t, mul(subscript k, scale k-1))
    /// for each further one, where add folds a variable or constant t (only possible for the bare first subscript) and mul
    /// folds a variable or constant subscript. In debug mode each step is jumpge(t, bound), a tile over t and a read of
    /// the bound, so it needs at least 2. Two such tiles in a row run the one that needs more first, the left one on a tie.</summary>
    internal static (int Need, IReadOnlyList<int> Order) Subscripts(IReadOnlyList<Typed> subscripts, bool debug)
    {
        var t = Tile.Of(subscripts[0].Need, 0);
        if (debug) t = Tile.Two(t, Tile.Header);
        for (var k = 1; k < subscripts.Count; k++)
        {
            var e = subscripts[k].Expression;
            var scaled = IsMemoryOrConstant(e) ? Tile.Folding(Tile.Header, k) : Tile.Two(Tile.Of(subscripts[k].Need, k), Tile.Header);
            t = !debug && k == 1 && IsMemoryOrConstant(subscripts[0].Expression)
                ? Tile.Folding(scaled, 0)
                : Tile.Two(t, scaled);
            if (debug) t = Tile.Two(t, Tile.Header);
        }
        return (t.Need, t.Order);
    }

    /// <summary>The need of a Blitz array element's address (varnode.cpp VectorVarNode::translate): a constant subscript is
    /// part of the address (1); any other is mul(subscript, 4), in debug mode over jumpge(subscript, size). The array
    /// variable is added last, folded when it is a variable read.</summary>
    internal static int VectorSubscript(Typed subscript, Typed vector, bool debug)
    {
        if (IsConstant(subscript.Expression)) return IsMemory(vector.Expression) ? 1 : vector.Need; // add(const, base) folds the constant
        var need = SubscriptNeed(subscript, debug);
        return IsMemory(vector.Expression) ? need : Pair(need, vector.Need);
    }

    static int SubscriptNeed(Typed subscript, bool debug) => debug ? Pair(subscript.Need, 1) : subscript.Need;

    /// <summary>Whether Blitz3D evaluates a Blitz array's base (the array itself, when it is not a variable: a field of an
    /// object) before a subscript that is not a constant: add(mul(subscript, 4), base) is a tile with the subscript on the
    /// left, so the base goes first only when it needs more (VectorVarNode::translate).</summary>
    internal static bool VectorBaseFirst(Typed subscript, Typed vector, bool debug) =>
        RightFirst(SubscriptNeed(subscript, debug), vector.Need);

    /// <summary>Whether a store evaluates the value before the element's or field's address: an int or float store is
    /// move(value, mem(address)), a tile with the value on the left; a string or object store is __bbStrStore or
    /// __bbObjStore(address, value), an argument sequence with the address on the left (varnode.cpp VarNode::store).</summary>
    internal static bool ValueFirst(BlitzKind kind, int valueNeed, int addressNeed) =>
        kind is BlitzKind.String or BlitzKind.Object ? RightFirst(addressNeed, valueNeed) : !RightFirst(valueNeed, addressNeed);

    /// <summary>The argument values to pass, in parameter order, with the code that must run before the call and the need
    /// of the sequence. When Blitz3D's order would be observable and differs from the parameter order, every
    /// non-constant argument is stored in a temporary in Blitz3D's order.</summary>
    public static (IReadOnlyList<Expression> Before, IReadOnlyList<Expression> Values, int Need) Arguments(
        IReadOnlyList<Typed> arguments, Func<Type, ParameterExpression> temporary)
    {
        var (need, order) = Order(arguments);
        var values = arguments.Select(a => a.Expression).ToArray();
        if (!Reordered(order, arguments)) return ([], values, need);

        var before = new List<Expression>();
        foreach (var k in order)
        {
            if (IsConstant(values[k])) continue;
            var stored = temporary(values[k].Type);
            before.Add(Ex.Assign(stored, values[k]));
            values[k] = stored;
        }
        return (before, values, need);
    }
}
