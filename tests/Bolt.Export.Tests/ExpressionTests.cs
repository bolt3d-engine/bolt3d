using System.Linq.Expressions;
using System.Reflection;
using System.Text;
using Bolt.Blitz;
using Bolt.Export;

namespace Bolt.Export.Tests;

/// <summary>Values printed from expression trees: literals, operators, calls, conversions, storage. Most tests build a
/// node by hand and compare the printed text; the ones about Blitz programs bind a program and print a value from its
/// finished trees. The tests that run whole programs both ways wait for the program printer (Task 8).</summary>
public class ExpressionTests
{
    /// <summary>A new <see cref="Names"/> with <paramref name="locals"/> numbered from 0, then the node printed at the
    /// lowest precedence.</summary>
    static string Print(Expression node, params ParameterExpression[] locals) => Print(new Names(), node, locals);

    static string Print(Names names, Expression node, params ParameterExpression[] locals)
    {
        foreach (var local in locals) names.Local(local);
        var output = new StringBuilder();
        new ExpressionPrinter(names, output).Value(node, 0);
        return output.ToString();
    }

    [Theory]
    // float.NaN is 0xFFC00000 on .NET (the plan said 2143289344, 0x7FC00000, which would drop its sign bit).
    [InlineData(float.NaN, "global::System.BitConverter.Int32BitsToSingle(-4194304)")]
    [InlineData(float.PositiveInfinity, "global::System.BitConverter.Int32BitsToSingle(2139095040)")]
    [InlineData(-0f, "-0f")]
    [InlineData(0.1f, "0.1f")]
    [InlineData(16777217f, "16777216f")]
    public void Literals_keep_every_bit(float value, string printed) => Assert.Equal(printed, Print(Expression.Constant(value)));

    [Fact] public void Int_min_prints_as_a_value() => Assert.Equal("int.MinValue", Print(Expression.Constant(int.MinValue)));

    [Fact] public void Strings_escape_what_CSharp_needs() =>
        Assert.Equal("\"a\\\"b\\\\c{d}\\u00E9\\u0007\"", Print(Expression.Constant("a\"b\\c{d}é\u0007")));

    [Fact] public void Left_chains_print_flat()
    {
        var y = Expression.Variable(typeof(int), "y");
        Expression sum = y;
        for (var i = 0; i < 3; i++) sum = Expression.Add(sum, y);
        Assert.Equal("v0_y + v0_y + v0_y + v0_y", Print(sum, y));
        Assert.Equal("v0_y - (v0_y - v0_y)", Print(Expression.Subtract(y, Expression.Subtract(y, y)), y));
    }

    [Fact(Skip = "Task 8")] public void Long_expressions_compile()
    {
        foreach (var source in new[] {
            "y = 1\nx = " + string.Join(" + ", Enumerable.Repeat("y", 3000)) + "\nPrint x",
            "y = 1\nx = " + new string('(', 300) + "y" + string.Concat(Enumerable.Repeat(" + 1)", 300)) + "\nPrint x",
            "s$ = \"a\"\nt$ = " + string.Join(" + ", Enumerable.Repeat("s", 3000)) + "\nPrint Len(t)",
            "Function f(x)\nReturn x\nEnd Function\nPrint " + string.Concat(Enumerable.Repeat("f(", 500)) + "1" + new string(')', 500) })
        {
            var (trees, printed) = BothWays.Run(source);
            Assert.Equal(trees, printed);
        }
    }

    [Fact(Skip = "Task 8")] public void Names_never_clash()
    {
        var (trees, printed) = BothWays.Run("""
            Global score = 7
            Type enemy
              Field class, objects$, string
            End Type
            Dim grid(2, 2)
            Dim grid_0(3)
            Function F(P, B)
              Local g_score = 1, a_grid = 2, l_enemy = 3, string = 4, v0_g_score = 5
              score = score + g_score
              e.enemy = New enemy
              e\class = 9 : e\string = P + B
              Return score * 100 + a_grid + l_enemy + string + v0_g_score + e\class + e\string
            End Function
            Print F(1, 2)
            Print score
            grid(1, 2) = 4 : grid_0(3) = 5
            Print grid(1, 2) + grid_0(3)
            """);
        Assert.Equal("826\n8\n9\n", trees);
        Assert.Equal(trees, printed);
    }

