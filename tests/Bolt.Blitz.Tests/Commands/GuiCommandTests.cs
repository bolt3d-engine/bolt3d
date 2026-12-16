using Bolt.Blitz.Tests.Conformance;
using Bolt.Ui;

namespace Bolt.Blitz.Tests.Commands;

/// <summary>The Gui commands' checks that need no window (Bolt.Blitz.SmokeTests GuiBridgeTests runs them in one). Real
/// Blitz3D has none of these commands, so they run on a <see cref="TestHost"/> only.</summary>
[Collection(BlitzProgramsCollection.Name)]
public sealed class GuiCommandTests
{
    [Fact] public void Anchors_parse_in_any_case_and_unknown_ones_are_named()
    {
        Assert.Equal(Anchor.BottomRight, GuiCommands.ParseAnchor("Bottom-Right"));
        Assert.Equal(Anchor.TopLeft, GuiCommands.ParseAnchor("top-left"));
        Assert.Equal(Anchor.Top, GuiCommands.ParseAnchor("TOP"));
        Assert.Equal(Anchor.TopRight, GuiCommands.ParseAnchor("top-right"));
        Assert.Equal(Anchor.Left, GuiCommands.ParseAnchor("left"));
        Assert.Equal(Anchor.Center, GuiCommands.ParseAnchor("Center"));
        Assert.Equal(Anchor.Right, GuiCommands.ParseAnchor("right"));
        Assert.Equal(Anchor.BottomLeft, GuiCommands.ParseAnchor("bottom-left"));
        Assert.Equal(Anchor.Bottom, GuiCommands.ParseAnchor("bottom"));
        var error = Assert.Throws<BlitzRuntimeException>(() => GuiCommands.ParseAnchor("middle"));
        Assert.Equal("Unknown anchor \"middle\": use top-left, top, top-right, left, center, right, bottom-left, bottom or bottom-right",
            error.BlitzMessage);
    }

    [Theory]
    [InlineData("GuiBegin")]
    [InlineData("GuiEnd")]
    [InlineData("GuiPanel \"p\", 0, 0, 10, 10")]
    [InlineData("GuiEndRow")]
    [InlineData("GuiFocus \"p/A\"")]
    [InlineData("x$ = GuiFocused$()")]
    public void Commands_without_a_window_say_so(string program) =>
        Assert.Equal("This command needs a window", Fails(program).BlitzMessage);

    [Fact] public void The_host_input_is_empty_unless_a_host_gives_one()
    {
        IBlitzHost console = new ConsoleHost();
        Assert.Equal(default, console.ReadGuiInput());
        var host = new TestHost { NextGuiInput = new GuiInput { Pointer = new(3, 4) } };
        Assert.Equal(new System.Numerics.Vector2(3, 4), ((IBlitzHost)host).ReadGuiInput().Pointer);
    }

    [Fact] public void GuiTheme_reports_a_bad_line_with_file_and_line()
    {
        using var folder = new TempFolder();
        File.WriteAllText(folder.Path("t.txt"), "button.color = #ff0000\nbutton.colour = #00ff00\n");
        using var rt = folder.Runtime();
        var error = Assert.Throws<BlitzRuntimeException>(() => GuiCommands.GuiTheme(rt, "t.txt"));
        Assert.StartsWith("t.txt(2): Theme key \"button.colour\"", error.BlitzMessage);
    }

    [Fact] public void GuiTheme_of_a_missing_file_says_so()
    {
        using var folder = new TempFolder();
        using var rt = folder.Runtime();
        Assert.Equal("Theme file \"none.txt\" not found",
            Assert.Throws<BlitzRuntimeException>(() => GuiCommands.GuiTheme(rt, "none.txt")).BlitzMessage);
    }

