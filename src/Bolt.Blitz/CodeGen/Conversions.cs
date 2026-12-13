using System.Linq.Expressions;
using System.Reflection;
using Ex = System.Linq.Expressions.Expression;

namespace Bolt.Blitz;

/// <summary>The one place that decides implicit conversions and operator typing, and builds them as expressions
/// (compiler/exprnode.cpp: CastNode, ArithExprNode, RelExprNode, BinExprNode, UniExprNode; compiler/type.cpp canCastTo).
/// Like Blitz3D, operations on constants are folded at compile time, so a constant zero divisor is a compile error and a
/// constant power-of-two divisor is known. The operator names are those of the grammar's s-expression text.
/// Every result carries what <see cref="EvaluationOrder"/> needs (<see cref="Typed.Need"/>, <see cref="Typed.Effects"/>), and
/// <see cref="Binary"/> evaluates its operands in Blitz3D's order; there is no other way to build an operator.</summary>
static class Conversions
{
    const string IllegalConversion = "Illegal type conversion";

    static readonly MethodInfo IntToString = Method(typeof(BlitzConvert), nameof(BlitzConvert.ToString), typeof(int));
    static readonly MethodInfo FloatToString = Method(typeof(BlitzConvert), nameof(BlitzConvert.ToString), typeof(float));
    static readonly MethodInfo FloatToInt = Method(typeof(BlitzConvert), nameof(BlitzConvert.ToInt), typeof(float));
    static readonly MethodInfo StringToInt = Method(typeof(BlitzConvert), nameof(BlitzConvert.ToInt), typeof(string));
    static readonly MethodInfo StringToFloat = Method(typeof(BlitzConvert), nameof(BlitzConvert.ToFloat), typeof(string));
    static readonly MethodInfo IntDivide = Method(typeof(BlitzMath), nameof(BlitzMath.Divide), typeof(int), typeof(int));
    static readonly MethodInfo IntModulo = Method(typeof(BlitzMath), nameof(BlitzMath.Modulo), typeof(int), typeof(int));
    static readonly MethodInfo FloatPow = Method(typeof(BlitzMath), nameof(BlitzMath.Pow), typeof(float), typeof(float));
    static readonly MethodInfo IntAbs = Method(typeof(BlitzMath), nameof(BlitzMath.Abs), typeof(int));
    static readonly MethodInfo FloatAbs = Method(typeof(BlitzMath), nameof(BlitzMath.Abs), typeof(float));
    static readonly MethodInfo IntSgn = Method(typeof(BlitzMath), nameof(BlitzMath.Sgn), typeof(int));
    static readonly MethodInfo FloatSgn = Method(typeof(BlitzMath), nameof(BlitzMath.Sgn), typeof(float));
    static readonly MethodInfo FloatEqual = Method(typeof(BlitzMath), nameof(BlitzMath.FloatEqual), typeof(float), typeof(float));
    static readonly MethodInfo FloatNotEqual = Method(typeof(BlitzMath), nameof(BlitzMath.FloatNotEqual), typeof(float), typeof(float));
    static readonly MethodInfo Concat = Method(typeof(string), nameof(string.Concat), typeof(string), typeof(string));
    static readonly MethodInfo ObjectAddress = RuntimeMembers.ObjectAddress;
    static readonly MethodInfo CompareOrdinal = Method(typeof(string), nameof(string.CompareOrdinal), typeof(string), typeof(string));

    // The runtime calls of conversions and operators that never raise a Blitz runtime error.
    static readonly HashSet<MethodInfo> neverFail =
    [
        IntToString, FloatToString, FloatToInt, StringToInt, StringToFloat, FloatPow, IntAbs, FloatAbs, IntSgn, FloatSgn,
        FloatEqual, FloatNotEqual, Concat, CompareOrdinal, RuntimeMembers.ObjectSame,
    ];

