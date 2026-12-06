using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

/// <summary>The reader of the style sheet subset: names per theme, rules, warnings, fallback to the built-in copy.</summary>
public class StyleSheetTests
{
    const string Clean = "/* top */\n:root { --a: #112233; --f: Inter, sans-serif; }\n"
        + "@media (prefers-color-scheme: dark) { :root { --a: #445566; } }\n"
        + "h1 { color: var(--a); font-size: 24px; }\n";

    [Fact]
    public void NamedValues_LightAndDark()
    {
        var sheet = StyleSheet.Parse(":root{--a:#112233} @media (prefers-color-scheme: dark){:root{--a:#445566}}");
        Assert.Equal(new Rgb(0x11, 0x22, 0x33), sheet.Color("--a", LookTheme.Light));
        Assert.Equal(new Rgb(0x44, 0x55, 0x66), sheet.Color("--a", LookTheme.Dark));
        Assert.Empty(sheet.Warnings);
    }

    [Fact]
    public void Dark_FallsBackToLight()
    {
        var sheet = StyleSheet.Parse(":root{--a:#112233}");
        Assert.Equal(new Rgb(0x11, 0x22, 0x33), sheet.Color("--a", LookTheme.Dark));
        Assert.True(sheet.Has("--a", LookTheme.Dark));
    }

    [Fact]
    public void Rule_ReadsEveryProperty()
    {
        var sheet = StyleSheet.Parse(":root{--f:Inter, sans-serif; --c:#102030}\n"
            + "h2 { color: #010203; background: var(--c); border-color: #0A0B0C; border-radius: 6px; font-family: var(--f);"
            + " font-size: 13.5px; font-weight: 600; line-height: 1.55; letter-spacing: 1px; text-transform: uppercase;"
            + " padding: 4px 8px; margin-top: 3px; gap: 12px; }");
        var r = sheet.Rule("h2", LookTheme.Light);
        Assert.Empty(sheet.Warnings);
        Assert.Equal(new Rgb(1, 2, 3), r.Color);
        Assert.Equal(new Rgb(0x10, 0x20, 0x30), r.Background);
        Assert.Equal(new Rgb(10, 11, 12), r.BorderColor);
        Assert.Equal(6, r.BorderRadius);
        Assert.Equal("Inter, sans-serif", r.FontFamily);
        Assert.Equal(13.5, r.FontSize);
        Assert.Equal(600, r.FontWeight);
        Assert.Equal(1.55, r.LineHeight);
        Assert.Equal(1, r.LetterSpacing);
        Assert.True(r.Uppercase);
        Assert.Equal(new Box(4, 8, 4, 8), r.Padding);
        Assert.Equal(3, r.MarginTop);
        Assert.Equal(12, r.Gap);
    }

    [Fact]
    public void Rule_PaddingOneAndFourValues_TextTransformNone()
    {
        var sheet = StyleSheet.Parse("p { padding: 5px; text-transform: none; } td { padding: 1px 2px 3px 4px; }");
        Assert.Equal(new Box(5, 5, 5, 5), sheet.Rule("p", LookTheme.Light).Padding);
        Assert.False(sheet.Rule("p", LookTheme.Light).Uppercase);
        Assert.Equal(new Box(1, 2, 3, 4), sheet.Rule("td", LookTheme.Light).Padding);
    }

    [Fact]
    public void Rule_UnknownSelector_AllNulls()
    {
        Assert.Equal(new StyleRule(null, null, null, null, null, null, null, null, null, null, null, null, null),
            StyleSheet.Parse(Clean).Rule(".nothing", LookTheme.Light));
    }

    [Fact]
    public void Rule_DarkOverride()
    {
        var sheet = StyleSheet.Parse("h1 { color: #111111; font-size: 20px; }\n"
            + "@media (prefers-color-scheme: dark) { h1 { color: #EEEEEE; } }");
        Assert.Empty(sheet.Warnings);
        Assert.Equal(new Rgb(0x11, 0x11, 0x11), sheet.Rule("h1", LookTheme.Light).Color);
        Assert.Equal(new Rgb(0xEE, 0xEE, 0xEE), sheet.Rule("h1", LookTheme.Dark).Color);
        Assert.Equal(20, sheet.Rule("h1", LookTheme.Dark).FontSize);
    }

