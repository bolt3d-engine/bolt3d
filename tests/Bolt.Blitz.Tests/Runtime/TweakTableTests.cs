namespace Bolt.Blitz.Tests.Runtime;

/// <summary>The store behind Tweak, TweakInt and TweakOn: where a value comes from (the code's default, tweaks.cfg, the
/// files of --tweaks, the --tweak options), how text becomes a value, the warnings, and how values are saved.</summary>
public sealed class TweakTableTests : IDisposable
{
    readonly string dir = Directory.CreateTempSubdirectory("bolt-tweaks-").FullName;
    readonly List<string> warnings = [];

    public void Dispose() => Directory.Delete(dir, true);

    TweakTable Begin(TweakTable? table = null)
    {
        table ??= new TweakTable();
        table.BeginRun(dir);
        return table;
    }

    float Get(TweakTable t, string name, float value = 7.5f, float low = 2, float high = 15, TweakKind kind = TweakKind.Float) =>
        t.Get(name, kind, value, low, high, warnings.Add);

    string Cfg(string text, string name = TweakTable.FileName)
    {
        var path = Path.Combine(dir, name);
        File.WriteAllText(path, text);
        return path;
    }

    // ----- where values come from -----

    [Fact] public void Without_any_source_the_code_s_default_is_used()
    {
        var t = Begin();
        Assert.Equal(7.5f, Get(t, "jump"));
        var e = Assert.Single(t.Entries);
        Assert.Equal(("jump", TweakKind.Float, 7.5f, 2f, 15f, 7.5f, TweakSource.Code), (e.Name, e.Kind, e.Default, e.Low, e.High, e.Value, e.Source));
        Assert.Empty(warnings);
    }

    [Fact] public void Tweaks_cfg_beside_the_program_comes_before_the_default()
    {
        Cfg("jump = 9\n# a comment line is skipped\nbroken line\n");
        var t = Begin();
        Assert.Equal(9f, Get(t, "jump"));
        Assert.Equal(TweakSource.File, t.Entries[0].Source);
    }

    [Fact] public void Files_given_with_tweaks_come_before_tweaks_cfg_and_the_last_wins()
    {
        Cfg("jump = 9\nspeed = 1\n");
        var a = Cfg("jump = 10\nspeed = 2\n", "a.cfg");
        var b = Cfg("speed = 3\n", "b.cfg");
        var t = new TweakTable();
        t.Files.Add(a);
        t.Files.Add(b);
        Begin(t);
        Assert.Equal(10f, Get(t, "jump"));
        Assert.Equal(3f, Get(t, "speed"));
    }

    [Fact] public void A_tweak_option_comes_before_every_file()
    {
        Cfg("jump = 9\n");
        var t = new TweakTable();
        t.Overrides["jump"] = "11";
        Begin(t);
        Assert.Equal(11f, Get(t, "jump"));
        Assert.Equal(TweakSource.CommandLine, t.Entries[0].Source);
    }

    [Fact] public void Names_are_matched_in_any_letter_case()
    {
        var t = new TweakTable();
        t.Overrides["Player/Jump"] = "11";
        Begin(t);
        Assert.Equal(11f, Get(t, "player/jump"));
    }

    [Fact] public void Reading_tweaks_cfg_can_be_turned_off()
    {
        Cfg("jump = 9\n");
        var t = new TweakTable { ReadDefaultFile = false };
        Begin(t);
        Assert.Equal(7.5f, Get(t, "jump"));
    }

    [Fact] public void A_new_run_starts_again_from_the_sources()
    {
        var t = Begin();
        Get(t, "jump");
        t.Set("jump", 3);
        Begin(t);
        Assert.Empty(t.Entries);
        Assert.Equal(7.5f, Get(t, "jump"));
    }

    // ----- text into values -----

    [Fact] public void Values_are_read_with_a_dot_whatever_the_system_s_language()
    {
        var t = new TweakTable();
        t.Overrides["jump"] = "8.25";
        Begin(t);
        Assert.Equal(8.25f, Get(t, "jump"));
    }

    [Fact] public void Int_tweaks_round_to_the_nearest_even_as_Blitz_does()
    {
        var t = new TweakTable();
        t.Overrides["a"] = "2.5";
        t.Overrides["b"] = "3.5";
        t.Overrides["c"] = "4.2";
        Begin(t);
        Assert.Equal(2f, Get(t, "a", 1, 0, 10, TweakKind.Int));
        Assert.Equal(4f, Get(t, "b", 1, 0, 10, TweakKind.Int));
        Assert.Equal(4f, Get(t, "c", 1, 0, 10, TweakKind.Int));
    }

    [Theory]
    [InlineData("1", 1)] [InlineData("0", 0)] [InlineData("on", 1)] [InlineData("Off", 0)]
    [InlineData("true", 1)] [InlineData("FALSE", 0)] [InlineData("yes", 1)] [InlineData("no", 0)]
    public void Switches_read_numbers_and_words(string text, float expected)
    {
        var t = new TweakTable();
        t.Overrides["fog"] = text;
        Begin(t);
        Assert.Equal(expected, Get(t, "fog", 1, 0, 1, TweakKind.Switch));
    }

