using System.Linq.Expressions;
using Ex = System.Linq.Expressions.Expression;

namespace Bolt.Blitz;

/// <summary>Builds operators and argument lists so that operands with side effects run in the order Blitz3D runs them.
///
/// Blitz3D's x86 code generator labels each tile with the registers it needs (Sethi-Ullman, codegen_x86/tile.cpp
/// Tile::label: a leaf needs 1; two children needing the same need one more, else the larger) and evaluates the child that
/// needs more first, the left one on a tie, the right one when both need all six registers (Tile::eval). Which nodes are
/// tiles with children follows codegen_x86.cpp: int + and * fold a variable or constant operand into the instruction,
/// - and shifts fold only a right one, compares fold as genCompare does, float operations fold nothing, and runtime calls
/// (string concatenation and comparison, Mod, ^) take their arguments as a left-nested pair. A command's arguments are a
/// right-nested sequence (exprnode.cpp ExprSeqNode::translate). Measured on Blitz3D 1.98 with Input in the operands.
///
/// Only when an operand that runs first in Blitz3D would run second in the tree, and both can be observed, is it stored
/// in a lambda-level temporary first.</summary>
static class EvaluationOrder
{
    /// <summary>tile.cpp NUM_REGS.</summary>
    const int Registers = 6;

    static int Pair(int left, int right) => left == right ? left + 1 : Math.Max(left, right);

    static bool RightFirst(int left, int right) => (left >= Registers && right >= Registers) || right > left;

    /// <summary>matchMEM: a variable read (a local, a parameter, a field of the program's storage).</summary>
    static bool IsMemory(Expression e) => e is ParameterExpression or MemberExpression;

    static bool IsConstant(Expression e) => e is ConstantExpression;

    static bool IsMemoryOrConstant(Expression e) => IsMemory(e) || IsConstant(e);

    static Typed Keep(Typed result, Typed from) => result with { Need = from.Need, Effects = from.Effects };

    /// <summary>A conversion, keeping what the operand needs.</summary>
    public static Typed To(Typed value, TypeTag target, SourcePosition at) => Keep(Conversions.To(value, target, at), value);

    /// <summary>A unary operator (Conversions.Unary). Each is one tile over its operand, or a runtime call with one argument,
    /// so it needs what its operand needs.</summary>
    public static Typed Unary(string op, Typed operand, SourcePosition at) => Keep(Conversions.Unary(op, operand, at), operand);

    /// <summary>A binary operator (Conversions.Binary), evaluated in Blitz3D's order.</summary>
    public static Typed Binary(Context context, string op, Typed left, Typed right, SourcePosition at)
    {
        Typed a = left, b = right;
        int need;
        bool rightFirst;
        if (left.Type.Kind == BlitzKind.Object || right.Type.Kind == BlitzKind.Object)
        {
            // __bbObjCompare( l, r ), or an error Conversions reports.
            need = Pair(a.Need, b.Need);
            rightFirst = RightFirst(a.Need, b.Need);
        }
        else
        {
            var kind = Conversions.OperandKind(op, left.Type, right.Type);
            var type = new TypeTag(kind);
            a = To(left, type, at);
            b = To(right, type, at);
            (need, rightFirst) = Needs(op, kind, a, b);
        }

        var effects = a.Effects || b.Effects || CanFail(op, a, b);
        if (rightFirst && b.Effects && !IsConstant(a.Expression))
        {
            var temporary = context.Temporary(b.Expression.Type);
            var spilled = Conversions.Binary(op, a, new Typed(temporary, b.Type), at);
            return new Typed(Ex.Block(Ex.Assign(temporary, b.Expression), spilled.Expression), spilled.Type) { Need = need, Effects = effects };
        }
        return Conversions.Binary(op, a, b, at) with { Need = need, Effects = effects };
    }

    /// <summary>Int / and Mod by anything but a constant can fail (division by zero).</summary>
    static bool CanFail(string op, Typed a, Typed b) =>
        op is "/" or "mod" && a.Type.Kind == BlitzKind.Int && b.Type.Kind == BlitzKind.Int && !IsConstant(b.Expression);

    /// <summary>The need of the operator's tile over operands already converted to <paramref name="kind"/>, and whether
    /// the right operand is evaluated before the left one's value is taken.</summary>
    static (int Need, bool RightFirst) Needs(string op, BlitzKind kind, Typed a, Typed b)
    {
        (int, bool) Both() => (Pair(a.Need, b.Need), RightFirst(a.Need, b.Need));
        (int, bool) LeftOnly() => (a.Need, false);    // the right operand is part of the instruction, read after the left
        (int, bool) RightOnly() => (b.Need, true);    // the left operand is part of the instruction, read after the right

        if (kind != BlitzKind.Int) return Both();     // floats and strings (runtime calls) fold nothing
        var bFolds = IsMemoryOrConstant(b.Expression);
        var aFolds = IsMemoryOrConstant(a.Expression);
        switch (op)
        {
            case "+" or "*":
                return bFolds ? LeftOnly() : aFolds ? RightOnly() : Both();
            case "-":
                return bFolds ? LeftOnly() : Both();
            case "/":
                return PowerOfTwo(b) ? LeftOnly() : Both();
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

    static bool PowerOfTwo(Typed t) => t.Expression is ConstantExpression { Value: int n } && n != 0 && (n & (n - 1)) == 0;

    /// <summary>The need of a command's argument sequence, and the order in which Blitz3D evaluates the arguments: a
    /// right-nested sequence seq(a0, seq(a1, ... seq(an-1))), each argument a move tile over its value.</summary>
    public static (int Need, IReadOnlyList<int> Order) Arguments(IReadOnlyList<Typed> arguments)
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

    /// <summary>True when an argument with effects runs, in Blitz3D, before a non-constant argument written left of it.</summary>
    static bool Reordered(IReadOnlyList<int> order, IReadOnlyList<Typed> arguments)
    {
        for (var i = 0; i < order.Count; i++)
            for (var j = i + 1; j < order.Count; j++)
                if (order[i] > order[j] && arguments[order[i]].Effects && !IsConstant(arguments[order[j]].Expression))
                    return true;
        return false;
    }

    /// <summary>The argument values to pass, in parameter order, with the code that must run first: when Blitz3D's order
    /// differs from the parameter order for arguments that can be observed, every non-constant argument is stored in a
    /// temporary in Blitz3D's order.</summary>
    public static (IReadOnlyList<Expression> Before, IReadOnlyList<Expression> Values, int Need) Arguments(Context context, IReadOnlyList<Typed> arguments)
    {
        var (need, order) = Arguments(arguments);
        var values = arguments.Select(a => a.Expression).ToArray();
        if (!Reordered(order, arguments)) return ([], values, need);

        var before = new List<Expression>();
        foreach (var k in order)
        {
            if (IsConstant(values[k])) continue;
            var temporary = context.Temporary(values[k].Type);
            before.Add(Ex.Assign(temporary, values[k]));
            values[k] = temporary;
        }
        return (before, values, need);
    }
}
