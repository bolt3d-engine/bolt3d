namespace Bolt.Blitz.Tests.Conformance;

/// <summary>Labels, Goto, Gosub and Return in the main program. Every expected output was printed by real Blitz3D 1.98 (run
/// them with BOLT_ORACLE=1 to check again), and the compile errors and their positions were confirmed on it. Runtime error
/// lines are Bolt's (Blitz3D's release build reports none).</summary>
[Collection(BlitzProgramsCollection.Name)]
public class JumpTests
{
    static void Same(string source, string expected, string input = "") => Assert.Equal(expected, BlitzRun.Output(source, input));

    // ----- Goto -----

    [Fact]
    public void Goto_forward_and_backward()
    {
        const string source = """
            Print 1
            Goto skip
            Print 2
            .skip
            Print 3
            n = 0
            .top
            n = n + 1
            Print "n" + n
            If n < 3 Then Goto top
            Print "end"
            """;
        Same(source, "1\n3\nn1\nn2\nn3\nend\n");
    }

    [Fact]
    public void Goto_out_of_three_nested_loops_keeps_the_counters()
    {
        const string source = """
            For a = 1 To 3
              For b = 1 To 3
                For c = 1 To 3
                  If a = 2 And b = 3 And c = 2 Then Goto out
                Next
              Next
            Next
            .out
            Print a + " " + b + " " + c
            """;
        Same(source, "2 3 2\n");
    }

    [Fact] // the start assignment is skipped; Next steps and tests whatever the counter holds
    public void Goto_into_a_For_body_runs_the_rest_of_the_loop_with_the_counter_intact()
    {
        const string source = """
            i = 2
            Goto inside
            For i = 1 To 3
              Print "a" + i
            .inside
              Print "b" + i
            Next
            Print "after " + i
            """;
        Same(source, "b2\na3\nb3\nafter 4\n");
    }

    [Fact]
    public void Goto_into_While_and_Repeat_bodies()
    {
        const string source = """
            i = 0
            Goto inw
            While i < 3
              Print "w" + i
            .inw
              i = i + 1
            Wend
            Print "after " + i
            j = 5
            Goto inr
            Repeat
              Print "r" + j
            .inr
              j = j + 1
            Until j >= 7
            Print "after " + j
            """;
        Same(source, "w1\nw2\nafter 3\nr6\nafter 7\n");
    }

    [Fact] // the case body ends with a jump to End Select
    public void Goto_into_a_Select_case_body()
    {
        const string source = """
            x = 1
            Goto c2
            Select x
            Case 1
              Print "one"
            Case 2
            .c2
              Print "two"
            Default
              Print "def"
            End Select
            Print "end"
            """;
        Same(source, "two\nend\n");
    }

    [Fact]
    public void Goto_into_the_then_and_else_bodies_of_an_If()
    {
        const string source = """
            x = 0
            Goto inThen
            If x
            .inThen
              Print "then"
            Else
              Print "else"
            EndIf
            Goto inElse
            If x = 0
              Print "t2"
            Else
            .inElse
              Print "e2"
            EndIf
            Print "end"
            """;
        Same(source, "then\ne2\nend\n");
    }

    [Fact] // labels are not case-sensitive; a Goto out of a Gosub routine keeps its return address
    public void Labels_ignore_case_and_Return_after_a_Goto_inside_the_routine()
    {
        const string source = """
            Goto FOO
            Print "skipped"
            .Foo
            Print "case"
            Gosub a
            Print "after a"
            End
            .a
            Goto b
            Print "x"
            .b
            Print "in b"
            Return
            """;
        Same(source, "case\nin b\nafter a\n");
    }

    // ----- Gosub and Return -----

    [Fact] // Review Focus 1: a Return into a loop body leaves the counter and limit intact
    public void Gosub_from_a_For_body_returns_into_the_loop()
    {
        const string source = """
            For i = 1 To 3
              Gosub show
            Next
            Print "end" : End
            .show
            Print i
            Return
            """;
        Same(source, "1\n2\n3\nend\n");
    }

    [Theory]
    [InlineData(1000)]
    [InlineData(100000)] // Blitz3D's machine stack holds about 250,000 return addresses; beyond that blitzcc crashes
    public void Gosub_nested_deeply_returns_correctly(int depth)
    {
        var source = $"""
            n = 0
            Gosub rec
            Print "done " + n
            End
            .rec
            n = n + 1
            If n < {depth} Then Gosub rec
            Return
            """;
        Same(source, $"done {depth}\n");
    }

