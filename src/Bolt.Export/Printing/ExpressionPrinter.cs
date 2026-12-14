using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;
using Bolt.Blitz;

namespace Bolt.Export;

/// <summary>Prints value expressions of the binder's finished trees as C#: literals, operators, calls, conversions,
/// storage, conditions, assignments and the value blocks the binder builds. It prints what the tree says and decides no
/// Blitz rule: integer <c>/</c> and <c>Mod</c> are already <c>B.Divide</c>/<c>B.Modulo</c> calls in the trees, so C#
/// never sees a constant division by zero.
///
/// Brackets are printed only where C#'s precedence and associativity need them, so a left-deep chain of one operator
/// prints flat (Roslyn binds a flat chain of 20,000 terms; one bracket per operation crashed it at 1,000), and such a
/// chain is printed by a loop, not by recursion. Runtime methods print as <c>B.&lt;name&gt;</c> through
/// <see cref="RuntimeMembers.PrintedTargets"/> (the file has <c>using B = global::Bolt.Blitz.PrintedCode;</c>); public methods and
/// types print fully qualified with <c>global::</c>; every Blitz name and variable through <see cref="Names"/>. A node it
/// does not know throws <see cref="NotSupportedException"/> naming its kind.
///
/// The variables of a value block are not declared here: the body printer declares every variable of a body at its top.</summary>
internal sealed class ExpressionPrinter(Names names, StringBuilder output)
{
    // C#'s precedence levels, loosest first (0 is "anything": an argument, a whole statement).
    const int Assignment = 1, Conditional = 2, LogicalOr = 3, LogicalAnd = 4, BitOr = 5, BitXor = 6, BitAnd = 7, Equality = 8,
        Relational = 9, Shift = 10, Additive = 11, Multiplicative = 12, Unary = 13, Primary = 14;

    static readonly MethodInfo concat = typeof(string).GetMethod(nameof(string.Concat), [typeof(string), typeof(string)])!;
    static readonly ConstructorInfo runtimeError = typeof(BlitzRuntimeException).GetConstructor([typeof(string)])!;
    static readonly FieldInfo statementField = typeof(ProgramState).GetField(nameof(ProgramState.Statement), BindingFlags.NonPublic | BindingFlags.Static)!;
    static readonly FieldInfo runtimeField = typeof(ProgramState).GetField(nameof(ProgramState.Runtime), BindingFlags.NonPublic | BindingFlags.Static)!;
    static readonly FieldInfo programField = typeof(ProgramState).GetField(nameof(ProgramState.Program), BindingFlags.NonPublic | BindingFlags.Static)!;

    /// <summary>Prints <paramref name="node"/>, in brackets when it binds more loosely than <paramref name="precedence"/>.</summary>
    public void Value(Expression node, int precedence)
    {
        node = Transparent(node);
        if (Precedence(node) >= precedence)
        {
            Print(node);
            return;
        }
        output.Append('(');
        Print(node);
        output.Append(')');
    }

    /// <summary>The node that prints in place of <paramref name="node"/>: extension nodes reduced, a block of one
    /// expression and a conversion to the operand's own type looked through.</summary>
    static Expression Transparent(Expression node)
    {
        while (true)
        {
            if (node.NodeType == ExpressionType.Extension && node.CanReduce) node = node.Reduce();
            else if (node is BlockExpression block && block.Type == block.Result.Type && block.Expressions.SkipLast(1).All(HasNoEffect)) node = block.Result;
            else if (node is UnaryExpression { NodeType: ExpressionType.Convert, Method: null } same && same.Type == same.Operand.Type) node = same.Operand;
            else return node;
        }
    }

    /// <summary>Whether a leading part of a value block can be left out: it only gives a value nobody reads.</summary>
    static bool HasNoEffect(Expression part) => Transparent(part) is ConstantExpression or DefaultExpression or ParameterExpression;

    /// <summary>How tightly <paramref name="node"/> binds as <see cref="Print"/> prints it (a node already
    /// <see cref="Transparent"/>, so what is printed is this node itself, never a part of it).</summary>
    int Precedence(Expression node) => node switch
    {
        ConstantExpression c => c.Value is null || Literal(c.Value, c.Type).StartsWith('-') ? Unary : Primary,
        BinaryExpression { NodeType: ExpressionType.Assign } => Assignment,
        ConditionalExpression => Conditional,
        // `new int[n][i]` would be a jagged array: bracketed wherever a primary is wanted.
        NewArrayExpression { NodeType: ExpressionType.NewArrayBounds } => Unary,
        UnaryExpression { NodeType: ExpressionType.Negate or ExpressionType.Not or ExpressionType.Convert } => Unary,
        _ when Infix(node) is { } infix => infix.Precedence,
        _ => Primary,
    };

