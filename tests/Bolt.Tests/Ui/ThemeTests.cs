using Bolt.Ui;

namespace Bolt.Tests.Ui;

/// <summary>Themes: the lookup chain, value forms, refused keys and values, theme files and the built-in themes.</summary>
public sealed class ThemeTests
{
    [Fact]
    public void A_class_key_overrides_the_control_key_which_overrides_the_global_one()
    {
        var t = Theme.Parse("");
        t["color"] = "#111";
        t["button.color"] = "#222";
        t["button.danger.color"] = "#333";
        Assert.Equal(new Color(0x33, 0x33, 0x33), t.GetColor("button", "danger", "color"));
        Assert.Equal(new Color(0x22, 0x22, 0x22), t.GetColor("button", null, "color"));
        Assert.Equal(new Color(0x22, 0x22, 0x22), t.GetColor("button", "", "color"));
        Assert.Equal(new Color(0x11, 0x11, 0x11), t.GetColor("slider", null, "color"));
        Assert.Equal("#222", t["button.color"]);
        Assert.Equal("#222", t["button.other.color"]);
    }

    [Fact]
    public void Fill_color_is_a_colour_looked_up_like_the_others()
    {
        var t = Theme.Parse("fill-color = #102030\nslider.fill-color = #405060\n");
        Assert.Equal(new Color(0x40, 0x50, 0x60), t.GetColor("slider", null, "fill-color"));
        Assert.Equal(new Color(0x10, 0x20, 0x30), t.GetColor("progress", null, "fill-color"));
        Assert.Equal(Theme.Dark.GetColor("button", null, "focus-color"), Theme.Dark.GetColor("button", null, "fill-color"));
        Assert.Equal(Theme.Light.GetColor("button", null, "focus-color"),
            Theme.Light.GetColor("button", null, "fill-color"));
        Assert.Contains("fill-color", ThemeValues.Properties);
    }

    [Fact]
    public void Ground_color_is_a_colour_defaulting_to_transparent()
    {
        Assert.Contains("ground-color", ThemeValues.Properties);
        var clear = new Color(0, 0, 0, 0);
        foreach (var built in new[] { Theme.Parse(""), Theme.Dark, Theme.Light })
        {
            Assert.Equal(clear, built.GetColor("scroll", null, "ground-color"));
            Assert.Equal(0f, built.GetNumber("scroll", null, "padding"));
        }
        var t = Theme.Parse("scroll.ground-color = #10203040\n");
        Assert.Equal(new Color(0x10, 0x20, 0x30, 0x40), t.GetColor("scroll", null, "ground-color"));
        Assert.Throws<ArgumentException>(() => t["scroll.ground-color"] = "12");
    }

    [Fact]
    public void A_missing_key_falls_back_to_the_built_in()
    {
        var t = Theme.Parse("");
        Assert.Equal(6f, t.GetNumber("button", null, "radius"));
        Assert.Equal(Theme.Dark.GetNumber("button", null, "radius"), t.GetNumber("button", null, "radius"));
        Assert.Equal(new Color(0x22, 0x25, 0x2b, 0xdd), t.GetColor("panel", null, "color"));
        Assert.Equal(1f, t.Scale);
        Assert.Equal(new FontSpec("builtin", 16), t.GetFont("label", null));
        Assert.Null(t.GetImage("button", null));
        Assert.Null(t.GetSound("button", null));
    }

    [Fact]
    public void Colours_in_three_six_and_eight_digits()
    {
        var t = Theme.Parse("");
        t["color"] = "#f80";
        Assert.Equal(new Color(255, 136, 0, 255), t.GetColor("button", null, "color"));
        t["color"] = "#FF8800";
        Assert.Equal(new Color(255, 136, 0, 255), t.GetColor("button", null, "color"));
        t["color"] = "#ff880080";
        Assert.Equal(new Color(255, 136, 0, 128), t.GetColor("button", null, "color"));
    }

