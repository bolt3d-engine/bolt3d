using System.Reflection;
using Bolt.Blitz.Tests.Conformance;

namespace Bolt.Blitz.Tests.Final;

/// <summary>A host for these tests: a <see cref="TestHost"/> underneath, with hooks on WriteLine and ProgramEnded.</summary>
sealed class HookHost(string input = "") : IBlitzHost
{
    public TestHost Inner { get; } = new(input);
    public Action<string>? OnWriteLine { get; set; }
    public Action? OnEnded { get; set; }
    public List<bool> Ended { get; } = [];
    public string Output => Inner.Output.ToString();

    public void Write(string text) => Inner.Write(text);
    public void WriteLine(string text)
    {
        Inner.WriteLine(text);
        OnWriteLine?.Invoke(text);
    }
    public string ReadLine(string prompt) => Inner.ReadLine(prompt);
    public void DebugLog(string text) => Inner.DebugLog(text);
    public int MilliSecs => Inner.MilliSecs;
    public void Delay(int milliseconds) => Inner.Delay(milliseconds);
    public bool KeyDown(int scancode) => Inner.KeyDown(scancode);
    public int KeyHit(int scancode) => Inner.KeyHit(scancode);
    public int GetKey() => Inner.GetKey();
    public int WaitKey() => Inner.WaitKey();
    public void FlushKeys() => Inner.FlushKeys();
    public bool MouseDown(int button) => Inner.MouseDown(button);
    public int MouseHit(int button) => Inner.MouseHit(button);
    public int GetMouse() => Inner.GetMouse();
    public int WaitMouse() => Inner.WaitMouse();
    public void FlushMouse() => Inner.FlushMouse();
    public int MouseX => Inner.MouseX;
    public int MouseY => Inner.MouseY;
    public int MouseZ => Inner.MouseZ;
    public int MouseXSpeed() => Inner.MouseXSpeed();
    public int MouseYSpeed() => Inner.MouseYSpeed();
    public int MouseZSpeed() => Inner.MouseZSpeed();
    public void MoveMouse(int x, int y) => Inner.MoveMouse(x, y);
    public void ProgramEnded(bool byEnd)
    {
        Ended.Add(byEnd);
        OnEnded?.Invoke();
    }
}

/// <summary>Records each pause and continues.</summary>
sealed class PauseRecorder : IBlitzDebugger
{
    public List<DebugPause> Pauses { get; } = [];
    public Func<DebugPause, DebugAction>? Answer { get; init; }

    public DebugAction Paused(DebugPause pause)
    {
        Pauses.Add(pause);
        return Answer?.Invoke(pause) ?? DebugAction.Continue;
    }

    public int[] Lines => Pauses.Select(p => p.Position.Line).ToArray();
}

public static class RunControlCommands
{
    public static BlitzRuntime? Captured;
    public static Action? Hook;

    [BlitzCommand] public static void CaptureRun(BlitzRuntime runtime) => Captured = runtime;
    [BlitzCommand] public static void RunHook() => Hook?.Invoke();
    [BlitzCommand] public static void FailWith(int kind)
    {
        switch (kind)
        {
            case 1: throw new InvalidOperationException("a bug in a command");
            case 2: throw new NullReferenceException("a null in a command");
            case 3: throw new DivideByZeroException("a division in a command");
            default: throw new IndexOutOfRangeException();
        }
    }
}