    /// <summary>Whether a runtime call in compiled code can never raise a Blitz runtime error (a conversion, a comparison,
    /// an operator other than int / and Mod); anything else may (StatementIds.cs).</summary>
    internal static bool CannotFail(MethodInfo method) => neverFail.Contains(method);

    static MethodInfo Method(Type type, string name, params Type[] parameters) =>
        type.GetMethod(name, BindingFlags.Public | BindingFlags.Static, parameters)
        ?? throw new InvalidOperationException($"{type.Name}.{name} not found");

    // ----- conversions -----

    /// <summary>Converts to <paramref name="target"/>: int, float and string convert to each other; an object only to its
    /// own type, and Null to any object type (type.cpp canCastTo). Anything else is the compile error "Illegal type
    /// conversion". Null converted to an object type is a null of that type's class in <paramref name="program"/>, which
    /// is why every caller passes its context.</summary>
    public static Typed To(Typed value, TypeTag target, SourcePosition at, Context program)
    {
        if (value.Type == target && target.Kind != BlitzKind.Unspecified) return value;
        if (BlitzType.IsNull(value.Type) && target.Kind == BlitzKind.Object)
            return new Typed(Ex.Constant(null, program.ClrType(target)), target);
        return Basic(value, target, at);
    }

    /// <summary><see cref="To"/> for a target that is not an object type (an operator's operands, a condition), which
    /// needs no program.</summary>
    static Typed Basic(Typed value, TypeTag target, SourcePosition at)
    {
        var from = value.Type;
        if (from == target && from.Kind != BlitzKind.Unspecified) return value;
        if (!IsNumberOrString(from) || !IsNumberOrString(target)) throw new BlitzCompileException(IllegalConversion, at);

        if (value.Expression is ConstantExpression { Value: { } constant })
            return Constant(Convert(constant, target.Kind));

        var e = value.Expression;
        return new Typed((from.Kind, target.Kind) switch
        {
            (BlitzKind.Int, BlitzKind.Float) => Ex.Convert(e, typeof(float)),
            (BlitzKind.Int, _) => Ex.Call(IntToString, e),
            (BlitzKind.Float, BlitzKind.Int) => Ex.Call(FloatToInt, e),
            (BlitzKind.Float, _) => Ex.Call(FloatToString, e),
            (_, BlitzKind.Int) => Ex.Call(StringToInt, e),
            _ => Ex.Call(StringToFloat, e),
        }, target) { Need = value.Need, Effects = value.Effects }; // a conversion is one tile or a runtime call over its operand
    }

    static object Convert(object value, BlitzKind target) => (value, target) switch
    {
        (int i, BlitzKind.Float) => (float)i,
        (int i, BlitzKind.String) => BlitzConvert.ToString(i),
        (float f, BlitzKind.Int) => BlitzConvert.ToInt(f),
        (float f, BlitzKind.String) => BlitzConvert.ToString(f),
        (string s, BlitzKind.Int) => BlitzConvert.ToInt(s),
        (string s, BlitzKind.Float) => BlitzConvert.ToFloat(s),
        _ => value,
    };

    /// <summary>A condition for If, While, Until and the like: the value converted to int, true when not 0. A comparison
    /// (whose int form is test ? 1 : 0, possibly after the store of an operand) gives its boolean test directly, so the
    /// condition does not turn it into 1 or 0 and back; the operands still run once, in the same order.</summary>
    public static Expression Truth(Typed value, SourcePosition at)
    {
        var i = Basic(value, TypeTag.Int, at).Expression;
        if (i is ConstantExpression { Value: int n }) return Ex.Constant(n != 0);
        return BooleanOf(i) ?? Ex.NotEqual(i, Ex.Constant(0));
    }

