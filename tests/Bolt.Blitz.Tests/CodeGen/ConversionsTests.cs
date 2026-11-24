using System.Linq.Expressions;

namespace Bolt.Blitz.Tests.CodeGen;

/// <summary>Operator typing, implicit conversions and the compile errors around them. Every expected value and message was
/// printed by real Blitz3D 1.98 (the oracle, tools/BlitzOracle) on 2026-11-23; the rules are those of compiler/exprnode.cpp
/// (ArithExprNode, RelExprNode, BinExprNode, UniExprNode, CastNode) and compiler/type.cpp (canCastTo).</summary>
public class ConversionsTests
{
    static readonly SourcePosition At = new("m.bb", 3, 5);

    /// <summary>The program every conversion is made in (Conversions.To requires one).</summary>
    static readonly Context Program = PendingStorage.Context(CommandTable.Blitz3D);

    /// <summary>The operands here are variables and constants, which never need storing.</summary>
    static ParameterExpression NoTemporaries(Type type) => throw new InvalidOperationException("no temporary expected");

    /// <summary>A placeholder for an emitted Blitz Type class until objects exist (Task A8).</summary>
    sealed class Thing : BlitzObject;
    sealed class Other;

    static TypeTag Tag(char kind) => kind switch { 'i' => TypeTag.Int, 'f' => TypeTag.Float, 's' => TypeTag.String, _ => throw new ArgumentException() };

    // The operand values of the operator matrix (the same in the Blitz program that produced the expected values).
    static object LeftValue(char kind) => kind switch { 'i' => -7, 'f' => 7.5f, _ => "12" };
    static object RightValue(char kind) => kind switch { 'i' => 2, 'f' => 2.5f, _ => "3" };

    /// <summary>Evaluates an expression whose free variables are the given parameters.</summary>
    static object? Eval(Expression body, params (ParameterExpression Parameter, object? Value)[] args)
    {
        var lambda = Expression.Lambda(body, args.Select(a => a.Parameter));
        try
        {
            return lambda.Compile().DynamicInvoke(args.Select(a => a.Value).ToArray());
        }
        catch (System.Reflection.TargetInvocationException e) when (e.InnerException is not null)
        {
            throw e.InnerException;
        }
    }

    /// <summary>A variable operand (so nothing folds) of the given type, with its value for <see cref="Eval"/>.</summary>
    static (Typed Typed, (ParameterExpression, object?) Arg) Var(TypeTag tag, object? value, Type? clrType = null)
    {
        var p = Expression.Parameter(clrType ?? BlitzType.ClrType(tag));
        return (new Typed(p, tag), (p, value));
    }

    static Typed Const(object value) => value switch
    {
        int i => new Typed(Expression.Constant(i), TypeTag.Int),
        float f => new Typed(Expression.Constant(f), TypeTag.Float),
        string s => new Typed(Expression.Constant(s), TypeTag.String),
        _ => throw new ArgumentException(),
    };

    /// <summary>The value as Print shows it.</summary>
    static string Printed(Typed result, params (ParameterExpression, object?)[] args) =>
        (string)Eval(Conversions.To(result, TypeTag.String, At, Program).Expression, args)!;

    static string RunBinary(string op, object left, object right)
    {
        var l = Var(TypeOf(left), left);
        var r = Var(TypeOf(right), right);
        return Printed(Conversions.Binary(op, l.Typed, r.Typed, At, NoTemporaries), l.Arg, r.Arg);
    }

    static TypeTag TypeOf(object value) => value switch { int => TypeTag.Int, float => TypeTag.Float, _ => TypeTag.String };

    static BlitzCompileException CompileError(Action action)
    {
        var e = Assert.Throws<BlitzCompileException>(action);
        Assert.Equal(At, e.Position);
        return e;
    }

    // ----- the operator matrix: every operator with every pair of int (i), float (f) and string (s) operands -----

