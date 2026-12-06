namespace Bolt.Ide.Tests.Ui;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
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