    [Fact(Skip = "Task 8")] public void Division_by_zero_is_a_runtime_error()
    {
        var (trees, printed) = BothWays.Run("x = 5\nz = 0\nPrint x / z\nPrint x Mod z");
        Assert.Contains("(3): Integer divide by zero", trees);
        Assert.Equal(trees, printed);
    }

    [Fact(Skip = "Task 8")] public void Odd_values_survive()
    {
        var (trees, printed) = BothWays.Run("Print $80000000 / -1\nPrint 2147483647 + 1\nf# = 0 : Print 1.0/f\nPrint -0.0\nPrint \"café {0} \\ q\"");
        Assert.Equal(trees, printed);
    }

    // ----- beyond the plan's tests -----

    /// <summary>What C# makes of each printed literal, compiled by Roslyn, has the bits of the constant.</summary>
    [Fact] public void Printed_literals_compile_to_the_same_bits()
    {
        // NaNs with either sign and a payload. (A signalling NaN is left out: the JIT keeps float constants as doubles
        // and quiets it, in trees as in printed code.)
        float[] floats = [float.NaN, BitConverter.Int32BitsToSingle(0x7FC00000), BitConverter.Int32BitsToSingle(0x7FC00123), float.PositiveInfinity, float.NegativeInfinity,
            -0f, 0f, 0.1f, 16777216f, float.Epsilon, -float.Epsilon, float.MaxValue, float.MinValue, 1e-38f, 3.4e38f, -1.5f, 1e20f];
        int[] ints = [int.MinValue, int.MaxValue, -1, 0, 7];
        string[] strings = ["", "a\"b\\c{d}é\u0007", "\0\r\n\t\u2028\uFFFF\uD800", "€ and ÿ"];
        var code = new StringBuilder("namespace BoltGame;\npublic static class Values\n{\n");
        code.Append("    public static float[] Floats => [").AppendJoin(", ", floats.Select(f => Print(Expression.Constant(f)))).Append("];\n");
        code.Append("    public static int[] Ints => [").AppendJoin(", ", ints.Select(i => Print(Expression.Constant(i)))).Append("];\n");
        code.Append("    public static string[] Strings => [").AppendJoin(", ", strings.Select(s => Print(Expression.Constant(s)))).Append("];\n}\n");
        var type = RoslynBackend.CompileAssembly(code.ToString()).GetType("BoltGame.Values")!;
        var printedFloats = (float[])type.GetProperty("Floats")!.GetValue(null)!;
        Assert.Equal(floats.Select(BitConverter.SingleToInt32Bits), printedFloats.Select(BitConverter.SingleToInt32Bits));
        Assert.Equal(ints, (int[])type.GetProperty("Ints")!.GetValue(null)!);
        Assert.Equal(strings, (string[])type.GetProperty("Strings")!.GetValue(null)!);
    }