    /// <summary>Left operands: i = -7, f = 7.5, s = "12"; right operands: i = 2, f = 2.5, s = "3". Blitz3D printed the
    /// same for variables and for constant operands (folded at compile time).</summary>
    [Theory]
    [InlineData("+", "ii", "-5")]
    [InlineData("+", "if", "-4.5")]
    [InlineData("+", "is", "-73")]
    [InlineData("+", "fi", "9.5")]
    [InlineData("+", "ff", "10.0")]
    [InlineData("+", "fs", "7.53")]
    [InlineData("+", "si", "122")]
    [InlineData("+", "sf", "122.5")]
    [InlineData("+", "ss", "123")]
    [InlineData("-", "ii", "-9")]
    [InlineData("-", "if", "-9.5")]
    [InlineData("-", "fi", "5.5")]
    [InlineData("-", "ff", "5.0")]
    [InlineData("*", "ii", "-14")]
    [InlineData("*", "if", "-17.5")]
    [InlineData("*", "fi", "15.0")]
    [InlineData("*", "ff", "18.75")]
    [InlineData("/", "ii", "-3")]
    [InlineData("/", "if", "-2.8")]
    [InlineData("/", "fi", "3.75")]
    [InlineData("/", "ff", "3.0")]
    [InlineData("mod", "ii", "-1")]
    [InlineData("mod", "if", "-2.0")]
    [InlineData("mod", "fi", "1.5")]
    [InlineData("mod", "ff", "0.0")]
    [InlineData("^", "ii", "49.0")]
    [InlineData("^", "if", "NaN")]
    [InlineData("^", "fi", "56.25")]
    [InlineData("^", "ff", "154.047")]
    [InlineData("=", "ii", "0")]
    [InlineData("=", "if", "0")]
    [InlineData("=", "is", "0")]
    [InlineData("=", "fi", "0")]
    [InlineData("=", "ff", "0")]
    [InlineData("=", "fs", "0")]
    [InlineData("=", "si", "0")]
    [InlineData("=", "sf", "0")]
    [InlineData("=", "ss", "0")]
    [InlineData("<>", "ii", "1")]
    [InlineData("<>", "if", "1")]
    [InlineData("<>", "is", "1")]
    [InlineData("<>", "fi", "1")]
    [InlineData("<>", "ff", "1")]
    [InlineData("<>", "fs", "1")]
    [InlineData("<>", "si", "1")]
    [InlineData("<>", "sf", "1")]
    [InlineData("<>", "ss", "1")]
    [InlineData("<", "ii", "1")]
    [InlineData("<", "if", "1")]
    [InlineData("<", "is", "1")]
    [InlineData("<", "fi", "0")]
    [InlineData("<", "ff", "0")]
    [InlineData("<", "fs", "0")]
    [InlineData("<", "si", "1")]
    [InlineData("<", "sf", "1")]
    [InlineData("<", "ss", "1")]
    [InlineData(">", "ii", "0")]
    [InlineData(">", "if", "0")]
    [InlineData(">", "is", "0")]
    [InlineData(">", "fi", "1")]
    [InlineData(">", "ff", "1")]
    [InlineData(">", "fs", "1")]
    [InlineData(">", "si", "0")]
    [InlineData(">", "sf", "0")]
    [InlineData(">", "ss", "0")]
    [InlineData("<=", "ii", "1")]
    [InlineData("<=", "if", "1")]
    [InlineData("<=", "is", "1")]
    [InlineData("<=", "fi", "0")]
    [InlineData("<=", "ff", "0")]
    [InlineData("<=", "fs", "0")]
    [InlineData("<=", "si", "1")]
    [InlineData("<=", "sf", "1")]
    [InlineData("<=", "ss", "1")]
    [InlineData(">=", "ii", "0")]
    [InlineData(">=", "if", "0")]
    [InlineData(">=", "is", "0")]
    [InlineData(">=", "fi", "1")]
    [InlineData(">=", "ff", "1")]
    [InlineData(">=", "fs", "1")]
    [InlineData(">=", "si", "0")]
    [InlineData(">=", "sf", "0")]
    [InlineData(">=", "ss", "0")]
    [InlineData("and", "ii", "0")]
    [InlineData("and", "if", "0")]
    [InlineData("and", "is", "1")]
    [InlineData("and", "fi", "0")]
    [InlineData("and", "ff", "0")]
    [InlineData("and", "fs", "0")]
    [InlineData("and", "si", "0")]
    [InlineData("and", "sf", "0")]
    [InlineData("and", "ss", "0")]
    [InlineData("or", "ii", "-5")]
    [InlineData("or", "if", "-5")]
    [InlineData("or", "is", "-5")]
    [InlineData("or", "fi", "10")]
    [InlineData("or", "ff", "10")]
    [InlineData("or", "fs", "11")]
    [InlineData("or", "si", "14")]
    [InlineData("or", "sf", "14")]
    [InlineData("or", "ss", "15")]
    [InlineData("xor", "ii", "-5")]
    [InlineData("xor", "if", "-5")]
    [InlineData("xor", "is", "-6")]
    [InlineData("xor", "fi", "10")]
    [InlineData("xor", "ff", "10")]
    [InlineData("xor", "fs", "11")]
    [InlineData("xor", "si", "14")]
    [InlineData("xor", "sf", "14")]
    [InlineData("xor", "ss", "15")]
    [InlineData("shl", "ii", "-28")]
    [InlineData("shl", "if", "-28")]
    [InlineData("shl", "is", "-56")]
    [InlineData("shl", "fi", "32")]
    [InlineData("shl", "ff", "32")]
    [InlineData("shl", "fs", "64")]
    [InlineData("shl", "si", "48")]
    [InlineData("shl", "sf", "48")]
    [InlineData("shl", "ss", "96")]
    [InlineData("shr", "ii", "1073741822")]
    [InlineData("shr", "if", "1073741822")]
    [InlineData("shr", "is", "536870911")]
    [InlineData("shr", "fi", "2")]
    [InlineData("shr", "ff", "2")]
    [InlineData("shr", "fs", "1")]
    [InlineData("shr", "si", "3")]
    [InlineData("shr", "sf", "3")]
    [InlineData("shr", "ss", "1")]
    [InlineData("sar", "ii", "-2")]
    [InlineData("sar", "if", "-2")]
    [InlineData("sar", "is", "-1")]
    [InlineData("sar", "fi", "2")]
    [InlineData("sar", "ff", "2")]
    [InlineData("sar", "fs", "1")]
    [InlineData("sar", "si", "3")]
    [InlineData("sar", "sf", "3")]
    [InlineData("sar", "ss", "1")]
    public void Operator_matrix(string op, string pair, string expected)
    {
        var left = LeftValue(pair[0]);
        var right = RightValue(pair[1]);
        Assert.Equal(expected, RunBinary(op, left, right));

        var folded = Conversions.Binary(op, Const(left), Const(right), At, NoTemporaries);
        Assert.IsAssignableFrom<ConstantExpression>(folded.Expression);
        Assert.Equal(expected, Printed(folded));
    }