    [Fact] public void Text_that_is_not_a_value_is_warned_about_and_the_next_source_is_used()
    {
        Cfg("jump = 9\n");
        var t = new TweakTable();
        t.Overrides["jump"] = "high";
        Begin(t);
        Assert.Equal(9f, Get(t, "jump"));
        Assert.Contains(warnings, w => w.Contains("\"jump\"") && w.Contains("\"high\"") && w.Contains("command line"));
    }

    // ----- warnings -----

    [Fact] public void A_value_outside_the_range_is_kept_and_warned_about_once()
    {
        var t = new TweakTable();
        t.Overrides["jump"] = "20";
        Begin(t);
        Assert.Equal(20f, Get(t, "jump"));
        Assert.Equal(20f, Get(t, "jump"));
        var w = Assert.Single(warnings);
        Assert.Contains("outside its range 2 to 15", w);
    }

    [Fact] public void A_default_outside_the_range_is_warned_about()
    {
        var t = Begin();
        Get(t, "jump", 30);
        Assert.Contains(warnings, w => w.Contains("default 30") && w.Contains("2 to 15"));
    }

    [Fact] public void A_range_the_wrong_way_round_is_swapped()
    {
        var t = Begin();
        Get(t, "jump", 7.5f, 15, 2);
        Assert.Equal((2f, 15f), (t.Entries[0].Low, t.Entries[0].High));
        Assert.Empty(warnings);
    }

    [Fact] public void The_same_name_asked_for_differently_keeps_the_first_and_warns_once()
    {
        var t = Begin();
        Assert.Equal(7.5f, Get(t, "jump"));
        Assert.Equal(7.5f, Get(t, "jump", 3));
        Assert.Equal(7.5f, Get(t, "jump", 3));
        var w = Assert.Single(warnings);
        Assert.Contains("default 3", w);
        Assert.Single(t.Entries);
    }

    [Theory]
    [InlineData("")] [InlineData("a=b")] [InlineData("a\nb")]
    public void A_name_that_cannot_be_saved_is_an_error(string name)
    {
        var t = Begin();
        var e = Assert.Throws<ArgumentException>(() => Get(t, name));
        Assert.Contains("A tweak name cannot be empty", e.Message);
    }

    [Fact] public void Overrides_the_program_never_asked_for_are_listed()
    {
        var t = new TweakTable();
        t.Overrides["jump"] = "9";
        t.Overrides["jmup"] = "9";
        Begin(t);
        Get(t, "jump");
        Assert.Equal(["jmup"], t.UnusedOverrides);
    }

    // ----- changing and saving -----

    [Fact] public void Set_changes_a_value_and_says_so()
    {
        var t = Begin();
        Get(t, "jump");
        var changed = 0;
        t.Changed += () => changed++;
        t.Set("jump", 12);
        Assert.Equal(12f, Get(t, "jump"));
        Assert.Equal(TweakSource.Overlay, t.Entries[0].Source);
        Assert.Equal(1, changed);
        Assert.Throws<KeyNotFoundException>(() => t.Set("nothing", 1));
    }

    [Fact] public void Save_writes_the_values_that_differ_from_the_code_and_keeps_lines_of_tweaks_not_used()
    {
        Cfg("jump = 9\nold/setting = 4\nspeed = 3\n");
        var t = Begin();
        Get(t, "jump");
        Get(t, "speed", 3, 0, 10);       // the file now equals the default: the line goes
        Get(t, "grip", 1, 0, 5, TweakKind.Int);
        t.Set("grip", 4);
        var path = Path.Combine(dir, TweakTable.FileName);
        t.Save(path);
        Assert.Equal("grip = 4\njump = 9\nold/setting = 4\n", File.ReadAllText(path));
    }

    [Fact] public void Save_writes_switches_as_0_or_1_and_floats_with_a_dot()
    {
        var t = Begin();
        Get(t, "fog", 1, 0, 1, TweakKind.Switch);
        Get(t, "jump");
        t.Set("fog", 0);
        t.Set("jump", 8.125f);
        var path = Path.Combine(dir, "out.cfg");
        t.Save(path);
        Assert.Equal("fog = 0\njump = 8.125\n", File.ReadAllText(path));
    }

    [Fact] public void A_failed_Save_leaves_no_temporary_file_behind()
    {
        var t = Begin();
        Get(t, "jump");
        t.Set("jump", 9);
        var path = Path.Combine(dir, "out.cfg");
        Directory.CreateDirectory(path);          // a folder where the file belongs: the move cannot succeed
        Assert.ThrowsAny<Exception>(() => t.Save(path));
        Assert.False(File.Exists(path + ".tmp"));
    }

    // ----- watches -----

    [Fact] public void Watch_keeps_the_latest_value_of_each_name_in_first_use_order()
    {
        var t = Begin();
        t.Watch("speed", "1.5");
        t.Watch("lives", "3");
        t.Watch("speed", "2.5");
        Assert.Equal([("speed", "2.5"), ("lives", "3")], t.Watches.Select(w => (w.Name, w.Value)));
    }
}
