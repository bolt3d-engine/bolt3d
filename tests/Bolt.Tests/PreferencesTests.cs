using System.Globalization;
using System.Text;

namespace Bolt.Tests;

/// <summary>The preferences store: its file format, reading damaged and hand-written files, number formats, refused names
/// and values, when it counts as changed, and saving that fails. Each test works in its own temporary folder.</summary>
public sealed class PreferencesTests : IDisposable
{
    readonly string folder = Directory.CreateTempSubdirectory("bolt-prefs-").FullName;

    string PrefsPath => Path.Combine(folder, ".prefs");

    public void Dispose()
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    [Fact]
    public void A_missing_file_is_an_empty_store()
    {
        var prefs = Preferences.Open(PrefsPath);
        Assert.Empty(prefs.Keys);
        Assert.Equal("x", prefs.Get("a", "x"));
        Assert.False(prefs.IsDirty);
        Assert.Equal(PrefsPath, prefs.Path);
        Assert.False(File.Exists(PrefsPath));
    }

    [Fact]
    public void Values_survive_a_save_and_a_fresh_open()
    {
        var prefs = Preferences.Open(PrefsPath);
        prefs.Set("name", "Ann");
        prefs.Set("count", 3);
        prefs.Set("volume", 0.6f);
        prefs.Set("full", true);
        Assert.True(prefs.Save());
        Assert.False(prefs.IsDirty);

        var again = Preferences.Open(PrefsPath);
        Assert.Equal("Ann", again.Get("name"));
        Assert.Equal(3, again.GetInt("count"));
        Assert.Equal(0.6f, again.GetFloat("volume"));
        Assert.True(again.GetBool("full"));
    }

    [Fact]
    public void The_file_is_sorted_key_equals_value_lines()
    {
        var prefs = Preferences.Open(PrefsPath);
        prefs.Set("b", "2");
        prefs.Set("a", "1");
        Assert.True(prefs.Save());
        var bytes = File.ReadAllBytes(PrefsPath);
        Assert.Equal((byte)'a', bytes[0]);
        Assert.Equal("a = 1\nb = 2\n", Encoding.UTF8.GetString(bytes));
    }

    [Fact]
    public void Spaces_and_equals_signs_in_values_come_back_exactly()
    {
        var prefs = Preferences.Open(PrefsPath);
        prefs.Set("k", " a = b ");
        Assert.True(prefs.Save());
        Assert.Equal(" a = b ", Preferences.Open(PrefsPath).Get("k"));
    }

    [Fact]
    public void Accents_and_emoji_survive()
    {
        var prefs = Preferences.Open(PrefsPath);
        prefs.Set("naïve", "café 🎮");
        Assert.True(prefs.Save());
        Assert.Equal("café 🎮", Preferences.Open(PrefsPath).Get("naïve"));
        Assert.Equal(new UTF8Encoding(false).GetBytes("naïve = café 🎮\n"), File.ReadAllBytes(PrefsPath));
    }

    [Fact]
    public void A_hand_written_file_without_spaces_reads()
    {
        File.WriteAllText(PrefsPath, "a=1\nb = 2\n");
        var prefs = Preferences.Open(PrefsPath);
        Assert.Equal("1", prefs.Get("a"));
        Assert.Equal("2", prefs.Get("b"));
    }

    [Fact]
    public void Damaged_lines_are_skipped_and_the_rest_kept()
    {
        File.WriteAllText(PrefsPath, "a = 1\nno equals here\n= empty key\nb = 2\n");
        var prefs = Preferences.Open(PrefsPath);
        Assert.Equal(["a", "b"], prefs.Keys);
        prefs.Set("c", "3");
        Assert.True(prefs.Save());
        Assert.Equal("a = 1\nb = 2\nc = 3\n", File.ReadAllText(PrefsPath));
    }

    [Fact]
    public void Numbers_use_the_invariant_culture()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            var prefs = Preferences.Open(PrefsPath);
            prefs.Set("v", 0.6f);
            Assert.True(prefs.Save());
            Assert.Equal("v = 0.6\n", File.ReadAllText(PrefsPath));
            Assert.Equal(0.6f, Preferences.Open(PrefsPath).GetFloat("v"));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void Unparsable_numbers_and_booleans_give_the_fallback()
    {
        var prefs = Preferences.Open(PrefsPath);
        prefs.Set("v", "abc");
        Assert.Equal(7, prefs.GetInt("v", 7));
        Assert.Equal(1.5f, prefs.GetFloat("v", 1.5f));
        Assert.True(prefs.GetBool("v", true));
        Assert.False(prefs.GetBool("v", false));
        prefs.Set("t", "TRUE");
        prefs.Set("f", "False");
        prefs.Set("one", true);
        prefs.Set("zero", false);
        Assert.True(prefs.GetBool("t"));
        Assert.False(prefs.GetBool("f", true));
        Assert.Equal("1", prefs.Get("one"));
        Assert.Equal("0", prefs.Get("zero"));
        Assert.False(prefs.GetBool("zero", true));
    }