    [Theory]
    [InlineData("+", "ii", 'i')] [InlineData("+", "if", 'f')] [InlineData("+", "fi", 'f')] [InlineData("+", "is", 's')] [InlineData("+", "sf", 's')]
    [InlineData("/", "ii", 'i')] [InlineData("/", "if", 'f')] [InlineData("mod", "ii", 'i')] [InlineData("mod", "fi", 'f')]
    [InlineData("^", "ii", 'f')]
    [InlineData("<", "ss", 'i')] [InlineData("=", "ff", 'i')] [InlineData("<>", "is", 'i')]
    [InlineData("and", "ff", 'i')] [InlineData("shl", "fs", 'i')] [InlineData("sar", "ss", 'i')]
    public void Result_type(string op, string pair, char expected)
    {
        var result = Conversions.Binary(op, Var(Tag(pair[0]), null).Typed, Var(Tag(pair[1]), null).Typed, At, NoTemporaries);
        Assert.Equal(Tag(expected), result.Type);
        Assert.Equal(BlitzType.ClrType(Tag(expected)), result.Expression.Type);
    }

    // ----- strings -----

    [Theory]
    [InlineData("-", "si")] [InlineData("*", "is")] [InlineData("/", "ss")] [InlineData("^", "sf")] [InlineData("mod", "fs")]
    public void Only_plus_applies_to_strings(string op, string pair)
    {
        var e = CompileError(() => Conversions.Binary(op, Var(Tag(pair[0]), null).Typed, Var(Tag(pair[1]), null).Typed, At, NoTemporaries));
        Assert.Equal("Operator cannot be applied to strings", e.Text);
    }

    [Fact] public void Concatenation_is_left_to_right()
    {
        // Print "a" + 1 + 2 : Print 1 + 2 + "a" : Print True + "x"
        Assert.Equal("a12", Printed(Conversions.Binary("+", Conversions.Binary("+", Const("a"), Const(1), At, NoTemporaries), Const(2), At, NoTemporaries)));
        Assert.Equal("3a", Printed(Conversions.Binary("+", Conversions.Binary("+", Const(1), Const(2), At, NoTemporaries), Const("a"), At, NoTemporaries)));
        Assert.Equal("a1.5", RunBinary("+", "a", 1.5f));
    }

