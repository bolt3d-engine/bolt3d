using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

public class SettingsTests : IDisposable
{
    readonly string root = Path.Combine(Path.GetTempPath(), "bolt-ide-settings-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, true);
    }

    [Fact]
    public void RoundTrip()
    {
        var path = Path.Combine(root, "sub", "ide.json");
        var s = new Settings { WindowWidth = 1000, WindowHeight = 700, ExamplesWidth = 300, HelpWidth = 400, OutputHeight = 250,
            ShowExamples = false, ShowHelp = false, ShowOutput = false, FollowCursor = false, Release = true, Mute = true, FontSize = 18 };
        s.AddRecent("a.bb");
        s.AddRecent("b.bb");
        s.Save(path);

        var loaded = Settings.Load(path);
        Assert.Equal(1000, loaded.WindowWidth);
        Assert.Equal(700, loaded.WindowHeight);
        Assert.Equal(300, loaded.ExamplesWidth);
        Assert.Equal(400, loaded.HelpWidth);
        Assert.Equal(250, loaded.OutputHeight);
        Assert.False(loaded.ShowExamples);
        Assert.False(loaded.ShowHelp);
        Assert.False(loaded.ShowOutput);
        Assert.False(loaded.FollowCursor);
        Assert.True(loaded.Release);
        Assert.True(loaded.Mute);
        Assert.Equal(18, loaded.FontSize);
        Assert.Equal(["b.bb", "a.bb"], loaded.RecentFiles);
    }

    [Fact]
    public void Settings_BrokenFile_GivesDefaults()
    {
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "ide.json");
        var defaults = new Settings();
        foreach (var text in new[] { "", "{", "not json", "[1,2]", "null", "\"x\"" })
        {
            File.WriteAllText(path, text);
            var s = Settings.Load(path);
            Assert.Equal(defaults.WindowWidth, s.WindowWidth);
            Assert.Equal(defaults.FontSize, s.FontSize);
            Assert.Empty(s.RecentFiles);
        }
        var missing = Settings.Load(Path.Combine(root, "missing.json"));
        Assert.Equal(1280, missing.WindowWidth);
        Assert.True(missing.ShowHelp);
        Assert.False(missing.Release);
    }

    [Fact]
    public void Load_ClampsSizes()
    {
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "ide.json");
        File.WriteAllText(path, """{"WindowWidth":5,"WindowHeight":99999,"ExamplesWidth":-3,"HelpWidth":100,"OutputHeight":10000,"FontSize":2,"RecentFiles":null}""");
        var s = Settings.Load(path);
        Assert.Equal(100, s.WindowWidth);
        Assert.Equal(10000, s.WindowHeight);
        Assert.Equal(100, s.ExamplesWidth);
        Assert.Equal(100, s.HelpWidth);
        Assert.Equal(10000, s.OutputHeight);
        Assert.Equal(8, s.FontSize);
        Assert.NotNull(s.RecentFiles);
        File.WriteAllText(path, """{"FontSize":400}""");
        Assert.Equal(40, Settings.Load(path).FontSize);
    }

    [Fact]
    public void RecentFiles_MostRecentFirst_Max10_NoDuplicatesIgnoringCase()
    {
        var s = new Settings();
        for (var i = 0; i < 12; i++)
            s.AddRecent($"f{i}.bb");
        Assert.Equal(10, s.RecentFiles.Count);
        Assert.Equal("f11.bb", s.RecentFiles[0]);
        Assert.Equal("f2.bb", s.RecentFiles[^1]);
        s.AddRecent("F5.BB");
        Assert.Equal(10, s.RecentFiles.Count);
        Assert.Equal("F5.BB", s.RecentFiles[0]);
        Assert.Single(s.RecentFiles, f => f.Equals("f5.bb", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Save_SwallowsIoErrors()
    {
        Directory.CreateDirectory(root);
        var blocker = Path.Combine(root, "file");
        File.WriteAllText(blocker, "x");
        new Settings().Save(Path.Combine(blocker, "ide.json"));     // the "folder" is a file
    }

    [Fact]
    public void Theme_RoundTripsAndUnknownIsSystem()
    {
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "ide.json");
        Assert.Equal("System", new Settings().Theme);
        foreach (var theme in new[] { "Light", "Dark", "System" })
        {
            new Settings { Theme = theme }.Save(path);
            Assert.Equal(theme, Settings.Load(path).Theme);
        }
        foreach (var text in new[] { """{"Theme":"Purple"}""", """{"Theme":null}""", """{"Theme":""}""", """{"Theme":7}""" })
        {
            File.WriteAllText(path, text);
            Assert.Equal("System", Settings.Load(path).Theme);
        }
        File.WriteAllText(path, """{"Theme":"dark"}""");
        Assert.Equal("Dark", Settings.Load(path).Theme);
    }

    [Fact]
    public void DefaultPath_IsInApplicationDataBolt()
    {
        var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Bolt", "ide.json");
        Assert.Equal(expected, Settings.DefaultPath);
    }
}