    /// <summary>Review Focus 3: a theme file set every frame is read once, and again only after it changes.</summary>
    [Fact] public void GuiTheme_every_frame_reads_the_file_once()
    {
        using var folder = new TempFolder();
        var file = folder.Path("t.txt");
        File.WriteAllText(file, "button.color = #ff0000\n");
        using var rt = folder.Runtime();
        var state = rt.State<GuiState>();
        for (int i = 0; i < 10; i++)
            GuiCommands.GuiTheme(rt, "t.txt");
        Assert.Equal(1, state.ThemeFileReads);
        Assert.Equal("#ff0000", state.ThemeOf(rt)["button.color"]);
        var theme = state.ThemeOf(rt);
        GuiCommands.GuiTheme(rt, "t.txt");
        Assert.Same(theme, state.ThemeOf(rt));   // the same theme object: the GUI's lookups stay cached

        File.WriteAllText(file, "button.color = #00ff00\n");
        File.SetLastWriteTimeUtc(file, File.GetLastWriteTimeUtc(file).AddMinutes(1));
        for (int i = 0; i < 10; i++)
            GuiCommands.GuiTheme(rt, "t.txt");
        Assert.Equal(2, state.ThemeFileReads);
        Assert.Equal("#00ff00", state.ThemeOf(rt)["button.color"]);
    }

    [Fact] public void GuiTheme_names_the_built_ins_in_any_case()
    {
        using var rt = new BlitzRuntime(new TestHost(), new BlitzRunOptions());
        var state = rt.State<GuiState>();
        Assert.Equal(Theme.Dark["panel.color"], state.ThemeOf(rt)["panel.color"]);
        GuiCommands.GuiTheme(rt, "Light");
        Assert.Equal(Theme.Light["panel.color"], state.ThemeOf(rt)["panel.color"]);
        GuiCommands.GuiTheme(rt, "DARK");
        Assert.Equal(Theme.Dark["panel.color"], state.ThemeOf(rt)["panel.color"]);
    }

    [Fact] public void GuiStyle_changes_one_key_of_the_current_theme_only()
    {
        var builtin = Theme.Dark["button.color"];
        Assert.NotEqual("#ff0000", builtin);
        using (var rt = new BlitzRuntime(new TestHost(), new BlitzRunOptions()))
        {
            GuiCommands.GuiTheme(rt, "dark");
            GuiCommands.GuiStyle(rt, "button.color", "#ff0000");
            var state = rt.State<GuiState>();
            Assert.Equal("#ff0000", state.ThemeOf(rt)["button.color"]);
            Assert.Equal(Theme.Dark["panel.color"], state.ThemeOf(rt)["panel.color"]);
            GuiCommands.GuiTheme(rt, "dark");   // a theme set again is the theme as it is, without the styles
            Assert.Equal(builtin, state.ThemeOf(rt)["button.color"]);
            GuiCommands.GuiStyle(rt, "button.color", "#ff0000");
        }
        // A run's styles stay in it: the next run's theme has none.
        using (var rt = new BlitzRuntime(new TestHost(), new BlitzRunOptions()))
        {
            GuiCommands.GuiTheme(rt, "dark");
            Assert.Equal(builtin, rt.State<GuiState>().ThemeOf(rt)["button.color"]);
        }
    }

    /// <summary>A program that sets its theme and the same styles every frame keeps one theme object, so the GUI's
    /// lookups stay cached. Styles that differ, or fewer of them before the theme is used, give a fresh theme with only
    /// the styles made since GuiTheme.</summary>
    [Fact] public void GuiTheme_and_the_same_GuiStyle_calls_every_frame_keep_the_theme()
    {
        using var rt = new BlitzRuntime(new TestHost(), new BlitzRunOptions());
        var state = rt.State<GuiState>();
        void Frame(params (string Key, string Value)[] styles)
        {
            GuiCommands.GuiTheme(rt, "dark");
            foreach (var (key, value) in styles)
                GuiCommands.GuiStyle(rt, key, value);
        }
        Frame(("button.color", "#ff0000"), ("panel.color", "#00ff00"));
        var theme = state.ThemeOf(rt);
        for (int i = 0; i < 5; i++)
        {
            Frame(("button.color", "#ff0000"), ("panel.color", "#00ff00"));
            Assert.Same(theme, state.ThemeOf(rt));
        }
        Assert.Equal("#ff0000", theme["button.color"]);
        Assert.Equal("#00ff00", theme["panel.color"]);

        // Only the first style this time: the theme is made afresh without the second.
        Frame(("button.color", "#ff0000"));
        var fewer = state.ThemeOf(rt);
        Assert.NotSame(theme, fewer);
        Assert.Equal("#ff0000", fewer["button.color"]);
        Assert.Equal(Theme.Dark["panel.color"], fewer["panel.color"]);

        // A different value: afresh, with the styles before it repeated.
        Frame(("button.color", "#ff0000"), ("panel.color", "#0000ff"));
        var other = state.ThemeOf(rt);
        Assert.Equal("#ff0000", other["button.color"]);
        Assert.Equal("#0000ff", other["panel.color"]);
        Frame(("button.color", "#ff0000"), ("panel.color", "#0000ff"));
        Assert.Same(other, state.ThemeOf(rt));
    }