    [Theory]
    [InlineData("a", "B", "<", "0")] // byte order, not alphabetical
    [InlineData("ab", "abc", "<", "1")]
    [InlineData("\u00C8", "d", ">", "1")] // Chr(200) > Chr(100): characters compare unsigned
    [InlineData("10", "9", "<", "1")] // Print 10 < "9": compared as strings
    [InlineData("2.5", "2.5", "=", "1")] // f# = 2.5 : Print f = "2.5"
    [InlineData("2.5", "2.50", "=", "0")]
    [InlineData("abc", "0", "=", "0")] // Print "abc" = 0
    [InlineData("a", "b", "<>", "1")]
    public void String_comparisons(string left, string right, string op, string expected) =>
        Assert.Equal(expected, RunBinary(op, left, right));

    [Fact] public void Number_compared_with_string_is_converted_to_string() =>
        Assert.Equal("1", RunBinary("<", 10, "9"));

    // ----- int arithmetic details -----

    [Fact] public void Int_arithmetic_wraps()
    {
        Assert.Equal("2147483647", RunBinary("-", int.MinValue, 1));
        Assert.Equal("0", RunBinary("*", int.MinValue, 2));
        Assert.Equal("-2147483648", RunBinary("+", int.MaxValue, 1));
    }

    [Theory]
    [InlineData(-7, 2, "-3")] // m = -7 : k = 2 : Print m / k
    [InlineData(-7, -2, "3")]
    [InlineData(-7, 3, "-2")]
    [InlineData(7, -3, "-2")]
    public void Int_division_truncates_toward_zero(int left, int right, string expected) =>
        Assert.Equal(expected, RunBinary("/", left, right));

    /// <summary>codegen_x86.cpp munchArith: dividing by a constant power of two is compiled as an arithmetic shift, so a
    /// negative dividend rounds down instead of toward zero (m = -7 : Print m / 2 printed -4).</summary>
    [Theory]
    [InlineData(1, "-7")]
    [InlineData(2, "-4")]
    [InlineData(4, "-2")]
    [InlineData(8, "-1")]
    [InlineData(int.MinValue, "-1")] // m / $80000000
    [InlineData(-2, "3")] // not a power of two: idiv
    [InlineData(3, "-2")]
    public void Int_division_by_a_constant_power_of_two_shifts(int divisor, string expected)
    {
        var m = Var(TypeTag.Int, -7);
        Assert.Equal(expected, Printed(Conversions.Binary("/", m.Typed, Const(divisor), At, NoTemporaries), m.Arg));
    }

    [Fact] public void Folded_int_division_truncates() => // Print -7 / 2 printed -3
        Assert.Equal("-3", Printed(Conversions.Binary("/", Const(-7), Const(2), At, NoTemporaries)));

    [Theory]
    [InlineData(-7, 3, "-1")]
    [InlineData(7, -3, "1")]
    [InlineData(-7, 2, "-1")]
    [InlineData(-7, 4, "-3")]
    public void Int_mod_has_the_sign_of_the_dividend(int left, int right, string expected) =>
        Assert.Equal(expected, RunBinary("mod", left, right));

    [Theory]
    [InlineData("/")]
    [InlineData("mod")]
    public void Int_division_by_zero_at_run_time_raises(string op)
    {
        var e = Assert.Throws<BlitzRuntimeException>(() => RunBinary(op, 5, 0));
        Assert.Equal("Integer divide by zero", e.BlitzMessage);
    }

    /// <summary>mn = $80000000 : Print mn / (k - 3) stopped Blitz3D with an error dialog: idiv overflows, which
    /// bbruntime_dll.cpp seTranslator reports as "Unknown runtime exception".</summary>
    [Theory]
    [InlineData("/")]
    [InlineData("mod")]
    public void Int_min_value_divided_by_minus_one_raises(string op)
    {
        var e = Assert.Throws<BlitzRuntimeException>(() => RunBinary(op, int.MinValue, -1));
        Assert.Equal("Unknown runtime exception", e.BlitzMessage);
    }

