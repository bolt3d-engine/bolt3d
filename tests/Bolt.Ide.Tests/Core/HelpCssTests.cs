using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

/// <summary>The shipped docs/help/help.css: inside the subset, complete, and readable in both themes.</summary>
public class HelpCssTests
{
    static readonly string file = Path.Combine(ScannerTests.RepoRoot(), "docs", "help", "help.css");

    static readonly string[] allNames =
    [
        "--chrome", "--panel", "--editor", "--code", "--popup", "--line", "--text", "--text-strong", "--text-muted",
        "--editor-text", "--line-number", "--current-line", "--selected", "--accent", "--on-accent", "--link", "--key",
        "--syntax-keyword", "--syntax-command", "--syntax-bolt", "--syntax-name", "--syntax-string", "--syntax-number",
        "--syntax-comment", "--syntax-label", "--error", "--not-implemented", "--font-text", "--font-code",
    ];

    static readonly string[] syntax =
    [
        "--syntax-keyword", "--syntax-command", "--syntax-bolt", "--syntax-name", "--syntax-string", "--syntax-number",
        "--syntax-comment", "--syntax-label",
    ];

    static string Normal(string s) => s.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n');

    [Fact]
    public void ShippedFile_HasNoWarnings()
    {
        var sheet = StyleSheet.Parse(File.ReadAllText(file));
        Assert.Empty(sheet.Warnings);
    }

    [Theory]
    [InlineData(LookTheme.Light)]
    [InlineData(LookTheme.Dark)]
    public void ShippedFile_HasEveryName(LookTheme theme)
    {
        var sheet = StyleSheet.Parse(File.ReadAllText(file));
        Assert.Equal(29, allNames.Length);
        foreach (var name in allNames) Assert.True(sheet.Has(name, theme), $"{name} is missing in {theme}");
    }

    [Fact]
    public void EmbeddedCopy_EqualsFile() =>
        Assert.Equal(Normal(File.ReadAllText(file)), Normal(StyleSheet.BuiltInText));

    [Fact]
    public void ShippedFile_StylesEveryHelpPart()
    {
        var sheet = StyleSheet.Parse(File.ReadAllText(file));
        foreach (var selector in new[] { "body", "h1", "h2", "h3", "a", "code", "pre", "li", "th", "td", ".crumbs", ".mark", ".signature", ".run" })
            Assert.NotEqual(sheet.Rule("p", LookTheme.Light), sheet.Rule(selector, LookTheme.Light));
        Assert.True(sheet.Rule("h2", LookTheme.Dark).Uppercase);
        Assert.Equal(new Box(4, 16, 4, 0), sheet.Rule("td", LookTheme.Light).Padding);
    }

    public static IEnumerable<object[]> Pairs()
    {
        string[][] fixedPairs =
        [
            ["--text", "--chrome"], ["--text", "--panel"], ["--text-muted", "--chrome"], ["--text-muted", "--panel"],
            ["--text-strong", "--panel"], ["--text-strong", "--selected"], ["--text", "--popup"],
            ["--editor-text", "--editor"], ["--editor-text", "--code"], ["--editor-text", "--current-line"],
            ["--line-number", "--editor"], ["--on-accent", "--accent"], ["--link", "--panel"], ["--key", "--chrome"],
            ["--error", "--panel"],
            // The brand word on the menu bar; the completion list (Bolt mark, muted kind, chosen row, current row).
            ["--link", "--chrome"], ["--syntax-bolt", "--popup"], ["--syntax-bolt", "--selected"], ["--text", "--selected"],
            ["--text-muted", "--popup"], ["--text-muted", "--current-line"],
            // (--text-strong on --selected, above, is also every selected row and selected text: lists, text boxes and
            // the editor.)
        ];
        var pairs = fixedPairs.ToList();
        foreach (var s in syntax.Append("--error").Append("--not-implemented"))
        {
            pairs.Add([s, "--editor"]);
            pairs.Add([s, "--current-line"]);
        }
        foreach (var s in syntax) pairs.Add([s, "--code"]);
        foreach (var theme in new[] { LookTheme.Light, LookTheme.Dark })
            foreach (var p in pairs)
                yield return [theme, p[0], p[1]];
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void Contrast_AtLeast4_5(LookTheme theme, string text, string background)
    {
        var sheet = StyleSheet.Parse(File.ReadAllText(file));
        double ratio = Contrast.Ratio(sheet.Color(text, theme), sheet.Color(background, theme));
        Assert.True(ratio >= 4.5, $"{theme}: {text} on {background} is {ratio:0.00}:1");
    }

    /// <summary>"F5" on the Run button: the on-accent colour at 85% opacity (Controls.axaml, TextBlock.shortcut),
    /// blended over the accent, then measured.</summary>
    [Theory]
    [InlineData(LookTheme.Light)]
    [InlineData(LookTheme.Dark)]
    public void Contrast_ShortcutOnRun_AtLeast4_5(LookTheme theme)
    {
        const double opacity = 0.85;
        var sheet = StyleSheet.Parse(File.ReadAllText(file));
        Rgb text = sheet.Color("--on-accent", theme), accent = sheet.Color("--accent", theme);
        static byte Mix(byte over, byte under) => (byte)Math.Round(over * opacity + under * (1 - opacity));
        var blended = new Rgb(Mix(text.R, accent.R), Mix(text.G, accent.G), Mix(text.B, accent.B));
        double ratio = Contrast.Ratio(blended, accent);
        Assert.True(ratio >= 4.5, $"{theme}: F5 on Run is {ratio:0.00}:1");
    }
}