    [Fact]
    public void Fonts_and_images_take_the_last_word_as_the_number()
    {
        var t = Theme.Parse("");
        t["button.font"] = "Open Sans 16";
        t["button.image"] = "my wood.png 12";
        t["button.sound"] = "sounds/click.wav";
        Assert.Equal(new FontSpec("Open Sans", 16), t.GetFont("button", null));
        Assert.Equal(new ImageSpec("my wood.png", 12), t.GetImage("button", null));
        Assert.Equal("sounds/click.wav", t.GetSound("button", null));
    }

    [Fact]
    public void Bad_keys_and_values_are_refused_with_the_key()
    {
        var t = Theme.Parse("");
        foreach (var (key, value) in new[]
                 {
                     ("buton.color", "#fff"), ("button.colour", "#fff"), ("button.color", "red"),
                     ("radius", "-1"), ("scale", "9"), ("button.font", "16"), ("button.image", "wood.png x"),
                 })
        {
            var e = Assert.Throws<ArgumentException>(() => t[key] = value);
            Assert.StartsWith("Theme key \"" + key + "\": ", e.Message);
        }
    }

    [Fact]
    public void A_bad_value_names_the_file_and_line()
    {
        var e = Assert.Throws<FormatException>(() =>
            Theme.Parse("button.color = #fff\n\nbutton.radius = x", "theme.txt"));
        Assert.StartsWith("theme.txt(3): ", e.Message);
    }

    [Fact]
    public void An_unknown_control_names_its_line()
    {
        var e = Assert.Throws<FormatException>(() => Theme.Parse("a.color = #fff", "theme.txt"));
        Assert.StartsWith("theme.txt(1): ", e.Message);
        var noEquals = Assert.Throws<FormatException>(() => Theme.Parse("; c\nbutton.color #fff", "theme.txt"));
        Assert.StartsWith("theme.txt(2): ", noEquals.Message);
    }

    [Fact]
    public void Comments_and_blank_lines_are_skipped()
    {
        var t = Theme.Parse("; c\n\nbutton.radius = 9 ; nine\n");
        Assert.Equal(9f, t.GetNumber("button", null, "radius"));
        Assert.Equal("9", t["button.radius"]);
    }

    [Fact]
    public void Load_reads_a_file_and_remembers_its_folder()
    {
        string folder = Directory.CreateTempSubdirectory("bolt-theme-").FullName;
        try
        {
            string path = Path.Combine(folder, "theme.txt");
            File.WriteAllText(path, "button.color = #123456\n");
            var t = Theme.Load(path);
            Assert.Equal(Path.GetFullPath(folder), t.BaseFolder);
            Assert.Equal(new Color(0x12, 0x34, 0x56), t.GetColor("button", null, "color"));
            Assert.Equal(Directory.GetCurrentDirectory(), Theme.Dark.BaseFolder);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_global_edit_to_a_built_in_copy_reaches_controls_the_built_in_styles()
    {
        var red = new Color(0x88, 0, 0);
        foreach (var t in new[] { Theme.Parse(""), Theme.Dark, Theme.Light })
        {
            t["color"] = "#800";
            Assert.Equal(red, t.GetColor("panel", null, "color"));
            Assert.Equal(red, t.GetColor("button", null, "color"));
        }
        Assert.Equal("#22252bdd", Theme.Dark["panel.color"]);
    }

    [Fact]
    public void Built_in_themes_are_copies()
    {
        var before = Theme.Dark.GetColor("button", null, "color");
        var a = Theme.Dark;
        a["button.color"] = "#000";
        Assert.Equal(before, Theme.Dark.GetColor("button", null, "color"));
        var c = a.Clone();
        c["button.color"] = "#fff";
        Assert.Equal(Color.Black, a.GetColor("button", null, "color"));
        Assert.NotEqual(Theme.Dark.GetColor("button", null, "color"), Theme.Light.GetColor("button", null, "color"));
    }

    [Fact]
    public void Setting_a_key_to_the_value_it_has_does_not_change_the_version()
    {
        var theme = Theme.Parse("button.color = #123");
        int version = theme.Version;
        theme["button.color"] = "#123";
        theme["button.color"] = " #123 ";
        Assert.Equal(version, theme.Version);
        theme["button.color"] = "#456";
        Assert.NotEqual(version, theme.Version);
    }
}
