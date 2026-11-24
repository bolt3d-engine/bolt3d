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

    [Fact]
    public void An_error_inside_the_second_call_of_a_statement_shows_the_callers_line_on_the_stack()
    {
        var source = "Print 1\nPrint F(1) + G()\nFunction G()\n Return 10 / (F(0) - F(0))\nEnd Function" + Identity;
        var e = Fails(source, true);
        Assert.Equal("m.bb(4): Integer divide by zero", e.Message);
        Assert.Equal([("g", 4), ("", 2)], e.BlitzStack.Select(f => (f.Function, f.Position.Line)));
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
}