    [Fact]
    public void Rule_VarFollowsTheTheme()
    {
        var sheet = StyleSheet.Parse(":root{--a:#111111} @media (prefers-color-scheme: dark){:root{--a:#222222}} h1{color:var(--a)}");
        Assert.Equal(new Rgb(0x11, 0x11, 0x11), sheet.Rule("h1", LookTheme.Light).Color);
        Assert.Equal(new Rgb(0x22, 0x22, 0x22), sheet.Rule("h1", LookTheme.Dark).Color);
    }

    [Fact]
    public void Var_ResolvesAcrossNames()
    {
        var sheet = StyleSheet.Parse(":root{--a:var(--b); --b:var(--c); --c:#123456}");
        Assert.Equal(new Rgb(0x12, 0x34, 0x56), sheet.Color("--a", LookTheme.Light));
        Assert.Empty(sheet.Warnings);
    }

    [Fact]
    public void Var_Missing_WarnsAndUsesBuiltIn()
    {
        var sheet = StyleSheet.Parse(":root{--chrome:var(--nope)}\nh1{color:var(--nope)}");
        Assert.Equal(2, sheet.Warnings.Count);
        Assert.Equal(StyleSheet.BuiltIn.Color("--chrome", LookTheme.Light), sheet.Color("--chrome", LookTheme.Light));
        Assert.Null(sheet.Rule("h1", LookTheme.Light).Color);
    }

    [Fact]
    public void Var_Cycle_WarnsAndReturns()
    {
        var sheet = StyleSheet.Parse(":root{--a:var(--b); --b:var(--a); --self:var(--self)}");
        Assert.NotEmpty(sheet.Warnings);
        Assert.Equal(new Rgb(0x80, 0x80, 0x80), sheet.Color("--a", LookTheme.Light));
        Assert.Equal(new Rgb(0x80, 0x80, 0x80), sheet.Color("--self", LookTheme.Dark));
    }

    [Fact]
    public void ShortAndLowerCaseHex()
    {
        var sheet = StyleSheet.Parse(":root{--a:#abc; --b:#AABBCC; --c:#aabbcc}");
        Assert.Equal(sheet.Color("--b", LookTheme.Light), sheet.Color("--a", LookTheme.Light));
        Assert.Equal(sheet.Color("--b", LookTheme.Light), sheet.Color("--c", LookTheme.Light));
        Assert.Equal(new Rgb(0xAA, 0xBB, 0xCC), sheet.Color("--a", LookTheme.Light));
    }

    [Fact]
    public void CrlfBomAndBracesInComments_ReadTheSame()
    {
        var clean = StyleSheet.Parse(Clean);
        var mangled = StyleSheet.Parse("\uFEFF" + Clean.Replace("/* top */", "/* a { b } { */").Replace("\n", "\r\n"));
        Assert.Empty(clean.Warnings);
        Assert.Empty(mangled.Warnings);
        foreach (var theme in new[] { LookTheme.Light, LookTheme.Dark })
        {
            Assert.Equal(clean.Color("--a", theme), mangled.Color("--a", theme));
            Assert.Equal(clean.Text("--f", theme), mangled.Text("--f", theme));
            Assert.Equal(clean.Rule("h1", theme), mangled.Rule("h1", theme));
        }
    }

    [Fact]
    public void WarningsCarryTheLine()
    {
        var sheet = StyleSheet.Parse("h1 { color: #111111; }\n\ndiv { color: #222222; }\nh2 {\n float: left;\n}");
        Assert.Equal([3, 5], sheet.Warnings.Select(w => w.Line).ToArray());
    }

