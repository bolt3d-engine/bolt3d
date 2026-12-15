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

    static System.Text.Json.JsonElement Json(Result r)
    {
        Assert.Single(r.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries));
        return System.Text.Json.JsonDocument.Parse(r.Out).RootElement;
    }

    [Fact]
    public void Check_json_gives_one_object_with_errors_hints_warnings_and_missing_commands()
    {
        var bad = Json(Run("", "check", Write("bad.bb", "a = 1\nIf a And Not b Then Print 1"), "--json"));
        Assert.Equal(1, bad.GetProperty("exit").GetInt32());
        Assert.Equal("compile-error", bad.GetProperty("result").GetString());
        var error = bad.GetProperty("errors")[0];
        Assert.Equal(("bad.bb", 2, 10, "compile", "Expecting expression"), (error.GetProperty("file").GetString(), error.GetProperty("line").GetInt32(),
            error.GetProperty("column").GetInt32(), error.GetProperty("code").GetString(), error.GetProperty("message").GetString()));
        Assert.Contains("Not right after And", error.GetProperty("hint").GetString());

        var r = Run("", "check", Write("ok.bb", "Graphics3D 640,480,0,2\nc = CreateCube()\nEntityBody c, 1\nx = CallDLL(\"a\", \"b\")"), "--json");
        Assert.Equal(0, r.Exit);
        var ok = Json(r);
        Assert.Equal("ok", ok.GetProperty("result").GetString());
        Assert.Equal(["CallDLL"], ok.GetProperty("missing").EnumerateArray().Select(m => m.GetString()));
        Assert.Equal(["BOLT101", "BOLT102"], ok.GetProperty("warnings").EnumerateArray().Select(w => w.GetProperty("code").GetString()));
    }

    const string Tuned = "jump# = Tweak(\"player/jump\", 7.5, 2, 15)\nfog = TweakOn(\"fx/fog\", True)\nWatch \"state\", \"done\"\nPrint jump#";

    [Fact]
    public void Tweak_options_and_files_reach_the_program()
    {
        Write("tweaks.cfg", "fx/fog = 0\n");
        var hard = Write("hard.cfg", "player/jump = 12\n");
        var r = Run("", "run", Write("t.bb", Tuned), "--no-wait", "--tweaks", hard);
        Assert.Equal("12.0\n", r.Host!.Output.ToString());
        Assert.Equal(0f, r.Options!.Tweaks.Entries[1].Value);
        r = Run("", "run", Write("t.bb", Tuned), "--no-wait", "--tweaks", hard, "--tweak", "player/jump=3");
        Assert.Equal("3.0\n", r.Host!.Output.ToString());
    }

    [Fact]
    public void A_tweaks_file_that_does_not_exist_is_a_usage_error()
    {
        var r = Run("", "run", Write("t.bb", Tuned), "--no-wait", "--tweaks", Path.Combine(dir, "none.cfg"));
        Assert.Equal(64, r.Exit);
        Assert.Contains("--tweaks: file not found", r.Err);
    }

    [Fact]
    public void A_tweak_option_the_program_never_used_is_named_after_the_run()
    {
        var r = Run("", "run", Write("t.bb", Tuned), "--no-wait", "--tweak", "player/jmup=9");
        Assert.Equal(0, r.Exit);
        Assert.Contains("bolt: --tweak player/jmup: the program never asked for this tweak", r.Err);
    }

    [Fact]
    public void Run_json_lists_the_tweaks_used_and_the_watched_values()
    {
        var json = Json(Run("", "run", Write("t.bb", Tuned), "--json", "--tweak", "player/jump=9", "--tweak", "nope=1"));
        var tweaks = json.GetProperty("tweaks").EnumerateArray().ToList();
        Assert.Equal(2, tweaks.Count);
        var jump = tweaks[0];
        Assert.Equal(("player/jump", "float", 9.0, 7.5, 2.0, 15.0, "command-line"), (jump.GetProperty("name").GetString(), jump.GetProperty("kind").GetString(),
            jump.GetProperty("value").GetDouble(), jump.GetProperty("default").GetDouble(), jump.GetProperty("low").GetDouble(),
            jump.GetProperty("high").GetDouble(), jump.GetProperty("source").GetString()));
        Assert.Equal(("switch", "code"), (tweaks[1].GetProperty("kind").GetString(), tweaks[1].GetProperty("source").GetString()));
        var watch = Assert.Single(json.GetProperty("watches").EnumerateArray());
        Assert.Equal(("state", "done"), (watch.GetProperty("name").GetString(), watch.GetProperty("value").GetString()));
        Assert.Contains(json.GetProperty("log").EnumerateArray(), l => l.GetString()!.Contains("--tweak nope"));
    }

    [Fact]
    public void Check_tweaks_lists_every_tweak_in_the_source_with_its_place()
    {
        var file = Write("t.bb", "Include \"inc.bb\"\n" + Tuned);
        Write("inc.bb", "speed# = Tweak(\"player/speed\", 4, 0, 10)\n");
        var r = Run("", "check", file, "--tweaks");
        Assert.Equal(0, r.Exit);
        Assert.Contains("tweak: player/speed = 4 (0 to 10) inc.bb(1,10)\n", r.Out);
        Assert.Contains("tweak: player/jump = 7.5 (2 to 15) t.bb(2,9)\n", r.Out);
        Assert.Contains("tweak: fx/fog = True (on or off) t.bb(3,7)\n", r.Out);
        Assert.DoesNotContain("tweak:", Run("", "check", file).Out);

        var json = Json(Run("", "check", file, "--tweaks", "--json"));
        var sites = json.GetProperty("tweaks").EnumerateArray().ToList();
        Assert.Equal(3, sites.Count);
        var jump = sites.Single(x => x.GetProperty("name").GetString() == "player/jump");
        Assert.Equal(("float", "7.5", "2", "15", "t.bb", 2), (jump.GetProperty("kind").GetString(),
            jump.GetProperty("default").GetString(), jump.GetProperty("low").GetString(), jump.GetProperty("high").GetString(),
            jump.GetProperty("file").GetString(), jump.GetProperty("line").GetInt32()));
    }

    [Fact]
    public void Run_json_reports_a_runtime_error_with_its_stack_and_what_the_program_printed()
    {
        var r = Run("", "run", Write("fail.bb", "Print \"before\"\nF(0)\nFunction F(d)\n Return 1 / d\nEnd Function"), "--json");
        Assert.Equal(2, r.Exit);
        Assert.Equal("", r.Err);
        var json = Json(r);
        Assert.Equal("runtime-error", json.GetProperty("result").GetString());
        var error = json.GetProperty("errors")[0];
        Assert.Equal(("fail.bb", 4, "Integer divide by zero"), (error.GetProperty("file").GetString(), error.GetProperty("line").GetInt32(),
            error.GetProperty("message").GetString()));
        Assert.Equal(["f", ""], error.GetProperty("stack").EnumerateArray().Select(f => f.GetProperty("function").GetString()));
        Assert.Contains(json.GetProperty("log").EnumerateArray(), l => l.GetString()!.EndsWith("fail.bb(4): Integer divide by zero"));
    }

    [Fact]
    public void ExitCode_sets_the_exit_code_of_a_program_that_ends_and_a_runtime_error_still_gives_2()
    {
        Assert.Equal(3, Run("", "run", Write("e.bb", "ExitCode 7\nExitCode 3\nPrint \"FAILED\""), "--no-wait").Exit);
        Assert.Equal(2, Run("", "run", Write("f.bb", "ExitCode 3\nd = 0\nx = 1 / d"), "--no-wait").Exit);
        var json = Json(Run("", "run", Write("g.bb", "ExitCode 5\nEnd"), "--json"));
        Assert.Equal((5, "ended"), (json.GetProperty("exit").GetInt32(), json.GetProperty("result").GetString()));
        var bad = Run("", "run", Write("h.bb", "ExitCode 256"), "--no-wait");
        Assert.Equal(2, bad.Exit);
        Assert.Contains("ExitCode: the code must be from 0 to 255", bad.Err);
    }

    [Fact]
    public void New_game_writes_the_template_with_the_title_and_it_checks_without_warnings()
    {
        var folder = Path.Combine(dir, "star-hopper");
        var r = Run("", "new", "game", folder);
        Assert.Equal(0, r.Exit);
        Assert.Contains("Made \"Star Hopper\"", r.Out);
        foreach (var file in new[] { "main.bb", "src/globals.bb", "src/settings.bb", "src/world.bb", "src/screens.bb", "README.md",
                     "CREDITS.md", "AGENTS.md", ".gitignore", "theme.txt", "tests/menu.txt", ".claude/skills/bolt3d/SKILL.md" })
            Assert.True(File.Exists(Path.Combine(folder, file)), file + " is missing");
        Assert.Contains("Const GAME_TITLE$ = \"Star Hopper\"", File.ReadAllText(Path.Combine(folder, "src", "globals.bb")));
        Assert.DoesNotContain("{{", string.Concat(Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(File.ReadAllText)));

        var check = Run("", "check", Path.Combine(folder, "main.bb"));
        Assert.Equal(0, check.Exit);
        Assert.Equal("ok\n", check.Out);
        Assert.Equal("", check.Err);
    }

    [Fact]
    public void New_game_takes_a_title_and_never_writes_over_a_folder_with_files()
    {
        var folder = Path.Combine(dir, "g");
        Assert.Equal(0, Run("", "new", "game", folder, "--title", "Moon Run").Exit);
        Assert.Contains("\"Moon Run\"", File.ReadAllText(Path.Combine(folder, "src", "globals.bb")));
        File.WriteAllText(Path.Combine(folder, "main.bb"), "; mine");
        var again = Run("", "new", "game", folder);
        Assert.Equal(64, again.Exit);
        Assert.Contains("already exists", again.Err);
        Assert.Equal("; mine", File.ReadAllText(Path.Combine(folder, "main.bb")));
    }

    [Theory]
    [InlineData("my-space_game", "My Space Game")]
    [InlineData("games/hop/", "Hop")]
    [InlineData("---", "My Game")]
    public void A_title_is_made_from_the_folder_name(string folder, string title) => Assert.Equal(title, GameTemplate.TitleFrom(folder));
}