    [Fact] // Bolt's cap: Blitz3D 1.98 crashes (an access violation in blitzcc) somewhere between 200,000 and 260,000
    public void Gosub_beyond_the_cap_is_a_stack_overflow_at_the_Gosub()
    {
        const string source = """
            n = 0
            Gosub rec
            Print "done"
            End
            .rec
            n = n + 1
            Gosub rec
            """;
        var e = BlitzRun.Fails(source);
        Assert.Equal("m.bb(7): Stack overflow!", e.Message);
    }

    [Fact] // the main program is itself called as a subroutine (prognode.cpp: jsr _begin); its Return leaves it
    public void Return_with_an_empty_stack_ends_the_program()
    {
        var host = new TestHost();
        BlitzRun.Load("Print 1\nReturn\nPrint 2", host).Run();
        Assert.Equal("1\n", host.Output.ToString());
        Assert.True(host.Ended);
        Assert.False(host.EndedByEnd);
        Same("Print 1\nReturn\nPrint 2", "1\n");
    }

    [Fact] // the end of the main program is a Return (prognode.cpp emits ret()), so it returns to the last Gosub
    public void Reaching_the_end_inside_a_Gosub_returns_to_it()
    {
        const string source = """
            Gosub a
            Print "back"
            End
            .a
            Print "in a"
            """;
        Same(source, "in a\nback\n");
    }

    [Fact]
    public void Gosub_to_a_label_inside_a_loop_runs_the_loop_on()
    {
        const string source = """
            Gosub inloop
            Print "back " + i
            End
            For i = 1 To 2
              Print "a" + i
            .inloop
              Print "b" + i
            Next
            Print "fell " + i
            Return
            """;
        Same(source, "b0\na1\nb1\na2\nb2\nfell 3\nback 3\n");
    }

    [Fact] // a Gosub that inline If and Select bodies hold returns into them
    public void Gosub_from_If_and_Select_bodies()
    {
        const string source = """
            For i = 1 To 3
              Select i
                Case 2 : Gosub show : Print "case " + i
                Default : If i = 3 Then Gosub show : Print "if " + i Else Print "else " + i
              End Select
            Next
            End
            .show
            Print "show " + i
            Return
            """;
        Same(source, "else 1\nshow 2\ncase 2\nshow 3\nif 3\n");
    }

    [Fact] // the return stack belongs to one run
    public void Each_run_starts_with_an_empty_Gosub_stack()
    {
        const string source = """
            If Input() = "1" Then Gosub a
            Print "main"
            Return
            .a
            End
            """;
        var first = new TestHost("1");
        BlitzRun.Load(source, first).Run();
        Assert.Equal("1\n", first.Output.ToString());
        var second = new TestHost("2");
        BlitzRun.Load(source, second).Run();
        Assert.Equal("2\nmain\n", second.Output.ToString());
    }

    // ----- compile errors -----

    [Theory]
    [InlineData(".a\nPrint 1\n.a", "duplicate label", 3, 1)]
    [InlineData("Print 1\n  Goto nowhere", "Undefined label 'nowhere'", 2, 3)]
    [InlineData("Print 1\n  Gosub nowhere", "Undefined label 'nowhere'", 2, 3)]
    [InlineData("Goto inf\nFunction f()\n.inf\nEnd Function", "Undefined label 'inf'", 1, 1)]
    [InlineData("Goto b\nGoto a\n.a\n.b\nPrint \"x\"\nGoto c\nGoto d", "Undefined label 'c'", 6, 1)]
    [InlineData("Return 5", "Main program cannot return a value", 1, 1)]
    public void Compile_errors(string source, string text, int line, int column)
    {
        var e = BlitzRun.CompileError(source);
        Assert.Equal(text, e.Text);
        Assert.Equal(new SourcePosition(BlitzRun.File, line, column), e.Position);
    }

    // ----- runtime error positions -----

    [Fact]
    public void A_statement_reached_by_Goto_reports_its_own_line()
    {
        const string source = """
            z = 0
            Goto there
            Print 1
            .there
            Print 1 / z
            """;
        Assert.Equal("m.bb(5): Integer divide by zero", BlitzRun.Fails(source).Message);
    }

    [Fact]
    public void A_statement_after_a_Return_reports_its_own_line()
    {
        const string source = """
            z = 0
            Gosub a
            Print 1 / z
            End
            .a
            Return
            """;
        Assert.Equal("m.bb(3): Integer divide by zero", BlitzRun.Fails(source).Message);
    }

    [Fact] // after a Return into a For body, the step and test belong to Next
    public void A_For_limit_failing_after_a_Return_reports_the_Next_line()
    {
        const string source = """
            z = 1
            For i = 1 To 10 / z
              Gosub a
            Next
            End
            .a
            z = 0
            Return
            """;
        Assert.Equal("m.bb(4): Integer divide by zero", BlitzRun.Fails(source).Message);
    }
}