    /// <summary>The boolean test of a comparison's int form (<see cref="Bool"/>), also as the last expression of a block
    /// without variables (an operand stored first); null for anything else.</summary>
    static Expression? BooleanOf(Expression e) => e switch
    {
        ConditionalExpression { IfTrue: ConstantExpression { Value: 1 }, IfFalse: ConstantExpression { Value: 0 } } c => c.Test,
        BlockExpression { Variables.Count: 0 } b when BooleanOf(b.Result) is { } test => Ex.Block(b.Expressions.SkipLast(1).Append(test)),
        _ => null,
    };

    // ----- binary operators -----

    /// <summary>A binary operator: <c>+ - * / mod ^</c>, <c>= &lt;&gt; &lt; &gt; &lt;= &gt;=</c>, <c>and or xor shl shr sar</c>.
    /// The operands run in Blitz3D's order: when Blitz3D evaluates the right one first and the order can be observed, the
    /// right one is stored first in a variable from <paramref name="temporary"/> (a lambda-level variable).</summary>
    public static Typed Binary(string op, Typed left, Typed right, SourcePosition at, Func<Type, ParameterExpression> temporary)
    {
        Typed a = left, b = right;
        BlitzKind? kind = null;
        if (IsNumberOrString(left.Type) && IsNumberOrString(right.Type))
        {
            kind = OperandKind(op, left.Type, right.Type);
            a = Basic(left, new TypeTag(kind.Value), at);
            b = Basic(right, new TypeTag(kind.Value), at);
        }
        var (need, rightFirst) = EvaluationOrder.Plan(op, kind, a, b);

        Typed result;
        if (EvaluationOrder.MustStoreRightFirst(rightFirst, a, b))
        {
            var stored = temporary(b.Expression.Type);
            var code = Code(op, a, new Typed(stored, b.Type), at);
            result = new Typed(Ex.Block(Ex.Assign(stored, b.Expression), code.Expression), code.Type);
        }
        else
        {
            result = Code(op, a, b, at);
            if (result.Expression is ConstantExpression) return result; // folded
        }
        var fails = kind == BlitzKind.Int && op is "/" or "mod" && b.Expression is not ConstantExpression; // division by zero
        return result with { Need = need, Effects = a.Effects || b.Effects || fails };
    }

    static Typed Code(string op, Typed left, Typed right, SourcePosition at) => op switch
    {
        "+" or "-" or "*" or "/" or "mod" or "^" => Arithmetic(op, left, right, at),
        "=" or "<>" or "<" or ">" or "<=" or ">=" => Relation(op, left, right, at),
        "and" or "or" or "xor" or "shl" or "shr" or "sar" => Bitwise(op, left, right, at),
        _ => throw new ArgumentException($"unknown binary operator '{op}'", nameof(op)),
    };

    /// <summary>The kind both operands of a binary operator on numbers or strings are converted to (ArithExprNode,
    /// RelExprNode and BinExprNode semant): bitwise operators work on ints; otherwise a string on either side makes it
    /// string, then <c>^</c> (arithmetic only) or a float on either side makes it float, else int. Object operands are
    /// not covered (they keep their own type).</summary>
    internal static BlitzKind OperandKind(string op, TypeTag left, TypeTag right)
    {
        if (op is "and" or "or" or "xor" or "shl" or "shr" or "sar") return BlitzKind.Int;
        if (left.Kind == BlitzKind.String || right.Kind == BlitzKind.String) return BlitzKind.String;
        if (op == "^" || left.Kind == BlitzKind.Float || right.Kind == BlitzKind.Float) return BlitzKind.Float;
        return BlitzKind.Int;
    }