    /// <summary>exprnode.cpp ArithExprNode::semant: a constant zero divisor is a compile error, for ints and floats, even
    /// when the dividend is a variable (Print x / 0, Print y# / 0.0, Print 5 Mod 0, Print 2.5 Mod 0, Print x / (1 - 1)).</summary>
    [Theory]
    [InlineData("/", 'i', 0)]
    [InlineData("mod", 'i', 0)]
    [InlineData("/", 'f', 0)]
    [InlineData("/", 'f', 0f)]
    [InlineData("mod", 'f', 0)]
    public void Division_by_a_constant_zero_is_a_compile_error(string op, char left, object zero)
    {
        var e = CompileError(() => Conversions.Binary(op, Var(Tag(left), null).Typed, Const(zero), At, NoTemporaries));
        Assert.Equal("Division by zero", e.Text);
        e = CompileError(() => Conversions.Binary(op, Const(LeftValue(left)), Const(zero), At, NoTemporaries));
        Assert.Equal("Division by zero", e.Text);
    }

    [Fact] public void Division_by_a_folded_zero_is_a_compile_error() =>
        Assert.Equal("Division by zero", CompileError(() =>
            Conversions.Binary("/", Var(TypeTag.Int, null).Typed, Conversions.Binary("-", Const(1), Const(1), At, NoTemporaries), At, NoTemporaries)).Text);

    // ----- float arithmetic details -----

    [Fact] public void Float_division_by_zero_at_run_time_is_infinity_and_mod_is_nan()
    {
        Assert.Equal("Infinity", RunBinary("/", 2.5f, 0f));
        Assert.Equal("NaN", RunBinary("mod", 2.5f, 0f));
    }

    [Theory]
    [InlineData(2, -1, "0.5")] // k ^ -1
    [InlineData(0f, 0f, "1.0")] // z ^ z
    [InlineData(-8f, 0.33333334f, "NaN")] // (-8) ^ (1.0 / 3)
    [InlineData(2, 3, "8.0")]
    [InlineData(7.5f, 2.5f, "154.047")]
    public void Power_is_float(object left, object right, string expected) =>
        Assert.Equal(expected, RunBinary("^", left, right));

    [Fact] public void Float_arithmetic_is_single_precision() // 1000000.0 * 10 printed 10000000.0; 0.1 + 0.2 printed 0.3
    {
        Assert.Equal("10000000.0", RunBinary("*", 1000000f, 10));
        Assert.Equal("0.3", RunBinary("+", 0.1f, 0.2f));
        Assert.Equal("0.333333", RunBinary("/", 1f, 3));
    }

    // ----- comparisons with NaN (codegen_x86.cpp munchFPRelop: fucompp, then set<cc> on the flags) -----

    /// <summary>n# = z# / z# : Print n = n, n <> n, n < 1, n > 1, n <= 1, n >= 1, 1 < n, 1 > n. An unordered compare sets
    /// every flag; when both operands are as simple (variables, constants) the left is pushed first and the results are these.</summary>
    [Theory]
    [InlineData("=", "1")]
    [InlineData("<>", "0")]
    [InlineData("<", "0")]
    [InlineData(">", "1")]
    [InlineData("<=", "0")]
    [InlineData(">=", "1")]
    public void Nan_comparisons(string op, string expected)
    {
        Assert.Equal(expected, RunBinary(op, float.NaN, 1f));
        Assert.Equal(expected, RunBinary(op, 1f, float.NaN));
        Assert.Equal(expected, RunBinary(op, float.NaN, float.NaN)); // n = n printed 1, n <> n and n < n printed 0
    }

    [Fact] public void Nan_equals_zero_so_not_nan_is_one()
    {
        var n = Var(TypeTag.Float, float.NaN);
        Assert.Equal("1", Printed(Conversions.Unary("not", n.Typed, At), n.Arg));
        Assert.Equal("1", RunBinary("=", float.NaN, 0));
    }

    /// <summary>-z = z printed 1; Sgn(-z) printed 0.0; y# / -0.0 is "Division by zero" (xUnit sees 0f and -0f as one
    /// InlineData, so these are facts).</summary>
    [Fact] public void Negative_zero_is_zero()
    {
        Assert.Equal("1", RunBinary("=", -0f, 0f));
        var z = Var(TypeTag.Float, -0f);
        Assert.Equal("0.0", Printed(Conversions.Unary("sgn", z.Typed, At), z.Arg));
        Assert.Equal("Division by zero", CompileError(() => Conversions.Binary("/", Var(TypeTag.Float, null).Typed, Const(-0f), At, NoTemporaries)).Text);
        Assert.Equal(0, BlitzConvert.ToInt(-0f));
    }

    // ----- And, Or, Xor and shifts convert both sides to int -----

