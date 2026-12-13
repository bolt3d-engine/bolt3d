using Bolt.Blitz.Tests.Conformance;
using Bolt.Cli;

namespace Bolt.Blitz.Tests.Cli;

/// <summary>The whole tool without a process: BoltCli.Run on files in a temp folder, with a TestHost instead of a window.</summary>
[Collection(BlitzProgramsCollection.Name)]
public sealed class BoltCliTests : IDisposable
{
    readonly string dir = Directory.CreateTempSubdirectory("bolt-cli-").FullName;

    public void Dispose() => Directory.Delete(dir, true);

    string Write(string name, string text)
    {
        var path = Path.Combine(dir, name);
        File.WriteAllText(path, text);
        return path;
    }

    sealed record Result(int Exit, string Out, string Err, TestHost? Host, BlitzRunOptions? Options);

    static Result Run(string stdin, params string[] args) => RunWith(stdin, null, null, args);

    static Result RunWith(string stdin, Func<BlitzRunOptions, IBlitzHost?>? factory, Func<string, string?>? environment, params string[] args)
    {
        var stdout = new StringWriter { NewLine = "\n" };
        var stderr = new StringWriter { NewLine = "\n" };
        TestHost? host = null;
        BlitzRunOptions? seen = null;
        var exit = BoltCli.Run(args, new StringReader(stdin), stdout, stderr, factory ?? (options => { seen = options; return host = new TestHost(); }), environment);
        return new Result(exit, stdout.ToString(), stderr.ToString(), host, seen);
    }

    [Fact]
    public void A_program_that_ends_exits_0_and_prints_to_its_host()
    {
        var file = Write("ok.bb", "Print \"hi\"");
        var r = Run("", "run", file);
        Assert.Equal(0, r.Exit);
        Assert.Equal("hi\n", r.Host!.Output.ToString());
        Assert.Equal("", r.Err);
    }

    [Fact]
    public void Debug_mode_is_the_default_and_release_turns_it_off()
    {
        var file = Write("ok.bb", "Print 1");
        Assert.True(Run("", "run", file).Options!.Debug);
        Assert.False(Run("", "run", file, "--release").Options!.Debug);
    }

    [Fact]
    public void The_3D_flags_reach_the_run_options()
    {
        var file = Write("ok.bb", "Print 1");
        var plain = Run("", "run", file).Options!;
        Assert.True(plain.Compatibility3D);
        Assert.False(plain.PixelLighting);
        var flagged = Run("", "run", file, "--no-compat-3d", "--pixel-lighting").Options!;
        Assert.False(flagged.Compatibility3D);
        Assert.True(flagged.PixelLighting);
    }

    [Fact]
    public void Mute_reaches_the_run_options()
    {
        var file = Write("ok.bb", "Print 1");
        Assert.False(Run("", "run", file).Options!.Mute);
        Assert.True(Run("", "run", file, "--mute").Options!.Mute);
    }

    [Fact]
    public void The_net_game_flags_reach_the_run_options()
    {
        var file = Write("ok.bb", "Print 1");
        var plain = Run("", "run", file).Options!.NetGame;
        Assert.Equal(NetGameStart.Search, plain.Start);
        Assert.Equal(47700, plain.Port);
        Assert.Equal(NetGameStart.Host, Run("", "run", file, "--net-host").Options!.NetGame.Start);
        var join = Run("", "run", file, "--net-join", "1.2.3.4:5", "--net-port", "47800").Options!.NetGame;
        Assert.Equal(NetGameStart.Join, join.Start);
        Assert.Equal("1.2.3.4:5", join.JoinAddress);
        Assert.Equal(47800, join.Port);
    }

    [Fact]
    public void The_options_carry_the_refresh_rate_command_line_and_the_files_folder()
    {
        var file = Write("ok.bb", "Print CommandLine()");
        var r = Run("", "run", file, "--refresh", "30", "--", "a", "b c");
        Assert.Equal(30, r.Options!.RefreshRate);
        Assert.Equal("a b c", r.Options.CommandLine);
        Assert.Equal(dir, r.Options.WorkingDirectory);
        Assert.Equal("a b c\n", r.Host!.Output.ToString());
    }

    [Fact]
    public void The_options_carry_the_choice_of_fullscreen()
    {
        var file = Write("ok.bb", "Print 1");
        Assert.Equal(FullscreenChoice.Program, Run("", "run", file).Options!.Fullscreen);
        Assert.Equal(FullscreenChoice.Always, Run("", "run", file, "--fullscreen").Options!.Fullscreen);
        Assert.Equal(FullscreenChoice.Never, Run("", "run", file, "--windowed").Options!.Fullscreen);
    }