    void Print(Expression node)
    {
        switch (node)
        {
            case ConstantExpression c:
                output.Append(Literal(c.Value, c.Type));
                return;
            case ParameterExpression p:
                output.Append(names.Local(p));
                return;
            case DefaultExpression d when d.Type != typeof(void):
                output.Append("default(").Append(names.Type(d.Type)).Append(')');
                return;
            case MemberExpression m:
                Member(m);
                return;
            case MethodCallExpression call when Infix(call) is null:
                Call(call);
                return;
            case InvocationExpression invoke:
                Invoke(invoke);
                return;
            case IndexExpression index when index.Indexer is null || index.Indexer.GetMethod?.IsPublic == true:
                Value(index.Object!, Primary);
                Arguments(index.Arguments, '[', ']');
                return;
            case BinaryExpression { NodeType: ExpressionType.ArrayIndex } element:
                Value(element.Left, Primary);
                output.Append('[');
                Value(element.Right, 0);
                output.Append(']');
                return;
            case BinaryExpression { NodeType: ExpressionType.Assign } assign:
                Value(assign.Left, Assignment + 1);
                output.Append(" = ");
                Value(assign.Right, Assignment);
                return;
            case ConditionalExpression c when c.Type != typeof(void):
                Value(c.Test, Conditional + 1);
                output.Append(" ? ");
                Value(c.IfTrue, Conditional + 1);
                output.Append(" : ");
                Value(c.IfFalse, Conditional);
                return;
            case UnaryExpression u:
                PrefixOrCast(u);
                return;
            case NewExpression n:
                New(n);
                return;
            case MemberInitExpression init:
                New(init.NewExpression, init.NewExpression.Arguments.Count > 0);
                output.Append(" { ");
                for (var k = 0; k < init.Bindings.Count; k++)
                {
                    if (init.Bindings[k] is not MemberAssignment binding) throw Unsupported(node, "a member binding other than an assignment");
                    if (k > 0) output.Append(", ");
                    output.Append(MemberName(binding.Member, node)).Append(" = ");
                    Value(binding.Expression, Assignment);
                }
                output.Append(" }");
                return;
            case NewArrayExpression { NodeType: ExpressionType.NewArrayInit } array:
                output.Append("new ").Append(names.Type(array.Type.GetElementType()!)).Append("[] ");
                Arguments(array.Expressions, '{', '}');
                return;
            case NewArrayExpression { NodeType: ExpressionType.NewArrayBounds } array when array.Type.GetElementType()!.IsArray:
                throw Unsupported(node, "a new array of arrays");
            case NewArrayExpression { NodeType: ExpressionType.NewArrayBounds } array:
                output.Append("new ").Append(names.Type(array.Type.GetElementType()!));
                Arguments(array.Expressions, '[', ']');
                return;
            case BlockExpression block when block.Type != typeof(void):
                Block(block);
                return;
            default:
                if (Infix(node) is { } infix)
                {
                    Chain(node, infix.Precedence);
                    return;
                }
                throw Unsupported(node);
        }
    }

    static NotSupportedException Unsupported(Expression node, string? what = null) =>
        new($"{node.NodeType} ({node.GetType().Name}, {node.Type.Name}) cannot be printed as a C# value{(what is null ? "" : ": " + what)}");

    // ----- operators -----