    /// <summary>A built-in theme's base folder is fixed when it is made; after ChangeDir, GuiTheme of the same built-in
    /// gives one based in the new folder.</summary>
    [Fact] public void GuiTheme_after_ChangeDir_bases_a_built_in_theme_in_the_new_folder()
    {
        using var folder = new TempFolder();
        Directory.CreateDirectory(folder.Path("sub"));
        using var rt = folder.Runtime();
        var state = rt.State<GuiState>();
        static string Trim(string path) => path.TrimEnd(Path.DirectorySeparatorChar);
        GuiCommands.GuiTheme(rt, "dark");
        Assert.Equal(Trim(Path.GetFullPath(folder.Path(""))), Trim(state.ThemeOf(rt).BaseFolder));
        FileCommands.ChangeDir(rt, "sub");
        Assert.Equal(Trim(Path.GetFullPath(folder.Path(""))), Trim(state.ThemeOf(rt).BaseFolder));
        GuiCommands.GuiTheme(rt, "dark");
        Assert.Equal(Trim(Path.GetFullPath(folder.Path("sub"))), Trim(state.ThemeOf(rt).BaseFolder));
    }

    /// <summary>A built-in theme's font, image and sound paths are found in the program's folder, not the
    /// process's.</summary>
    [Fact] public void Built_in_themes_are_based_in_the_program_s_folder()
    {
        using var folder = new TempFolder();
        using var rt = folder.Runtime();
        var state = rt.State<GuiState>();
        var expected = Path.GetFullPath(folder.Path(""));
        Assert.Equal(expected.TrimEnd(Path.DirectorySeparatorChar), state.ThemeOf(rt).BaseFolder.TrimEnd(Path.DirectorySeparatorChar));
        GuiCommands.GuiTheme(rt, "light");
        Assert.Equal(expected.TrimEnd(Path.DirectorySeparatorChar), state.ThemeOf(rt).BaseFolder.TrimEnd(Path.DirectorySeparatorChar));
    }

    [Fact] public void GuiStyle_of_a_bad_key_or_value_gives_the_engine_s_message()
    {
        using var rt = new BlitzRuntime(new TestHost(), new BlitzRunOptions());
        Assert.StartsWith("Theme key \"button.colour\"",
            Assert.Throws<BlitzRuntimeException>(() => GuiCommands.GuiStyle(rt, "button.colour", "#ff0000")).BlitzMessage);
        Assert.StartsWith("Theme key \"button.color\"",
            Assert.Throws<BlitzRuntimeException>(() => GuiCommands.GuiStyle(rt, "button.color", "red-ish")).BlitzMessage);
    }

    [Fact] public void Theme_commands_and_GuiKeys_need_no_window() =>
        Assert.Equal("", BlitzRun.Output("GuiTheme \"light\" : GuiStyle \"button.radius\", \"8\" : GuiKeys 0"));

    [Theory]
    [InlineData("GuiLabel \"a\"")]
    [InlineData("x = GuiButton(\"a\")")]
    [InlineData("x = GuiWantsMouse()")]
    [InlineData("GuiImage 1")]
    public void Controls_without_a_window_say_so(string program) =>
        Assert.Equal("This command needs a window", Fails(program).BlitzMessage);

    sealed class TempFolder : IDisposable
    {
        readonly string root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bolt-gui-" + Guid.NewGuid().ToString("N"));
        public TempFolder() => Directory.CreateDirectory(root);
        public string Path(string name) => System.IO.Path.Combine(root, name);
        public BlitzRuntime Runtime() => new(new TestHost(), new BlitzRunOptions { WorkingDirectory = root });
        public void Dispose() => Directory.Delete(root, true);
    }

    static BlitzRuntimeException Fails(string source) =>
        Assert.Throws<BlitzRuntimeException>(() => BlitzRun.Load(source, new TestHost()).Run());
}
