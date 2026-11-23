namespace Bolt.Blitz.Tests.Commands;

// Timer tick rules are derived from gxtimer.cpp (a periodic timer of 1000/hertz ms counts ticks; wait blocks until a tick
// is pending and returns the ticks since the last wait) and tested on the fake clock. RuntimeError, GetEnv/SetEnv and
// CommandLine follow bbruntime.cpp; values that depend on this machine are not asserted.
public class SystemCommandsTests
{
    static (BlitzRuntime Runtime, TestHost Host) Make(string commandLine = "")
    {
        var host = new TestHost();
        return (new BlitzRuntime(host, new BlitzRunOptions { CommandLine = commandLine }), host);
    }

    [Fact] public void MilliSecs_follows_the_clock_and_Delay_advances_it()
    {
        var (rt, host) = Make();
        host.Clock = 1234;
        Assert.Equal(1234, SystemCommands.MilliSecs(rt));
        SystemCommands.Delay(rt, 50);
        Assert.Equal(1284, SystemCommands.MilliSecs(rt));
    }

    [Fact] public void A_10Hz_timer_ticks_every_100_ms()
    {
        var (rt, host) = Make();
        host.Clock = 500;
        var timer = SystemCommands.CreateTimer(rt, 10);
        Assert.Equal(1, timer);
        Assert.Equal(1, SystemCommands.WaitTimer(rt, timer));
        Assert.Equal(600, host.Clock);
        SystemCommands.Delay(rt, 350);                       // ticks at 700, 800, 900 are pending
        Assert.Equal(3, SystemCommands.WaitTimer(rt, timer));
        Assert.Equal(950, host.Clock);                       // no waiting: ticks were already pending
        Assert.Equal(1, SystemCommands.WaitTimer(rt, timer));
        Assert.Equal(1000, host.Clock);
    }

    [Fact] public void Timers_are_independent()
    {
        var (rt, host) = Make();
        var a = SystemCommands.CreateTimer(rt, 10);
        var b = SystemCommands.CreateTimer(rt, 100);
        Assert.NotEqual(a, b);
        Assert.Equal(1, SystemCommands.WaitTimer(rt, b));
        Assert.Equal(10, host.Clock);
    }

    [Fact] public void Hertz_above_1000_ticks_every_millisecond()
    {
        var (rt, host) = Make();
        var t = SystemCommands.CreateTimer(rt, 5000);
        Assert.Equal(1, SystemCommands.WaitTimer(rt, t));
        Assert.Equal(1, host.Clock);
    }

    [Fact] public void Non_positive_hertz_is_an_error()
    {
        var (rt, _) = Make();
        Assert.Throws<BlitzRuntimeException>(() => SystemCommands.CreateTimer(rt, 0));
        Assert.Throws<BlitzRuntimeException>(() => SystemCommands.CreateTimer(rt, -1));
        Assert.Throws<BlitzRuntimeException>(() => SystemCommands.CreateTimer(rt, int.MinValue));
    }

    [Fact] public void A_freed_unknown_or_foreign_timer_handle_is_a_Blitz_error()
    {
        var (rt, _) = Make();
        var timer = SystemCommands.CreateTimer(rt, 10);
        var other = rt.Handles.Add("not a timer");
        SystemCommands.FreeTimer(rt, timer);
        SystemCommands.FreeTimer(rt, timer);                 // gxRuntime::freeTimer ignores unknown timers
        SystemCommands.FreeTimer(rt, other);                 // and a handle of another kind is left alone
        Assert.True(rt.Handles.TryGet<string>(other, out _));
        foreach (var bad in new[] { timer, other, 0, 777 })
            Assert.Equal("Memory access violation",
                Assert.Throws<BlitzRuntimeException>(() => SystemCommands.WaitTimer(rt, bad)).BlitzMessage);
    }

    [Fact] public void RuntimeError_throws_with_the_message()
    {
        var (rt, _) = Make();
        var ex = Assert.Throws<BlitzRuntimeException>(() => SystemCommands.RuntimeError(rt, "boom"));
        Assert.Equal("boom", ex.BlitzMessage);
    }

    [Fact] public void RuntimeError_cuts_the_message_at_255_characters()
    {
        var (rt, _) = Make();
        var ex = Assert.Throws<BlitzRuntimeException>(() => SystemCommands.RuntimeError(rt, new string('x', 300)));
        Assert.Equal(255, ex.BlitzMessage.Length);
    }

    [Fact] public void CommandLine_comes_from_the_options() =>
        Assert.Equal("-a b", SystemCommands.CommandLine(Make("-a b").Runtime));