    [Fact]
    public void A_compile_error_goes_to_stderr_with_exit_code_1()
    {
        var file = Write("bad.bb", "a = \nPrint 1");
        var r = Run("", "run", file);
        Assert.Equal(1, r.Exit);
        Assert.Equal("", r.Out);
        Assert.Matches(@"bad\.bb\(\d+,\d+\): .+\n$", r.Err);
        Assert.Null(r.Host);
    }

    [Fact]
    public void A_missing_file_is_exit_code_1_with_a_message()
    {
        var r = Run("", "run", Path.Combine(dir, "nope.bb"));
        Assert.Equal(1, r.Exit);
        Assert.Contains("nope.bb", r.Err);
        Assert.Contains("not found", r.Err);
    }

    [Fact]
    public void A_runtime_error_prints_the_message_and_in_debug_mode_the_call_stack_with_exit_code_2()
    {
        var file = Write("fail.bb", "F(0)\nFunction F(d)\n Return 1 / d\nEnd Function");
        var r = Run("", "run", file);
        Assert.Equal(2, r.Exit);
        var lines = r.Err.TrimEnd().Split('\n');
        Assert.Equal($"{file}(3): Integer divide by zero", lines[0]);
        Assert.Equal($"  at f ({file}(3))", lines[1]);
        Assert.Equal("  at main program", lines[2]);
        Assert.Equal(3, lines.Length);
    }

    [Fact]
    public void A_runtime_error_in_release_mode_prints_only_the_message()
    {
        var file = Write("fail.bb", "F(0)\nFunction F(d)\n Return 1 / d\nEnd Function");
        var r = Run("", "run", file, "--release");
        Assert.Equal(2, r.Exit);
        Assert.Equal($"{file}(3): Integer divide by zero\n", r.Err);
    }

    [Fact]
    public void Stop_pauses_in_the_console_debugger_which_reads_the_given_input()
    {
        var file = Write("stop.bb", "a = 4\nStop\nPrint a * 2");
        var r = Run("p a\nc\n", "run", file);
        Assert.Equal(0, r.Exit);
        Assert.Equal("8\n", r.Host!.Output.ToString());
        Assert.Contains("stop.bb(2)", r.Out);
        Assert.Contains("  Stop", r.Out);
        Assert.Contains("a% = 4", r.Out);
    }

    [Fact]
    public void The_debugger_shows_lines_of_included_files()
    {
        Write("inc.bb", "Function F()\n Local z = 3\n Stop\nEnd Function");
        var file = Write("main.bb", "Include \"inc.bb\"\nF()");
        var r = Run("c\n", "run", file);
        Assert.Equal(0, r.Exit);
        Assert.Contains("inc.bb(3)\n  Stop\n", r.Out);
    }

    [Fact]
    public void Release_mode_has_no_debugger_so_Stop_does_nothing()
    {
        var file = Write("stop.bb", "Stop\nPrint 1");
        var r = Run("", "run", file, "--release");
        Assert.Equal(0, r.Exit);
        Assert.Equal("", r.Out);
        Assert.Equal("1\n", r.Host!.Output.ToString());
    }

    [Fact]
    public void Quit_in_the_debugger_ends_the_program_with_exit_code_0()
    {
        var file = Write("stop.bb", "Stop\nPrint 1");
        var r = Run("q\n", "run", file);
        Assert.Equal(0, r.Exit);
        Assert.Equal("", r.Host!.Output.ToString());
    }

    [Fact]
    public void Check_prints_ok_and_exit_code_0()
    {
        var r = Run("", "check", Write("ok.bb", "Print 1"));
        Assert.Equal(0, r.Exit);
        Assert.Equal("ok\n", r.Out);
        Assert.Null(r.Host);
    }

    [Fact]
    public void Check_lists_missing_commands_sorted_and_is_still_ok()
    {
        var file = Write("m.bb", "Print 1\nRuntimeStats\nx=CallDLL(\"a\",\"b\")\nPrint 2");   // neither is implemented
        var r = Run("", "check", file);
        Assert.Equal(0, r.Exit);
        Assert.Equal("ok\nmissing: CallDLL\nmissing: RuntimeStats\n", r.Out);
    }

