using Bolt.Blitz.Oracle;

namespace Bolt.Blitz.Tests.Conformance;

/// <summary>Tests that the task reviews of the compiler track asked for and that no other class holds: operand pairs the
/// operators reject, float printing across the e-notation thresholds, the line a runtime error reports, labels, Return and End
/// in functions, running programs more than once, and the call stack in debug mode. Output expectations were printed by real
/// Blitz3D 1.98 (BOLT_ORACLE=1 checks them again); runtime error lines, call stacks and debug-mode behaviour are Bolt's own
/// (Blitz3D's release build, which the oracle runs, reports none of them).</summary>
[Collection(BlitzProgramsCollection.Name)]
public class ReviewGapTests
{
    static void Same(string source, string expected, bool debug = true) => Assert.Equal(expected, BlitzRun.Output(source, debug: debug));

    static bool OracleOn => Environment.GetEnvironmentVariable("BOLT_ORACLE") == "1" && Blitz3DOracle.IsAvailable;

    // ----- A2: operators other than + do not apply to strings -----

    public static TheoryData<string, string, string> StringOperandPairs()
    {
        var data = new TheoryData<string, string, string>();
        foreach (var op in new[] { "-", "*", "/", "^", "Mod" })
            foreach (var (left, right) in new[] { ("\"a\"", "\"b\""), ("\"a\"", "1"), ("1", "\"b\""), ("\"a\"", "1.5"), ("1.5", "\"b\"") })
                data.Add(op, left, right);
        return data;
    }

    [Theory]
    [MemberData(nameof(StringOperandPairs))]
    public void Only_plus_applies_to_strings(string op, string left, string right)
    {
        var source = $"Print {left} {op} {right}";
        Assert.Equal("Operator cannot be applied to strings", BlitzRun.CompileError(source).Text);
        if (OracleOn)
            Assert.Contains("Operator cannot be applied to strings", Assert.Throws<OracleException>(() => Blitz3DOracle.Run(source)).Message);
    }

    // ----- A2: a float whose rounding to 6 digits carries across a threshold of the e-notation (stdutil.cpp ftoa) -----

    /// <summary>Bits of the float, then what <c>Print</c> showed on Blitz3D 1.98 (the bits read back with PokeInt and PeekFloat).
    /// 99999944 stays fixed and 99999952 rounds up to 1.e+008; 0.00099999995 rounds up out of the e-notation into 0.001.</summary>
    [Theory]
    [InlineData(0x4CBEBC19u, "99999900.0")] // 99999944.0
    [InlineData(0x4CBEBC1Au, "1.e+008")] // 99999952.0
    [InlineData(0x4CBEBC1Fu, "1.e+008")] // 99999992.0
    [InlineData(0xCCBEBC1Fu, "-1.e+008")] // -99999992.0
    [InlineData(0x4E6E6B27u, "1.e+009")] // 999999940.0
    [InlineData(0x4B18967Bu, "10000000.0")] // 9999995.0: carries from 7 to 8 digits, still fixed
    [InlineData(0x3A83126Eu, "0.001")] // 0.00099999995: carries back into the fixed form
    [InlineData(0xBA83126Eu, "-0.001")] // -0.00099999995
    [InlineData(0x3A83126Au, "9.99999e-004")] // 0.0009999995: no carry
    [InlineData(0x3A831269u, "9.99999e-004")] // 0.0009999994
    [InlineData(0x38D1B710u, "9.99999e-005")] // 9.999995e-05: no carry
    [InlineData(0x38D1B717u, "1.e-004")] // 9.9999995e-05: carries to 1.e-004
    [InlineData(0x497423F7u, "999999.0")] // 999999.44
    [InlineData(0x497423F9u, "1000000.0")] // 999999.56
    [InlineData(0x47C34FFAu, "100000.0")] // 99999.95
    [InlineData(0x461C3FFBu, "10000.0")] // 9999.995
    [InlineData(0x411FFFFFu, "10.0")] // 9.9999995
    [InlineData(0x3F7FFFFFu, "1.0")] // 0.99999995
    [InlineData(0x3DCCCCCCu, "0.1")] // 0.099999995
    [InlineData(0x3C23D70Au, "0.01")] // 0.0099999995
    public void Rounding_carries_across_the_e_notation_thresholds(uint bits, string expected) =>
        Assert.Equal(expected, BlitzConvert.ToString(BitConverter.UInt32BitsToSingle(bits)));

    // ----- A4: the line a runtime error reports is the innermost statement's -----