    /// <summary>A node printed as <c>left op right</c>: its precedence, operator, operands, and whether the operands are
    /// compared as references (printed through <c>(object)</c>, so that C# never picks an overloaded <c>==</c>). Joining
    /// two strings is <c>+</c>, as C# compiles it.</summary>
    static (int Precedence, string Operator, Expression Left, Expression Right, bool References)? Infix(Expression node)
    {
        if (node is MethodCallExpression { Object: null } call && call.Method == concat)
            return (Additive, "+", call.Arguments[0], call.Arguments[1], false);
        if (node is not BinaryExpression b || b.IsLifted) return null;
        var references = b.NodeType is ExpressionType.Equal or ExpressionType.NotEqual && !b.Left.Type.IsValueType && b.Left.Type != typeof(string);
        // A user-defined operator is printed as its C# operator only for string equality, the one C# picks by itself.
        if (b.Method is not null && !(b.Left.Type == typeof(string) && b.NodeType is ExpressionType.Equal or ExpressionType.NotEqual)) return null;
        (int, string)? op = b.NodeType switch
        {
            ExpressionType.Multiply => (Multiplicative, "*"),
            ExpressionType.Divide => (Multiplicative, "/"),
            ExpressionType.Modulo => (Multiplicative, "%"),
            ExpressionType.Add => (Additive, "+"),
            ExpressionType.Subtract => (Additive, "-"),
            ExpressionType.LeftShift => (Shift, "<<"),
            ExpressionType.RightShift => (Shift, ">>"),
            ExpressionType.LessThan => (Relational, "<"),
            ExpressionType.LessThanOrEqual => (Relational, "<="),
            ExpressionType.GreaterThan => (Relational, ">"),
            ExpressionType.GreaterThanOrEqual => (Relational, ">="),
            ExpressionType.Equal => (Equality, "=="),
            ExpressionType.NotEqual => (Equality, "!="),
            ExpressionType.And => (BitAnd, "&"),
            ExpressionType.ExclusiveOr => (BitXor, "^"),
            ExpressionType.Or => (BitOr, "|"),
            ExpressionType.AndAlso => (LogicalAnd, "&&"),
            ExpressionType.OrElse => (LogicalOr, "||"),
            _ => null,
        };
        return op is var (precedence, text) ? (precedence, text, b.Left, b.Right, references) : null;
    }

    /// <summary>A left-deep chain of operators of one precedence, printed flat by a loop: the left spine is walked down,
    /// then each right operand is printed one level tighter (all these operators associate to the left).</summary>
    void Chain(Expression node, int precedence)
    {
        var rights = new Stack<(string Operator, Expression Right, bool References)>();
        var left = node;
        while (Infix(left) is { } infix && infix.Precedence == precedence)
        {
            rights.Push((infix.Operator, infix.Right, infix.References));
            left = Transparent(infix.Left);
        }
        Operand(left, precedence, rights.Peek().References);
        while (rights.TryPop(out var right))
        {
            output.Append(' ').Append(right.Operator).Append(' ');
            Operand(right.Right, precedence + 1, right.References);
        }
    }

    void Operand(Expression operand, int precedence, bool asObject)
    {
        if (!asObject)
        {
            Value(operand, precedence);
            return;
        }
        if (Transparent(operand) is ConstantExpression { Value: null })
        {
            output.Append("null");
            return;
        }
        output.Append("(object)");
        Value(operand, Unary);
    }

    void PrefixOrCast(UnaryExpression u)
    {
        switch (u.NodeType)
        {
            // C# negates int, long, float and double as the tree does; it would widen any other type.
            case ExpressionType.Negate when u.Method is null && (u.Type == typeof(int) || u.Type == typeof(long) || u.Type == typeof(float) || u.Type == typeof(double)):
                output.Append('-');
                Signed(u.Operand);
                return;
            case ExpressionType.Not when u.Method is null:
                output.Append(u.Type == typeof(bool) ? '!' : '~');
                Value(u.Operand, Unary);
                return;
            case ExpressionType.Convert when u.Method is null && !u.IsLifted:
                output.Append('(').Append(names.Type(u.Type)).Append(')');
                Signed(u.Operand);
                return;
            case ExpressionType.ArrayLength:
                Value(u.Operand, Primary);
                output.Append(".Length");
                return;
            case ExpressionType.Throw when u.Operand is NewExpression { Arguments: [ConstantExpression { Value: string message }] } error
                                           && error.Constructor == runtimeError && u.Type != typeof(void):
                output.Append("B.Fail<").Append(names.Type(u.Type)).Append(">(").Append(Literal(message, typeof(string))).Append(')');
                return;
            default:
                throw Unsupported(u);
        }
    }

    /// <summary>The operand of a prefix <c>-</c> or of a cast, in brackets when it starts with a sign: <c>-(-x)</c> is
    /// never <c>--x</c>, and <c>(T)(-x)</c> never a subtraction.</summary>
    void Signed(Expression operand)
    {
        var start = output.Length;
        Value(operand, Unary);
        if (output.Length > start && output[start] is '-' or '+')
        {
            output.Insert(start, '(');
            output.Append(')');
        }
    }

    // ----- members, calls, objects -----

