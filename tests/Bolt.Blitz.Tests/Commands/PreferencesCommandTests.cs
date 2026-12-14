using Bolt.Blitz.Tests.Conformance;

namespace Bolt.Blitz.Tests.Commands;

/// <summary>SetPref, Pref$, PrefInt, PrefFloat, PrefExists, DeletePref and ClearPrefs: Bolt's own commands for a game's
/// saved settings, kept in the file <c>.prefs</c>. Each test runs in a new start folder. Run on Bolt only: real Blitz3D
/// has none of these commands.</summary>
[Collection(BlitzProgramsCollection.Name)]
public sealed class PreferencesCommandTests : IDisposable
{
    readonly string top = Path.Combine(Path.GetTempPath(), "bolt-prefs-" + Guid.NewGuid().ToString("N"));
    readonly string start;

    public PreferencesCommandTests()
    {
        start = Path.Combine(top, "start");
        Directory.CreateDirectory(start);
    }

    public void Dispose()
    {
        var game = Path.Combine(top, "game");
        if (Directory.Exists(game))
            ReadOnly(game, false);
        Directory.Delete(top, true);
    }

    string PrefsFile => Path.Combine(start, ".prefs");

    [Fact] public void A_value_set_in_one_run_is_read_in_the_next()
    {
        Output("SetPref \"name\", \"Ann\" : SetPref \"volume\", 0.6");
        Assert.Equal("Ann 0.6\n", Output("Print Pref(\"name\") + \" \" + PrefFloat(\"volume\")"));
    }

    [Fact] public void Missing_keys_give_the_defaults() =>
        Assert.Equal("|d|0|5|1.5\n",
            Output("Print Pref(\"x\") + \"|\" + Pref(\"x\", \"d\") + \"|\" + PrefInt(\"x\") + \"|\" + PrefInt(\"x\", 5) + \"|\" + PrefFloat(\"x\", 1.5)"));

    [Fact] public void Numbers_convert_as_Int_and_Float_do()
    {
        Assert.Equal("3\n", Output("SetPref \"n\", \"3.7\" : Print PrefInt(\"n\")"));
        Assert.Equal("0\n", Output("SetPref \"m\", \"abc\" : Print PrefInt(\"m\", 9)"));   // Int("abc") is 0: the key exists
    }

    [Fact] public void PrefExists_DeletePref_and_ClearPrefs()
    {
        Assert.Equal("1\n0\n", Output("SetPref \"a\", \"1\" : Print PrefExists(\"a\") : DeletePref \"a\" : Print PrefExists(\"a\")"));
        Output("SetPref \"b\", \"2\" : ClearPrefs");
        Assert.False(File.Exists(PrefsFile));
    }

    [Fact] public void A_bad_key_stops_the_program()
    {
        var error = Assert.Throws<BlitzRuntimeException>(() => Load("SetPref \"a=b\", \"1\"", new TestHost(), Options()).Run());
        Assert.Contains("cannot be empty or contain", error.Message);
    }

    [Fact] public void The_file_is_written_at_the_end_of_the_run()
    {
        Output("SetPref \"a\", \"1\"");
        Assert.Equal("a = 1\n", File.ReadAllText(PrefsFile));
    }

    [Fact] public void SaveIfChanged_writes_only_after_a_change()
    {
        using var rt = new BlitzRuntime(new TestHost(), Options());
        var state = rt.State<PreferencesState>();
        state.Of(rt).Set("v", "1");
        state.SaveIfChanged(rt);
        Assert.Equal("v = 1\n", File.ReadAllText(PrefsFile));
        File.Delete(PrefsFile);
        state.SaveIfChanged(rt);
        Assert.False(File.Exists(PrefsFile));
        state.Of(rt).Set("v", "2");
        state.SaveIfChanged(rt);
        Assert.Equal("v = 2\n", File.ReadAllText(PrefsFile));
    }

    [Fact] public void ChangeDir_does_not_move_the_file()
    {
        Directory.CreateDirectory(Path.Combine(start, "D"));
        Output("ChangeDir \"D\" : SetPref \"a\", \"1\"");
        Assert.True(File.Exists(PrefsFile));
        Assert.False(File.Exists(Path.Combine(start, "D", ".prefs")));
    }

    [Fact] public void An_exported_game_saves_in_its_save_folder()
    {
        var (game, saves) = ExportedGame();
        Output("SetPref \"a\", \"1\"", Exported(game, saves));
        Assert.True(File.Exists(Path.Combine(saves, ".prefs")));
        Assert.False(File.Exists(Path.Combine(game, ".prefs")));
    }