    [Theory]
    [InlineData("zero = 0\nIf 1 Then Print 5 / zero", 2)]
    [InlineData("zero = 0\nIf 1 Then Print \"x\" : Print 5 / zero Else Print \"y\"", 2)]
    [InlineData("zero = 0\nSelect 1\nCase 1\nPrint 5 / zero\nEnd Select", 4)]
    [InlineData("zero = 0\nSelect 2\nCase 1\nPrint 1\nDefault\nPrint 5 / zero\nEnd Select", 6)]
    [InlineData("zero = 0\nFor i = 1 To 2\nFor j = 1 To 2\nPrint 10 / zero\nNext\nNext", 4)]
    [InlineData("zero = 0\nWhile 1\nRepeat\nIf 1 Then Print 10 / zero\nUntil 1\nWend", 4)]
    [InlineData("zero = 0\nFor i = 1 To 2\nSelect i\nCase 1\nIf i Then Print 10 / zero\nEnd Select\nNext", 5)]
    public void A_runtime_error_reports_the_innermost_line(string source, int line) =>
        Assert.Equal($"m.bb({line}): Integer divide by zero", BlitzRun.Fails(source).Message);

    [Fact] public void A_float_For_counter_keeps_its_value_after_Exit() =>
        Same("For f# = 1 To 10 Step 0.5\nIf f = 2.5 Then Exit\nNext\nPrint f", "2.5\n");

    [Fact] public void A_float_For_counter_after_a_complete_loop_is_one_step_past_the_limit() =>
        Same("For f# = 1 To 2 Step 0.5\nNext\nPrint f", "2.5\n");

    [Fact] public void Exit_inside_a_Select_inside_a_For_leaves_the_For_with_the_counter_kept() =>
        Same("For i = 1 To 5\nSelect i\nCase 3\nExit\nEnd Select\nPrint \"i\" + i\nNext\nPrint i", "i1\ni2\n3\n");

    [Fact] public void Exit_inside_a_Select_inside_nested_loops_leaves_only_the_innermost() =>
        Same("For i = 1 To 2\nFor j = 1 To 3\nSelect j\nCase 2\nExit\nEnd Select\nPrint i + \":\" + j\nNext\nPrint \"j\" + j\nNext\nPrint i", "1:1\nj2\n2:1\nj2\n3\n");

    // ----- A5: labels -----

    [Fact] public void A_label_name_may_be_used_in_the_main_program_and_in_a_function()
    {
        const string source = """
            Print F()
            Goto here
            Print "skipped"
            .here
            Print "main"
            Function F()
             Goto here
             Return 1
             .here
             Return 2
            End Function
            """;
        Same(source, "2\nmain\n");
    }

    [Fact] public void A_label_may_be_a_Goto_target_and_a_Restore_label()
    {
        const string source = """
            Restore here
            Read a
            Print a
            Goto here
            Print "skipped"
            .here
            Data 7
            Print "end"
            """;
        Same(source, "7\nend\n");
    }

    // ----- A6: Return and End in functions, running programs again -----

    [Fact] public void Return_from_inside_For_While_and_Select_in_a_function()
    {
        const string source = """
            Print F(1)
            Print G()
            Print H(2)
            Print H(5)
            Function F(n)
             For i = 1 To 10
              If i = n + 2 Then Return i * 10
             Next
             Return -1
            End Function
            Function G()
             k = 0
             While 1
              k = k + 1
              If k = 4 Then Return k
             Wend
            End Function
            Function H(n)
             Select n
              Case 2
               For i = 1 To 3
                While 1
                 Return 77
                Wend
               Next
             End Select
             Return 0
            End Function
            """;
        Same(source, "30\n4\n77\n0\n");
    }

    [Fact] public void End_inside_a_function_ends_the_program()
    {
        const string source = "Print \"a\"\nF()\nPrint \"never\"\nFunction F()\n Print \"in\"\n End\n Print \"never\"\nEnd Function";
        Same(source, "a\nin\n");
        var host = new TestHost();
        BlitzRun.Load(source, host).Run();
        Assert.True(host.EndedByEnd);
    }

    const string FailsInNestedFunction = """
        Global n
        n = n + 1
        Print n
        F()
        Function F()
         G()
        End Function
        Function G()
         Local z = 0
         Print 1 / z
        End Function
        """;

    [Fact] public void A_second_Run_after_a_runtime_error_in_a_nested_function_starts_clean()
    {
        var host = new TestHost();
        var program = BlitzRun.Load(FailsInNestedFunction, host);
        var first = Assert.Throws<BlitzRuntimeException>(() => program.Run());
        var second = Assert.Throws<BlitzRuntimeException>(() => program.Run());
        Assert.Equal("m.bb(10): Integer divide by zero", first.Message);
        Assert.Equal(first.Message, second.Message);
        Assert.Equal(first.BlitzStack, second.BlitzStack);
        Assert.Equal("1\n1\n", host.Output.ToString()); // the global starts at 0 again
        // And the program that ran after the failures is not blocked by them.
        var other = new TestHost();
        BlitzRun.Load("Print \"fine\"", other).Run();
        Assert.Equal("fine\n", other.Output.ToString());
    }