    /// <summary>ArithExprNode: a string on either side makes <c>+</c> a concatenation and any other operator an error;
    /// otherwise float if either side is float or the operator is <c>^</c>, else int.</summary>
    static Typed Arithmetic(string op, Typed left, Typed right, SourcePosition at)
    {
        if (left.Type.Kind == BlitzKind.Object || right.Type.Kind == BlitzKind.Object)
            throw new BlitzCompileException("Arithmetic operator cannot be applied to custom type objects", at);
        var kind = OperandKind(op, left.Type, right.Type);
        if (kind == BlitzKind.String && op != "+") throw new BlitzCompileException("Operator cannot be applied to strings", at);
        var type = new TypeTag(kind);
        var a = Basic(left, type, at).Expression;
        var b = Basic(right, type, at).Expression;

        var rc = b as ConstantExpression;
        if (op is "/" or "mod" && (rc?.Value is int id && id == 0 || rc?.Value is float fd && fd == 0))
            throw new BlitzCompileException("Division by zero", at);
        if (a is ConstantExpression lc && rc is not null)
            return Constant(FoldArithmetic(op, lc.Value!, rc.Value!));

        return new Typed(kind switch
        {
            BlitzKind.String => Ex.Call(Concat, a, b),
            BlitzKind.Int => op switch
            {
                "+" => Ex.Add(a, b),
                "-" => Ex.Subtract(a, b),
                "*" => Ex.Multiply(a, b),
                // codegen_x86.cpp munchArith: a constant power-of-two divisor becomes sar, which rounds down.
                "/" when rc?.Value is int d && IsPowerOfTwo(d) => Ex.RightShift(a, Ex.Constant(int.TrailingZeroCount(d))),
                "/" => Ex.Call(IntDivide, a, b),
                _ => Ex.Call(IntModulo, a, b),
            },
            _ => op switch
            {
                "+" => Ex.Add(a, b),
                "-" => Ex.Subtract(a, b),
                "*" => Ex.Multiply(a, b),
                "/" => Ex.Divide(a, b),
                "mod" => Ex.Modulo(a, b), // fmod (basic.cpp _bbFMod)
                _ => Ex.Call(FloatPow, a, b),
            },
        }, type);
    }

    /// <summary>getShift in codegen_x86.cpp: 1 &lt;&lt; k for k in 0..31, which includes int.MinValue.</summary>
    internal static bool IsPowerOfTwo(int d) => d != 0 && (d & (d - 1)) == 0;

    /// <summary>ArithExprNode::semant's folding, which uses C++ / (truncating, not the shift) and fmod/pow.</summary>
    static object FoldArithmetic(string op, object a, object b) => (a, b) switch
    {
        (string x, string y) => x + y,
        (int x, int y) => unchecked(op switch
        {
            "+" => x + y,
            "-" => x - y,
            "*" => x * y,
            "/" => y == -1 ? -x : x / y,
            _ => y == -1 ? 0 : x % y,
        }),
        (float x, float y) => op switch
        {
            "+" => x + y,
            "-" => x - y,
            "*" => x * y,
            "/" => x / y,
            "mod" => x % y,
            _ => BlitzMath.Pow(x, y),
        },
        _ => throw new InvalidOperationException("operands of different types"),
    };