    [Fact] public void Brackets_follow_precedence_and_associativity()
    {
        var (a, b, c) = (Expression.Variable(typeof(int), "a"), Expression.Variable(typeof(int), "b"), Expression.Variable(typeof(int), "c"));
        Assert.Equal("v0_a + v1_b * v2_c", Print(Expression.Add(a, Expression.Multiply(b, c)), a, b, c));
        Assert.Equal("(v0_a + v1_b) * v2_c", Print(Expression.Multiply(Expression.Add(a, b), c), a, b, c));
        Assert.Equal("v0_a << v1_b + v2_c", Print(Expression.LeftShift(a, Expression.Add(b, c)), a, b, c));
        Assert.Equal("(v0_a & v1_b) == v2_c", Print(Expression.Equal(Expression.And(a, b), c), a, b, c));
        Assert.Equal("v0_a | v1_b ^ v2_c & v0_a", Print(Expression.Or(a, Expression.ExclusiveOr(b, Expression.And(c, a))), a, b, c));
        Assert.Equal("(int)((uint)v0_a >> v1_b)", Print(Expression.Convert(Expression.RightShift(Expression.Convert(a, typeof(uint)), b), typeof(int)), a, b));
        Assert.Equal("!(v0_a <= v1_b)", Print(Expression.Not(Expression.LessThanOrEqual(a, b)), a, b));
        Assert.Equal("~v0_a", Print(Expression.Not(a), a));
        Assert.Equal("v0_a < v1_b ? 1 : 0", Print(Expression.Condition(Expression.LessThan(a, b), Expression.Constant(1), Expression.Constant(0)), a, b));
        Assert.Equal("v0_a = v1_b = 3", Print(Expression.Assign(a, Expression.Assign(b, Expression.Constant(3))), a, b));
    }

    [Fact] public void Negations_never_print_as_decrements()
    {
        var a = Expression.Variable(typeof(int), "a");
        Assert.Equal("-(-v0_a)", Print(Expression.Negate(Expression.Negate(a)), a));
        Assert.Equal("-(-5)", Print(Expression.Negate(Expression.Constant(-5))));
        Assert.Equal("-(-0f)", Print(Expression.Negate(Expression.Constant(-0f))));
        Assert.Equal("v0_a - -5", Print(Expression.Subtract(a, Expression.Constant(-5)), a));
        Assert.Equal("(float)(-v0_a)", Print(Expression.Convert(Expression.Negate(a), typeof(float)), a));
    }

    [Fact] public void Joined_strings_print_as_a_flat_sum()
    {
        var s = Expression.Variable(typeof(string), "s");
        var concat = typeof(string).GetMethod(nameof(string.Concat), [typeof(string), typeof(string)])!;
        Expression joined = s;
        for (var i = 0; i < 3; i++) joined = Expression.Call(concat, joined, s);
        Assert.Equal("v0_s + v0_s + v0_s + v0_s", Print(joined, s));
        Assert.Equal("v0_s + (v0_s + v0_s)", Print(Expression.Call(concat, s, Expression.Call(concat, s, s)), s));
    }

    [Fact] public void A_long_chain_prints_without_deep_recursion()
    {
        var y = Expression.Variable(typeof(int), "y");
        Expression sum = y;
        for (var i = 0; i < 100_000; i++) sum = Expression.Add(sum, y);
        var text = Print(sum, y);
        Assert.Equal(100_001, text.Split(" + ").Length);
    }

    [Fact] public void Runtime_methods_print_through_the_support_class()
    {
        var (x, y) = (Expression.Variable(typeof(int), "x"), Expression.Variable(typeof(int), "y"));
        var divide = typeof(BlitzMath).GetMethod(nameof(BlitzMath.Divide), [typeof(int), typeof(int)])!;
        Assert.Equal("B.Divide(v0_x, v1_y)", Print(Expression.Call(divide, x, y), x, y));
        var toText = typeof(BlitzConvert).GetMethod(nameof(BlitzConvert.ToString), [typeof(int)])!;
        Assert.Equal("global::Bolt.Blitz.BlitzConvert.ToString(v0_x)", Print(Expression.Call(toText, x), x));
        var empty = typeof(Array).GetMethod(nameof(Array.Empty))!.MakeGenericMethod(typeof(float));
        Assert.Equal("global::System.Array.Empty<float>()", Print(Expression.Call(empty)));
        Assert.Equal("B.Statement = 4", Print(Expression.Assign(Expression.Field(null, typeof(ProgramState).GetField("Statement", BindingFlags.NonPublic | BindingFlags.Static)!), Expression.Constant(4))));
    }

