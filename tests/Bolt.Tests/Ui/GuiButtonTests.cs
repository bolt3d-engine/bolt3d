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
}
