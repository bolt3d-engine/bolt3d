namespace Bolt.Blitz.Tests.Conformance;

/// <summary>If, Select, While, Repeat, For, Exit and End in running programs. Every expected output was printed by real
/// Blitz3D 1.98 (run them with BOLT_ORACLE=1 to check again); the compile errors were confirmed on it by hand. Runtime
/// error lines are Bolt's (Blitz3D's release build reports none) and follow Blitz3D's debug positions.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class ControlFlowTests
{
    static void Same(string source, string expected, string input = "") => Assert.Equal(expected, BlitzRun.Output(source, input));

    // ----- For -----

    [Theory]
    [InlineData("For i = 1 To 3 : Print i : Next : Print \"after \" + i", "1\n2\n3\nafter 4\n")]
    [InlineData("For i = 1 To 0 : Print i : Next : Print \"done\"", "done\n")]
    [InlineData("For i = 1 To 0 : Print i : Next : Print \"done \" + i", "done 1\n")]
    [InlineData("For i = 10 To 1 Step -3 : Print i : Next : Print \"after \" + i", "10\n7\n4\n1\nafter -2\n")]
    [InlineData("For f# = 0 To 1 Step 0.25 : Print f : Next : Print f", "0.0\n0.25\n0.5\n0.75\n1.0\n1.25\n")]
    [InlineData("For i = 3 To 3 : Print \"c\" + i : Next : Print i", "c3\n4\n")]
    [InlineData("For i = 1 To 3 Step -1 : Print \"d\" + i : Next : Print i", "1\n")]
    [InlineData("For f# = 1 To 2.5 : Print f : Next : Print f", "1.0\n2.0\n3.0\n")]
    [InlineData("For i = 1.6 To 3.4 : Print i : Next", "2\n3\n")]
    [InlineData("For i = 1 To 2.5 : Print i : Next", "1\n2\n")]
    [InlineData("For i = 1 To 10 Step 2.6 : Print i : Next", "1\n4\n7\n10\n")]
    [InlineData("For f# = 1 To 0 Step -0.5 : Print f : Next", "1.0\n0.5\n0.0\n")]
    [InlineData("For f# = 10 To 9 Step -0.3 : Print f : Next : Print f", "10.0\n9.7\n9.4\n9.1\n8.8\n")]
    [InlineData("Const s = 2 : For i = 1 To 5 Step s : Print i : Next", "1\n3\n5\n")]
    [InlineData("For i = 1 To 3 Step 1 + 1 : Print i : Next", "1\n3\n")]
    [InlineData("For i = 1 To 5 Step 0 : Print \"a\" + i : Exit : Next", "")]          // step 0 tests counter < limit
    [InlineData("For i = 5 To 1 Step 0 : Print \"b\" + i : Exit : Next", "b5\n")]
    [InlineData("For i = 1 To 5 : If i = 3 Then Exit\nNext\nPrint \"exit \" + i", "exit 3\n")]
    public void For_loops(string source, string expected) => Same(source, expected);

    [Fact] // the float counter accumulates in single precision: ten steps of 0.1 pass 1
    public void A_float_counter_accumulates_its_step() =>
        Same("For f# = 0 To 1 Step 0.1\nPrint f\nNext\nPrint f", "0.0\n0.1\n0.2\n0.3\n0.4\n0.5\n0.6\n0.7\n0.8\n0.9\n1.0\n");

    [Fact]
    public void The_body_may_change_the_counter() =>
        Same("For i = 1 To 10\nPrint i\ni = i + 2\nNext\nPrint \"after \" + i", "1\n4\n7\n10\nafter 13\n");

    [Fact] // the brief said the limit is evaluated once; Blitz3D compares with the limit expression at every test (ForNode::translate)
    public void The_limit_is_evaluated_at_every_test() =>
        Same("n = 5\nFor i = 1 To n\nPrint i\nn = 3\nNext\nPrint \"after \" + i", "1\n2\n3\nafter 4\n");

    [Fact]
    public void A_limit_calling_Input_is_asked_at_every_test() =>
        Same("For i = 1 To Input(\"limit? \")\nPrint i\nNext\nPrint \"after \" + i", "limit? 3\n1\nlimit? 3\n2\nlimit? 3\n3\nlimit? 3\nafter 4\n",
            "3\n3\n3\n3\n");

    [Fact]
    public void The_start_is_evaluated_once_before_the_limit() =>
        Same("For i = Input(\"from? \") To Input(\"to? \")\nPrint i\nNext", "from? 1\nto? 2\n1\nto? 2\n2\nto? 2\n", "1\n2\n2\n2\n");

    [Theory]
    [InlineData("x = 2 : For i = 1 To 5 Step x : Next", "Step value must be constant", 9)]
    [InlineData("For s$ = 1 To 2 : Next", "index variable must be integer or real", 1)]
    [InlineData("Const c = 1 : For c = 1 To 2 : Next", "Index variable can not be constant", 15)]
    [InlineData("Select Null : End Select", "Select cannot be used with objects", 1)]
    [InlineData("Exit", "break must appear inside a loop", 1)]
    [InlineData("If 1 Then Exit", "break must appear inside a loop", 11)]
    public void Compile_errors(string source, string text, int column)
    {
        var e = BlitzRun.CompileError(source);
        Assert.Equal(text, e.Text);
        Assert.Equal(new SourcePosition(BlitzRun.File, 1, column), e.Position);
    }

    // ----- Exit and nesting -----

    [Fact]
    public void Exit_leaves_the_innermost_loop_of_three()
    {
        const string source = """
            For a = 1 To 3
              For b = 1 To 3
                For c = 1 To 3
                  If c = 2 Then Exit
                  Print a + "" + b + c
                Next
                If b = 2 Then Exit
              Next
            Next
            Print a + " " + b + " " + c
            """;
        Same(source, "111\n121\n211\n221\n311\n321\n4 2 2\n");
    }

    [Fact]
    public void Exit_in_each_loop_kind()
    {
        const string source = """
            i = 0
            While True
              i = i + 1
              Select i
                Case 3 : Exit
              End Select
            Wend
            Print "w " + i
            Repeat : j = j + 1 : If j > 4 Then Exit
            Forever
            Print "r " + j
            Repeat
              k = k + 1
              While True : Exit : Wend
            Until k = 3
            Print "k " + k
            """;
        Same(source, "w 3\nr 5\nk 3\n");
    }

    // ----- Select -----

    [Fact]
    public void Select_takes_the_first_matching_case_only()
    {
        const string source = """
            x = 2
            Select x
              Case 1, 2, 3 : Print "small"
              Case 2 : Print "two"
              Default : Print "other"
            End Select
            Select x * 2
              Case x + 2 : Print "expr"
            End Select
            Select 7
              Case 1 : Print "no"
            End Select
            Print "nomatch"
            Select 1
              Default
                Print "only default"
            End Select
            Select 5
              Case 5
              Print "five"
              Case 6
              Print "six"
            End Select
            x = 5 : Select x : Case 5 : x = 1 : Print "first" : Case 1 : Print "second" : End Select
            """;
        Same(source, "small\nexpr\nnomatch\nonly default\nfive\nfirst\n");
    }

    [Fact] // case values are converted to the selector's type: Case 1.5 matches the int 2
    public void Select_on_strings_and_floats()
    {
        const string source = """
            Select "b"
              Case "a" : Print "A"
              Case "b", "c" : Print "BC"
            End Select
            Select 1.5
              Case 1 : Print "one"
              Case 1.5 : Print "onefive"
            End Select
            Select 2
              Case 1.5 : Print "c1.5"
              Case 2.4 : Print "c2.4"
            End Select
            Select 1 : Case "a" : Print 1 : End Select : Print "ok"
            """;
        Same(source, "BC\nonefive\nc1.5\nok\n");
    }

    [Fact]
    public void The_selector_is_evaluated_once_and_case_values_in_order_until_one_matches()
    {
        const string source = """
            Select Input("sel? ")
              Case "a" : Print "is a"
              Case "b" : Print "is b"
              Default : Print "dflt"
            End Select
            Select 3
              Case Input("c1? ") : Print "m1"
              Case Input("c2? ") : Print "m2"
              Case Input("c3? ") : Print "m3"
            End Select
            """;
        Same(source, "sel? b\nis b\nc1? 1\nc2? 3\nm2\n", "b\n1\n3\n9\n");
    }

    // ----- If -----

    [Fact]
    public void If_one_line_and_block_forms()
    {
        const string source = """
            x = 2
            If x = 1 Then Print "one" Else If x = 2 Then Print "two" Else Print "many"
            If x = 1 Then Print "one" ElseIf x = 3 Print "three" Else Print "else"
            If x = 2 Print "a" : Print "b" Else Print "c" : Print "d"
            If x = 3 Print "a" : Print "b" Else Print "c" : Print "d"
            If x = 2 Then Print "e" : Print "f"
            Print "g"
            If x > 1
              Print "block"
            ElseIf x > 0
              Print "no"
            Else
              Print "no2"
            EndIf
            If x < 1
              Print "no"
            Else If x < 3
              Print "elseif2"
            End If
            If x < 1
            ElseIf x < 2
            Else
              Print "else3"
            EndIf
            If x Then Print "x" : If x = 2 Then Print "nested" Else Print "nested else"
            If 1 Then If 0 Then Print "in" Else Print "inner else"
            Print "end"
            """;
        Same(source, "two\nelse\na\nb\nc\nd\ne\nf\ng\nblock\nelseif2\nelse3\nx\nnested\ninner else\nend\n");
    }

    [Fact] // a condition is converted to int: floats round to nearest, strings are read as numbers
    public void Conditions_that_are_not_ints()
    {
        const string source = """
            If 0.4 Then Print "0.4 true" Else Print "0.4 false"
            If 0.6 Then Print "0.6 true" Else Print "0.6 false"
            If -0.5 Then Print "-0.5 true" Else Print "-0.5 false"
            f# = 0.3 : If f Then Print "f true" Else Print "f false"
            If "abc" Then Print "abc true" Else Print "abc false"
            If "5" Then Print "5 true" Else Print "5 false"
            s$ = "" : If s Then Print "s true" Else Print "s false"
            s$ = "x" : If s Then Print "sx true" Else Print "sx false"
            If Not 0 Then Print "not0"
            """;
        Same(source, "0.4 false\n0.6 true\n-0.5 false\nf false\nabc false\n5 true\ns false\nsx false\nnot0\n");
    }

    // ----- While and Repeat -----

    [Fact]
    public void While_and_Repeat()
    {
        const string source = """
            n = 0
            While Input("go? ") = "y"
              n = n + 1
            Wend
            Print n
            Repeat
              r = r + 1
              Local q = r * 2
            Until q >= 6
            Print r + " " + q
            i = 0
            While i < 3 : i = i + 1 : Print i : Wend
            While 0 : Print "never" : Wend
            Repeat : Print "once" : Until 1
            Repeat : Print "until str" : Until "1"
            Print "end"
            """;
        Same(source, "go? y\ngo? y\ngo? n\n2\n3 6\n1\n2\n3\nonce\nuntil str\nend\n", "y\ny\nn\n");
    }

    // ----- End -----

    [Fact]
    public void End_stops_the_program_and_tells_the_host()
    {
        Same("Print 1 : End : Print 2", "1\n");
        var host = new TestHost();
        BlitzRun.Load("Print 1 : End : Print 2", host).Run();
        Assert.True(host.EndedByEnd);
        Assert.Equal("1\n", host.Output.ToString());
    }

    [Fact]
    public void End_inside_nested_loops()
    {
        const string source = "For i = 1 To 3 : While True : Repeat : If i = 2 Then End\nPrint i : Exit : Forever : Exit : Wend : Next : Print \"no\"";
        Same(source, "1\n");
        var host = new TestHost();
        BlitzRun.Load(source, host).Run();
        Assert.True(host.EndedByEnd);
    }

    // ----- runtime error lines (Blitz3D debug positions: the condition after the body is at Wend, Until, Next) -----

    [Theory]
    [InlineData("z = 0\nWhile 10 / z\nPrint 1\nWend", 2)]
    [InlineData("z = 1\nWhile 10 / z\nz = 0\nWend", 4)]
    [InlineData("z = 1\nRepeat\nz = 0\nUntil 10 / z", 4)]
    [InlineData("z = 0\nFor i = 1 To 10 / z\nNext", 2)]
    [InlineData("z = 1\nFor i = 1 To 10 / z\nz = 0\nNext", 4)]
    [InlineData("z = 0\nIf 1 / z Then\nPrint 1\nEndIf", 2)]
    [InlineData("z = 0\nSelect 1\nCase 1 / z\nEnd Select", 2)]
    public void A_runtime_error_in_a_condition_reports_its_line(string source, int line) =>
        Assert.Equal($"m.bb({line}): Integer divide by zero", BlitzRun.Fails(source).Message);
}
