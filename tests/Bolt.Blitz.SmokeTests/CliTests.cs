using System.Diagnostics;
using System.Reflection;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The built tool as a process (dotnet Bolt.Cli.dll) on small programs written to a temp folder. Each process is
/// started, and on a timeout killed with its whole tree, only through its own Process handle.</summary>
[Collection(WindowCollection.Name)]
public sealed class CliTests : IDisposable
{
    readonly string dir = Directory.CreateTempSubdirectory("bolt-cli-smoke-").FullName;

    public void Dispose() => Directory.Delete(dir, true);

    /// <summary>The built tool, as the build of the test project says (assembly metadata "BoltCliPath"); a missing file fails with its path.</summary>
    static string ToolPath()
    {
        var path = typeof(CliTests).Assembly.GetCustomAttributes<System.Reflection.AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "BoltCliPath")?.Value;
        Assert.True(path is not null, "the test project does not say where Bolt.Cli.dll is (assembly metadata BoltCliPath)");
        Assert.True(File.Exists(path), $"the built tool is missing: expected {path} (build tools/Bolt.Cli in the same configuration)");
        return path;
    }

    string Write(string name, string text)
    {
        var path = Path.Combine(dir, name);
        File.WriteAllText(path, text);
        return path;
    }

    sealed record Result(int Exit, string Out, string Err);

    Result Bolt(string stdin, params string[] args)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = dir,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add(ToolPath());
        foreach (var a in args) start.ArgumentList.Add(a);
        using var process = Process.Start(start)!;
        try
        {
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            process.StandardInput.Write(stdin);
            process.StandardInput.Close();
            if (!process.WaitForExit(60_000)) Assert.Fail("bolt did not end within 60 s");
            return new Result(process.ExitCode, output.Result.Replace("\r\n", "\n"), error.Result.Replace("\r\n", "\n"));
        }
        finally
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
    }

    [Fact]
    public void A_compile_error_is_on_stderr_with_exit_code_1()
    {
        var r = Bolt("", "run", Write("bad.bb", "Print 1\na = \n"));
        Assert.Equal(1, r.Exit);
        Assert.Equal("", r.Out);
        Assert.Matches(@"bad\.bb\(2,\d+\): .+", r.Err);
    }

    [Fact]
    public void A_runtime_error_is_on_stderr_with_the_call_stack_and_exit_code_2()
    {
        var r = Bolt("", "run", Write("fail.bb", "F(0)\nFunction F(d)\n Return 1 / d\nEnd Function"), "--no-wait");
        Assert.Equal(2, r.Exit);
        Assert.Contains("fail.bb(3): Integer divide by zero", r.Err);
        Assert.Contains("  at f (", r.Err);
        Assert.EndsWith("  at main program\n", r.Err);
    }

    [Fact]
    public void Release_mode_runs_a_program_to_its_end_without_waiting_and_without_a_call_stack()
    {
        var ok = Bolt("", "run", Write("ok.bb", "Print \"hello\""), "--release");
        Assert.Equal(0, ok.Exit);
        Assert.Equal("hello\n", ok.Out);
        var fail = Bolt("", "run", Write("fail.bb", "d = 0\na = 1 / d"), "--release");
        Assert.Equal(2, fail.Exit);
        Assert.DoesNotContain("  at ", fail.Err);
    }

    [Fact]
    public void No_wait_ends_a_debug_mode_program_at_once_and_the_program_reads_its_command_line()
    {
        var r = Bolt("", "run", Write("args.bb", "Print CommandLine()"), "--no-wait", "--", "level", "2");
        Assert.Equal(0, r.Exit);
        Assert.Equal("level 2\n", r.Out);
    }

    [Fact]
    public void Check_lists_the_missing_commands_and_exits_0()
    {
        var r = Bolt("", "check", Write("m.bb", "Print 1\nRuntimeStats\nx=CallDLL(\"a\",\"b\")"));   // neither is implemented
        Assert.Equal(0, r.Exit);
        Assert.Equal("ok\nmissing: CallDLL\nmissing: RuntimeStats\n", r.Out);
    }

    [Fact]
    public void The_debugger_reads_its_commands_from_standard_input()
    {
        var r = Bolt("p a\nc\n", "run", Write("stop.bb", "a = 6\nStop\nPrint a * 7"), "--no-wait");
        Assert.Equal(0, r.Exit);
        Assert.Contains("stop.bb(2)\n  Stop\n> a% = 6\n> ", r.Out);
        Assert.EndsWith("42\n", r.Out);
    }

    [Fact]
    public void Bad_usage_is_exit_code_64()
    {
        var r = Bolt("", "run", "--bogus");
        Assert.Equal(64, r.Exit);
        Assert.Contains("Usage:", r.Err);
    }

    // ----- unattended runs: --frames, --fixed-time, --shot, --input, --headless, --timeout -----

    [Fact]
    public void Fixed_time_gives_a_virtual_clock_of_ticks_and_frames_ends_the_run_with_exit_0()
    {
        var program = Write("clock.bb", "Graphics 160,120,0,2\nt0 = MilliSecs()\nRepeat\n Print MilliSecs() - t0\n Flip\nForever");
        var r = Bolt("", "run", program, "--fixed-time", "--frames", "4", "--headless", "--mute");
        Assert.Equal(0, r.Exit);
        Assert.Equal("0\n16\n33\n50\n", r.Out);
        Assert.Contains("ended after frame 4 (--frames 4)", r.Err);
        Assert.Equal(r.Out, Bolt("", "run", program, "--fixed-time", "--frames", "4", "--headless", "--mute").Out);
    }

    [Fact]
    public void Fixed_time_advances_delay_and_timers_without_waiting_and_ends_busy_waits()
    {
        var program = Write("timers.bb", """
            Graphics 160,120,0,2
            t0 = MilliSecs()
            Delay 1000
            Print MilliSecs() - t0
            timer = CreateTimer(10)
            For i = 1 To 5 : WaitTimer timer : Next
            Print MilliSecs() - t0
            t1 = MilliSecs()
            Repeat : Until MilliSecs() > t1 + 5
            Print "busy wait over"
            """);
        var watch = Stopwatch.StartNew();
        var r = Bolt("", "run", program, "--fixed-time", "--headless", "--mute");
        Assert.Equal(0, r.Exit);
        Assert.Equal("1000\n1500\nbusy wait over\n", r.Out);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"took {watch.Elapsed}");
    }

    [Fact]
    public void Shots_are_saved_as_png_of_the_frames_asked_for()
    {
        var program = Write("shots.bb", """
            Graphics 160,120,0,2
            SetBuffer BackBuffer()
            For f = 1 To 3
              ClsColor f * 80, 0, 0 : Cls
              Flip
            Next
            """);
        var r = Bolt("", "run", program, "--shot", "2,3", "--shot-dir", "pics", "--headless", "--mute");
        Assert.Equal(0, r.Exit);
        foreach (var (frame, red) in new[] { (2, 160), (3, 240) })
        {
            var path = Path.Combine(dir, "pics", $"frame-00000{frame}.png");
            Assert.Contains($"frame {frame}: shot saved to ", r.Err);
            Assert.Contains(Path.Combine("pics", $"frame-00000{frame}.png"), r.Err);
            var pixels = Texture.LoadPixels(path, out var width, out var height);
            Assert.Equal((160, 120), (width, height));
            Assert.Equal(new Color((byte)red, 0, 0), pixels[60 * 160 + 80]);
        }
        Assert.False(File.Exists(Path.Combine(dir, "pics", "frame-000001.png")));
    }

    [Fact]
    public void Shot_never_shows_the_tweaks_overlay()
    {
        var program = Write("overlay.bb", """
            Graphics 320,240,0,2
            SetBuffer BackBuffer()
            ClsColor 0, 0, 200
            For f = 1 To 12
              jump# = Tweak("player/jump", 12, 4, 20)
              Cls
              Flip
            Next
            """);
        Write("in.txt", "5 key f1 press\n");
        var r = Bolt("", "run", program, "--input", "in.txt", "--shot", "10", "--shot-dir", "pics", "--fixed-time", "--headless", "--mute");
        Assert.Equal(0, r.Exit);
        var pixels = Texture.LoadPixels(Path.Combine(dir, "pics", "frame-000010.png"), out var width, out _);
        foreach (var x in new[] { 200, 260, 310 })
            Assert.Equal(new Color(0, 0, 200), pixels[100 * width + x]);
    }

    [Fact]
    public void Scripted_input_presses_keys_and_clicks_the_mouse_by_frame()
    {
        var program = Write("input.bb", """
            Graphics 320,240,0,2
            Repeat
              f = f + 1
              If KeyDown(205) Then x = x + 1
              If MouseHit(1) Then Print "click " + MouseX() + "," + MouseY() + " frame " + f
              Flip
            Until KeyHit(1)
            Print "x " + x + " esc frame " + f
            """);
        Write("in.txt", "10 key right down\n20 key right up\n30 mouse 100,50 click\n+5 key esc press\n");
        var r = Bolt("", "run", program, "--input", "in.txt", "--fixed-time", "--headless", "--mute");
        Assert.Equal(0, r.Exit);
        Assert.Equal("click 100,50 frame 31\nx 10 esc frame 35\n", r.Out);
    }

    [Fact]
    public void Scripted_input_answers_waitkey_and_input_at_once()
    {
        var program = Write("prompts.bb", "Graphics 320,240,0,2\nk = WaitKey()\nPrint \"key \" + k\nn$ = Input(\"name? \")\nPrint \"hi \" + n$");
        Write("in.txt", "100 key a press\n200 type Ada\n200 key enter press\n");
        var r = Bolt("", "run", program, "--input", "in.txt", "--headless", "--mute", "--timeout", "30");
        Assert.Equal(0, r.Exit);
        Assert.Equal("key 97\nname? Ada\nhi Ada\n", r.Out);
    }

    [Fact]
    public void A_bad_input_script_is_a_usage_error_naming_its_line()
    {
        Write("bad.txt", "10 key space press\n20 hop\n");
        var r = Bolt("", "run", Write("p.bb", "Print 1"), "--input", "bad.txt");
        Assert.Equal(64, r.Exit);
        Assert.Contains("bad.txt(2): unknown event 'hop'", r.Err);
    }

    [Fact]
    public void Timeout_ends_a_program_that_never_ends_with_exit_124_and_says_where_it_was()
    {
        var program = Write("hang.bb", "Graphics 160,120,0,2\nSpin()\nFunction Spin()\n Repeat\n  i = i + 1\n Forever\nEnd Function");
        // 3 s, not 1: on a busy machine (a full test run) starting the window and compiling can take a second, and a
        // timeout before the program reaches its loop (or its WaitKey) names no line of it.
        var r = Bolt("", "run", program, "--timeout", "3", "--headless", "--mute");
        Assert.Equal(124, r.Exit);
        Assert.Matches(@"timed out after 3 s \(--timeout\) at .*hang\.bb\([4-6]\)", r.Err);
        Assert.Contains("  at spin (", r.Err);
        var waiting = Bolt("", "run", Write("wait.bb", "Graphics 160,120,0,2\nWaitKey"), "--timeout", "3", "--headless", "--mute");
        Assert.Equal(124, waiting.Exit);
        Assert.Contains("waits for input (WaitKey); give it some with --input", waiting.Err);
    }

    [Fact]
    public void A_new_game_plays_itself_to_the_end_and_its_menus_answer_scripted_keys()
    {
        var made = Bolt("", "new", "game", "hop");
        Assert.Equal(0, made.Exit);
        var game = Path.Combine(dir, "hop");

        var auto = Bolt("", "run", Path.Combine(game, "main.bb"), "--headless", "--mute", "--fixed-time", "--frames", "3000",
            "--timeout", "60", "--", "autotest");
        Assert.True(auto.Exit == 0, $"exit {auto.Exit}\n{auto.Out}\n{auto.Err}");
        Assert.Contains("autotest: playing\n", auto.Out);
        Assert.Matches(@"won at frame \d+\n", auto.Out);
        Assert.DoesNotContain("ended after frame", auto.Err);
        Assert.False(File.Exists(Path.Combine(game, ".prefs")), "the autotest wrote .prefs");

        // tests/menu.txt: into Settings, Difficulty one step (saved as a preference), back, Play, pause, resume, pause, menu.
        var menus = Bolt("", "run", Path.Combine(game, "main.bb"), "--headless", "--mute", "--fixed-time", "--frames", "300",
            "--shot", "210", "--input", Path.Combine(game, "tests", "menu.txt"), "--timeout", "60");
        Assert.True(menus.Exit == 0, $"exit {menus.Exit}\n{menus.Out}\n{menus.Err}");
        Assert.Contains("difficulty = 3", File.ReadAllText(Path.Combine(game, ".prefs")));
        Assert.Contains("ended after frame 300", menus.Err);
        Assert.True(File.Exists(Path.Combine(game, "frame-000210.png")));
    }

    /// <summary>tools/AgentEval/check.py on a game made by bolt new game, with a task written here: everything passes, and a
    /// line the game never prints fails. Skipped without python3.</summary>
    [Fact]
    public void The_agent_eval_checker_scores_a_new_game()
    {
        var python = FindOnPath(OperatingSystem.IsWindows() ? "python.exe" : "python3");
        if (python is null) return;
        var repo = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ToolPath())!, "..", "..", "..", "..", ".."));
        var checker = Path.Combine(repo, "tools", "AgentEval", "check.py");
        Assert.True(File.Exists(checker), checker);
        Assert.Equal(0, Bolt("", "new", "game", "g").Exit);

        var task = Path.Combine(dir, "task");
        Directory.CreateDirectory(task);
        string Check(string expect)
        {
            File.WriteAllText(Path.Combine(task, "task.json"), $$"""
                { "title": "template", "autotest": { "frames": 3000, "expect": [{{expect}}] },
                  "quit": { "frames": 600, "input": "60 key esc press\n90 key esc press\n" }, "commands": ["KeyDown"] }
                """);
            var start = new ProcessStartInfo(python) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            foreach (var a in new[] { checker, task, Path.Combine(dir, "g"), "--bolt", BoltCommand() }) start.ArgumentList.Add(a);
            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(240_000)) { process.Kill(entireProcessTree: true); Assert.Fail("check.py did not end"); }
            return $"exit {process.ExitCode}\n{output.Result}{error.Result}".Replace("\r\n", "\n");
        }

        var pass = Check("\"won at frame \\\\d+\"");
        Assert.True(pass.StartsWith("exit 0\n", StringComparison.Ordinal), pass);
        Assert.Contains("template: 7/7 checks pass", pass);

        var fail = Check("\"RESULT: pass\"");
        Assert.True(fail.StartsWith("exit 1\n", StringComparison.Ordinal), fail);
        Assert.Contains("FAIL autotest prints /RESULT: pass/", fail);
    }

    /// <summary>The built tool as one command for scripts: its apphost beside Bolt.Cli.dll.</summary>
    static string BoltCommand()
    {
        var apphost = Path.ChangeExtension(ToolPath(), OperatingSystem.IsWindows() ? ".exe" : null);
        Assert.True(File.Exists(apphost), apphost);
        return apphost;
    }

    static string? FindOnPath(string name) =>
        (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(d => Path.Combine(d, name)).FirstOrDefault(File.Exists);
}