    [Theory]
    [InlineData("and", 7, 2.5f, "2")] // 2.5 rounds to 2
    [InlineData("or", 7, 2.5f, "7")]
    [InlineData("xor", 7, 2.5f, "5")]
    [InlineData("and", 7, "3", "3")]
    [InlineData("or", "3", 4, "7")]
    [InlineData("and", "a", 1, "0")]
    [InlineData("shl", 1, 2.5f, "4")]
    [InlineData("shl", 2.5f, 1, "4")]
    [InlineData("shl", "3", 1, "6")]
    [InlineData("xor", 2.5f, -1, "-3")] // ~2.5
    [InlineData("xor", "a", -1, "-1")] // ~"a"
    public void Bitwise_operators_convert_to_int(string op, object left, object right, string expected) =>
        Assert.Equal(expected, RunBinary(op, left, right));

    [Theory]
    [InlineData("shl", 1, 33, "2")] // the count is masked to 5 bits, as x86 shl does
    [InlineData("shl", 1, -1, "-2147483648")]
    [InlineData("shr", -16, 28, "15")]
    [InlineData("shr", -7, 32, "-7")]
    [InlineData("sar", -16, 2, "-4")]
    [InlineData("sar", -7, 1, "-4")]
    public void Shifts(string op, int left, int right, string expected)
    {
        Assert.Equal(expected, RunBinary(op, left, right));
        Assert.Equal(expected, Printed(Conversions.Binary(op, Const(left), Const(right), At, NoTemporaries)));
    }

    // ----- unary operators -----

    [Theory]
    [InlineData("neg", 7, "-7")]
    [InlineData("neg", 2.5f, "-2.5")]
    [InlineData("neg", int.MinValue, "-2147483648")]
    [InlineData("neg", 0f, "0.0")]
    [InlineData("pos", 2, "2")]
    [InlineData("abs", int.MinValue, "-2147483648")]
    [InlineData("abs", -2.5f, "2.5")]
    [InlineData("abs", float.NaN, "NaN")]
    [InlineData("abs", -0f, "0.0")]
    [InlineData("sgn", -2.5f, "-1.0")]
    [InlineData("sgn", -7, "-1")]
    [InlineData("sgn", 0f, "0.0")]
    [InlineData("sgn", float.NaN, "-1.0")] // _bbFSgn compiled by Visual C++ 6: NaN is "less than zero"
    [InlineData("not", 5, "0")]
    [InlineData("not", 0, "1")]
    [InlineData("not", -1, "0")]
    [InlineData("not", 0.5f, "0")] // Not compares with 0 in the operand's type: 0.5 = 0.0 is false
    [InlineData("not", 0f, "1")]
    [InlineData("not", "", "0")] // "" = "0" is false
    [InlineData("not", "0", "1")]
    [InlineData("not", "3", "0")]
    [InlineData("int", 2.5f, "2")]
    [InlineData("int", "  -12x", "-12")]
    [InlineData("float", 3, "3.0")]
    [InlineData("float", "2", "2.0")]
    [InlineData("str", 5, "5")]
    [InlineData("str", 2.5f, "2.5")]
    public void Unary(string op, object operand, string expected)
    {
        var x = Var(TypeOf(operand), operand);
        Assert.Equal(expected, Printed(Conversions.Unary(op, x.Typed, At), x.Arg));
        var folded = Conversions.Unary(op, Const(operand), At);
        Assert.IsAssignableFrom<ConstantExpression>(folded.Expression);
        Assert.Equal(expected, Printed(folded));
    }

    [Theory]
    [InlineData("neg")]
    [InlineData("pos")]
    [InlineData("abs")]
    [InlineData("sgn")]
    public void Sign_operators_need_a_number(string op)
    {
        // Print -"a", Print Abs("a"), Print Sgn("a")
        Assert.Equal("Illegal operator for type", CompileError(() => Conversions.Unary(op, Const("a"), At)).Text);
        Assert.Equal("Illegal operator for type", CompileError(() => Conversions.Unary(op, ThingVar().Typed, At)).Text);
    }

    [Theory]
    [InlineData("sgn", 'f')]
    [InlineData("abs", 'f')]
    [InlineData("neg", 'f')]
    [InlineData("sgn", 'i')]
    [InlineData("int", 'f')]
    [InlineData("float", 'i')]
    [InlineData("str", 'i')]
    [InlineData("not", 'f')]
    public void Unary_result_type(string op, char operand)
    {
        var result = Conversions.Unary(op, Var(Tag(operand), null).Typed, At);
        var expected = op switch { "int" or "not" => TypeTag.Int, "float" => TypeTag.Float, "str" => TypeTag.String, _ => Tag(operand) };
        Assert.Equal(expected, result.Type);
    }