    void Member(MemberExpression m)
    {
        if (m.Expression is null)
        {
            if (m.Member == statementField) output.Append("B.Statement");
            else if (m.Member == runtimeField) output.Append("B.Runtime");
            else if (IsPublic(m.Member)) output.Append(names.Type(m.Member.DeclaringType!)).Append('.').Append(m.Member.Name);
            else throw Unsupported(m, $"static member {m.Member.DeclaringType?.Name}.{m.Member.Name} is not public");
            return;
        }
        if (Stored(m) is { } stored)
        {
            output.Append(stored);
            return;
        }
        Value(m.Expression, Primary);
        output.Append('.').Append(MemberName(m.Member, m));
    }

    /// <summary>The field of the program class that <paramref name="m"/> reads: <c>Field(Convert(Field(null,
    /// ProgramState.Program), the program class), field)</c> in the tree. Null when it reads anything else.</summary>
    static FieldInfo? ProgramField(MemberExpression m) =>
        m is { Member: FieldInfo field, Expression: UnaryExpression { NodeType: ExpressionType.Convert, Operand: MemberExpression { Member: var instance } } }
        && instance == programField ? field : null;

    /// <summary>The C# name of a field of the program class that holds a value, or null when <paramref name="m"/> reads
    /// no field of it.</summary>
    string? Stored(MemberExpression m)
    {
        if (ProgramField(m) is not { } field) return null;
        var storage = names.Storage ?? throw Unsupported(m, "a field of the program class, printed without its storage");
        if (storage.GlobalOf.TryGetValue(field, out var global)) return names.Global(global);
        if (storage.ArrayOf.TryGetValue(field, out var array)) return names.Array(array.Array, array.Scale);
        if (storage.ListOf.TryGetValue(field, out var list)) return names.List(list);
        if (field == storage.DataField) return names.Data;
        throw Unsupported(m, $"program field {field.Name} is read other than by calling it");
    }

    /// <summary>A member of a Type class by its Blitz field's name; any other public member by its own name.</summary>
    string MemberName(MemberInfo member, Expression node)
    {
        if (names.Storage is { } storage && member.DeclaringType is { } declaring && storage.TypeOf.TryGetValue(declaring, out var type))
            return names.Field(type.Members.FirstOrDefault(f => f.Name == member.Name)
                ?? throw Unsupported(node, $"Type {type.Name} has no Blitz field {member.Name}"));
        return IsPublic(member) ? member.Name : throw Unsupported(node, $"member {member.DeclaringType?.Name}.{member.Name} is not public");
    }

    static bool IsPublic(MemberInfo member) => member.DeclaringType?.IsVisible == true && member switch
    {
        FieldInfo f => f.IsPublic,
        PropertyInfo p => p.GetMethod?.IsPublic == true,
        _ => false,
    };

    void Call(MethodCallExpression call)
    {
        var method = call.Method;
        if (method.GetParameters().Any(p => p.ParameterType.IsByRef)) throw Unsupported(call, $"{method.Name} takes a parameter by reference");
        if (call.Object is null && RuntimeMembers.PrintedTargets.TryGetValue(method.IsGenericMethod ? method.GetGenericMethodDefinition() : method, out var target))
            output.Append("B.").Append(target);
        else if (!method.IsPublic || method.IsSpecialName || method.DeclaringType?.IsVisible != true)
            throw Unsupported(call, $"{method.DeclaringType?.Name}.{method.Name} is neither public nor a runtime method");
        else
        {
            if (call.Object is null) output.Append(names.Type(method.DeclaringType));
            else Value(call.Object, Primary);
            output.Append('.').Append(method.Name);
        }
        if (method.IsGenericMethod) output.Append('<').AppendJoin(", ", method.GetGenericArguments().Select(names.Type)).Append('>');
        Arguments(call.Arguments, '(', ')');
    }

    /// <summary>A call of a Blitz function through its field of the program class prints as the call of its method.</summary>
    void Invoke(InvocationExpression invoke)
    {
        if (Transparent(invoke.Expression) is not MemberExpression m || ProgramField(m) is not { } field
            || names.Storage is not { } storage || !storage.FunctionOf.TryGetValue(field, out var function))
            throw Unsupported(invoke, "a call of something other than a Blitz function");
        output.Append(names.Function(function));
        Arguments(invoke.Arguments, '(', ')');
    }

    void New(NewExpression n, bool arguments = true)
    {
        if (n.Constructor is { } constructor && (!constructor.IsPublic || constructor.DeclaringType?.IsVisible != true) && names.Storage?.TypeOf.ContainsKey(n.Type) != true)
            throw Unsupported(n, $"the constructor of {n.Type.Name} is not public");
        output.Append("new ").Append(names.Type(n.Type));
        if (arguments) Arguments(n.Arguments, '(', ')');
    }

