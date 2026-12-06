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
            Assert.Equal(PrintColour(ThemeVariant.Light), EditorColourOfPrint(tab));

            window.ThemeDarkItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            TestIde.Pump();
            // The editor drew its lines again in the dark syntax colours, with no call from the window.
            Assert.Equal(PrintColour(ThemeVariant.Dark), EditorColourOfPrint(tab));
            Assert.NotEqual(PrintColour(ThemeVariant.Light), PrintColour(ThemeVariant.Dark));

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

    /// <summary>The colour the editor draws "Print" in (the first word of its first line), as its visual line has it.</summary>
    static Color? EditorColourOfPrint(DocumentTab tab)
    {
        var textView = tab.Editor.TextArea.TextView;
        textView.EnsureVisualLines();
        var line = textView.GetOrConstructVisualLine(tab.Editor.Document.GetLineByNumber(1));
        return BrushColor(line.Elements.First(e => e.RelativeTextOffset == 0).TextRunProperties.ForegroundBrush);
    }

    static Color? PrintColour(ThemeVariant variant) =>
        BrushColor(Highlighter.Runs("Print 1", Palette.For(variant), CommandCatalog.Default).First().Foreground);

    [AvaloniaFact]
    public void HelpStyles_OnePerRule()
    {
        string[] selectors = ["body", "h1", "h2", "h3", "p", "a", "code", "pre", "li", "table", "th", "td", ".crumbs", ".mark", ".signature", ".run"];
        AppLook.Current.Apply(Application.Current!);
        var styles = AppLook.AppliedHelpStyles(Application.Current!);
        Assert.NotNull(styles);
        Assert.Single(Application.Current!.Styles, s => ReferenceEquals(s, styles));
        Assert.Equal(selectors, AppLook.HelpSelectors);
        Assert.Equal(selectors.Length, styles.Count);
        for (var i = 0; i < selectors.Length; i++)
        {
            var rule = Assert.IsAssignableFrom<Styles>(styles[i]);
            foreach (var style in rule.OfType<Style>())
                Assert.Matches(@"\.help-" + selectors[i].TrimStart('.') + @"(:nth-child\(1\))?$", style.Selector?.ToString());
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

    [AvaloniaFact]
    public void NameOfTheWrongKind_WindowKeepsTheBuiltInColour()
    {
        using var ide = new TestIde();
        var file = ide.WriteFile("help.css", ":root{--chrome: red}");
        var look = new AppLook(StyleSheet.Load(file, out var problem), problem);
        Assert.NotNull(problem);
        look.Apply(Application.Current!);
        try
        {
            var window = ide.Show(ide.NewServices(Settings.Load(ide.SettingsPath), look: look));
            Assert.Equal(problem, window.StatusMessage.Text);
            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                SetTheme(variant);
                Assert.True(window.TryFindResource("Look.chrome", window.ActualThemeVariant, out var chrome));
                Assert.Equal(ColorOf(StyleSheet.BuiltIn.Color("--chrome", AppLook.ThemeOf(variant))), BrushColor(chrome));
                Assert.True(window.TryFindResource("Look.font-code", window.ActualThemeVariant, out var font));
                Assert.IsType<FontFamily>(font);
                Assert.Equal(BrushColor(chrome), BrushColor(window.Background));
            }
        }
        finally
        {
            AppLook.Current.Apply(Application.Current!);
            SetTheme(ThemeVariant.Default);
        }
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

    /// <summary>Lines of C# outside Look/ that may set a look property: content colouring and the user's text size.
    /// (File, a piece of the line.)</summary>
    static readonly (string File, string Line)[] LookSettersAllowed =
    [
        ("Highlighter.cs", "{ Foreground = span.Brush }"),          // a run of code in its syntax colour (help pages)
        ("ParameterHint.cs", "{ FontWeight = FontWeight.Bold }"),    // the parameter being typed, in bold
        ("DocumentSet.cs", "settings.FontSize = size;"),            // View > Larger/Smaller Text: the user's size
        ("DocumentSet.cs", "tab.Editor.FontSize = size;"),
        ("DocumentTab.cs", "FontSize = fontSize,"),                 // a new editor in the user's size
    ];

    /// <summary>The window's C# outside Look/ sets no look value: no thickness, spacing, opacity, font size or weight,
    /// corner radius, foreground or background, except <see cref="LookSettersAllowed"/>.</summary>
    [Fact]
    public void CSharp_OutsideLook_SetsNoLookValues()
    {
        var ide = Path.Combine(PictureTests.RepositoryRoot(), "tools", "Bolt.Ide");
        var lookFolder = Path.Combine(ide, "Look") + Path.DirectorySeparatorChar;
        var files = Directory.EnumerateFiles(ide, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.StartsWith(lookFolder, StringComparison.OrdinalIgnoreCase))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .ToList();
        Assert.Contains(files, f => f.EndsWith("Dialogs.cs"));
        var setter = new System.Text.RegularExpressions.Regex(
            @"new (Avalonia\.)?Thickness\(|\b(Spacing|Opacity|FontSize|FontWeight|Foreground|Background) =|\bCornerRadius\b");
        var problems = new List<string>();
        var used = new HashSet<(string, string)>();
        foreach (var file in files)
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].TrimStart().StartsWith("//", StringComparison.Ordinal) || !setter.IsMatch(lines[i]))
                    continue;
                var allowed = LookSettersAllowed.FirstOrDefault(a => Path.GetFileName(file) == a.File && lines[i].Contains(a.Line));
                if (allowed.File is null)
                    problems.Add($"{Path.GetRelativePath(ide, file)}:{i + 1}: {lines[i].Trim()}");
                else
                    used.Add(allowed);
            }
        }
        Assert.Empty(problems);
        Assert.Equal(LookSettersAllowed.Length, used.Count);    // no stale entries
    }

    [AvaloniaFact]
    public void Dialog_TakesItsMeasuresFromTheStyles()
    {
        var dialog = WindowDialogs.Build("Save changes?", ["Save", "Don't save", "Cancel"], out var buttons);
        dialog.Show();
        try
        {
            TestIde.Pump();
            Assert.Contains("dialog", dialog.Classes);
            Assert.Equal(320, dialog.MinWidth);
            var body = Assert.IsType<StackPanel>(dialog.Content);
            Assert.Equal(new Thickness(16), body.Margin);
            Assert.Equal(16, body.Spacing);
            Assert.Equal(480, body.Children.OfType<TextBlock>().Single().MaxWidth);
            var row = (StackPanel)buttons[0].Parent!;
            Assert.Equal(8, row.Spacing);
            Assert.All(buttons, b => Assert.Equal(80, b.MinWidth));
            Assert.True(buttons[0].IsDefault);
            Assert.True(buttons[^1].IsCancel);
        }
        finally
        {
            dialog.Close();
        }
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

    static T Part<T>(Control control, string name) where T : Control =>
        control.GetVisualDescendants().OfType<T>().First(c => c.Name == name);

    /// <summary>Fluent draws a selected row and selected text in its accent, amber in the dark theme, under light text.
    /// Here they take the selection colour and the strong text colour.</summary>
    [AvaloniaFact]
    public void SelectedRows_TakeTheSelectionColour_InTheDarkTheme()
    {
        using var ide = new TestIde();
        var window = ide.Show(HelpFixture.Services(ide));
        try
        {
            SetTheme(ThemeVariant.Dark);
            Assert.True(window.TryFindResource("Look.selected", ThemeVariant.Dark, out var selected));
            Assert.True(window.TryFindResource("Look.text-strong", ThemeVariant.Dark, out var strong));

            var pane = window.HelpPane;
            pane.SearchText = "fl";
            TestIde.Pump();
            pane.SearchList.SelectedIndex = 0;
            TestIde.Pump();
            var hitRow = pane.SearchList.GetVisualDescendants().OfType<ListBoxItem>().First(i => i.IsSelected);
            var hitPresenter = Part<Avalonia.Controls.Presenters.ContentPresenter>(hitRow, "PART_ContentPresenter");
            Assert.Equal(BrushColor(selected), BrushColor(hitPresenter.Background));
            Assert.Equal(BrushColor(strong), BrushColor(hitPresenter.Foreground));

            window.OutputPane.AppendRange([("one", false), ("two", true)]);
            TestIde.Pump();
            foreach (var index in new[] { 0, 1 })
            {
                window.OutputPane.List.SelectedIndex = index;
                TestIde.Pump();
                var outputRow = window.OutputPane.List.GetVisualDescendants().OfType<ListBoxItem>().First(i => i.IsSelected);
                var outputPresenter = Part<Avalonia.Controls.Presenters.ContentPresenter>(outputRow, "PART_ContentPresenter");
                Assert.Equal(BrushColor(selected), BrushColor(outputPresenter.Background));
                // An error line on the chosen row: the error colour is below 4.5 on the selection colour.
                var text = outputRow.GetVisualDescendants().OfType<TextBlock>().First();
                Assert.Equal(BrushColor(strong), BrushColor(text.Foreground));
            }

            var editor = window.Documents.Active!.Editor;
            Assert.Equal(BrushColor(selected), BrushColor(editor.TextArea.SelectionBrush));
            Assert.Equal(BrushColor(strong), BrushColor(editor.TextArea.SelectionForeground));
            Assert.Equal(BrushColor(selected), BrushColor(pane.SearchBox.SelectionBrush));
            Assert.Equal(BrushColor(strong), BrushColor(pane.SearchBox.SelectionForegroundBrush));
        }
        finally
        {
            SetTheme(ThemeVariant.Default);
        }
    }

    /// <summary>Colours that live in template parts: the active tab's top line, the chosen part of the Debug/Release
    /// switch, the chosen example, the completion list's outline.</summary>
    [AvaloniaFact]
    public void TemplateParts_TakeTheSheetColours()
    {
        using var ide = new TestIde();
        var window = ide.Show(HelpFixture.Services(ide));
        foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            try
            {
                SetTheme(variant);
                Color Sheet(string name) => ColorOf(AppLook.Current.Sheet.Color(name, AppLook.ThemeOf(variant)));

                var tab = window.DocumentTabs.GetVisualDescendants().OfType<TabItem>().First(t => t.IsSelected);
                Assert.Equal(Sheet("--accent"), BrushColor(Part<Border>(tab, "PART_SelectedPipe").Background));

                Assert.True(window.DebugButton.IsChecked);
                Assert.Equal(Sheet("--selected"),
                    BrushColor(Part<Avalonia.Controls.Presenters.ContentPresenter>(window.DebugButton, "PART_ContentPresenter").Background));

                var tree = window.ExamplesPane.Tree;
                var row = tree.GetVisualDescendants().OfType<TreeViewItem>().First(i => i.Classes.Contains("exampleEntry"));
                tree.SelectedItem = row;
                TestIde.Pump();
                Assert.Equal(Sheet("--selected"), BrushColor(Part<Border>(row, "PART_LayoutRoot").Background));

                var editorTab = window.Documents.Active!;
                TestIde.FocusEditor(window);
                TestIde.Type(window, "CreateC");
                Assert.True(editorTab.IsCompletionOpen);
                var listBox = editorTab.CompletionList!.ListBox!;
                Assert.Equal(Sheet("--line"), BrushColor(Part<Border>(listBox, "border").BorderBrush));
                TestIde.Press(window, Avalonia.Input.Key.Escape);
                editorTab.Editor.Document.Text = "";
                TestIde.Pump();
            }
            finally
            {
                SetTheme(ThemeVariant.Default);
            }
        }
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
        foreach (var setter in new[] { "FontSize =", "FontWeight =", "Foreground =", "Background", "Padding =", "Margin =", "CornerRadius", "Spacing =", "FontFamily =", "AppLook.Current.Font", "MinWidth =" })
            Assert.DoesNotContain(setter, text);
        // Grid columns are Auto or *, never a number of pixels.
        Assert.DoesNotMatch(@"ColumnDefinitions\(""[^""]*\d", text);
    }

    /// <summary>A list right under a heading starts at the page's gap, as a paragraph would: the first item takes no
    /// li margin-top, the others do.</summary>
    [AvaloniaFact]
    public void HelpPage_FirstListItem_SitsAtTheGap()
    {
        using var ide = new TestIde();
        ide.WriteFile("help/language/lists.md", "# Lists\n\n## Bullets\n\n- one\n- two\n\n## Words\n\nA paragraph.\n");
        var window = ide.Show(HelpFixture.Services(ide));
        window.HelpPane.FollowCursor = false;
        window.HelpPane.Show("language/lists");
        TestIde.Pump();
        var pane = window.HelpPane;
        var sheet = AppLook.Current.Sheet;

        var items = Drawn<Border>(pane, "help-li").ToList();
        Assert.Equal(2, items.Count);
        Assert.Equal(0, items[0].Margin.Top);
        Assert.Equal(sheet.Rule("li", LookTheme.Light).MarginTop, items[1].Margin.Top);

        double Below(Control heading, Control next) =>
            next.TranslatePoint(new Point(0, 0), pane)!.Value.Y - heading.TranslatePoint(new Point(0, heading.Bounds.Height), pane)!.Value.Y;
        var headings = Drawn<TextBlock>(pane, "help-h2").ToList();
        var paragraph = Drawn<TextBlock>(pane, "help-p").Last();    // "A paragraph."
        Assert.Equal(sheet.Rule("body", LookTheme.Light).Gap!.Value, Below(headings[1], paragraph), 0.5);
        Assert.Equal(Below(headings[1], paragraph), Below(headings[0], items[0]), 0.5);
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