    [Fact] public void A_value_block_prints_as_a_sequence()
    {
        var (t, a, b) = (Expression.Variable(typeof(int), "$t0"), Expression.Variable(typeof(int), "a"), Expression.Variable(typeof(int), "b"));
        var print = typeof(ConsoleCommands).GetMethod(nameof(ConsoleCommands.Print))!;
        var runtime = Expression.Field(null, typeof(ProgramState).GetField("Runtime", BindingFlags.NonPublic | BindingFlags.Static)!);
        var names = new Names();
        var block = Expression.Block(Expression.Assign(t, a), Expression.Call(print, runtime, Expression.Constant("x")), b, Expression.Add(t, b));
        Assert.Equal("P.Seq(P.Seq(t0 = v1_a, P.V0_Print(B.Runtime, \"x\")), t0 + v2_b)", Print(names, block, t, a, b));
        Assert.True(names.UsesSequence);
        Assert.Equal("v1_a * 2", Print(Expression.Multiply(Expression.Block(a), Expression.Constant(2)), t, a));
    }

    [Fact] public void Scales_never_clash_with_arrays()
    {
        var names = new Names();
        var (grid, grid0) = (new ArraySymbol("grid", TypeTag.Int, 2), new ArraySymbol("grid_0", TypeTag.Int, 1));
        Assert.Equal("P.a0_grid", names.Array(grid, 0));
        Assert.Equal("P.a_grid_0", names.Array(grid0, -1));
        Assert.NotEqual(names.Array(grid, 0), names.Array(grid0, -1));
    }

    [Fact] public void A_block_with_leading_parts_of_no_effect_keeps_its_brackets()
    {
        var (a, b) = (Expression.Variable(typeof(int), "a"), Expression.Variable(typeof(int), "b"));
        Assert.Equal("(v0_a + v1_b) * 2", Print(Expression.Multiply(Expression.Block(b, Expression.Add(a, b)), Expression.Constant(2)), a, b));
        Assert.Equal("(v0_a + v1_b) * 2", Print(Expression.Multiply(Expression.Block(Expression.Constant(1), Expression.Default(typeof(int)), Expression.Add(a, b)), Expression.Constant(2)), a, b));
        Assert.Equal("-(-v0_a)", Print(Expression.Negate(Expression.Block(b, Expression.Negate(a))), a, b));
    }

    [Fact] public void References_compare_as_objects()
    {
        var (x, y) = (Expression.Variable(typeof(BlitzObjectList), "x"), Expression.Variable(typeof(BlitzObjectList), "y"));
        Assert.Equal("(object)v0_x == (object)v1_y", Print(Expression.Equal(x, y), x, y));
        Assert.Equal("(object)v0_x != null", Print(Expression.NotEqual(x, Expression.Constant(null, typeof(BlitzObjectList))), x));
        Assert.Equal("(object)v0_x == (object)v1_y", Print(Expression.ReferenceEqual(x, y), x, y));
        var s = Expression.Variable(typeof(string), "s");
        Assert.Equal("v0_s == \"a\"", Print(Expression.Equal(s, Expression.Constant("a")), s));
    }

    [Fact] public void New_arrays_print_or_are_refused()
    {
        var i = Expression.Variable(typeof(int), "i");
        var bounds = Expression.NewArrayBounds(typeof(int), Expression.Constant(3));
        Assert.Equal("new int[3]", Print(bounds));
        Assert.Equal("(new int[3])[v0_i]", Print(Expression.ArrayAccess(bounds, i), i));
        Assert.Equal("new int[] {1, 2}[v0_i]", Print(Expression.ArrayAccess(Expression.NewArrayInit(typeof(int), Expression.Constant(1), Expression.Constant(2)), i), i));
        Assert.Throws<NotSupportedException>(() => Print(Expression.NewArrayBounds(typeof(int[]), Expression.Constant(3))));
    }