/// <summary>Final review, items 2, 3, 5, 7 and 17: how a run ends, what it reports, and how a host controls it. Nothing
/// here prints anything Blitz3D could compare.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class RunControlTests
{
    static BlitzProgram Load(string source, IBlitzHost host, IBlitzDebugger? debugger = null, bool debug = true)
    {
        var options = new BlitzRunOptions { Host = host, Debug = debug, Debugger = debugger };
        options.Commands.Add(typeof(RunControlCommands));
        return BlitzProgram.LoadFromText(BlitzRun.File, source, options);
    }

    // ----- item 2: only the CLR's IndexOutOfRangeException is a Blitz error -----

    [Theory]
    [InlineData(1, typeof(InvalidOperationException))]
    [InlineData(2, typeof(NullReferenceException))]
    [InlineData(3, typeof(DivideByZeroException))]
    public void An_exception_a_command_throws_leaves_Run_as_itself(int kind, Type type)
    {
        var host = new HookHost();
        var e = Assert.Throws(type, Load($"Print 1\nFailWith {kind}\nPrint 2", host).Run);
        Assert.IsNotType<BlitzRuntimeException>(e);
        Assert.Equal("1\n", host.Output);
        Assert.Equal([false], host.Ended);
    }

    /// <summary>The engine's ShaderException (a device that cannot compile a shader) is no program's fault, but it must
    /// not leave Run as a CLR exception. Tested with a command that throws it: the Blitz layer has no fake device.</summary>
    [Fact]
    public void A_shader_the_device_cannot_build_is_a_Blitz_error_at_its_line()
    {
        RunControlCommands.Hook = () => throw new ShaderException("0:12: syntax error");
        var host = new HookHost();
        var e = Assert.Throws<BlitzRuntimeException>(Load("Print 1\nRunHook\nPrint 2", host).Run);
        Assert.Equal("m.bb(2): The graphics device could not build a shader: 0:12: syntax error", e.Message);
        Assert.IsType<ShaderException>(e.InnerException);
        Assert.Equal("1\n", host.Output);
    }

    [Fact]
    public void An_InvalidOperationException_from_a_user_command_surfaces_unchanged()
    {
        var e = Assert.Throws<InvalidOperationException>(Load("FailWith 1", new HookHost()).Run);
        Assert.Equal("a bug in a command", e.Message);
        Assert.Null(e.InnerException);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_array_index_out_of_bounds_is_still_a_Blitz_error_at_its_line(bool debug)
    {
        var e = Assert.Throws<BlitzRuntimeException>(Load("Dim a(3)\nPrint 1\na(7) = 1\nPrint 2", new HookHost(), debug: debug).Run);
        Assert.Equal("m.bb(3): Array index out of bounds", e.Message);
    }

    // ----- item 3: the host ends a run, or asks it to pause -----

    [Fact]
    public void A_host_ends_the_program_by_throwing_BlitzEndException()
    {
        var host = new HookHost { OnWriteLine = text => { if (text == "2") throw new BlitzEndException(); } };
        Load("Print 1\nPrint 2\nPrint 3", host).Run();
        Assert.Equal("1\n2\n", host.Output);
        Assert.Equal([false], host.Ended);
    }

    [Fact]
    public void The_End_command_still_ends_with_byEnd_true()
    {
        var host = new HookHost();
        Load("Print 1\nEnd\nPrint 2", host).Run();
        Assert.Equal("1\n", host.Output);
        Assert.Equal([true], host.Ended);
    }

    [Fact]
    public void BlitzEndException_from_ProgramEnded_is_ignored()
    {
        var host = new HookHost { OnEnded = () => throw new BlitzEndException() };
        Load("Print 1", host).Run();
        Assert.Equal([false], host.Ended);
    }

    [Fact]
    public void BlitzEndException_from_the_debugger_ends_the_run_as_the_host_would()
    {
        var host = new HookHost();
        var debugger = new PauseRecorder { Answer = _ => throw new BlitzEndException() };
        Load("Print 1\nStop\nPrint 2", host, debugger).Run();
        Assert.Equal("1\n", host.Output);
        Assert.Equal([false], host.Ended);
    }

    [Fact]
    public void BlitzProgram_RequestPause_from_the_host_pauses_at_the_next_statement()
    {
        var host = new HookHost();
        var debugger = new PauseRecorder();
        var program = Load("Print 1\nx = 2\nPrint 3", host, debugger);
        host.OnWriteLine = text => { if (text == "1") program.RequestPause(); };
        program.Run();
        Assert.Equal([2], debugger.Lines);
        Assert.Equal("1\n3\n", host.Output);
    }

    [Fact]
    public void BlitzProgram_RequestPause_does_nothing_when_the_program_is_not_running()
    {
        var host = new HookHost();
        var debugger = new PauseRecorder();
        var program = Load("Print 1\nPrint 2", host, debugger);
        program.RequestPause();
        program.Run();
        program.RequestPause();
        Assert.Empty(debugger.Pauses);
        program.Run();
        Assert.Empty(debugger.Pauses);
    }

    [Fact]
    public void BlitzProgram_RequestPause_does_nothing_in_release_mode()
    {
        var host = new HookHost();
        var debugger = new PauseRecorder();
        var program = Load("Print 1\nx = 2\nPrint 3", host, debugger, debug: false);
        host.OnWriteLine = _ => program.RequestPause();
        program.Run();
        Assert.Empty(debugger.Pauses);
        Assert.Equal("1\n3\n", host.Output);
    }

    // ----- item 5: one "current runtime" mechanism -----

    [Fact]
    public void BlitzRuntime_has_no_static_Current_any_more() =>
        Assert.Null(typeof(BlitzRuntime).GetProperty("Current", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static));

    // ----- item 7: the run's slot is released last, before the host hears of the end -----

    [Fact]
    public void ProgramEnded_may_start_another_run()
    {
        var inner = new HookHost();
        var host = new HookHost { OnEnded = () => Load("Print 2", inner).Run() };
        Load("Print 1", host).Run();
        Assert.Equal("1\n", host.Output);
        Assert.Equal("2\n", inner.Output);
    }

    [Fact]
    public void A_run_after_a_failed_run_starts_clean()
    {
        // The first run fails inside a Gosub; a Gosub still pending in the second would make its last Return print "back" again.
        const string source = "n = Input()\nGosub s\nPrint \"back\"\nReturn\n.s\nIf n = 1 Then x = 1 / (n - 1)\nPrint \"in s\"\nReturn";
        Assert.Throws<BlitzRuntimeException>(Load(source, new HookHost("1\n")).Run);
        var host = new HookHost("0\n");
        Load(source, host).Run();
        Assert.Equal("0\nin s\nback\n", host.Output);
    }

    // ----- item 17: a pause request aimed at a finished run never pauses the next one -----

    [Fact]
    public void A_runtime_of_a_finished_run_cannot_pause_a_later_run()
    {
        Load("CaptureRun", new HookHost()).Run();
        var stale = RunControlCommands.Captured!;
        var debugger = new PauseRecorder();
        var host = new HookHost { OnWriteLine = _ => stale.RequestPause() };
        Load("Print 1\nx = 2\nPrint 3", host, debugger).Run();
        Assert.Empty(debugger.Pauses);
    }

    [Fact]
    public void A_request_written_after_its_run_ended_is_dropped_by_the_next_run()
    {
        // The race: RequestPause checked that its run was in progress, the run ended and the next began, and only then
        // was the request written. Write such a request (for the previous run's number) by hand.
        var field = typeof(BlitzRuntime).Assembly.GetType("Bolt.Blitz.DebugState")!
            .GetField("pauseRequested", BindingFlags.NonPublic | BindingFlags.Static)!;
        var debugger = new PauseRecorder();
        RunControlCommands.Hook = () =>
        {
            var current = RunControlCommands.Captured!.Run;
            field.SetValue(null, -(current - 1));
        };
        try
        {
            Load("CaptureRun\nRunHook\nx = 2\nPrint 3\nRunHook\nPrint 4", new HookHost(), debugger).Run();
        }
        finally { RunControlCommands.Hook = null; }
        Assert.Empty(debugger.Pauses);
    }

    [Fact]
    public void A_request_for_the_run_in_progress_still_pauses()
    {
        var debugger = new PauseRecorder();
        RunControlCommands.Hook = () => RunControlCommands.Captured!.RequestPause();
        try
        {
            Load("CaptureRun\nRunHook\nx = 2\nPrint 3", new HookHost(), debugger).Run();
        }
        finally { RunControlCommands.Hook = null; }
        Assert.Equal([3], debugger.Lines);
    }
}