    [Fact]
    public void Check_names_missing_commands_as_the_command_table_writes_them_sorted_ignoring_case()
    {
        var file = Write("m.bb", "x=calldll(\"a\",\"b\")\nRUNTIMESTATS\nenabledirectinput 1\nb=createbank(1)");
        var r = Run("", "check", file);
        Assert.Equal(0, r.Exit);
        Assert.Equal("ok\nmissing: CallDLL\nmissing: RuntimeStats\n", r.Out);
    }

    [Fact]
    public void Check_reports_a_compile_error_with_exit_code_1()
    {
        var r = Run("", "check", Write("bad.bb", "a = \n"));
        Assert.Equal(1, r.Exit);
        Assert.Matches(@"bad\.bb\(\d+,\d+\): ", r.Err);
        Assert.Equal("", r.Out);
    }

    [Fact]
    public void Bad_usage_prints_the_message_and_usage_on_stderr_with_exit_code_64()
    {
        var r = Run("", "run", "a.bb", "--frobnicate");
        Assert.Equal(64, r.Exit);
        Assert.Contains("--frobnicate", r.Err);
        Assert.Contains("Usage:", r.Err);
        Assert.Equal("", r.Out);
    }

    [Fact]
    public void No_arguments_is_bad_usage()
    {
        var r = Run("");
        Assert.Equal(64, r.Exit);
        Assert.Contains("Usage:", r.Err);
    }

    [Fact]
    public void An_internal_error_is_one_line_with_a_hint_and_exit_code_70()
    {
        var file = Write("ok.bb", "Print 1");
        var r = RunWith("", _ => throw new InvalidOperationException("boom"), _ => null, "run", file);
        Assert.Equal(70, r.Exit);
        Assert.Equal("bolt: internal error: InvalidOperationException: boom\nSet the environment variable BOLT_TRACE=1 to see the stack trace.\n", r.Err);
    }

    [Fact]
    public void An_internal_error_shows_the_trace_when_BOLT_TRACE_is_1()
    {
        var file = Write("ok.bb", "Print 1");
        var r = RunWith("", _ => throw new InvalidOperationException("boom"), name => name == "BOLT_TRACE" ? "1" : null, "run", file);
        Assert.Equal(70, r.Exit);
        Assert.StartsWith("bolt: internal error: InvalidOperationException: boom\n", r.Err);
        Assert.Contains("System.InvalidOperationException: boom", r.Err);
        Assert.Contains("   at ", r.Err);
        Assert.DoesNotContain("Set the environment variable", r.Err);
    }

    [Fact]
    public void An_exception_while_loading_is_handled_as_well_and_prints_no_trace()
    {
        // A folder where a file is expected: the tool says it is not found.
        var r = RunWith("", null, _ => null, "run", dir);
        Assert.NotEqual(0, r.Exit);
        Assert.DoesNotContain("   at ", r.Err);
    }

    [Fact]
    public void Help_prints_the_usage_on_stdout_with_exit_code_0()
    {
        var r = Run("", "--help");
        Assert.Equal(0, r.Exit);
        Assert.Contains("Usage:", r.Out);
        Assert.Contains("bolt run", r.Out);
        Assert.Contains("--no-wait", r.Out);
        Assert.Contains("--no-compat-3d", r.Out);
        Assert.Contains("--pixel-lighting", r.Out);
        Assert.Contains("--mute", r.Out);
        Assert.Contains("--net-host", r.Out);
        Assert.Contains("--net-join <address>", r.Out);
        Assert.Contains("--net-port <n>", r.Out);
        Assert.Contains($"(default {Bolt.Blitz.NetGame.NetLimits.DefaultPort})", r.Out);
        Assert.Equal("", r.Err);
    }

    [Fact]
    public void Check_lists_pitfall_warnings_after_ok_and_still_exits_0()
    {
        var file = Write("phys.bb", "Graphics3D 640,480,0,2\nc = CreateCube()\nEntityBody c, 1\nRenderWorld");
        var r = Run("", "check", file);
        Assert.Equal(0, r.Exit);
        var lines = r.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("ok", lines[0]);
        Assert.StartsWith("warning: phys.bb(3,1): EntityBody is used but WorldGravity never is", lines[1]);
        Assert.EndsWith("[BOLT101]", lines[1]);
        Assert.Contains("[BOLT102]", lines[2]);
    }

    [Fact]
    public void A_confusing_compile_error_is_followed_by_a_hint()
    {
        var r = Run("", "check", Write("bad.bb", "a = 1\nIf a And Not b Then Print 1"));
        Assert.Equal(1, r.Exit);
        Assert.EndsWith("bad.bb(2,10): Expecting expression\nhint: Blitz does not allow Not right after And: write a And (Not b).\n", r.Err);
    }
}