    [Fact] public void An_exported_game_reads_what_it_saved()
    {
        var (game, saves) = ExportedGame();
        Output("SetPref \"a\", \"1\"", Exported(game, saves));
        Assert.Equal("1\n", Output("Print Pref(\"a\")", Exported(game, saves)));
    }

    [Fact] public void A_save_that_fails_logs_once_and_keeps_running()
    {
        Directory.CreateDirectory(PrefsFile);                          // a folder where the file should be: every save fails
        var host = new TestHost();
        Load("SetPref \"a\", \"1\" : Print Pref(\"a\")", host, Options()).Run();
        Assert.Equal("1\n", host.Output.ToString());
        Assert.Single(host.DebugLines);
        Assert.StartsWith("Preferences could not be saved to", host.DebugLines[0]);
    }

    [Fact] public void After_a_failed_save_Flip_waits_for_the_next_change()
    {
        Directory.CreateDirectory(PrefsFile);                          // a folder where the file should be: saves fail
        var host = new TestHost();
        using var rt = new BlitzRuntime(host, Options());
        var state = rt.State<PreferencesState>();
        PreferencesCommands.SetPref(rt, "a", "1");
        state.SaveIfChanged(rt);
        state.SaveIfChanged(rt);
        state.SaveIfChanged(rt);
        Assert.Equal(1, state.SaveAttempts);
        Assert.Single(host.DebugLines);

        PreferencesCommands.SetPref(rt, "a", "1");                     // the value it has: not a change
        state.SaveIfChanged(rt);
        Assert.Equal(1, state.SaveAttempts);

        PreferencesCommands.SetPref(rt, "b", "2");
        state.SaveIfChanged(rt);
        Assert.Equal(2, state.SaveAttempts);
        Assert.Single(host.DebugLines);                                // still one line for the run

        Directory.Delete(PrefsFile);
        state.SaveIfChanged(rt);                                       // nothing changed since the failure
        Assert.Equal(2, state.SaveAttempts);
        Assert.False(File.Exists(PrefsFile));

        PreferencesCommands.DeletePref(rt, "a");
        state.SaveIfChanged(rt);
        Assert.Equal(3, state.SaveAttempts);
        Assert.Equal("b = 2\n", File.ReadAllText(PrefsFile));
    }

    [Fact] public void The_end_of_the_run_tries_again_after_a_failed_save()
    {
        Directory.CreateDirectory(PrefsFile);
        var rt = new BlitzRuntime(new TestHost(), Options());
        var state = rt.State<PreferencesState>();
        PreferencesCommands.SetPref(rt, "a", "1");
        state.SaveIfChanged(rt);
        Directory.Delete(PrefsFile);
        rt.Dispose();
        Assert.Equal("a = 1\n", File.ReadAllText(PrefsFile));
    }

    [Fact] public void A_program_without_preferences_writes_nothing()
    {
        Assert.Equal("1\n", Output("Print 1"));
        Assert.False(File.Exists(PrefsFile));
    }

    BlitzRunOptions Options() => new() { WorkingDirectory = start };

    static BlitzRunOptions Exported(string game, string saves) => new() { WorkingDirectory = game, SaveFolder = saves };

    /// <summary>A read-only game folder, as an installed app's is, and a save folder that does not exist yet.</summary>
    (string Game, string Saves) ExportedGame()
    {
        var game = Path.Combine(top, "game");
        var saves = Path.Combine(top, "saves");
        Directory.CreateDirectory(game);
        File.WriteAllText(Path.Combine(game, "data.txt"), "packed");
        ReadOnly(game, true);
        return (game, saves);
    }

    /// <summary>Makes the folder and its files read-only (or writable again), as <see cref="SaveFolderTests"/> does.</summary>
    static void ReadOnly(string folder, bool on)
    {
        if (OperatingSystem.IsWindows())
        {
            foreach (var file in Directory.EnumerateFiles(folder))
                File.SetAttributes(file, on ? FileAttributes.ReadOnly : FileAttributes.Normal);
            return;
        }
        var mode = UnixFileMode.UserRead | UnixFileMode.GroupRead | UnixFileMode.OtherRead
            | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
        if (!on)
            mode |= UnixFileMode.UserWrite;
        File.SetUnixFileMode(folder, mode);
    }

    string Output(string source) => Output(source, Options());

    static string Output(string source, BlitzRunOptions options)
    {
        var host = new TestHost();
        Load(source, host, options).Run();
        return host.Output.ToString();
    }

    static BlitzProgram Load(string source, TestHost host, BlitzRunOptions options)
    {
        options.Host = host;
        return BlitzProgram.LoadFromText(BlitzRun.File, source, options);
    }
}