    [Theory]
    [InlineData("div { color: #111111; }")]
    [InlineData("h1 { float: left; }")]
    [InlineData("h1 { color: red; }")]
    [InlineData("h1 { font-size: 2em; }")]
    [InlineData("h1 { color: #111111;")]
    [InlineData("@import url(x);")]
    [InlineData("h1, h2 { }")]
    // Sizes outside what a page can show.
    [InlineData("body { font-size: 0px; }")]
    [InlineData("body { font-size: -12px; }")]
    [InlineData("body { font-size: 99999px; }")]
    [InlineData("h1 { font-size: 5.9px; }")]
    [InlineData("h1 { font-size: 97px; }")]
    [InlineData("body { line-height: 0; }")]
    [InlineData("body { line-height: 0.7; }")]
    [InlineData("body { line-height: 4.5; }")]
    [InlineData("pre { padding: -1px; }")]
    [InlineData("pre { padding: 4px -2px; }")]
    [InlineData("pre { padding: 201px 4px 4px 4px; }")]
    [InlineData("h2 { margin-top: -4px; }")]
    [InlineData("h2 { margin-top: 201px; }")]
    [InlineData("body { gap: -1px; }")]
    [InlineData("body { gap: 201px; }")]
    [InlineData(".mark { border-radius: -1px; }")]
    [InlineData(".mark { border-radius: 1000px; }")]
    [InlineData("h2 { letter-spacing: -6px; }")]
    [InlineData("h2 { letter-spacing: 21px; }")]
    [InlineData("h1 { font-weight: 50; }")]
    [InlineData("h1 { font-weight: 950; }")]
    [InlineData(":root { --s: -3px; } body { font-size: var(--s); }")]
    // A known name with a value of the wrong kind.
    [InlineData(":root { --chrome: red; }")]
    [InlineData(":root { --text: 12px; }")]
    [InlineData(":root { --font-code: #fff; }")]
    public void BadInput_WarnsNeverThrows(string css)
    {
        var sheet = StyleSheet.Parse(css);
        Assert.NotEmpty(sheet.Warnings);
    }

    [Fact]
    public void Sizes_AtTheEndsOfTheirRanges_Accepted()
    {
        var sheet = StyleSheet.Parse("body { font-size: 6px; line-height: 0.8; padding: 0px 200px; gap: 0px; }\n"
            + "h1 { font-size: 96px; line-height: 4; margin-top: 200px; font-weight: 100; letter-spacing: -5px; }\n"
            + "h2 { font-weight: 900; letter-spacing: 20px; margin-top: 0px; border-radius: 999px; }\n"
            + "pre { border-radius: 0px; gap: 200px; }");
        Assert.Empty(sheet.Warnings);
        Assert.Equal(6, sheet.Rule("body", LookTheme.Light).FontSize);
        Assert.Equal(96, sheet.Rule("h1", LookTheme.Light).FontSize);
        Assert.Equal(-5, sheet.Rule("h1", LookTheme.Light).LetterSpacing);
        Assert.Equal(999, sheet.Rule("h2", LookTheme.Light).BorderRadius);
    }

    [Fact]
    public void SizeOutOfRange_LeavesThePropertyUnset()
    {
        var sheet = StyleSheet.Parse("body { font-size: 0px; color: #111111; }");
        Assert.Null(sheet.Rule("body", LookTheme.Light).FontSize);
        Assert.Equal(new Rgb(0x11, 0x11, 0x11), sheet.Rule("body", LookTheme.Light).Color);
    }

