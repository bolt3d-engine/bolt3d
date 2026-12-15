using System.Numerics;
using Bolt.Ui;

namespace Bolt.Tests.Ui;

/// <summary>Buttons and check boxes: clicks, presses that are lost, the mouse the GUI wants, and theme
/// sounds.</summary>
[Collection("GraphicsDevice")]
public sealed class GuiButtonTests
{
    // A panel at (100, 100) of 300 x 200 with one button; returns the button's rectangle and whether it was clicked.
    static (Rect Rect, bool Clicked) Frame(GuiTesting t, GuiInput input)
    {
        Rect rect = default;
        bool clicked = false;
        t.Run(g =>
        {
            using (g.Panel("p", 100, 100, 300, 200))
            {
                clicked = g.Button("OK");
                rect = g.LastRect;
            }
        }, input);
        return (rect, clicked);
    }

    static Vector2 Centre(Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    [Fact]
    public void A_click_is_press_and_release_on_the_button()
    {
        using var t = new GuiTesting();
        var (rect, before) = Frame(t, GuiTesting.Input());
        var over = Centre(rect);
        var (_, onPress) = Frame(t, GuiTesting.Input(over, down: true, pressed: true));
        var (_, onRelease) = Frame(t, GuiTesting.Input(over, released: true));
        var (_, after) = Frame(t, GuiTesting.Input(over));
        Assert.False(before);
        Assert.False(onPress);
        Assert.True(onRelease);
        Assert.False(after);
    }

    [Fact]
    public void Releasing_elsewhere_is_no_click()
    {
        using var t = new GuiTesting();
        var (rect, _) = Frame(t, GuiTesting.Input());
        Frame(t, GuiTesting.Input(Centre(rect), down: true, pressed: true));
        Frame(t, GuiTesting.Input(new Vector2(5, 5), down: true));
        var (_, released) = Frame(t, GuiTesting.Input(new Vector2(5, 5), released: true));
        Assert.False(released);
    }

    [Fact]
    public void A_button_that_vanishes_loses_its_press()
    {
        using var t = new GuiTesting();
        Rect first = default, second = default;
        void Both(GuiInput input) => t.Run(g =>
        {
            using (g.Panel("p", 100, 100, 300, 200))
            {
                g.Button("OK");
                first = g.LastRect;
                g.Button("OK");
                second = g.LastRect;
            }
        }, input);
        Both(GuiTesting.Input());
        Both(GuiTesting.Input(Centre(second), down: true, pressed: true));

        // The second "OK" is gone; the one left is "p/OK", and the press was not on it.
        var (rect, clicked) = Frame(t, GuiTesting.Input(Centre(first), released: true));
        Assert.Equal(first, rect);
        Assert.False(clicked);
    }

    [Fact]
    public void A_check_box_toggles_on_click()
    {
        using var t = new GuiTesting();
        bool value = false;
        Rect rect = default;
        bool changed = false;
        void Frame(GuiInput input) => t.Run(g =>
        {
            using (g.Panel("p", 100, 100, 300, 200))
            {
                changed = g.CheckBox("Sound", ref value);
                rect = g.LastRect;
            }
        }, input);
        Frame(GuiTesting.Input());
        Frame(GuiTesting.Input(Centre(rect), down: true, pressed: true));
        Assert.False(changed);
        Assert.False(value);
        Frame(GuiTesting.Input(Centre(rect), released: true));
        Assert.True(changed);
        Assert.True(value);
        Frame(GuiTesting.Input(Centre(rect)));
        Assert.False(changed);
        Assert.True(value);
    }

    [Theory, InlineData(true), InlineData(false)]
    public void A_ticked_check_box_is_filled_with_the_accent_and_an_unticked_one_is_not(bool ticked)
    {
        using var t = new GuiTesting();
        bool value = ticked;
        Rect rect = default;
        int before = t.Fake.Quads().Count;
        t.Run(g =>
        {
            using (g.Panel("p", 100, 100, 300, 200))
            {
                g.CheckBox("Sound", ref value);
                rect = g.LastRect;
            }
        });
        var fill = Theme.Dark.GetColor("checkbox", null, "fill-color");
        var accent = t.Fake.Quads().Skip(before).Where(q => q.color == fill).ToList();
        if (!ticked)
        {
            Assert.Empty(accent);
            return;
        }
        // The whole box, border too, in the fill colour: it starts at the control's left edge and is square, as high
        // as a line of text (no smaller mark inside the box).
        float s = t.Gui.Scale;
        Assert.NotEmpty(accent);
        float left = accent.Min(q => q.min.X), right = accent.Max(q => q.max.X);
        float top = accent.Min(q => q.min.Y), bottom = accent.Max(q => q.max.Y);
        Assert.Equal(rect.X * s, left, 0.01f);
        Assert.Equal(right - left, bottom - top, 0.01f);
        Assert.True(right - left >= 0.75f * rect.Height * s, $"The accent is {right - left} wide in a {rect.Height * s} high control.");
    }

    [Fact]
    public void WantsMouse_over_a_panel_and_not_elsewhere()
    {
        using var t = new GuiTesting();
        Frame(t, GuiTesting.Input(new Vector2(150, 250)));
        Assert.True(t.Gui.WantsMouse);
        Frame(t, GuiTesting.Input(new Vector2(600, 500)));
        Assert.False(t.Gui.WantsMouse);
    }

    [Fact]
    public void A_press_on_a_control_wants_the_mouse_while_it_is_held()
    {
        using var t = new GuiTesting();
        var (rect, _) = Frame(t, GuiTesting.Input());
        Frame(t, GuiTesting.Input(Centre(rect), down: true, pressed: true));
        Frame(t, GuiTesting.Input(new Vector2(600, 500), down: true));
        Assert.True(t.Gui.WantsMouse);
        Frame(t, GuiTesting.Input(new Vector2(600, 500), released: true));
        Assert.False(t.Gui.WantsMouse);
    }

    [Fact]
    public void A_theme_sound_is_requested_on_click()
    {
        string folder = Directory.CreateTempSubdirectory("bolt-gui-").FullName;
        try
        {
            string file = Path.Combine(folder, "theme.txt");
            File.WriteAllText(file, "button.sound = click.wav\n");
            using var t = new GuiTesting();
            t.Gui.Theme = Theme.Load(file);
            var heard = new List<string>();
            t.Gui.SoundRequested += heard.Add;
            var (rect, _) = Frame(t, GuiTesting.Input());
            Frame(t, GuiTesting.Input(Centre(rect), down: true, pressed: true));
            Assert.Empty(heard);
            Frame(t, GuiTesting.Input(Centre(rect), released: true));
            Assert.Equal([Path.Combine(folder, "click.wav")], heard);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void A_button_clipped_out_of_its_panel_does_not_take_the_pointer()
    {
        using var t = new GuiTesting();
        Rect panel = new(100, 100, 300, 60), last = default;
        bool clicked = false;
        void Small(GuiInput input) => t.Run(g =>
        {
            using (g.Panel("p", panel.X, panel.Y, panel.Width, panel.Height))
            {
                g.Button("One");
                g.Button("Two");
                clicked = g.Button("Three");
                last = g.LastRect;
            }
        }, input);
        Small(GuiTesting.Input());
        // "Three" is laid out below the panel's bottom edge, so it is clipped away.
        Assert.True(last.Y > panel.Bottom, $"{last} is not below {panel}");
        var below = Centre(last);
        Small(GuiTesting.Input(below, down: true, pressed: true));
        Small(GuiTesting.Input(below, released: true));
        Assert.False(clicked);
        Assert.False(t.Gui.WantsMouse);
    }

    [Fact]
    public void A_tap_pressed_and_released_in_one_step_clicks_buttons_and_check_boxes()
    {
        using var t = new GuiTesting();
        bool value = false, changed = false, clicked = false;
        Rect button = default, box = default;
        void Frame(GuiInput input) => t.Run(g =>
        {
            using (g.Panel("p", 100, 100, 300, 200))
            {
                clicked = g.Button("OK");
                button = g.LastRect;
                changed = g.CheckBox("Sound", ref value);
                box = g.LastRect;
            }
        }, input);
        Frame(GuiTesting.Input());
        Frame(GuiTesting.Input(Centre(button), pressed: true, released: true));
        Assert.True(clicked);
        Frame(GuiTesting.Input(Centre(box), pressed: true, released: true));
        Assert.True(changed);
        Assert.True(value);
    }

    [Fact]
    public void WantsMouse_over_a_root_level_button_or_scroll_region()
    {
        using var t = new GuiTesting();
        Rect button = default, region = default;
        void Frame(GuiInput input) => t.Run(g =>
        {
            g.Button("Root");
            button = g.LastRect;
            using (g.Scroll("list", 100))
                g.Label("Item");
            region = g.LastRect;
        }, input);
        Frame(GuiTesting.Input(new Vector2(1000, 600)));
        Assert.False(t.Gui.WantsMouse);
        Frame(GuiTesting.Input(Centre(button)));
        Assert.True(t.Gui.WantsMouse);
        // Over the region below its label, where no control is.
        var empty = new Vector2(region.X + 10, region.Bottom - 5);
        Frame(GuiTesting.Input(empty));
        Assert.True(t.Gui.WantsMouse);
    }
}
