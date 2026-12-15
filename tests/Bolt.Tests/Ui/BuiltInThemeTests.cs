using Bolt.Ui;

namespace Bolt.Tests.Ui;

/// <summary>The built-in looks, <c>dark</c> and <c>light</c>: every value is the one the owner approved
/// (<c>.superpowers/specs/2026-12-14-gui-look.md</c>), and their text is readable.</summary>
public sealed class BuiltInThemeTests
{
    static Theme Named(string name) => name == "dark" ? Theme.Dark : Theme.Light;

    // The approved values, copied from .superpowers/specs/2026-12-14-gui-look.md, with the controller's rulings for the
    // keys the look file leaves open (fonts per control, the primary and danger hover and pressed shades and text, the
    // scroll region, the text selection). Each key is read through the lookup chain, as the GUI reads it.
    static readonly (string Key, string Dark, string Light)[] Approved =
    [
        ("panel.color", "#16191ef0", "#f4f5f7f5"),
        ("panel.border-color", "#2c313a", "#c9ced6"),
        ("panel.padding", "24", "24"),
        ("panel.spacing", "14", "14"),
        ("text-color", "#e6e8eb", "#1c1f24"),
        ("label.text-color", "#e6e8eb", "#1c1f24"),
        ("label.muted.text-color", "#9aa3ad", "#5a626d"),
        ("color", "#262b33", "#ffffff"),
        ("button.color", "#262b33", "#ffffff"),
        ("hover-color", "#2f3540", "#eef0f3"),
        ("pressed-color", "#1d2128", "#e2e5ea"),
        ("border-color", "#3a404b", "#c9ced6"),
        ("focus-color", "#7fa7d6", "#2f5f96"),
        ("fill-color", "#3f72ab", "#2f5f96"),
        ("button.primary.color", "#3f72ab", "#2f5f96"),
        ("button.primary.hover-color", "#3a699d", "#2a5687"),
        ("button.primary.pressed-color", "#356090", "#264d79"),
        ("button.primary.text-color", "#ffffff", "#ffffff"),
        ("button.danger.color", "#a4433a", "#a3392f"),
        ("button.danger.hover-color", "#973e35", "#96342b"),
        ("button.danger.pressed-color", "#8a3831", "#8a3028"),
        ("button.danger.text-color", "#f2e9e7", "#ffffff"),
        ("textfield.color", "#0f1114", "#ffffff"),
        ("textfield.fill-color", "#3f72ab80", "#2f5f9640"),
        ("slider.color", "#2c313a", "#d5d9df"),
        ("progress.color", "#2c313a", "#d5d9df"),
        ("spinner.color", "#9aa3ad4d", "#5a626d4d"),
        ("spinner.text-color", "#9aa3ad", "#5a626d"),
        ("scroll.color", "#2c313a", "#d5d9df"),
        ("scroll.hover-color", "#9aa3ad", "#5a626d"),
        ("scroll.ground-color", "#0f1114", "#ffffff"),
        ("scroll.border-color", "#2c313a", "#c9ced6"),
        ("scroll.padding", "4", "4"),
        ("scroll.radius", "2", "2"),
        ("ground-color", "#00000000", "#00000000"),
        ("radius", "4", "4"),
        ("border", "1", "1"),
        ("padding", "10", "10"),
        ("spacing", "8", "8"),
        ("font", "gui 16", "gui 16"),
        ("label.font", "gui 16", "gui 16"),
        ("textfield.font", "gui 16", "gui 16"),
        ("button.font", "gui-semibold 15", "gui-semibold 15"),
        ("label.title.font", "gui-semibold 22", "gui-semibold 22"),
        ("label.muted.font", "gui-semibold 13", "gui-semibold 13"),
        ("scale", "1", "1"),
    ];

    [Theory, InlineData("dark"), InlineData("light")]
    public void Every_value_is_the_approved_one(string name)
    {
        var theme = Named(name);
        foreach (var (key, dark, light) in Approved)
            Assert.True(string.Equals(name == "dark" ? dark : light, theme[key], StringComparison.OrdinalIgnoreCase),
                $"{name}: {key} is {theme[key]}, not {(name == "dark" ? dark : light)}");
    }