    [Fact] public void Unknown_nodes_are_refused_by_kind()
    {
        var e = Assert.Throws<NotSupportedException>(() => Print(Expression.Lambda<Func<int>>(Expression.Constant(1))));
        Assert.Contains("Lambda", e.Message);
        var loop = Assert.Throws<NotSupportedException>(() => Print(Expression.Loop(Expression.Empty())));
        Assert.Contains("Loop", loop.Message);
    }

    [Fact] public void Unnamed_variables_and_locals_count_up_per_body()
    {
        var names = new Names();
        var (a, t, b) = (Expression.Variable(typeof(int), "a"), Expression.Variable(typeof(int), "$t3"), Expression.Variable(typeof(int)));
        Assert.Equal("v0_a", names.Local(a));
        Assert.Equal("t1", names.Local(t));
        Assert.Equal("t2", names.Local(b));
        Assert.Equal("v0_a", names.Local(a));
        Assert.Equal("L0", names.Label(Expression.Label("x")));
        names.NewBody();
        Assert.Equal("v0_b", names.Local(Expression.Variable(typeof(int), "b")));
        Assert.Equal("L0", names.Label(Expression.Label("y")));
    }

    // ----- values of real programs -----

    /// <summary>The finished trees of a program bound in release mode.</summary>
    static ProgramTrees Trees(string source, bool debug = false) =>
        ProgramCompiler.Trees(BlitzProgram.Bind(ProgramLoader.LoadFromText("main.bb", source), new BlitzRunOptions { Debug = debug }));

    /// <summary>The right side of each assignment in the main program, in order, whose left side is a global.</summary>
    static List<string> GlobalAssignments(ProgramTrees trees)
    {
        var names = new Names(trees.Storage);
        var found = new AssignmentFinder(trees.Storage);
        found.Visit(trees.Main.Body);
        return found.Values.Select(v => Print(names, v)).ToList();
    }

    sealed class AssignmentFinder(ProgramStorage storage) : ExpressionVisitor
    {
        public List<Expression> Values { get; } = [];

        protected override Expression VisitBinary(BinaryExpression node)
        {
            if (node.NodeType == ExpressionType.Assign && node.Left is MemberExpression { Member: FieldInfo field } && storage.GlobalOf.ContainsKey(field))
                Values.Add(node.Right);
            return base.VisitBinary(node);
        }
    }

    [Fact] public void Storage_and_functions_print_through_names()
    {
        var values = GlobalAssignments(Trees("""
            Global score, total#, name$
            Type enemy
              Field class, hp#
            End Type
            Dim grid(3, 4)
            Function f(x)
              Return x
            End Function
            score = f(score) + grid(1, 2)
            e.enemy = New enemy
            total = e\hp + Float(e\class)
            name = "x" + score
            """));
        // The call stores its statement's id again: the array element after it can still fail.
        Assert.Contains(values, v => v.StartsWith("B.At(P.F_f(P.g_score), ", StringComparison.Ordinal) && v.EndsWith(") + P.a_grid[1 + 2 * P.a0_grid]", StringComparison.Ordinal));
        Assert.Contains(values, v => v.Contains("f_hp") && v.Contains("f_class") && v.Contains("B.Live<T_enemy>("));
        Assert.Contains("\"x\" + global::Bolt.Blitz.BlitzConvert.ToString(P.g_score)", values);
    }

    [Fact] public void A_new_object_keeps_its_initial_values()
    {
        var trees = Trees("Type thing\nField name$, v[3]\nEnd Type\nGlobal t.thing = New thing");
        var values = GlobalAssignments(trees);
        Assert.Contains("B.NewObject<T_thing>(P.l_thing, new T_thing { f_name = \"\", f_v = B.NewArray<int>(4) })", values);
    }

    [Fact] public void Object_comparison_is_by_reference()
    {
        var trees = Trees("Type thing\nField n\nEnd Type\nGlobal a.thing, b.thing, same\nsame = a = b\nsame = a <> Null");
        var values = GlobalAssignments(trees);
        Assert.Contains(values, v => v.Contains("B.Same(P.g_a, P.g_b)"));
    }

