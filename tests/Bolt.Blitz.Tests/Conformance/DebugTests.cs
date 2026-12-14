namespace Bolt.Blitz.Tests.Conformance;

/// <summary>Commands the debug tests call from Blitz code: hand the running runtime to the test, ask for a pause, decide
/// whether a program stops.</summary>
public static class DebugTestCommands
{
    public static volatile BlitzRuntime? Captured;
    public static bool StopNext;

    [BlitzCommand] public static void CaptureRuntime(BlitzRuntime runtime) => Captured = runtime;
    [BlitzCommand] public static void PauseNow(BlitzRuntime runtime) => runtime.RequestPause();
    [BlitzCommand] public static int ShouldStop() => StopNext ? 1 : 0;
}

/// <summary>Debug mode: Stop, RequestPause, stepping and what a pause shows. Blitz3D's debugger (debugger/mainframe.cpp)
/// is the model: Stop pauses at its own statement (bbStop calls debugStop after debugStmt has recorded the Stop line);
/// step into pauses at the next statement; step over pauses at the next statement whose call depth is not deeper
/// (shouldRun: step_level &lt; frames). A Gosub pushes no frame (only functions call __bbDebugEnter), so stepping over a
/// Gosub enters the subroutine. Positions are Bolt's own; nothing here prints differently from Blitz3D.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class DebugTests
{
    /// <summary>Records every pause and answers from a script (then Continue).</summary>
    sealed class Recorder(params DebugAction[] script) : IBlitzDebugger
    {
        readonly Queue<DebugAction> actions = new(script);
        public List<DebugPause> Pauses { get; } = [];
        public Func<DebugPause, DebugAction>? Answer { get; init; }

        public DebugAction Paused(DebugPause pause)
        {
            Pauses.Add(pause);
            if (Answer is { } answer) return answer(pause);
            return actions.TryDequeue(out var action) ? action : DebugAction.Continue;
        }

        public int[] Lines => Pauses.Select(p => p.Position.Line).ToArray();
    }

    static BlitzProgram Load(string source, TestHost host, IBlitzDebugger? debugger, bool debug = true)
    {
        var options = new BlitzRunOptions { Host = host, Debug = debug, Debugger = debugger };
        options.Commands.Add(typeof(DebugTestCommands));
        return BlitzProgram.LoadFromText(BlitzRun.File, source, options);
    }

    static TestHost Run(string source, IBlitzDebugger? debugger, bool debug = true)
    {
        var host = new TestHost();
        Load(source, host, debugger, debug).Run();
        return host;
    }

    static DebugVariable Var(IReadOnlyList<DebugVariable> list, string name) => Assert.Single(list, v => v.Name == name);

    // ----- Stop -----

    [Fact]
    public void Stop_pauses_at_its_own_line_with_the_locals_and_the_globals()
    {
        const string source = """
            Global g = 7
            Global name$ = "bolt"
            Dim grid(3)
            a = 1
            b$ = "x"
            f# = 2.5
            Stop
            c = 9
            Print a
            """;
        var debugger = new Recorder();
        var host = Run(source, debugger);
        Assert.Equal("1\n", host.Output.ToString());
        var pause = Assert.Single(debugger.Pauses);
        Assert.Equal(new SourcePosition(BlitzRun.File, 7, 1), pause.Position);
        Assert.Equal([new DebugFrame("", new SourcePosition(BlitzRun.File, 7, 1))], pause.Stack);
        // Locals in declaration order, each its own type, the ones not yet assigned still 0.
        Assert.Equal(["a", "b", "f", "c"], pause.Locals.Select(v => v.Name));
        Assert.Equal(new DebugVariable("a", TypeTag.Int, 1), pause.Locals[0]);
        Assert.Equal(new DebugVariable("b", TypeTag.String, "x"), pause.Locals[1]);
        Assert.Equal(new DebugVariable("f", TypeTag.Float, 2.5f), pause.Locals[2]);
        Assert.Equal(new DebugVariable("c", TypeTag.Int, 0), pause.Locals[3]);
        Assert.Equal(new DebugVariable("g", TypeTag.Int, 7), Var(pause.Globals, "g"));
        Assert.Equal(new DebugVariable("name", TypeTag.String, "bolt"), Var(pause.Globals, "name"));
        var grid = Var(pause.Globals, "grid");
        Assert.Equal(TypeTag.Int, grid.Type);
        Assert.Equal(4, Assert.IsType<int[]>(grid.Value).Length);
    }

    [Fact]
    public void Stop_inside_a_function_shows_two_frames_and_the_functions_own_locals()
    {
        const string source = """
            Global g = 1
            x = 5
            F(3)
            Function F(p)
             Local q = p * 2
             Stop
            End Function
            """;
        var debugger = new Recorder();
        Run(source, debugger);
        var pause = Assert.Single(debugger.Pauses);
        Assert.Equal(6, pause.Position.Line);
        Assert.Equal([new DebugFrame("f", new SourcePosition(BlitzRun.File, 6, 2)), new DebugFrame("", new SourcePosition(BlitzRun.File, 3, 1))],
            pause.Stack);
        Assert.Equal([new DebugVariable("p", TypeTag.Int, 3), new DebugVariable("q", TypeTag.Int, 6)], pause.Locals);
        Assert.Equal(1, Var(pause.Globals, "g").Value);
    }

    [Fact]
    public void Recursion_shows_only_the_innermost_frames_locals()
    {
        const string source = """
            F(1)
            Function F(n)
             If n < 2 Then F(n + 1)
             Stop
            End Function
            """;
        var debugger = new Recorder();
        Run(source, debugger);
        Assert.Equal(2, debugger.Pauses.Count);
        var inner = debugger.Pauses[0];
        Assert.Equal([new DebugVariable("n", TypeTag.Int, 2)], inner.Locals);
        Assert.Equal([("f", 4), ("f", 3), ("", 1)], inner.Stack.Select(f => (f.Function, f.Position.Line)));
        var outer = debugger.Pauses[1];
        Assert.Equal([new DebugVariable("n", TypeTag.Int, 1)], outer.Locals);
        Assert.Equal([("f", 4), ("", 1)], outer.Stack.Select(f => (f.Function, f.Position.Line)));
    }

    [Fact]
    public void A_pause_inside_For_Each_shows_the_current_object()
    {
        const string source = """
            Type T
             Field v
            End Type
            For i = 1 To 2 : o.T = New T : o\v = i * 10 : Next
            For o.T = Each T
             Stop
            Next
            """;
        var debugger = new Recorder();
        Run(source, debugger);
        Assert.Equal([6, 6], debugger.Lines);
        foreach (var (pause, expected) in debugger.Pauses.Zip([10, 20]))
        {
            var o = Var(pause.Locals, "o");
            Assert.Equal(TypeTag.Object("t"), o.Type);
            Assert.NotNull(o.Value);
            // The tree back end's class names the field "v", a printed Type class "f_v" (BOLT_PRINTED_CSHARP=1).
            var field = o.Value!.GetType().GetField(Bolt.Export.Testing.PrintedSwitch.On ? "f_v" : "v");
            Assert.NotNull(field);
            Assert.Equal(expected, field.GetValue(o.Value));
        }
    }

    [Fact]
    public void Stop_without_a_debugger_does_nothing()
    {
        Assert.Equal("1\n2\n", Run("Print 1 : Stop : Print 2", null).Output.ToString());
    }

    // ----- stepping -----

    const string Stepping = """
        Stop
        a = 1
        F()
        Print a
        Function F()
         b = 2
         c = 3
        End Function
        """;

    [Fact]
    public void Step_visits_consecutive_statements_and_enters_a_called_function()
    {
        var debugger = new Recorder(DebugAction.Step, DebugAction.Step, DebugAction.Step);
        var host = Run(Stepping, debugger);
        Assert.Equal([1, 2, 3, 6], debugger.Lines);
        Assert.Equal("1\n", host.Output.ToString());
        Assert.Equal([("f", 6), ("", 3)], debugger.Pauses[3].Stack.Select(f => (f.Function, f.Position.Line)));
    }

    [Fact]
    public void StepOver_does_not_enter_a_called_function()
    {
        var debugger = new Recorder(DebugAction.StepOver, DebugAction.StepOver, DebugAction.StepOver);
        Run(Stepping, debugger);
        Assert.Equal([1, 2, 3, 4], debugger.Lines);
    }

    const string LastInFunction = """
        F()
        Print 1
        Function F()
         Stop
        End Function
        """;

    [Fact]
    public void Step_across_a_function_return_pauses_at_the_callers_next_statement()
    {
        var debugger = new Recorder(DebugAction.Step);
        Run(LastInFunction, debugger);
        Assert.Equal([4, 2], debugger.Lines);
        Assert.Equal("", debugger.Pauses[1].Stack.Single().Function);
    }

    [Fact]
    public void StepOver_at_the_last_statement_of_a_function_pauses_in_the_caller()
    {
        var debugger = new Recorder(DebugAction.StepOver);
        Run(LastInFunction, debugger);
        Assert.Equal([4, 2], debugger.Lines);
    }

    [Fact]
    public void StepOver_a_Gosub_pauses_in_the_subroutine()
    {
        const string source = """
            Stop
            Gosub sub
            Print 2
            End
            .sub
            Print 1
            Return
            """;
        var debugger = new Recorder(DebugAction.StepOver, DebugAction.StepOver);
        Run(source, debugger);
        Assert.Equal([1, 2, 6], debugger.Lines);
        Assert.Single(debugger.Pauses[2].Stack);
    }

    [Fact]
    public void Stepping_pauses_at_a_loops_own_line_each_time_round()
    {
        // The condition after the body is a statement of its own (Blitz3D's debug() at wendPos).
        var debugger = new Recorder(DebugAction.Step, DebugAction.Step, DebugAction.Step, DebugAction.Step);
        Run("Stop\nWhile i < 2\n i = i + 1\nWend", debugger);
        Assert.Equal([1, 2, 3, 4, 3], debugger.Lines);
    }

    // ----- Quit -----

    [Fact]
    public void Quit_ends_the_program_as_End_does()
    {
        var debugger = new Recorder(DebugAction.Quit);
        var host = Run("Print 1 : Stop : Print 2", debugger);
        Assert.Equal("1\n", host.Output.ToString());
        Assert.True(host.Ended);
        Assert.True(host.EndedByEnd);
    }

    [Fact]
    public void Quit_from_inside_a_nested_call_ends_the_program()
    {
        const string source = """
            Print "a"
            F()
            Print "b"
            Function F()
             G()
             Print "c"
            End Function
            Function G()
             Stop
            End Function
            """;
        var debugger = new Recorder(DebugAction.Quit);
        var host = Run(source, debugger);
        Assert.Equal("a\n", host.Output.ToString());
        Assert.True(host.EndedByEnd);
        Assert.Equal(3, debugger.Pauses.Single().Stack.Count);
    }

    // ----- RequestPause -----

    [Theory]
    [InlineData("While 1 : Wend")]
    [InlineData("Repeat : Forever")]
    public async Task RequestPause_from_another_thread_stops_an_endless_loop(string loop)
    {
        DebugTestCommands.Captured = null;
        var debugger = new Recorder(DebugAction.Quit);
        var host = new TestHost();
        var program = Load($"CaptureRuntime()\n{loop}\nPrint \"never\"", host, debugger);
        var run = Task.Factory.StartNew(program.Run, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (DebugTestCommands.Captured is null && waited.ElapsedMilliseconds < 10_000 && !run.IsCompleted) await Task.Delay(1);
        var runtime = Assert.IsType<BlitzRuntime>(DebugTestCommands.Captured);
        runtime.RequestPause();
        Assert.True(await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(10))) == run, "the program did not pause within 10 s");
        await run;
        Assert.Equal(2, debugger.Pauses.Single().Position.Line);
        Assert.True(host.EndedByEnd);
        Assert.Equal("", host.Output.ToString());
    }

    [Fact]
    public void RequestPause_on_the_programs_own_thread_pauses_at_the_next_statement()
    {
        var debugger = new Recorder();
        Run("PauseNow()\nPrint 1", debugger);
        Assert.Equal([2], debugger.Lines);
    }

    [Fact]
    public void Release_mode_never_calls_the_debugger()
    {
        var debugger = new Recorder(DebugAction.Step);
        var host = Run("Stop\nPauseNow()\nPrint 1\nStop\nF()\nFunction F()\n Stop\nEnd Function", debugger, debug: false);
        Assert.Empty(debugger.Pauses);
        Assert.Equal("1\n", host.Output.ToString());
    }

    // ----- a debugger that fails, and runs after a pause -----

    [Fact]
    public void An_exception_from_the_debugger_surfaces_from_Run_as_itself_after_cleanup()
    {
        var debugger = new Recorder { Answer = _ => throw new NullReferenceException("debugger bug") };
        var host = new TestHost();
        var program = Load("Print 1 : Stop : Print 2", host, debugger);
        var e = Assert.Throws<NullReferenceException>(program.Run);
        Assert.Equal("debugger bug", e.Message);
        Assert.True(host.Ended);
        // Nothing is left running or paused: the next program runs.
        Assert.Equal("1\n", Run("Print 1", new Recorder()).Output.ToString());
    }

    [Fact]
    public void A_second_run_starts_unpaused()
    {
        const string source = "If ShouldStop() Then Stop\na = 1\nb = 2";
        var debugger = new Recorder(DebugAction.Step, DebugAction.Step, DebugAction.Step);
        var program = Load(source, new TestHost(), debugger);
        DebugTestCommands.StopNext = true;
        try { program.Run(); }
        finally { DebugTestCommands.StopNext = false; }
        Assert.Equal([1, 2, 3], debugger.Lines);       // the run ended while stepping
        program.Run();
        Assert.Equal(3, debugger.Pauses.Count);
    }

    // ----- runtime errors carry the Blitz call stack -----

    const string Failing = """
        F(0)
        Function F(d)
         Return 1 / d
        End Function
        """;

    [Fact]
    public void A_runtime_error_in_debug_mode_carries_the_call_stack()
    {
        var e = Assert.Throws<BlitzRuntimeException>(() => Load(Failing, new TestHost(), null).Run());
        Assert.Equal("m.bb(3): Integer divide by zero", e.Message);
        Assert.Equal([new DebugFrame("f", new SourcePosition(BlitzRun.File, 3, 2)), new DebugFrame("", new SourcePosition(BlitzRun.File, 1, 1))],
            e.BlitzStack);
    }

    [Fact]
    public void A_runtime_error_in_release_mode_has_no_call_stack()
    {
        var e = Assert.Throws<BlitzRuntimeException>(() => Load(Failing, new TestHost(), null, debug: false).Run());
        Assert.Equal("m.bb(3): Integer divide by zero", e.Message);
        Assert.Empty(e.BlitzStack);
    }

    [Fact]
    public void A_command_error_carries_the_call_stack_too()
    {
        var e = Assert.Throws<BlitzRuntimeException>(() => Load("F()\nFunction F()\n RuntimeError \"no\"\nEnd Function", new TestHost(), null).Run());
        Assert.Equal([("f", 3), ("", 1)], e.BlitzStack.Select(f => (f.Function, f.Position.Line)));
    }

    // ----- DebugLog -----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DebugLog_reaches_the_host_in_both_modes(bool debug)
    {
        var host = Run("DebugLog \"x\"\nPrint 1", null, debug);
        Assert.Equal(["x"], host.DebugLines);
        Assert.Equal("1\n", host.Output.ToString());
    }
}
