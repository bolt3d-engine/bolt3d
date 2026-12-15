using Bolt.Tests.Ui;
using Bolt.Ui;

namespace Bolt.Tests.Text;

/// <summary>The GUI's bundled font (Inter, regular and semi-bold): it loads at a size, and a theme reaches it by the name
/// <c>gui</c> (or <c>gui-semibold</c>) or by its family name, before a font file or an installed font of that name.</summary>
[Collection("GraphicsDevice")]
public sealed class GuiFontTests
{
    const string Sample = "Options WWW 0123";

    [Fact]
    public void The_GUI_font_loads_at_a_size()
    {
        using var t = new GuiTesting();
        using var regular = Font.LoadGui(16);
        using var semibold = Font.LoadGui(16, semibold: true);
        Assert.Equal(16, regular.Size);
        Assert.Equal(16, semibold.Size);
        Assert.True(regular.MeasureText("Options").X > 0);
        Assert.True(semibold.MeasureText("Options").X > 0);
        // Two weights, and neither is the built-in font.
        Assert.NotEqual(regular.MeasureText(Sample), semibold.MeasureText(Sample));
        using var builtin = Font.LoadBuiltIn(16);
        Assert.NotEqual(builtin.MeasureText(Sample), regular.MeasureText(Sample));
    }

    // The names match in any case, as the family names do.
    [Theory]
    [InlineData("gui", 18, false)]
    [InlineData("gui-semibold", 18, true)]
    [InlineData("GUI", 16, false)]
    [InlineData("Gui-SemiBold", 15, true)]
    public void The_theme_name_gui_is_the_embedded_font(string name, float size, bool semibold)
    {
        using var t = new GuiTesting();
        t.Gui.Theme = Theme.Parse($"font = {name} {size}");
        AssertResolvesToGui(t, size, semibold);
    }

    // The embedded fonts' licences reach every build of a program referencing Bolt (this test project is one), not
    // only an app made by bolt export: Inter's OFL must go with the font.
    [Theory]
    [InlineData("Inter.LICENSE.txt", "SIL Open Font License")]
    [InlineData("ProggyClean.LICENSE.txt", "Tristan Grimmer")]
    public void The_embedded_fonts_licences_are_in_the_build_output(string file, string text)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "licenses", file);
        Assert.True(File.Exists(path), $"{path} is missing");
        Assert.Contains(text, File.ReadAllText(path));
    }

    [Fact]
    public void The_embedded_font_bytes_are_read_once()
    {
        // A re-bake (a new size, or a new device) reuses the bytes instead of copying the resource again.
        Assert.Same(Font.GuiFontData(semibold: false), Font.GuiFontData(semibold: false));
        Assert.Same(Font.GuiFontData(semibold: true), Font.GuiFontData(semibold: true));
        Assert.Same(Font.BuiltInFontData(), Font.BuiltInFontData());
        Assert.NotSame(Font.GuiFontData(semibold: false), Font.GuiFontData(semibold: true));
    }

    [Theory]
    [InlineData("Inter", false)]
    [InlineData("Inter SemiBold", true)]
    public void The_family_name_finds_the_embedded_font_before_a_file_or_system_one(string family, bool semibold)
    {
        string folder = Directory.CreateTempSubdirectory("gui-font-").FullName;
        try
        {
            // A file of the family's name beside the theme: it is ProggyClean, so using it would show.
            using (var proggy = typeof(Font).Assembly.GetManifestResourceStream("Bolt.ProggyClean.ttf")!)
            using (var file = File.Create(Path.Combine(folder, family)))
                proggy.CopyTo(file);
            string theme = Path.Combine(folder, "theme.txt");
            File.WriteAllText(theme, $"font = {family} 16\n");
            using var t = new GuiTesting();
            t.Gui.Theme = Theme.Load(theme);
            AssertResolvesToGui(t, 16, semibold);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Theory, InlineData("builtin"), InlineData("BuiltIn")]
    public void The_name_builtin_is_still_ProggyClean(string name)
    {
        using var t = new GuiTesting();
        t.Gui.Theme = Theme.Parse($"font = {name} 16");
        t.Run(g =>
        {
            int pixels = (int)MathF.Round(16 * g.Scale);
            using var builtin = Font.LoadBuiltIn(pixels);
            Assert.Equal(builtin.MeasureText(Sample), g.FontOf("label", null).MeasureText(Sample));
        });
    }

    static void AssertResolvesToGui(GuiTesting t, float size, bool semibold)
    {
        t.Run(g =>
        {
            int pixels = (int)MathF.Round(size * g.Scale);
            var font = g.FontOf("label", null);
            using var expected = Font.LoadGui(pixels, semibold);
            using var other = Font.LoadGui(pixels, !semibold);
            Assert.Equal(pixels, font.Size);
            Assert.Equal(expected.GetMetrics('W'), font.GetMetrics('W'));
            Assert.Equal(expected.MeasureText(Sample), font.MeasureText(Sample));
            Assert.NotEqual(other.MeasureText(Sample), font.MeasureText(Sample));
        });
    }
}