    [Fact] public void A_different_program_runs_after_the_first_and_neither_sees_the_other()
    {
        var hostA = new TestHost();
        var hostB = new TestHost();
        var a = BlitzRun.Load("Global x\nx = x + 1\nPrint \"a\" + x\nF()\nFunction F()\n Print \"fa\" + x\nEnd Function", hostA);
        var b = BlitzRun.Load("Global x$\nx = x + \"b\"\nPrint x\nF()\nFunction F()\n Print \"fb\" + x\nEnd Function", hostB);
        a.Run();
        b.Run();
        a.Run();
        b.Run();
        Assert.Equal("a1\nfa1\na1\nfa1\n", hostA.Output.ToString());
        Assert.Equal("b\nfbb\nb\nfbb\n", hostB.Output.ToString());
    }

    // ----- A10: the call stack in debug mode -----

    sealed class Recorder(Func<DebugPause, DebugAction>? answer = null) : IBlitzDebugger
    {
        public List<DebugPause> Pauses { get; } = [];

        public DebugAction Paused(DebugPause pause)
        {
            Pauses.Add(pause);
            return answer?.Invoke(pause) ?? DebugAction.Continue;
        }
    }

    static BlitzProgram LoadDebug(string source, TestHost host, IBlitzDebugger? debugger) =>
        BlitzProgram.LoadFromText(BlitzRun.File, source, new BlitzRunOptions { Host = host, Debug = true, Debugger = debugger });

    [Fact] public void A_rerun_after_an_error_in_a_nested_function_starts_with_an_empty_call_stack()
    {
        const string source = "Stop\nF()\nFunction F()\n G()\nEnd Function\nFunction G()\n Local z = 0\n Print 1 / z\nEnd Function";
        var debugger = new Recorder();
        var program = LoadDebug(source, new TestHost(), debugger);
        var first = Assert.Throws<BlitzRuntimeException>(() => program.Run());
        var second = Assert.Throws<BlitzRuntimeException>(() => program.Run());
        Assert.Equal(2, debugger.Pauses.Count);
        // At the Stop only the main program is on the stack, in both runs.
        Assert.All(debugger.Pauses, p => Assert.Equal([new DebugFrame("", new SourcePosition(BlitzRun.File, 1, 1))], p.Stack));
        Assert.Equal([("g", 8), ("f", 4), ("", 2)], first.BlitzStack.Select(f => (f.Function, f.Position.Line)));
        Assert.Equal(first.BlitzStack, second.BlitzStack);
    }

    [Fact] public void A_rerun_after_End_in_a_nested_function_starts_with_an_empty_call_stack()
    {
        const string source = "Stop\nF()\nPrint \"never\"\nFunction F()\n G()\nEnd Function\nFunction G()\n End\nEnd Function";
        var debugger = new Recorder();
        var host = new TestHost();
        var program = LoadDebug(source, host, debugger);
        program.Run();
        Assert.True(host.EndedByEnd);
        program.Run();
        Assert.Equal(2, debugger.Pauses.Count);
        Assert.All(debugger.Pauses, p => Assert.Equal([new DebugFrame("", new SourcePosition(BlitzRun.File, 1, 1))], p.Stack));
        Assert.Equal("", host.Output.ToString());
    }

    [Fact] public void End_inside_a_function_with_a_debugger_attached_ends_the_run_while_stepping()
    {
        const string source = "Stop\nF()\nPrint \"never\"\nFunction F()\n End\nEnd Function";
        var debugger = new Recorder(_ => DebugAction.Step);
        var host = new TestHost();
        LoadDebug(source, host, debugger).Run();
        Assert.True(host.EndedByEnd);
        Assert.Equal("", host.Output.ToString());
        // The last pause is at the End statement inside the function; nothing pauses after it.
        Assert.Equal(("f", 5), (debugger.Pauses[^1].Stack[0].Function, debugger.Pauses[^1].Stack[0].Position.Line));
        Assert.DoesNotContain(debugger.Pauses, p => p.Position.Line == 3);
    }

    [Fact] public void A_stack_overflow_carries_the_Blitz_call_stack()
    {
        const string source = "Function F(n)\n F(n + 1)\nEnd Function\nF(0)";
        var e = Assert.Throws<BlitzRuntimeException>(() => LoadDebug(source, new TestHost(), null).Run());
        Assert.Equal("m.bb(2): Stack overflow!", e.Message);
        // Every frame is a call of f from line 2 except the outermost: the main program, which called f at line 4.
        Assert.True(e.BlitzStack.Count > 100, $"{e.BlitzStack.Count} frames");
        Assert.All(e.BlitzStack.SkipLast(1), f => Assert.Equal(("f", 2), (f.Function, f.Position.Line)));
        Assert.Equal(new DebugFrame("", new SourcePosition(BlitzRun.File, 4, 1)), e.BlitzStack[^1]);
    }
}