    // ----- implicit conversions -----

    [Theory]
    [InlineData(7, 's', "7")]
    [InlineData(2.5f, 'i', 2)]
    [InlineData(3.5f, 'i', 4)]
    [InlineData(3, 'f', 3f)]
    [InlineData(16777217, 'f', 16777216f)]
    [InlineData("12abc", 'i', 12)]
    [InlineData("1.5x", 'f', 1.5f)]
    [InlineData(2.5f, 's', "2.5")]
    [InlineData(4, 'i', 4)]
    public void To(object value, char target, object expected)
    {
        var v = Var(TypeOf(value), value);
        var result = Conversions.To(v.Typed, Tag(target), At, Program);
        Assert.Equal(Tag(target), result.Type);
        Assert.Equal(expected, Eval(result.Expression, v.Arg));
        var folded = Conversions.To(Const(value), Tag(target), At, Program);
        Assert.IsAssignableFrom<ConstantExpression>(folded.Expression);
        Assert.Equal(expected, ((ConstantExpression)folded.Expression).Value);
    }

    [Fact] public void A_statement_has_no_value_to_convert()
    {
        var statement = Typed.Statement(Expression.Empty());
        Assert.Equal(BlitzKind.Unspecified, statement.Type.Kind);
        Assert.Equal("Illegal type conversion", CompileError(() => Conversions.To(statement, TypeTag.Int, At, Program)).Text);
        Assert.Equal("Illegal type conversion", CompileError(() => Conversions.Binary("+", statement, Const(1), At, NoTemporaries)).Text);
    }

    // ----- truth of If / While conditions (stmtnode.cpp IfNode, WhileNode: the condition is converted to int) -----

    [Theory]
    [InlineData(0.4f, false)]
    [InlineData(0.6f, true)]
    [InlineData(0.5f, false)]
    [InlineData(1.5f, true)]
    [InlineData(float.NaN, true)] // converts to int.MinValue
    [InlineData("abc", false)]
    [InlineData("5x", true)]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    public void Truth(object value, bool expected)
    {
        var v = Var(TypeOf(value), value);
        var truth = Conversions.Truth(v.Typed, At);
        Assert.Equal(typeof(bool), truth.Type);
        Assert.Equal(expected, Eval(truth, v.Arg));
    }

    [Fact] public void An_object_is_not_a_condition() => // If t Then ...
        Assert.Equal("Illegal type conversion", CompileError(() => Conversions.Truth(ThingVar().Typed, At)).Text);

    // ----- objects: only = and <> against the same type or Null -----

    static (Typed Typed, (ParameterExpression, object?) Arg) ThingVar(Thing? value = null) =>
        Var(TypeTag.Object("Thing"), value, typeof(Thing));

    static Typed Null => new(Expression.Constant(null, typeof(BlitzObject)), BlitzType.Null);

    [Fact] public void Objects_compare_by_reference()
    {
        var a = new Thing();
        var l = ThingVar(a);
        var r = ThingVar(a);
        Assert.Equal("1", Printed(Conversions.Binary("=", l.Typed, r.Typed, At, NoTemporaries), l.Arg, r.Arg));
        Assert.Equal("0", Printed(Conversions.Binary("<>", l.Typed, r.Typed, At, NoTemporaries), l.Arg, r.Arg));
        var other = ThingVar(new Thing());
        Assert.Equal("0", Printed(Conversions.Binary("=", l.Typed, other.Typed, At, NoTemporaries), l.Arg, other.Arg));
        Assert.Equal("1", Printed(Conversions.Binary("<>", l.Typed, other.Typed, At, NoTemporaries), l.Arg, other.Arg));
    }

    [Fact] public void Objects_compare_with_null_on_either_side()
    {
        var t = ThingVar(new Thing());
        Assert.Equal("0", Printed(Conversions.Binary("=", t.Typed, Null, At, NoTemporaries), t.Arg)); // Print t = Null
        Assert.Equal("0", Printed(Conversions.Binary("=", Null, t.Typed, At, NoTemporaries), t.Arg)); // Print Null = t
        Assert.Equal("1", Printed(Conversions.Binary("<>", Null, t.Typed, At, NoTemporaries), t.Arg));
        var none = ThingVar(null);
        Assert.Equal("1", Printed(Conversions.Binary("=", none.Typed, Null, At, NoTemporaries), none.Arg));
        Assert.Equal("1", Printed(Conversions.Binary("=", Null, Null, At, NoTemporaries))); // Print Null = Null
    }

