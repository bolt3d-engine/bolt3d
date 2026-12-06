namespace Bolt.Ide.Tests.Ui;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Avalonia.Media;
using Avalonia.Styling;
using Bolt.Ide.Core;
using AvaloniaWindow = Avalonia.Controls.Window;

/// <summary>The app's colours and styles come from help.css, in the theme chosen in the View menu.</summary>
public class LookTests
{
    static Color ColorOf(Rgb rgb) => Color.FromRgb(rgb.R, rgb.G, rgb.B);

    static Color? BrushColor(object? brush) => (brush as ISolidColorBrush)?.Color;

    static void SetTheme(ThemeVariant variant)
    {
        Application.Current!.RequestedThemeVariant = variant;
        TestIde.Pump();
    }

    [AvaloniaFact]
    public void Resources_FollowTheTheme()
    {
        using var ide = new TestIde();
        AppLook.Current.Apply(Application.Current!);
        var window = ide.Show();
        try
        {
            SetTheme(ThemeVariant.Dark);
            Assert.True(window.TryFindResource("Look.editor", window.ActualThemeVariant, out var dark));
            Assert.Equal(Color.Parse("#0F1E5A"), BrushColor(dark));
            // Fluent's palette follows the sheet too, so standard controls keep no stock colour.
            Assert.True(window.TryFindResource("SystemAccentColor", window.ActualThemeVariant, out var accent));
            Assert.Equal(ColorOf(AppLook.Current.Sheet.Color("--accent", LookTheme.Dark)), accent);
            Assert.True(window.TryFindResource("SystemControlBackgroundAltHighBrush", window.ActualThemeVariant, out var altHigh));
            Assert.Equal(Color.Parse("#0F1E5A"), BrushColor(altHigh));

            SetTheme(ThemeVariant.Light);
            Assert.True(window.TryFindResource("Look.editor", window.ActualThemeVariant, out var light));
            Assert.Equal(Color.Parse("#FFFFFF"), BrushColor(light));
        }
        finally
        {
            SetTheme(ThemeVariant.Default);
        }
    }

    [AvaloniaFact]
    public void Editor_UsesTheSheet()
    {
        using var ide = new TestIde();
        var window = ide.Show();
        var editor = window.Documents.Active!.Editor;
        var theme = AppLook.ThemeOf(editor.ActualThemeVariant);

        Assert.True(window.TryFindResource("Look.editor", editor.ActualThemeVariant, out var resource));
        Assert.Equal(BrushColor(resource), BrushColor(editor.Background));
        Assert.Equal(ColorOf(AppLook.Current.Sheet.Color("--editor", theme)), BrushColor(editor.Background));
        Assert.Equal(ColorOf(AppLook.Current.Sheet.Color("--editor-text", theme)), BrushColor(editor.Foreground));
        Assert.Equal(ColorOf(AppLook.Current.Sheet.Color("--line-number", theme)), BrushColor(editor.LineNumbersForeground));
        Assert.Equal(ColorOf(AppLook.Current.Sheet.Color("--current-line", theme)),
            BrushColor(editor.TextArea.TextView.CurrentLineBackground));
        Assert.Equal(ColorOf(AppLook.Current.Sheet.Color("--syntax-command", LookTheme.Dark)),
            BrushColor(Palette.For(ThemeVariant.Dark).Command));
        Assert.Equal(ColorOf(AppLook.Current.Sheet.Color("--error", LookTheme.Light)),
            BrushColor(Palette.For(ThemeVariant.Light).Error));
    }