    [Theory, InlineData("dark"), InlineData("light")]
    public void Text_has_a_contrast_of_at_least_4_5(string name)
    {
        var theme = Named(name);
        Color C(string control, string? cls, string property) => theme.GetColor(control, cls, property);
        var pairs = new List<(string What, Color Text, Color Ground)>();
        foreach (string? cls in new[] { null, "primary", "danger" })
            foreach (string state in new[] { "color", "hover-color", "pressed-color" })
                pairs.Add(($"button {cls} {state}", C("button", cls, "text-color"), C("button", cls, state)));
        foreach (var under in new[] { Color.Black, Color.White })
        {
            var panel = Over(C("panel", null, "color"), under);
            pairs.Add(($"label on panel over {under}", C("label", null, "text-color"), panel));
            pairs.Add(($"muted label on panel over {under}", C("label", "muted", "text-color"), panel));
            pairs.Add(($"check box text on panel over {under}", C("checkbox", null, "text-color"), panel));
        }
        var field = C("textfield", null, "color");
        pairs.Add(("text field", C("textfield", null, "text-color"), field));
        pairs.Add(("selected text", C("textfield", null, "text-color"),
            Over(C("textfield", null, "fill-color"), field)));
        pairs.Add(("label in a scroll region", C("label", null, "text-color"),
            Over(C("scroll", null, "ground-color"), Color.Black)));
        foreach (var (what, text, ground) in pairs)
        {
            double ratio = Contrast(text, ground);
            Assert.True(ratio >= 4.5, $"{name}: {what}: {text} on {ground} is {ratio:0.00}:1");
        }
    }

    // Ruling R6: in both looks a primary or danger button darkens when hovered (by about 8 %) and darker still when
    // pressed, so its white (or pale) text only gains contrast.
    [Theory, InlineData("dark"), InlineData("light")]
    public void Primary_and_danger_buttons_darken_when_hovered_and_more_when_pressed(string name)
    {
        var theme = Named(name);
        foreach (string cls in new[] { "primary", "danger" })
        {
            double color = Luminance(theme.GetColor("button", cls, "color"));
            double hover = Luminance(theme.GetColor("button", cls, "hover-color"));
            double pressed = Luminance(theme.GetColor("button", cls, "pressed-color"));
            Assert.True(hover < color, $"{name}: {cls} hover is not darker than its colour");
            Assert.True(hover > color * 0.75, $"{name}: {cls} hover darkens by much more than 8 %");
            Assert.True(pressed < hover, $"{name}: {cls} pressed is not darker than its hover");
        }
    }

    [Fact]
    public void The_default_theme_is_dark_with_the_gui_font()
    {
        var theme = new Gui().Theme;
        Assert.Equal(Theme.Dark.GetColor("panel", null, "color"), theme.GetColor("panel", null, "color"));
        Assert.Equal(new FontSpec("gui", 16), theme.GetFont("label", null));
        Assert.Equal(new FontSpec("gui", 16), theme.GetFont("textfield", null));
        Assert.Equal(new FontSpec("gui-semibold", 15), theme.GetFont("button", null));
        Assert.Equal(new FontSpec("gui-semibold", 22), theme.GetFont("label", "title"));
    }

    [Fact]
    public void The_contrast_ratio_is_the_WCAG_one()
    {
        Assert.Equal(21, Contrast(Color.Black, Color.White), 2);
        Assert.Equal(1, Contrast(Color.White, Color.White), 2);
        Assert.Equal(4.99, Contrast(Color.White, new Color(0x3f, 0x72, 0xab)), 2);
    }

    /// <summary>A colour with alpha laid over an opaque one.</summary>
    static Color Over(Color top, Color under)
    {
        float a = top.A / 255f;
        byte Mix(byte t, byte u) => (byte)MathF.Round(t * a + u * (1 - a));
        return new Color(Mix(top.R, under.R), Mix(top.G, under.G), Mix(top.B, under.B));
    }

    /// <summary>The WCAG 2 contrast ratio of two opaque colours.</summary>
    static double Contrast(Color a, Color b)
    {
        double la = Luminance(a), lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    static double Luminance(Color c)
    {
        static double Linear(byte v)
        {
            double s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
    }
}