    [Theory]
    [InlineData("<")]
    [InlineData(">=")]
    public void Objects_have_no_ordering(string op) // Print t < Null, Print Null < Null
    {
        Assert.Equal("Illegal operator for custom type objects", CompileError(() => Conversions.Binary(op, ThingVar().Typed, Null, At, NoTemporaries)).Text);
        Assert.Equal("Illegal operator for custom type objects", CompileError(() => Conversions.Binary(op, Null, Null, At, NoTemporaries)).Text);
    }

    [Theory]
    [InlineData("+")]
    [InlineData("*")]
    public void Objects_have_no_arithmetic(string op) // Print t + 1, Print t * t, Print Null + 1
    {
        const string text = "Arithmetic operator cannot be applied to custom type objects";
        Assert.Equal(text, CompileError(() => Conversions.Binary(op, ThingVar().Typed, Const(1), At, NoTemporaries)).Text);
        Assert.Equal(text, CompileError(() => Conversions.Binary(op, ThingVar().Typed, ThingVar().Typed, At, NoTemporaries)).Text);
        Assert.Equal(text, CompileError(() => Conversions.Binary(op, Null, Const(1), At, NoTemporaries)).Text);
        Assert.Equal(text, CompileError(() => Conversions.Binary(op, Const("a"), ThingVar().Typed, At, NoTemporaries)).Text);
    }

    [Fact] public void Objects_do_not_convert() // Print t = 1, Print t = "a", Print t = u, i = t, s$ = t, Print t, Print t And 1, Not t, Print Null
    {
        const string text = "Illegal type conversion";
        var other = Var(TypeTag.Object("Other"), null, typeof(Other)).Typed;
        Assert.Equal(text, CompileError(() => Conversions.Binary("=", ThingVar().Typed, Const(1), At, NoTemporaries)).Text);
        Assert.Equal(text, CompileError(() => Conversions.Binary("=", Const("a"), ThingVar().Typed, At, NoTemporaries)).Text);
        Assert.Equal(text, CompileError(() => Conversions.Binary("=", ThingVar().Typed, other, At, NoTemporaries)).Text);
        Assert.Equal(text, CompileError(() => Conversions.To(ThingVar().Typed, TypeTag.Int, At, Program)).Text);
        Assert.Equal(text, CompileError(() => Conversions.To(ThingVar().Typed, TypeTag.String, At, Program)).Text);
        Assert.Equal(text, CompileError(() => Conversions.To(ThingVar().Typed, TypeTag.Object("other"), At, Program)).Text);
        Assert.Equal(text, CompileError(() => Conversions.To(Null, TypeTag.String, At, Program)).Text);
        Assert.Equal(text, CompileError(() => Conversions.To(Const(0), TypeTag.Object("thing"), At, Program)).Text);
        Assert.Equal(text, CompileError(() => Conversions.Binary("and", ThingVar().Typed, Const(1), At, NoTemporaries)).Text);
        Assert.Equal(text, CompileError(() => Conversions.Unary("not", ThingVar().Typed, At)).Text);
    }

    [Fact] public void Null_and_the_same_type_convert_to_an_object_type()
    {
        var t = ThingVar();
        Assert.Equal(t.Typed, Conversions.To(t.Typed, TypeTag.Object("thing"), At, Program));
        var program = PendingStorage.Context(CommandTable.Blitz3D);
        program.DeclareType(new TypeSymbol("thing", []), At);
        var converted = Conversions.To(Null, TypeTag.Object("thing"), At, program);
        Assert.Equal(TypeTag.Object("thing"), converted.Type);
        Assert.Equal(program.ClrType(TypeTag.Object("thing")), converted.Expression.Type); // typed: no caller casts
        Assert.Null(Eval(converted.Expression));
    }

    [Fact] public void Unknown_operator_is_a_programming_error()
    {
        Assert.Throws<ArgumentException>(() => Conversions.Binary("**", Const(1), Const(2), At, NoTemporaries));
        Assert.Throws<ArgumentException>(() => Conversions.Unary("~", Const(1), At));
    }
}