    [Fact]
    public void Load_SizeOutOfRange_ProblemAndBuiltInSize()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "body{font-size:0px}");
            var sheet = StyleSheet.Load(path, out var problem);
            Assert.Equal("help.css: 1 problems, built-in values used where needed", problem);
            Assert.Equal(StyleSheet.BuiltIn.Rule("body", LookTheme.Light).FontSize, sheet.Rule("body", LookTheme.Light).FontSize);
            Assert.Equal(14, sheet.Rule("body", LookTheme.Light).FontSize);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("--chrome", "red", "colour")]
    [InlineData("--text", "12px", "colour")]
    [InlineData("--font-code", "#fff", "font list")]
    public void KnownName_WrongKind_WarnsAndKeepsBuiltIn(string name, string value, string kind)
    {
        var sheet = StyleSheet.Parse($":root {{ {name}: {value}; }}");
        var warning = Assert.Single(sheet.Warnings);
        Assert.Contains(name, warning.Text);
        Assert.Contains(kind, warning.Text);
        Assert.False(sheet.Has(name, LookTheme.Light));
        Assert.Equal(StyleSheet.BuiltIn.Text(name, LookTheme.Dark), sheet.Text(name, LookTheme.Dark));
    }

    [Fact]
    public void UnknownName_AnyKind_NoWarning()
    {
        var sheet = StyleSheet.Parse(":root { --mine: red; --size: 12px; --c: #fff; }");
        Assert.Empty(sheet.Warnings);
        Assert.Equal("red", sheet.Text("--mine", LookTheme.Light));
        Assert.Equal(NameKind.Font, sheet.Kind("--mine", LookTheme.Light));
        Assert.Equal(NameKind.Size, sheet.Kind("--size", LookTheme.Light));
        Assert.Equal(12, sheet.Number("--size", LookTheme.Light));
        Assert.Equal(NameKind.Colour, sheet.Kind("--chrome", LookTheme.Light));
    }

    [Fact]
    public void EmptyText_NoWarnings()
    {
        Assert.Empty(StyleSheet.Parse("").Warnings);
        Assert.Empty(StyleSheet.Parse("  \n /* only a comment */ ").Warnings);
    }

    [Fact]
    public void HugeInput_DoesNotThrow()
    {
        var sheet = StyleSheet.Parse(new string('{', 1_000_000));
        Assert.NotEmpty(sheet.Warnings);
    }

    [Fact]
    public void Load_MissingFile()
    {
        var sheet = StyleSheet.Load(Path.Combine(Path.GetTempPath(), "bolt-no-such-dir", "help.css"), out var problem);
        Assert.Equal("help.css: not found, built-in values used", problem);
        Assert.Equal(StyleSheet.BuiltIn.Color("--accent", LookTheme.Dark), sheet.Color("--accent", LookTheme.Dark));
        StyleSheet.Load(null, out var none);
        Assert.Equal("help.css: not found, built-in values used", none);
    }

    [Fact]
    public void Load_UnreadableFile_SaysSo()
    {
        // A folder where the file should be: it exists, but cannot be read as a file.
        var folder = Path.Combine(Path.GetTempPath(), "bolt-help-css-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var sheet = StyleSheet.Load(folder, out var problem);
            Assert.Equal("help.css: not found, built-in values used", problem);
            File.WriteAllText(Path.Combine(folder, "help.css"), "body{}");
            if (OperatingSystem.IsWindows())    // a file held open by another with no sharing
            using (File.Open(Path.Combine(folder, "help.css"), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                StyleSheet.Load(Path.Combine(folder, "help.css"), out var locked);
                Assert.Equal("help.css: cannot be read, built-in values used", locked);
            }
            Assert.Equal(StyleSheet.BuiltIn.Color("--accent", LookTheme.Dark), sheet.Color("--accent", LookTheme.Dark));
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    [Fact]
    public void Load_PartialFile_FilledFromBuiltIn()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, ":root{--chrome:#000000}");
            var sheet = StyleSheet.Load(path, out var problem);
            Assert.Null(problem);
            Assert.Equal(new Rgb(0, 0, 0), sheet.Color("--chrome", LookTheme.Light));
            Assert.Equal(StyleSheet.BuiltIn.Color("--accent", LookTheme.Light), sheet.Color("--accent", LookTheme.Light));
            Assert.Equal(StyleSheet.BuiltIn.Rule("h2", LookTheme.Dark), sheet.Rule("h2", LookTheme.Dark));
            Assert.Contains("--accent", sheet.Names);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Load_FileWithWarnings_SaysHowMany()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "div { color: #000000; }\nh1 { float: left; }\n");
            var sheet = StyleSheet.Load(path, out var problem);
            Assert.Equal("help.css: 2 problems, built-in values used where needed", problem);
            Assert.Equal(2, sheet.Warnings.Count);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Contrast_Ratio()
    {
        Assert.Equal(21, Contrast.Ratio(new Rgb(0, 0, 0), new Rgb(255, 255, 255)), 0.01);
        Assert.Equal(4.48, Contrast.Ratio(new Rgb(0x77, 0x77, 0x77), new Rgb(255, 255, 255)), 0.01);
        Assert.Equal(1, Contrast.Ratio(new Rgb(9, 9, 9), new Rgb(9, 9, 9)), 0.0001);
    }
}