    /// <summary>RelExprNode: objects allow only = and &lt;&gt;, against the same type or Null; otherwise the operands are
    /// compared as strings if either is a string, else as floats if either is a float, else as ints. The result is int 1 or 0.</summary>
    static Typed Relation(string op, Typed left, Typed right, SourcePosition at)
    {
        if (left.Type.Kind == BlitzKind.Object || right.Type.Kind == BlitzKind.Object)
        {
            // RelExprNode::semant: = and <> only, both sides cast to the type that is not Null; node.cpp compare calls
            // _bbObjCompare, which compares the objects' fields, so a deleted object equals Null and any other deleted one.
            if (op is not ("=" or "<>")) throw new BlitzCompileException("Illegal operator for custom type objects", at);
            var objectType = BlitzType.IsNull(left.Type) ? right.Type : left.Type;
            foreach (var side in new[] { left.Type, right.Type })
                if (side != objectType && !(BlitzType.IsNull(side) && objectType.Kind == BlitzKind.Object))
                    throw new BlitzCompileException(IllegalConversion, at);
            var l = left.Expression;
            var r = right.Expression;
            if (l is ConstantExpression && r is ConstantExpression) // Null = Null
                return Constant(op == "=" ? 1 : 0);
            Expression same = Ex.Call(RuntimeMembers.ObjectSame, l, r);
            return Bool(op == "=" ? same : Ex.Not(same));
        }

        var kind = OperandKind(op, left.Type, right.Type);
        var type = new TypeTag(kind);
        var a = Basic(left, type, at).Expression;
        var b = Basic(right, type, at).Expression;
        if (a is ConstantExpression lc && b is ConstantExpression rc)
            return Constant(FoldRelation(op, lc.Value!, rc.Value!) ? 1 : 0);

        return Bool(kind switch
        {
            BlitzKind.String => op switch
            {
                "=" => Ex.Equal(a, b),
                "<>" => Ex.NotEqual(a, b),
                _ => Compare(op, Ex.Call(CompareOrdinal, a, b), Ex.Constant(0)),
            },
            // codegen_x86.cpp munchFPRelop: with NaN (unordered) = gives 1, <> 0, < 0, > 1, <= 0, >= 1, as Blitz3D printed
            // for operands of equal complexity. Each form evaluates each operand once.
            BlitzKind.Float => op switch
            {
                "=" => Ex.Call(FloatEqual, a, b),
                "<>" => Ex.Call(FloatNotEqual, a, b),
                "<" => Ex.LessThan(a, b),
                ">" => Ex.Not(Ex.LessThanOrEqual(a, b)),
                "<=" => Ex.LessThanOrEqual(a, b),
                _ => Ex.Not(Ex.LessThan(a, b)),
            },
            _ => Compare(op, a, b),
        });
    }

    static Expression Compare(string op, Expression a, Expression b) => op switch
    {
        "=" => Ex.Equal(a, b),
        "<>" => Ex.NotEqual(a, b),
        "<" => Ex.LessThan(a, b),
        ">" => Ex.GreaterThan(a, b),
        "<=" => Ex.LessThanOrEqual(a, b),
        _ => Ex.GreaterThanOrEqual(a, b),
    };

    static bool FoldRelation(string op, object a, object b) => (a, b) switch
    {
        (int x, int y) => Ordered(op, x.CompareTo(y)),
        (string x, string y) => Ordered(op, string.CompareOrdinal(x, y)),
        (float x, float y) => op switch
        {
            "=" => BlitzMath.FloatEqual(x, y),
            "<>" => BlitzMath.FloatNotEqual(x, y),
            "<" => x < y,
            ">" => !(x <= y),
            "<=" => x <= y,
            _ => !(x < y),
        },
        _ => throw new InvalidOperationException("operands of different types"),
    };

    static bool Ordered(string op, int compare) => op switch
    {
        "=" => compare == 0,
        "<>" => compare != 0,
        "<" => compare < 0,
        ">" => compare > 0,
        "<=" => compare <= 0,
        _ => compare >= 0,
    };

    static Typed Bool(Expression test) => new(Ex.Condition(test, Ex.Constant(1), Ex.Constant(0)), TypeTag.Int);

    /// <summary>BinExprNode: both sides are converted to int. Shr is unsigned, Sar signed; the shift count is masked to
    /// five bits, as the x86 shift instructions do.</summary>
    static Typed Bitwise(string op, Typed left, Typed right, SourcePosition at)
    {
        var a = Basic(left, TypeTag.Int, at).Expression;
        var b = Basic(right, TypeTag.Int, at).Expression;
        if (a is ConstantExpression { Value: int x } && b is ConstantExpression { Value: int y })
            return Constant(op switch
            {
                "and" => x & y,
                "or" => x | y,
                "xor" => x ^ y,
                "shl" => x << y,
                "shr" => (int)((uint)x >> y),
                _ => x >> y,
            });
        return new Typed(op switch
        {
            "and" => Ex.And(a, b),
            "or" => Ex.Or(a, b),
            "xor" => Ex.ExclusiveOr(a, b),
            "shl" => Ex.LeftShift(a, b),
            "shr" => Ex.Convert(Ex.RightShift(Ex.Convert(a, typeof(uint)), b), typeof(int)),
            _ => Ex.RightShift(a, b),
        }, TypeTag.Int);
    }