    [AvaloniaFact]
    public async Task ThemeMenu_SwitchesSavesAndRedraws()
    {
        using var ide = new TestIde();
        var path = ide.WriteFile("prog.bb", "Print 1\n");
        var window = ide.Show();
        try
        {
            var tab = await window.OpenDocument(path);
            Assert.NotNull(tab);
            window.ShowContents();
            TestIde.Pump();

            window.ThemeDarkItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            TestIde.Pump();

            Assert.Equal(ThemeVariant.Dark, window.ActualThemeVariant);
            Assert.True(window.ThemeDarkItem.IsChecked);
            Assert.False(window.ThemeSystemItem.IsChecked);
            Assert.False(window.ThemeLightItem.IsChecked);
            Assert.Contains("\"Theme\": \"Dark\"", File.ReadAllText(ide.SettingsPath));
            Assert.Equal(ColorOf(AppLook.Current.Sheet.Color("--editor", LookTheme.Dark)), BrushColor(tab.Editor.Background));

            // A new window over the settings read again starts dark, whatever the application was showing.
            SetTheme(ThemeVariant.Light);
            var again = ide.Show(ide.NewServices(Settings.Load(ide.SettingsPath)));
            Assert.Equal(ThemeVariant.Dark, again.ActualThemeVariant);
            Assert.True(again.ThemeDarkItem.IsChecked);

            again.ThemeSystemItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            TestIde.Pump();
            Assert.Equal(ThemeVariant.Default, Application.Current!.RequestedThemeVariant);
            Assert.Equal("System", Settings.Load(ide.SettingsPath).Theme);
        }
        finally
        {
            SetTheme(ThemeVariant.Default);
        }
    }