    [Fact] public void A_void_command_used_as_a_value_goes_through_a_wrapper()
    {
        var trees = Trees("Global x\nx = Print(\"hi\")");
        var names = new Names(trees.Storage);
        var finder = new AssignmentFinder(trees.Storage);
        finder.Visit(trees.Main.Body);
        Assert.Equal("P.V0_Print(B.Runtime, \"hi\")", Print(names, finder.Values.Single()));
        Assert.Equal(typeof(ConsoleCommands).GetMethod(nameof(ConsoleCommands.Print)), Assert.Single(names.VoidWrappers).Key);
    }

    [Fact] public void A_call_that_restores_the_statement_prints_as_At()
    {
        var values = GlobalAssignments(Trees("Global x\nDim a(2)\nFunction f()\nReturn 1\nEnd Function\nx = f() + a(f())"));
        Assert.Contains(values, v => v.Contains("B.At(P.F_f(), "));
    }

    // ----- every value of the samples and games -----

    /// <summary>Each statement-level value of every sample and game, in release and debug mode, prints: the node kinds
    /// the binder builds are all known. (Whether the printed code compiles and runs the same is Task 8's check.)</summary>
    [Fact] public void Every_value_of_the_samples_prints()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "Bolt.sln"))) root = Path.GetDirectoryName(root)!;
        var programs = Directory.GetFiles(Path.Combine(root, "samples", "blitz"), "main.bb", SearchOption.AllDirectories);
        Assert.NotEmpty(programs);
        var printed = 0;
        foreach (var file in programs)
            foreach (var debug in new[] { false, true })
            {
                var trees = ProgramCompiler.Trees(BlitzProgram.Bind(ProgramLoader.Load(file), new BlitzRunOptions { Debug = debug }));
                var names = new Names(trees.Storage);
                var bodies = trees.Functions.Select(f => f.Code).Prepend(trees.Main);
                foreach (var body in bodies)
                {
                    names.NewBody();
                    var values = new StatementValues();
                    values.Visit(body.Body);
                    foreach (var value in values.Found)
                    {
                        try { new ExpressionPrinter(names, new StringBuilder()).Value(value, 0); }
                        catch (NotSupportedException e) { Assert.Fail($"{Path.GetRelativePath(root, file)} (debug {debug}): {e.Message}\n{value}"); }
                        printed++;
                    }
                }
            }
        Assert.True(printed > 10_000, $"only {printed} values");
    }

    /// <summary>The values a body printer will hand to <see cref="ExpressionPrinter"/>: statements with a value (an
    /// assignment), the tests of void conditions and switches, and the arguments of void calls.</summary>
    sealed class StatementValues : ExpressionVisitor
    {
        public List<Expression> Found { get; } = [];

        protected override Expression VisitBlock(BlockExpression node)
        {
            // Every part of a block with a value that is not void is a value (an assignment, or the block's result),
            // except a function's tail, which holds its return label: the body printer prints that one.
            foreach (var part in node.Expressions)
            {
                var statement = part;
                while (statement.NodeType == ExpressionType.Extension && statement.CanReduce) statement = statement.Reduce();
                if (statement.Type != typeof(void) && statement is not BlockExpression { Expressions: [LabelExpression, ..] }) Found.Add(statement);
            }
            return base.VisitBlock(node);
        }

        protected override Expression VisitConditional(ConditionalExpression node)
        {
            if (node.Type == typeof(void)) Found.Add(node.Test);
            return base.VisitConditional(node);
        }

        protected override Expression VisitSwitch(SwitchExpression node)
        {
            Found.Add(node.SwitchValue);
            return base.VisitSwitch(node);
        }

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (node.Type == typeof(void)) Found.AddRange(node.Arguments);
            return base.VisitMethodCall(node);
        }
    }
}