    void Arguments(IReadOnlyList<Expression> arguments, char open, char close)
    {
        output.Append(open);
        for (var k = 0; k < arguments.Count; k++)
        {
            if (k > 0) output.Append(", ");
            Value(arguments[k], 0);
        }
        output.Append(close);
    }

    // ----- value blocks -----

    /// <summary>A block with a value. The binder's restore after a call (<c>r = call; Statement = id; r</c>) prints as
    /// <c>B.At(call, id)</c>; a command without a result used as a value (<c>command(…); 0</c>) as its wrapper in
    /// <c>P</c>; anything else as nested <c>P.Seq(first, value)</c> calls, with parts that have no effect left out and a
    /// command without a result among them called through its wrapper.</summary>
    void Block(BlockExpression block)
    {
        var parts = block.Expressions.Select(Transparent).ToList();
        if (parts is [BinaryExpression { NodeType: ExpressionType.Assign, Left: ParameterExpression result } call,
                BinaryExpression { NodeType: ExpressionType.Assign, Left: MemberExpression { Member: var stored } } store, var last]
            && stored == statementField && last == result)
        {
            output.Append("B.At(");
            Value(call.Right, 0);
            output.Append(", ");
            Value(store.Right, 0);
            output.Append(')');
            return;
        }
        // A block whose leading parts all have no effect never gets here: Transparent prints its last part in its place.
        var effects = parts.SkipLast(1).Where(p => !HasNoEffect(p)).ToList();
        if (effects is [MethodCallExpression { Object: null } only] && only.Type == typeof(void) && parts[^1] is ConstantExpression { Value: 0 })
        {
            output.Append(names.VoidWrapper(only.Method));
            Arguments(only.Arguments, '(', ')');
            return;
        }
        // Seq(Seq(a, b), value): opened all at once, then each part closes one.
        for (var k = 0; k < effects.Count; k++) output.Append(names.Sequence).Append('(');
        for (var k = 0; k < effects.Count; k++)
        {
            if (effects[k] is MethodCallExpression { Object: null } command && command.Type == typeof(void))
            {
                output.Append(names.VoidWrapper(command.Method));
                Arguments(command.Arguments, '(', ')');
            }
            else if (effects[k].Type == typeof(void)) throw Unsupported(effects[k], "a statement inside a value");
            else Value(effects[k], 0);
            output.Append(k == 0 ? ", " : "), ");
        }
        Value(parts[^1], 0);
        output.Append(')');
    }

    // ----- literals -----

    /// <summary>A constant as C#. Floats print with "R" and every bit kept: NaN and the infinities through their bits,
    /// -0 as <c>-0f</c>. <c>int.MinValue</c> prints by name (its digits are not an int literal). Strings escape what C#
    /// needs and every character outside printable ASCII, so the file is plain ASCII.</summary>
    internal string Literal(object? value, Type type) => value switch
    {
        null => $"({names.Type(type)})null",
        bool b => b ? "true" : "false",
        int i => i == int.MinValue ? "int.MinValue" : i.ToString(CultureInfo.InvariantCulture),
        uint u => u.ToString(CultureInfo.InvariantCulture) + "u",
        long l => l == long.MinValue ? "long.MinValue" : l.ToString(CultureInfo.InvariantCulture) + "L",
        float f => float.IsFinite(f)
            ? f.ToString("R", CultureInfo.InvariantCulture) + "f"
            : $"global::System.BitConverter.Int32BitsToSingle({BitConverter.SingleToInt32Bits(f).ToString(CultureInfo.InvariantCulture)})",
        double d => double.IsFinite(d)
            ? d.ToString("R", CultureInfo.InvariantCulture) + "d"
            : $"global::System.BitConverter.Int64BitsToDouble({BitConverter.DoubleToInt64Bits(d).ToString(CultureInfo.InvariantCulture)}L)",
        string s => Quote(s),
        _ => throw new NotSupportedException($"a constant of type {value.GetType().Name} cannot be printed"),
    };

    static string Quote(string text)
    {
        var quoted = new StringBuilder(text.Length + 2).Append('"');
        foreach (var c in text)
        {
            if (c is '"' or '\\') quoted.Append('\\').Append(c);
            else if (c is >= ' ' and <= '~') quoted.Append(c);
            else quoted.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
        }
        return quoted.Append('"').ToString();
    }
}