    [Fact]
    public void Bad_keys_and_values_are_refused()
    {
        var prefs = Preferences.Open(PrefsPath);
        foreach (var key in new[] { "", "a=b", "a\nb", "a\rb" })
        {
            var error = Assert.Throws<ArgumentException>(() => prefs.Set(key, "x"));
            Assert.Equal($"A preference name cannot be empty or contain \"=\" or a line break: \"{key}\"", error.Message);
        }
        foreach (var value in new[] { "x\ny", "x\ry" })
        {
            var error = Assert.Throws<ArgumentException>(() => prefs.Set("a", value));
            Assert.Equal("A preference value cannot contain a line break", error.Message);
        }
        Assert.Empty(prefs.Keys);
        Assert.False(prefs.IsDirty);
    }

    [Fact]
    public void Setting_the_same_value_is_not_a_change()
    {
        var prefs = Preferences.Open(PrefsPath);
        prefs.Set("a", "1");
        Assert.True(prefs.IsDirty);
        Assert.True(prefs.Save());
        prefs.Set("a", "1");
        prefs.Set("a", 1);
        Assert.False(prefs.IsDirty);
    }

    [Fact]
    public void SaveIfChanged_writes_only_when_dirty()
    {
        var prefs = Preferences.Open(PrefsPath);
        prefs.Set("a", "1");
        Assert.True(prefs.Save());
        File.Delete(PrefsPath);
        Assert.True(prefs.SaveIfChanged());
        Assert.False(File.Exists(PrefsPath));
        prefs.Set("b", "2");
        Assert.True(prefs.SaveIfChanged());
        Assert.Equal("a = 1\nb = 2\n", File.ReadAllText(PrefsPath));
        Assert.False(prefs.IsDirty);
    }

    [Fact]
    public void Remove_and_Clear()
    {
        var prefs = Preferences.Open(PrefsPath);
        prefs.Set("a", "1");
        prefs.Set("b", "2");
        Assert.True(prefs.Save());
        Assert.True(prefs.Remove("a"));
        Assert.False(prefs.Remove("a"));
        Assert.False(prefs.Contains("a"));
        Assert.True(prefs.Contains("b"));
        prefs.Clear();
        Assert.Empty(prefs.Keys);
        Assert.True(prefs.IsDirty);
        Assert.True(prefs.Save());
        Assert.False(File.Exists(PrefsPath));
    }

    [Fact]
    public void Save_makes_a_missing_folder()
    {
        var path = Path.Combine(folder, "save", "game", ".prefs");
        var prefs = Preferences.Open(path);
        prefs.Set("a", "1");
        Assert.True(prefs.Save());
        Assert.Equal("a = 1\n", File.ReadAllText(path));
    }

    [Fact]
    public void Saving_an_empty_store_in_a_missing_folder_works()
    {
        var path = Path.Combine(folder, "save", "game", ".prefs");
        var prefs = Preferences.Open(path);
        prefs.Set("a", "1");
        prefs.Remove("a");
        Assert.True(prefs.Save());
        Assert.False(prefs.IsDirty);
        Assert.False(Directory.Exists(Path.Combine(folder, "save")));
    }

    [Fact]
    public void A_failed_write_keeps_the_values_and_says_why()
    {
        var prefs = Preferences.Open(PrefsPath);
        prefs.Set("a", "1");
        Directory.CreateDirectory(PrefsPath);                // a folder where the file goes: the move fails on every system
        Assert.False(prefs.Save());
        Assert.True(prefs.IsDirty);
        Assert.NotNull(prefs.LastError);
        Assert.Equal("1", prefs.Get("a"));
        Assert.Equal([".prefs"], Directory.EnumerateFileSystemEntries(folder).Select(Path.GetFileName));

        Directory.Delete(PrefsPath);
        Assert.True(prefs.Save());
        Assert.False(prefs.IsDirty);
        Assert.Equal("a = 1\n", File.ReadAllText(PrefsPath));
    }

    [Fact]
    public void Open_refuses_a_missing_path()
    {
        Assert.Throws<ArgumentNullException>(() => Preferences.Open(null!));
        Assert.Throws<ArgumentException>(() => Preferences.Open(""));
    }

    [Fact]
    public void Path_is_full_for_a_relative_input()
    {
        var prefs = Preferences.Open("settings.prefs");
        Assert.True(Path.IsPathFullyQualified(prefs.Path));
        Assert.Equal(Path.GetFullPath("settings.prefs"), prefs.Path);
    }

    [Fact]
    public void No_temporary_file_is_left_behind()
    {
        var prefs = Preferences.Open(PrefsPath);
        prefs.Set("a", "1");
        Assert.True(prefs.Save());
        prefs.Set("a", "2");
        Assert.True(prefs.Save());
        Assert.Equal([".prefs"], Directory.EnumerateFileSystemEntries(folder).Select(Path.GetFileName));
    }
}
