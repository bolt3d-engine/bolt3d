using Bolt.Blitz.Tests.Conformance;

namespace Bolt.Blitz.Tests.Final;

/// <summary>Final review P2: functions no longer save and restore their caller's statement id; the caller stores it again
/// after a call where something later in the statement can still fail, release mode stores no id for a statement that
/// cannot fail, and only functions on a recursion cycle check the stack. Every runtime error must still be reported at
/// the line Blitz3D's debug build reports (the line whose statement or loop part was running), in both modes.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class StatementIdTests
{
    static BlitzRuntimeException Fails(string source, bool debug)
    {
        var program = BlitzProgram.LoadFromText(BlitzRun.File, source, new BlitzRunOptions { Host = new TestHost(), Debug = debug });
        return Assert.Throws<BlitzRuntimeException>(program.Run);
    }

    const string Identity = """

        Function F(i)
         x = 1
         Return i
        End Function
        """;

    // ----- an error after a call, in code reached from two id stores -----

    [Theory]
    [InlineData(true, 9, 3)]
    [InlineData(false, 9, 3)]
    [InlineData(true, 0, 5)]
    [InlineData(false, 0, 5)]
    public void A_While_condition_that_fails_after_a_call_reports_the_While_first_and_the_Wend_later(bool debug, int start, int line)
    {
        var source = $"Dim a(3)\ni = {start}\nWhile a(F(i)) = 0\n i = i + 1\nWend\nPrint i" + Identity;
        Assert.Equal($"m.bb({line}): Array index out of bounds", Fails(source, debug).Message);
    }

    [Theory]
    [InlineData(true, 9, 3)]
    [InlineData(false, 9, 3)]
    [InlineData(true, 0, 5)]
    [InlineData(false, 0, 5)]
    public void A_For_limit_that_fails_after_a_call_reports_the_For_first_and_the_Next_later(bool debug, int start, int line)
    {
        var source = $"Dim a(3)\nj = {start}\nFor k = 1 To a(F(j)) + 100\n j = j + 1\nNext\nPrint k" + Identity;
        Assert.Equal($"m.bb({line}): Array index out of bounds", Fails(source, debug).Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_Until_condition_that_fails_after_a_call_reports_the_Until(bool debug)
    {
        var source = "Dim a(3)\ni = 0\nRepeat\n i = i + 1\nUntil a(F(i)) = 7\nPrint i" + Identity;
        Assert.Equal("m.bb(5): Array index out of bounds", Fails(source, debug).Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_condition_whose_call_fails_inside_reports_the_line_inside(bool debug)
    {
        var source = "i = 0\nWhile G(i) > 0\n i = i + 1\nWend\nFunction G(i)\n x = 1\n Return 10 / (3 - i)\nEnd Function";
        Assert.Equal("m.bb(7): Integer divide by zero", Fails(source, debug).Message);
    }

    // ----- an error after a call in an ordinary statement -----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_error_after_two_calls_reports_the_callers_line(bool debug)
    {
        var source = "Print 1\nPrint 10 / (F(1) - F(1))\nPrint 2" + Identity;
        Assert.Equal("m.bb(2): Integer divide by zero", Fails(source, debug).Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_store_into_an_element_after_a_call_reports_the_store(bool debug)
    {
        var source = "Dim a(3)\na(9) = F(1)\nPrint 2" + Identity;
        Assert.Equal("m.bb(2): Array index out of bounds", Fails(source, debug).Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_error_in_a_statement_after_statements_that_cannot_fail(bool debug)
    {
        var source = "Dim a(3)\nx = F(2)\ny = x + 2\nz = y * 3\na(z) = 1" + Identity;
        Assert.Equal("m.bb(5): Array index out of bounds", Fails(source, debug).Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_error_inside_the_second_call_of_a_statement_shows_the_callers_line_on_the_stack(bool debug)
    {
        var source = "Print 1\nPrint F(1) + G()\nFunction G()\n Return 10 / (F(0) - F(0))\nEnd Function" + Identity;
        var e = Fails(source, debug);
        Assert.Equal("m.bb(4): Integer divide by zero", e.Message);
        // Release mode keeps no Blitz call stack.
        (string, int)[] expected = debug ? [("g", 4), ("", 2)] : [];
        Assert.Equal(expected, e.BlitzStack.Select(f => (f.Function, f.Position.Line)));
    }

    [Fact]
    public void A_pause_inside_the_second_call_of_a_statement_shows_the_callers_line_on_the_stack()
    {
        var debugger = new PauseRecorder();
        var source = "Print F(1) + G()\nFunction G()\n Stop\n Return 1\nEnd Function" + Identity;
        BlitzProgram.LoadFromText(BlitzRun.File, source, new BlitzRunOptions { Host = new TestHost(), Debugger = debugger }).Run();
        var pause = Assert.Single(debugger.Pauses);
        Assert.Equal([("g", 3), ("", 1)], pause.Stack.Select(f => (f.Function, f.Position.Line)));
    }

    // ----- release mode: no id for code that cannot fail -----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Errors_in_loop_bodies_between_statements_that_cannot_fail(bool debug)
    {
        const string source = """
            Dim a(3)
            i = 0
            While i < 10
             x = i * 2
             y = x + 1
             a(i) = y
             i = i + 1
            Wend
            """;
        Assert.Equal("m.bb(6): Array index out of bounds", Fails(source, debug).Message);
        const string forSource = "Dim a(3)\nFor i = 0 To 9\n x = i\n If x > 1 Then x = x - 1\n a(i + 1) = x\nNext";
        Assert.Equal("m.bb(5): Array index out of bounds", Fails(forSource, debug).Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_error_in_a_command_or_a_division_after_quiet_statements(bool debug)
    {
        Assert.Equal("m.bb(4): Integer divide by zero", Fails("x = 1\ny = x - 1\nz = y\nPrint 10 / z", debug).Message);
        Assert.Equal("m.bb(3): Integer divide by zero", Fails("x = 0\nRepeat\nUntil 5 Mod x", debug).Message);
    }

    [Fact]
    public void Statements_that_cannot_fail_store_no_id_in_release_mode()
    {
        // None of these statements can fail: release mode stores no id (debug mode one per statement and at Wend).
        static int Code(bool debug)
        {
            var bound = ProgramBinder.Bind(ProgramLoader.LoadFromText("m.bb", "x = 1\ny = x + 2\nIf y Then y = 0\nWhile y < 3\n y = y + 1\nWend"),
                CommandTable.Blitz3D, null, debug);
            var finder = new StoreFinder();
            foreach (var e in bound.Main) finder.Visit(e);
            return finder.Stores;
        }
        Assert.Equal(0, Code(debug: false));
        Assert.True(Code(debug: true) >= 6);
    }

    sealed class StoreFinder : System.Linq.Expressions.ExpressionVisitor
    {
        public int Stores { get; private set; }

        protected override System.Linq.Expressions.Expression VisitMember(System.Linq.Expressions.MemberExpression node)
        {
            if (node.Member == ProgramState.StatementField) Stores++;
            return base.VisitMember(node);
        }
    }

    // ----- the stack check on recursion cycles only -----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mutual_recursion_ends_in_a_stack_overflow_at_a_Blitz_line(bool debug)
    {
        const string source = """
            Print "a"
            Print Ping(1)
            Function Ping(n)
             Return Pong(n + 1) + 1
            End Function
            Function Pong(n)
             Return Ping(n + 1) + 1
            End Function
            """;
        var e = Fails(source, debug);
        Assert.Equal("Stack overflow!", e.BlitzMessage);
        Assert.Contains(e.Position!.Value.Line, new[] { 4, 7 });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_three_function_cycle_entered_in_the_middle_ends_in_a_stack_overflow(bool debug)
    {
        const string source = """
            Function A(n)
             Return B(n + 1)
            End Function
            Function B(n)
             Return C(n + 1)
            End Function
            Function C(n)
             x = Leaf(n)
             Return A(x + 1)
            End Function
            Function Leaf(n)
             Return n
            End Function
            Print C(0)
            """;
        var e = Fails(source, debug);
        Assert.Equal("Stack overflow!", e.BlitzMessage);
        Assert.Contains(e.Position!.Value.Line, new[] { 2, 5, 8, 9 });
    }

    [Fact]
    public void Deep_non_recursive_chains_and_recursion_still_compute()
    {
        const string source = """
            Function Fib(n)
             If n < 2 Then Return n
             Return Fib(n - 1) + Fib(n - 2)
            End Function
            Function Twice(n)
             Return Add(n, n)
            End Function
            Function Add(a, b)
             Return a + b
            End Function
            Print Fib(20) + Twice(3)
            """;
        Assert.Equal("6771\n", BlitzRun.Output(source));
    }

    [Theory]
    [InlineData("Function Ping(n)\n Return Pong(n)\nEnd Function\nFunction Pong(n)\n Return Ping(n)\nEnd Function\nPrint Ping(1)", "ping")]
    [InlineData("Function F(n)\n Return F(n) + G(n)\nEnd Function\nFunction G(n)\n Return n\nEnd Function\nPrint F(1)", "f")]
    [InlineData("Function A(n)\n Return B(n)\nEnd Function\nFunction B(n)\n Return C(n)\nEnd Function\nFunction C(n)\n Return A(n)\nEnd Function\nPrint B(1)", "b")]
    [InlineData("Function A(n)\n Return B(n)\nEnd Function\nFunction B(n)\n Return n\nEnd Function\nPrint A(1)", "")]
    [InlineData("Function A(n)\n Return A(n)\nEnd Function\nFunction B(n)\n Return B(n)\nEnd Function\nPrint 1", "a b")]
    public void Only_the_targets_of_back_edges_check_the_stack(string source, string expected)
    {
        var bound = ProgramBinder.Bind(ProgramLoader.LoadFromText("m.bb", source), CommandTable.Blitz3D, null);
        var entries = bound.Program.RecursionEntries().Select(f => f.Name).Order(StringComparer.Ordinal);
        Assert.Equal(expected, string.Join(" ", entries));
    }
}
