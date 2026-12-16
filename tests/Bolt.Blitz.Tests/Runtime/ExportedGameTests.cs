using Bolt.Export;
using Bolt.Export.Testing;

namespace Bolt.Blitz.Tests.Runtime;

/// <summary>How an exported game starts (<see cref="ExportedGame"/>): printed programs, compiled with Roslyn, run through
/// <see cref="ExportedGame.Run(PrintedProgram, ExportedGameSettings, string[])"/>'s own path on a <see cref="TestHost"/>,
/// with the process's folders, environment and streams given by the test.</summary>
[Collection(Conformance.BlitzProgramsCollection.Name)] // a run takes the process-wide slot
public class ExportedGameTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("bolt exported ").FullName;
    readonly Dictionary<string, string> environment = new();
    readonly StringWriter output = new() { NewLine = "\n" }, errors = new() { NewLine = "\n" };
    TestHost host = new();
    BlitzRunOptions? seen;

    public void Dispose() => Directory.Delete(root, recursive: true);

    static readonly ExportedGameSettings Game = new() { Id = "cargo-hill-7f3a", Name = "Cargo Hill", Version = "1.2" };

    static PrintedProgram Print(string source, bool debug = false) =>
        RoslynBackend.Load(ProgramPrinter.Print(ProgramCompiler.Trees(BlitzProgram.Bind(ProgramLoader.LoadFromText("main.bb", source),
            new BlitzRunOptions { Debug = debug })), name => name));

    ExportedGameLaunch Launch(string? baseDirectory = null, GamePlatform platform = GamePlatform.Linux) => new()
    {
        BaseDirectory = baseDirectory ?? Path.Combine(root, "Cargo Hill"),
        Platform = platform,
        Environment = name => environment.GetValueOrDefault(name),
        Home = Path.Combine(root, "home"),
        Out = output,
        Error = errors,
        HostFactory = options => { seen = options; return host; },
        Now = () => new DateTime(2026, 12, 14, 9, 30, 0),
    };

    int Run(string source, string[]? args = null, ExportedGameSettings? settings = null, ExportedGameLaunch? launch = null) =>
        ExportedGame.Run(Print(source), settings ?? Game, args ?? [], launch ?? Launch());

    // ----- the command line -----

    [Fact] public void The_words_after_the_name_are_the_command_line()
    {
        Assert.Equal(0, Run("Print \"[\" + CommandLine() + \"]\"", ["autotest", "level", "3"]));
        Assert.Equal("[autotest level 3]\n", host.Output.ToString());
        Assert.Equal("autotest level 3", seen!.CommandLine);
    }

    [Fact] public void No_words_give_an_empty_command_line()
    {
        Assert.Equal(0, Run("Print \"[\" + CommandLine() + \"]\""));
        Assert.Equal("[]\n", host.Output.ToString());
    }

    // ----- the game folder -----

    [Theory]
    [InlineData("MacOS", "Cargo Hill.app/Contents/MacOS", "Cargo Hill.app/Contents/Resources/game")]
    [InlineData("MacOS", "Cargo Hill.app/Contents/MacOS/", "Cargo Hill.app/Contents/Resources/game")]
    [InlineData("MacOS", "Cargo Hill", "Cargo Hill/game")]           // a Mac program outside an app
    [InlineData("Windows", "Cargo Hill", "Cargo Hill/game")]
    [InlineData("Linux", "Cargo Hill", "Cargo Hill/game")]
    [InlineData("Linux", "x/Contents/MacOS", "x/Contents/MacOS/game")] // only a Mac has app bundles
    public void The_game_folder_is_where_the_export_packs_it(string platform, string program, string game)
    {
        Assert.Equal(Path.GetFullPath(Path.Combine(root, game)), ExportedGame.GameFolder(Path.Combine(root, program), Enum.Parse<GamePlatform>(platform)));
    }

    [Fact] public void The_game_folder_is_the_programs_folder()
    {
        var macOS = Path.Combine(root, "Cargo Hill.app", "Contents", "MacOS") + Path.DirectorySeparatorChar;
        var game = Path.Combine(root, "Cargo Hill.app", "Contents", "Resources", "game");
        Directory.CreateDirectory(game);
        File.WriteAllText(Path.Combine(game, "level1.txt"), "hill");
        Assert.Equal(0, Run("f = ReadFile(\"level1.txt\")\nPrint ReadLine(f)\nPrint CurrentDir()", launch: Launch(macOS, GamePlatform.MacOS)));
        Assert.Equal("hill\n" + game + Path.DirectorySeparatorChar + "\n", host.Output.ToString());
        Assert.Equal(game, seen!.WorkingDirectory);
    }

    // ----- the save folder -----

    [Fact] public void The_save_folder_follows_each_system()
    {
        var home = Path.Combine(root, "home");
        string? Env(string name) => environment.GetValueOrDefault(name);
        Assert.Equal(Path.Combine(home, "Library", "Application Support", "g-1"), ExportedGame.SaveFolder("g-1", GamePlatform.MacOS, Env, home));
        Assert.Equal(Path.Combine(home, "AppData", "Roaming", "g-1"), ExportedGame.SaveFolder("g-1", GamePlatform.Windows, Env, home));
        Assert.Equal(Path.Combine(home, ".local", "share", "g-1"), ExportedGame.SaveFolder("g-1", GamePlatform.Linux, Env, home));

        environment["APPDATA"] = Path.Combine(root, "roaming");
        environment["XDG_DATA_HOME"] = Path.Combine(root, "data");
        Assert.Equal(Path.Combine(root, "roaming", "g-1"), ExportedGame.SaveFolder("g-1", GamePlatform.Windows, Env, home));
        Assert.Equal(Path.Combine(root, "data", "g-1"), ExportedGame.SaveFolder("g-1", GamePlatform.Linux, Env, home));
        Assert.Equal(Path.Combine(home, "Library", "Application Support", "g-1"), ExportedGame.SaveFolder("g-1", GamePlatform.MacOS, Env, home));

        environment["XDG_DATA_HOME"] = "relative/data";   // the XDG rule: a relative path is ignored
        Assert.Equal(Path.Combine(home, ".local", "share", "g-1"), ExportedGame.SaveFolder("g-1", GamePlatform.Linux, Env, home));
    }

    [Theory, InlineData("MacOS"), InlineData("Windows"), InlineData("Linux")]
    public void BOLT_SAVES_names_the_save_folder(string platform)
    {
        environment["BOLT_SAVES"] = Path.Combine(root, "saves");
        Assert.Equal(Path.Combine(root, "saves"), ExportedGame.SaveFolder("g-1", Enum.Parse<GamePlatform>(platform), n => environment.GetValueOrDefault(n), root));
    }

    [Fact] public void The_run_gets_the_save_folder_of_the_games_id()
    {
        Assert.Equal(0, Run("Print 1", launch: Launch(platform: GamePlatform.MacOS)));
        Assert.Equal(Path.Combine(root, "home", "Library", "Application Support", "cargo-hill-7f3a"), seen!.SaveFolder);
        Assert.False(Directory.Exists(seen.SaveFolder), "a run without an error makes no save folder of its own");
        environment["BOLT_SAVES"] = Path.Combine(root, "saves");
        host = new TestHost();
        Assert.Equal(0, Run("Print 1"));
        Assert.Equal(Path.Combine(root, "saves"), seen!.SaveFolder);
    }

    // ----- options and the environment -----

    [Fact] public void The_settings_become_the_runs_options()
    {
        Assert.Equal(0, Run("Print 1"));
        Assert.False(seen!.Debug);
        Assert.Null(seen.Debugger);
        Assert.True(seen.Compatibility3D);
        Assert.False(seen.PixelLighting);
        Assert.Equal(FullscreenChoice.Program, seen.Fullscreen);
        Assert.Equal(60, seen.RefreshRate);
        Assert.False(seen.Mute);

        Assert.Equal(0, Run("Print 1", settings: new() { Id = "x", Name = "X", Version = "1", Compat3D = false, PixelLighting = true, Fullscreen = "always", Refresh = 0 }));
        Assert.False(seen!.Compatibility3D);
        Assert.True(seen.PixelLighting);
        Assert.Equal(FullscreenChoice.Always, seen.Fullscreen);
        Assert.Equal(0, seen.RefreshRate);

        Assert.Equal(0, Run("Print 1", settings: new() { Id = "x", Name = "X", Version = "1", Fullscreen = "never" }));
        Assert.Equal(FullscreenChoice.Never, seen!.Fullscreen);
    }

    [Fact] public void BOLT_MUTE_mutes_and_BOLT_WINDOWED_keeps_a_window()
    {
        environment["BOLT_MUTE"] = "1";
        environment["BOLT_WINDOWED"] = "1";
        Assert.Equal(0, Run("Print 1", settings: new() { Id = "x", Name = "X", Version = "1", Fullscreen = "always" }));
        Assert.True(seen!.Mute);
        Assert.Equal(FullscreenChoice.Never, seen.Fullscreen);

        environment["BOLT_MUTE"] = "0";
        environment["BOLT_WINDOWED"] = "yes";   // only 1 counts
        Assert.Equal(0, Run("Print 1", settings: new() { Id = "x", Name = "X", Version = "1", Fullscreen = "always" }));
        Assert.False(seen!.Mute);
        Assert.Equal(FullscreenChoice.Always, seen.Fullscreen);
    }

    [Fact] public void Stop_does_nothing()
    {
        Assert.Equal(0, ExportedGame.Run(Print("Print 1\nStop\nPrint 2", debug: true), Game, [], Launch()));
        Assert.Equal("1\n2\n", host.Output.ToString());
    }

    // ----- exit codes and errors -----

    [Fact] public void End_and_the_end_of_the_program_give_0()
    {
        Assert.Equal(0, Run("Print 1\nEnd\nPrint 2"));
        Assert.Equal("1\n", host.Output.ToString());
        Assert.True(host.EndedByEnd);
        host = new TestHost();
        Assert.Equal(0, Run("Print 1"));
        Assert.False(host.EndedByEnd);
        Assert.Equal("", errors.ToString());
    }

    [Fact] public void ExitCode_is_the_exit_code_of_the_game()
    {
        Assert.Equal(3, Run("Print \"lost\"\nExitCode 3\nEnd"));
        Assert.Equal("lost\n", host.Output.ToString());
        host = new TestHost();
        Assert.Equal(7, Run("ExitCode 9\nExitCode 7"));          // the last call counts, and the end of the program keeps it
        host = new TestHost();
        Assert.Equal(0, Run("Print 1"));                           // each run asks for its own
        host = new TestHost();
        environment["BOLT_SAVES"] = Path.Combine(root, "saves");
        Assert.Equal(2, Run("ExitCode 3\nx = 0\nPrint 10 / x"));  // a runtime error still gives 2
    }

    [Fact] public void A_runtime_error_gives_2_and_last_error_txt()
    {
        environment["BOLT_SAVES"] = Path.Combine(root, "saves");
        Assert.Equal(2, Run("Print \"go\"\nx = 0\nPrint 10 / x"));
        Assert.Equal("go\n", host.Output.ToString());
        Assert.Equal("main.bb(3): Integer divide by zero\n", errors.ToString());
        Assert.Equal("The game stopped\n\nInteger divide by zero\nmain.bb, line 3\n\nCargo Hill 1.2, 2026-12-14 09:30:00\n",
            File.ReadAllText(Path.Combine(root, "saves", "last-error.txt")));
    }

    [Fact] public void A_runtime_error_in_a_RuntimeError_call_is_the_programs_message()
    {
        environment["BOLT_SAVES"] = Path.Combine(root, "saves");
        Assert.Equal(2, Run("Function f()\nRuntimeError \"No level 9\"\nEnd Function\nf()"));
        Assert.StartsWith("The game stopped\n\nNo level 9\nmain.bb, line 2\n", File.ReadAllText(Path.Combine(root, "saves", "last-error.txt")));
    }

    [Fact] public void A_fault_of_Bolt_gives_70_and_says_so_in_last_error_txt()
    {
        environment["BOLT_SAVES"] = Path.Combine(root, "saves");
        var launch = Launch();
        launch = new ExportedGameLaunch
        {
            BaseDirectory = launch.BaseDirectory, Platform = launch.Platform, Environment = launch.Environment, Home = launch.Home,
            Out = output, Error = errors, HostFactory = _ => throw new InvalidOperationException("broken driver"),
        };
        Assert.Equal(70, Run("Print 1", launch: launch));
        Assert.Equal("Bolt: internal error: InvalidOperationException: broken driver\n", errors.ToString());
        Assert.StartsWith("Bolt failed\nSystem.InvalidOperationException: broken driver", File.ReadAllText(Path.Combine(root, "saves", "last-error.txt")));
    }

    /// <summary>What GLFW says on Linux with no display server (found on Fedora with DISPLAY, WAYLAND_DISPLAY and
    /// XDG_RUNTIME_DIR unset), and on X11 without DISPLAY.</summary>
    [Theory]
    [InlineData("GLFW Init failed, 65550: Failed to detect any supported platform")]
    [InlineData("X11: The DISPLAY environment variable is missing")]
    public void No_display_gives_69_and_says_so_as_bolt_run_does(string glfwMessage)
    {
        environment["BOLT_SAVES"] = Path.Combine(root, "saves");
        var launch = Launch();
        launch = new ExportedGameLaunch
        {
            BaseDirectory = launch.BaseDirectory, Platform = launch.Platform, Environment = launch.Environment, Home = launch.Home,
            Out = output, Error = errors, HostFactory = _ => throw new InvalidOperationException(glfwMessage),
        };
        Assert.Equal(69, Run("Print 1", launch: launch));
        var lines = errors.ToString().Split('\n');
        Assert.StartsWith("Bolt: no display to open a window on. ", lines[0]);
        Assert.Contains("desktop", lines[0]);
        Assert.Equal("  (" + glfwMessage + ")", lines[1]);
        Assert.DoesNotContain("internal error", errors.ToString());
        Assert.False(File.Exists(Path.Combine(root, "saves", "last-error.txt")), "no display is not a fault of the game");
    }

    [Theory]
    [InlineData("", "program", 60)]
    [InlineData("a b", "program", 60)]
    [InlineData("é", "program", 60)]
    [InlineData("ok", "sometimes", 60)]
    [InlineData("ok", "Always", 60)]
    [InlineData("ok", "program", -1)]
    [InlineData("ok", "program", 1001)]
    public void Wrong_settings_are_a_fault_of_the_export(string id, string fullscreen, int refresh)
    {
        Assert.Equal(70, Run("Print 1", settings: new() { Id = id, Name = "X", Version = "1", Fullscreen = fullscreen, Refresh = refresh }));
        Assert.Contains("ArgumentException", errors.ToString());
        Assert.Equal("", host.Output.ToString());
    }

    [Fact] public void A_save_folder_that_cannot_be_made_does_not_hide_the_error()
    {
        File.WriteAllText(Path.Combine(root, "file"), "");
        environment["BOLT_SAVES"] = Path.Combine(root, "file", "saves");
        Assert.Equal(2, Run("RuntimeError \"x\""));
        Assert.Equal("main.bb(1): x\n", errors.ToString());
    }

    [Fact] public void The_quiet_writer_stops_at_a_broken_stream()
    {
        var broken = new BrokenWriter();
        var quiet = new QuietWriter(broken);
        quiet.Write("a");
        quiet.WriteLine("b");
        quiet.Flush();
        Assert.Equal(1, broken.Writes);
    }

    sealed class BrokenWriter : TextWriter
    {
        public int Writes;
        public override System.Text.Encoding Encoding => System.Text.Encoding.UTF8;
        public override void Write(char value) { Writes++; throw new IOException("Broken pipe"); }
        public override void Write(string? value) { Writes++; throw new IOException("Broken pipe"); }
    }
}