    // ----- unary operators -----

    /// <summary>A unary operator: <c>neg pos abs sgn</c> (int or float only, the result of the operand's type), <c>not</c>
    /// (the operand = 0, compared in the operand's type), and the conversions <c>int float str</c>.</summary>
    public static Typed Unary(string op, Typed operand, SourcePosition at)
    {
        // Each is one tile, or a runtime call, over its operand.
        var result = operand.Type.Kind == BlitzKind.Object && op is "int" or "float" or "str" ? ObjectCast(op, operand) : UnaryCode(op, operand, at);
        return result.Expression is ConstantExpression ? result : result with { Need = operand.Need, Effects = operand.Effects };
    }

    /// <summary>Int, Float and Str of an object (parser.cpp makes them CastNodes, which canCastTo does not check): Str is
    /// _bbObjToStr, the fields in brackets; Int and Float pass Blitz3D's pointer through, for which Bolt gives a number
    /// that is 0 for Null and not 0 for an object (<see cref="BlitzObjects.Address"/>).</summary>
    static Typed ObjectCast(string op, Typed operand)
    {
        if (op == "str") return new Typed(Ex.Call(RuntimeMembers.ObjectToText, operand.Expression), TypeTag.String);
        Expression address = Ex.Call(ObjectAddress, operand.Expression);
        return op == "int" ? new Typed(address, TypeTag.Int) : new Typed(Ex.Convert(address, typeof(float)), TypeTag.Float);
    }

    static Typed UnaryCode(string op, Typed operand, SourcePosition at)
    {
        switch (op)
        {
            case "not":
                return Code("=", operand, Constant(0), at);
            case "int":
                return Basic(operand, TypeTag.Int, at);
            case "float":
                return Basic(operand, TypeTag.Float, at);
            case "str":
                return Basic(operand, TypeTag.String, at);
            case "neg" or "pos" or "abs" or "sgn":
                break;
            default:
                throw new ArgumentException($"unknown unary operator '{op}'", nameof(op));
        }

        // UniExprNode::semant
        var kind = operand.Type.Kind;
        if (kind is not (BlitzKind.Int or BlitzKind.Float)) throw new BlitzCompileException("Illegal operator for type", at);
        var e = operand.Expression;
        if (e is ConstantExpression { Value: int i })
            return Constant(op switch { "neg" => unchecked(-i), "pos" => i, "abs" => BlitzMath.Abs(i), _ => BlitzMath.Sgn(i) });
        if (e is ConstantExpression { Value: float f })
            return Constant(op switch { "neg" => -f, "pos" => f, "abs" => BlitzMath.Abs(f), _ => BlitzMath.Sgn(f) });

        var isInt = kind == BlitzKind.Int;
        return new Typed(op switch
        {
            "neg" => Ex.Negate(e),
            "pos" => e,
            "abs" => Ex.Call(isInt ? IntAbs : FloatAbs, e),
            _ => Ex.Call(isInt ? IntSgn : FloatSgn, e),
        }, operand.Type);
    }

    // ----- helpers -----

    static bool IsNumberOrString(TypeTag type) => type.Kind is BlitzKind.Int or BlitzKind.Float or BlitzKind.String;

    static Typed Constant(object value) => value switch
    {
        int i => new Typed(Ex.Constant(i), TypeTag.Int),
        float f => new Typed(Ex.Constant(f), TypeTag.Float),
        string s => new Typed(Ex.Constant(s), TypeTag.String),
        _ => throw new ArgumentException("not a Blitz constant", nameof(value)),
    };
}