    [Fact] public void AppTitle_is_stored_for_the_host_to_show()
    {
        var (rt, _) = Make();
        SystemCommands.AppTitle(rt, "Game", "Really quit?");
        Assert.Equal("Game", rt.State<AppState>().Title);
        Assert.Equal("Really quit?", rt.State<AppState>().ClosePrompt);
    }

    [Fact] public void SetEnv_and_GetEnv_round_trip_and_unset_is_empty()
    {
        var (rt, _) = Make();
        var name = "BOLT_B3_TEST_" + Guid.NewGuid().ToString("N");
        Assert.Equal("", SystemCommands.GetEnv(rt, name));
        SystemCommands.SetEnv(rt, name, "hello");
        Assert.Equal("hello", SystemCommands.GetEnv(rt, name));
        Assert.Equal("hello", SystemCommands.GetEnv(rt, name.ToLowerInvariant()));      // names are case-insensitive
        SystemCommands.SetEnv(rt, name, "");                 // putenv("name=") removes the variable
        Assert.Equal("", SystemCommands.GetEnv(rt, name));
        Assert.Equal("", SystemCommands.GetEnv(rt, ""));
    }

    [Fact] public void Environment_changes_stay_in_their_run_and_never_reach_the_process()
    {
        var (a, _) = Make();
        var (b, _) = Make();
        var name = "BOLT_B3_ISOLATED_" + Guid.NewGuid().ToString("N");
        SystemCommands.SetEnv(a, name, "mine");
        Assert.Equal("mine", SystemCommands.GetEnv(a, name));
        Assert.Equal("", SystemCommands.GetEnv(b, name));
        Assert.Null(Environment.GetEnvironmentVariable(name));
    }

    [Fact] public void A_run_can_hide_and_override_a_process_variable_without_changing_it()
    {
        var (a, _) = Make();
        var (b, _) = Make();
        var name = "BOLT_B3_PROCESS_" + Guid.NewGuid().ToString("N");
        Environment.SetEnvironmentVariable(name, "outer");
        try
        {
            Assert.Equal("outer", SystemCommands.GetEnv(a, name));
            SystemCommands.SetEnv(a, name, "inner");
            Assert.Equal("inner", SystemCommands.GetEnv(a, name));
            SystemCommands.SetEnv(a, name, "");
            Assert.Equal("", SystemCommands.GetEnv(a, name));
            Assert.Equal("outer", SystemCommands.GetEnv(b, name));
            Assert.Equal("outer", Environment.GetEnvironmentVariable(name));
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, null);
        }
    }

    [Fact] public void Hostile_environment_names_and_values_never_throw()
    {
        var (rt, _) = Make();
        var names = new[] { "\0abc", "a\0b", "a=b", "=", "=x", new string('n', 100000), " ", "\u00ff\u0100", "PATH\0", "a\nb" };
        var values = new[] { "", "v", "a\0b", new string('v', 100000), "\u00ff" };
        foreach (var name in names)
            foreach (var value in values)
            {
                SystemCommands.SetEnv(rt, name, value);
                Assert.NotNull(SystemCommands.GetEnv(rt, name));
            }
        SystemCommands.SetEnv(rt, "\0abc", "kept");
        Assert.Equal("kept", SystemCommands.GetEnv(rt, "\0abc"));
    }

    [Fact] public void SystemProperty_knows_cpu_and_directories_and_is_empty_otherwise()
    {
        var (rt, _) = Make();
        Assert.Equal("Intel", SystemCommands.SystemProperty(rt, "CPU"));
        Assert.EndsWith("\\", SystemCommands.SystemProperty(rt, "TempDir"));
        Assert.EndsWith("\\", SystemCommands.SystemProperty(rt, "appdir"));
        Assert.Equal("", SystemCommands.SystemProperty(rt, "nonsense"));
        Assert.Equal("", SystemCommands.SystemProperty(rt, "Direct3D7"));
    }

    [Fact] public void AppDir_is_the_working_directory_when_one_is_set_else_the_program_directory()
    {
        var dir = Path.Combine(Path.GetTempPath(), "bolt-appdir");
        var withDir = new BlitzRuntime(new TestHost(), new BlitzRunOptions { WorkingDirectory = dir });
        Assert.Equal(Path.GetFullPath(dir).Replace('/', '\\') + "\\", SystemCommands.SystemProperty(withDir, "AppDir"));
        var without = Make().Runtime;
        Assert.Equal(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory).Replace('/', '\\') + "\\", SystemCommands.SystemProperty(without, "appdir"));
    }

    [Fact] public void ExecFile_is_not_supported()
    {
        var ex = Assert.Throws<BlitzRuntimeException>(() => SystemCommands.ExecFile("notepad"));
        Assert.Equal("ExecFile is not supported", ex.BlitzMessage);
    }
}