    [AvaloniaFact]
    public void HelpStyles_OnePerRule()
    {
        string[] selectors = ["body", "h1", "h2", "h3", "p", "a", "code", "pre", "li", "table", "th", "td", ".crumbs", ".mark", ".signature", ".run"];
        var styles = AppLook.Current.HelpStyles;
        Assert.Equal(selectors, AppLook.HelpSelectors);
        Assert.Equal(selectors.Length, styles.Count);
        for (var i = 0; i < selectors.Length; i++)
        {
            var rule = Assert.IsAssignableFrom<Styles>(styles[i]);
            foreach (var style in rule.OfType<Style>())
                Assert.EndsWith(".help-" + selectors[i].TrimStart('.'), style.Selector?.ToString());
            if (selectors[i] is not ("p" or "table"))    // the two rules help.css leaves empty
                Assert.NotEmpty(rule);
        }

        var heading = new TextBlock { Text = "Title", Classes = { "help-h1" } };
        var plain = new TextBlock { Text = "Plain" };
        var window = new AvaloniaWindow { Content = new StackPanel { Children = { heading, plain } } };
        window.Show();
        try
        {
            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark, ThemeVariant.Light })
            {
                SetTheme(variant);
                var rule = AppLook.Current.Sheet.Rule("h1", AppLook.ThemeOf(heading.ActualThemeVariant));
                Assert.Equal(variant, heading.ActualThemeVariant);
                Assert.Equal(24, heading.FontSize);
                Assert.NotEqual(24, plain.FontSize);
                Assert.Equal(ColorOf(rule.Color!.Value), BrushColor(heading.Foreground));
            }
        }
        finally
        {
            window.Close();
            SetTheme(ThemeVariant.Default);
        }
    }

    [AvaloniaFact]
    public void BrokenFile_StillWorks()
    {
        using var ide = new TestIde();
        var file = ide.WriteFile("help.css", "}}} nonsense");
        var look = new AppLook(StyleSheet.Load(file, out var problem), problem);
        Assert.NotNull(problem);
        Assert.Equal(problem, look.Problem);

        var window = ide.Show(ide.NewServices(Settings.Load(ide.SettingsPath), look: look));
        Assert.Equal(problem, window.StatusMessage.Text);
        Assert.Equal(ColorOf(StyleSheet.BuiltIn.Color("--accent", LookTheme.Light)),
            BrushColor(look.Brush("--accent", ThemeVariant.Light)));
        Assert.NotNull(window.Documents.Active);
    }

    // ---- The window as drawn ---------------------------------------------------------------------------------------

    static readonly string[] LookAttributes = ["Background", "Foreground", "BorderBrush", "FontSize", "FontWeight", "CornerRadius", "Padding"];

    /// <summary>The window's XAML outside Look/ carries classes, names, handlers and layout: no look resource, no
    /// colour, no style, and no look value repeated on two elements of one file (a repeated value belongs in a style).
    /// Zero values ("0", "0,0"…) are layout, not look, and are not counted.</summary>
    [Fact]
    public void Xaml_OutsideLook_CarriesNoLookValues()
    {
        var ide = Path.Combine(PictureTests.RepositoryRoot(), "tools", "Bolt.Ide");
        var lookFolder = Path.Combine(ide, "Look") + Path.DirectorySeparatorChar;
        var files = Directory.EnumerateFiles(ide, "*.axaml", SearchOption.AllDirectories)
            .Where(f => !f.StartsWith(lookFolder, StringComparison.OrdinalIgnoreCase))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .ToList();
        Assert.Contains(files, f => f.EndsWith("MainWindow.axaml"));
        var problems = new List<string>();
        foreach (var file in files)
        {
            var name = Path.GetRelativePath(ide, file);
            var text = File.ReadAllText(file);
            if (System.Text.RegularExpressions.Regex.IsMatch(text, @"\bLook\.\w"))
                problems.Add($"{name}: refers to a Look. resource");
            if (System.Text.RegularExpressions.Regex.Match(text, @"#[0-9A-Fa-f]{3,8}\b") is { Success: true } colour)
                problems.Add($"{name}: colour {colour.Value}");
            // A Style or a Styles file; a StyleInclude of a file in Look/ is how the look comes in.
            if (System.Text.RegularExpressions.Regex.IsMatch(text, @"<Styles?[\s>/]"))
                problems.Add($"{name}: has a <Style");
            var repeated = System.Xml.Linq.XDocument.Parse(text).Descendants()
                .SelectMany(e => e.Attributes())
                .Where(a => LookAttributes.Contains(a.Name.LocalName) && a.Value.Any(c => char.IsDigit(c) && c != '0' || char.IsLetter(c)))
                .GroupBy(a => (a.Name.LocalName, a.Value))
                .Where(g => g.Count() > 1);
            foreach (var group in repeated)
                problems.Add($"{name}: {group.Key.LocalName}=\"{group.Key.Value}\" on {group.Count()} elements");
        }
        Assert.Empty(problems);
    }

    static IEnumerable<string> Texts(Avalonia.LogicalTree.ILogical root) =>
        root.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text ?? "");

    [AvaloniaFact]
    public void Toolbar_HasIconsAndFilledRun()
    {
        using var ide = new TestIde();
        var window = ide.Show();

        Assert.Contains("run", window.RunButton.Classes);
        Assert.True(window.RunButton.IsEnabled);
        Assert.True(window.TryFindResource("Look.accent", window.ActualThemeVariant, out var accent));
        Assert.Equal(BrushColor(accent), BrushColor(window.RunButton.Background));
        Assert.Contains("Run", Texts(window.RunButton));
        Assert.Contains("F5", Texts(window.RunButton));

        foreach (var (button, word) in new[] { (window.NewButton, "New"), (window.OpenButton, "Open"), (window.SaveButton, "Save") })
        {
            Assert.Contains("tool", button.Classes);
            Assert.Contains(word, Texts(button));
            var icon = button.GetLogicalDescendants().FirstOrDefault(d => d is PathIcon or Avalonia.Controls.Shapes.Path);
            Assert.NotNull(icon);
            Assert.True(((Control)icon).Bounds.Width > 0);
        }
    }

    [AvaloniaFact]
    public void DebugReleaseSwitch_MatchesMenuAndSettings()
    {
        using var ide = new TestIde();
        var window = ide.Show();
        Assert.True(window.DebugButton.IsChecked);
        Assert.False(window.ReleaseButton.IsChecked);

        window.ReleaseButton.IsChecked = true;
        TestIde.Pump();
        Assert.False(window.DebugButton.IsChecked);
        Assert.True(window.ReleaseMenuItem.IsChecked);
        Assert.Equal("Release", window.ModeText.Text);
        Assert.True(ide.Services.Settings.Release);

        window.ReleaseMenuItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        TestIde.Pump();
        Assert.True(window.DebugButton.IsChecked);
        Assert.False(window.ReleaseButton.IsChecked);
        Assert.False(window.ReleaseMenuItem.IsChecked);
        Assert.Equal("Debug", window.ModeText.Text);
        Assert.False(ide.Services.Settings.Release);
    }

    static string HintsText(MainWindow window) =>
        string.Join("  ", window.KeyHints.Children.Select(hint => string.Join(" ", Texts(hint))));

    [AvaloniaFact]
    public void StatusLine_ShowsKeyHints_MessageReplacesThem()
    {
        using var ide = new TestIde();
        var window = ide.Show();
        Assert.True(window.KeyHints.IsVisible);
        var hints = HintsText(window);
        foreach (var hint in new[] { "F1 Help", "F5 Run", "Shift+F5 Stop", "Ctrl+Space Complete" })
            Assert.Contains(hint, hints);
        Assert.All(window.KeyHints.GetLogicalDescendants().OfType<TextBlock>().Where(t => t.Text is "F1" or "F5" or "Shift+F5" or "Ctrl+Space"),
            key => Assert.Contains("key", key.Classes));

        window.SetStatus("x");
        TestIde.Pump();
        Assert.False(window.KeyHints.IsVisible);
        Assert.True(window.StatusMessage.IsVisible);
        Assert.Equal("x", window.StatusMessage.Text);

        window.SetStatus("");
        TestIde.Pump();
        Assert.True(window.KeyHints.IsVisible);
    }

    [AvaloniaFact]
    public void NarrowWindow_KeepsPositionAndMode()
    {
        using var ide = new TestIde();
        var window = ide.Show();
        window.Width = 480;
        window.Documents.FontSize = 40;
        TestIde.Pump();

        foreach (var text in new[] { window.CaretPosition, window.ModeText })
        {
            var origin = text.TranslatePoint(new Point(0, 0), window);
            Assert.NotNull(origin);
            Assert.True(text.Bounds.Width > 0, $"{text.Name} has no width");
            Assert.True(origin.Value.X >= 0 && origin.Value.X + text.Bounds.Width <= window.Bounds.Width,
                $"{text.Name} at {origin.Value.X}, width {text.Bounds.Width}, window {window.Bounds.Width}");
            Assert.True(text.DesiredSize.Width <= text.Bounds.Width + 0.5, $"{text.Name} is cut");
        }
    }

    [AvaloniaFact]
    public void CompletionList_ShowsBoltMark()
    {
        using var ide = new TestIde();
        var window = ide.Show();
        var tab = window.Documents.Active!;
        TestIde.FocusEditor(window);
        TestIde.Type(window, "CreateC");
        Assert.True(tab.IsCompletionOpen);

        IEnumerable<string> RowTexts(string name)
        {
            var list = tab.CompletionList!;
            var data = list.CompletionData.First(d => d.Text == name);
            list.ScrollIntoView(data);
            TestIde.Pump();
            var row = list.ListBox!.GetRealizedContainers().OfType<ListBoxItem>().First(item => item.DataContext == data || item.Content == data);
            return row.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToList();
        }

        Assert.Contains("Bolt", RowTexts("CreateColorFilter"));
        Assert.DoesNotContain("Bolt", RowTexts("CreateCube"));
    }

    [AvaloniaFact]
    public void PaneHeadings_Present()
    {
        using var ide = new TestIde();
        var window = ide.Show();
        var headings = window.GetLogicalDescendants().OfType<TextBlock>()
            .Where(t => t.Classes.Contains("paneHeading"))
            .Select(t => (t.Text ?? "").ToUpperInvariant())
            .ToList();
        Assert.Contains("EXAMPLES", headings);
        Assert.Contains("HELP", headings);
        Assert.Contains("OUTPUT", headings);
    }

    // ---- The help page as drawn -----------------------------------------------------------------------------------

    /// <summary>A command page with a section heading, a link and a runnable block, in the help pane of a window.</summary>
    static HelpPane ShowHelpPage(TestIde ide)
    {
        ide.WriteFile("help/commands/Color.md",
            "Sets the colour. See [the loops](../language/loops.md).\n\n## Parameters\n\nThree numbers, like `red`; see `Cls`.\n\n```bb run\nColor 1,2,3\n```\n");
        var window = ide.Show(HelpFixture.Services(ide));
        window.HelpPane.FollowCursor = false;
        window.HelpPane.Show("command:Color");
        TestIde.Pump();
        return window.HelpPane;
    }

    static IEnumerable<T> Drawn<T>(HelpPane pane, string styleClass) where T : Control =>
        pane.MarkdownView.GetVisualDescendants().OfType<T>().Where(c => c.Classes.Contains(styleClass));

    static Color SheetColor(Control control, string name) =>
        ColorOf(AppLook.Current.Sheet.Color(name, AppLook.ThemeOf(control.ActualThemeVariant)));

    [AvaloniaFact]
    public void HelpPage_DrawnThroughTheStyles()
    {
        using var ide = new TestIde();
        var pane = ShowHelpPage(ide);
        var sheet = AppLook.Current.Sheet;

        var title = Drawn<TextBlock>(pane, "help-h1").Single(t => t.Text == "Color");
        Assert.Equal(sheet.Rule("h1", LookTheme.Light).FontSize, title.FontSize);
        Assert.Equal(24, title.FontSize);
        Assert.Equal(24 * 1.2, title.LineHeight, 3);
        // Text takes body's line height (1.55 of 14px) from the page, as CSS's line-height is inherited.
        Assert.Equal(14 * 1.55, Drawn<TextBlock>(pane, "help-p").First().LineHeight, 3);
        Assert.Equal(SheetColor(title, "--text-strong"), BrushColor(title.Foreground));

        var heading = Drawn<TextBlock>(pane, "help-h2").Single();
        Assert.Equal("PARAMETERS", string.Concat(heading.Inlines!.OfType<Run>().Select(r => r.Text)));
        Assert.Equal(12, heading.FontSize);
        Assert.Equal(SheetColor(heading, "--text-muted"), BrushColor(heading.Foreground));

        var signature = Drawn<Border>(pane, "help-signature").Single();
        Assert.Equal(SheetColor(signature, "--code"), BrushColor(signature.Background));
        Assert.Contains("Color", signature.GetVisualDescendants().OfType<SelectableTextBlock>().Single().Inlines!.Select(i => (i as Run)?.Text));

        // Run and "Open in a new tab" in a row above the code; nothing under it.
        var code = Drawn<Border>(pane, "help-pre").Single();
        var run = pane.MarkdownView.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == "Run");
        var open = pane.MarkdownView.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == "Open in a new tab");
        Assert.Contains("run", run.Classes);
        Assert.True(window(pane).TryFindResource("Look.accent", run.ActualThemeVariant, out var accent));
        Assert.Equal(BrushColor(accent), BrushColor(run.Background));
        Assert.Same(run.Parent, open.Parent);
        var row = (Control)run.Parent!;
        Assert.Same(row.Parent, code.Parent);
        var block = (Panel)code.Parent!;
        Assert.True(block.Children.IndexOf(row) < block.Children.IndexOf(code));
        Assert.Empty(code.GetVisualDescendants().OfType<Button>());
        Assert.True(run.TranslatePoint(new Point(0, run.Bounds.Height), code)!.Value.Y <= 0);

        var link = Drawn<TextBlock>(pane, "help-a").Single(t => t.Text == "the loops");
        Assert.Equal(SheetColor(link, "--link"), BrushColor(link.Foreground));
        Assert.Equal(Drawn<TextBlock>(pane, "help-p").First().FontSize, link.FontSize);

        // Inline code and a command's name are in the code font; the name is still in the link colour.
        var codeFont = AppLook.Current.Font("--font-code");
        var inline = Drawn<TextBlock>(pane, "help-p").SelectMany(t => t.Inlines!.OfType<Run>()).Single(r => r.Text == "red");
        Assert.Contains("help-code", inline.Classes);
        Assert.Equal(codeFont, inline.FontFamily);
        var command = Drawn<TextBlock>(pane, "help-a").Single(t => t.Text == "Cls");
        Assert.Equal(codeFont, command.FontFamily);
        Assert.Equal(SheetColor(command, "--link"), BrushColor(command.Foreground));

        // The code block's lines are pre's line height, from the Border around the code.
        var codeText = code.GetVisualDescendants().OfType<SelectableTextBlock>().Single();
        Assert.Equal(13 * 1.55, codeText.LineHeight, 3);
        Assert.Equal(13, codeText.FontSize);

        static Avalonia.Controls.TopLevel window(HelpPane pane) => Avalonia.Controls.TopLevel.GetTopLevel(pane)!;
    }

    /// <summary>The help view sets no look value itself: its controls carry the classes of help.css's rules.</summary>
    [Fact]
    public void MarkdownView_SetsNoLookValues()
    {
        var file = Path.Combine(PictureTests.RepositoryRoot(), "tools", "Bolt.Ide", "Help", "MarkdownView.cs");
        var text = File.ReadAllText(file);
        foreach (var setter in new[] { "FontSize =", "FontWeight =", "Foreground =", "Background", "Padding =", "Margin =", "CornerRadius", "Spacing =", "FontFamily =", "AppLook.Current.Font" })
            Assert.DoesNotContain(setter, text);
    }

    [AvaloniaFact]
    public void HelpPage_RedrawsOnThemeSwitch()
    {
        using var ide = new TestIde();
        var pane = ShowHelpPage(ide);
        try
        {
            SetTheme(ThemeVariant.Light);
            Assert.Equal(ColorOf(AppLook.Current.Sheet.Color("--text-strong", LookTheme.Light)),
                BrushColor(Drawn<TextBlock>(pane, "help-h1").Single().Foreground));

            SetTheme(ThemeVariant.Dark);    // no Render, no Redraw from here

            var title = Drawn<TextBlock>(pane, "help-h1").Single();
            Assert.Equal(ColorOf(AppLook.Current.Sheet.Color("--text-strong", LookTheme.Dark)), BrushColor(title.Foreground));
            var code = Drawn<Border>(pane, "help-pre").Single().GetVisualDescendants().OfType<SelectableTextBlock>().Single();
            var command = code.Inlines!.OfType<Run>().First(r => r.Text == "Color");
            Assert.Equal(BrushColor(Palette.For(ThemeVariant.Dark).Command), BrushColor(command.Foreground));
        }
        finally
        {
            SetTheme(ThemeVariant.Default);
        }
    }

    [AvaloniaFact]
    public void HelpBar_AsDrawn()
    {
        using var ide = new TestIde();
        var pane = ShowHelpPage(ide);

        foreach (var button in new[] { pane.BackButton, pane.ForwardButton })
        {
            Assert.Equal(28, button.Bounds.Width, 0.5);
            Assert.Equal(28, button.Bounds.Height, 0.5);
        }
        Assert.Equal(28, pane.SearchBox.Bounds.Height, 0.5);

        pane.FollowCursor = true;
        TestIde.Pump();
        var presenter = pane.FollowToggle.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>()
            .First(p => p.Name == "PART_ContentPresenter");
        Assert.True(pane.TryFindResource("Look.selected", pane.ActualThemeVariant, out var selected));
        Assert.Equal(BrushColor(selected), BrushColor(presenter.Background));

        pane.FollowCursor = false;
        TestIde.Pump();
        Assert.NotEqual(BrushColor(selected), BrushColor(presenter.Background));
    }

    [AvaloniaFact]
    public void Uppercase_And_VariantFor()
    {
        Assert.True(AppLook.Current.Uppercase("h2", ThemeVariant.Light));
        Assert.True(AppLook.Current.Uppercase("h2", ThemeVariant.Dark));
        Assert.False(AppLook.Current.Uppercase("h1", ThemeVariant.Light));
        Assert.False(AppLook.Current.Uppercase(".crumbs", ThemeVariant.Dark));
        Assert.Equal(ThemeVariant.Light, AppLook.VariantFor("Light"));
        Assert.Equal(ThemeVariant.Dark, AppLook.VariantFor("Dark"));
        Assert.Equal(ThemeVariant.Default, AppLook.VariantFor("System"));
        Assert.Equal(ThemeVariant.Default, AppLook.VariantFor("nonsense"));
        Assert.Equal(LookTheme.Dark, AppLook.ThemeOf(ThemeVariant.Dark));
        Assert.Equal(LookTheme.Light, AppLook.ThemeOf(ThemeVariant.Default));
        Assert.Equal(LookTheme.Light, AppLook.ThemeOf(null));
    }
}
