using System.Numerics;
using Bolt.Ui;

namespace Bolt.Tests.Ui;

/// <summary>Focus, keys and the gamepad: moving between controls, pressing them, Back and the focus ring.</summary>
[Collection("GraphicsDevice")]
public sealed class GuiFocusTests
{
    // A focus colour no other part of the theme uses, so the ring can be found by its colour.
    static readonly Color Ring = new(255, 0, 255, 255);

    sealed class Menu
    {
        public bool A, B, CheckBoxChanged, SliderChanged, FieldChanged;
        public bool Check;
        public float Value = 0.5f;
        public string Text = "";
        public Rect RectA;
    }

    // A GUI whose panels open with nothing focused, so the tests of moving and pressing start from no focus; the
    // focus a newly shown panel gives its first control is tested with NewPanels().
    static GuiTesting Testing()
    {
        var t = NewPanels();
        t.Gui.FocusNewPanels = false;
        return t;
    }

    // A GUI as made, focusing the first control of a panel shown for the first time.
    static GuiTesting NewPanels()
    {
        var t = new GuiTesting();
        t.Gui.Theme = Theme.Parse("focus-color = #ff00ff");
        return t;
    }

    // One frame of a panel with buttons "A", "B", a check box "C", a slider "S" (0..1) and a text field "T".
    static void Run(GuiTesting t, Menu m, GuiInput input)
    {
        t.Run(g =>
        {
            using (g.Panel("m", 100, 100, 400, 400))
            {
                m.A = g.Button("A");
                m.RectA = g.LastRect;
                m.B = g.Button("B");
                m.CheckBoxChanged = g.CheckBox("C", ref m.Check);
                m.SliderChanged = g.Slider("S", ref m.Value, 0, 1);
                m.FieldChanged = g.TextField("T", ref m.Text);
            }
        }, input);
    }

    static GuiInput Keys(params Key[] keys) => GuiTesting.Input(keysPressed: keys, keysDown: keys);

    static GuiInput Pad(params GamepadButton[] buttons) => GuiTesting.Input(padPressed: buttons);

    static GuiInput None => GuiTesting.Input();

    [Fact]
    public void The_first_Tab_focuses_the_first_control_and_wraps()
    {
        using var t = Testing();
        var m = new Menu();
        Run(t, m, None);
        Assert.Null(t.Gui.FocusedId);
        Run(t, m, Keys(Key.Tab));
        Assert.Equal("m/A", t.Gui.FocusedId);
        for (int i = 0; i < 4; i++)
            Run(t, m, Keys(Key.Tab));
        Assert.Equal("m/T", t.Gui.FocusedId);
        Run(t, m, Keys(Key.Tab));
        Assert.Equal("m/A", t.Gui.FocusedId);
    }

    [Fact]
    public void LastFocused_tells_whether_the_last_control_has_the_focus()
    {
        using var t = Testing();
        var m = new Menu();
        var seen = new List<bool>();
        void Frame(GuiInput input) => t.Run(g =>
        {
            seen.Clear();
            using (g.Panel("m", 100, 100, 400, 400))
            {
                g.Button("A");
                seen.Add(g.LastFocused);
                g.Label("text");
                seen.Add(g.LastFocused);
                g.Slider("S", ref m.Value, 0, 1);
                seen.Add(g.LastFocused);
            }
            seen.Add(g.LastFocused);
        }, input);
        Frame(None);
        Assert.Equal([false, false, false, false], seen);
        Frame(Keys(Key.Tab));
        Assert.Equal([true, false, false, false], seen);
        Frame(Keys(Key.Tab));
        Assert.Equal([false, false, true, false], seen);
    }

    [Fact]
    public void Shift_Tab_and_Up_go_back()
    {
        using var t = Testing();
        var m = new Menu();
        Run(t, m, None);
        Run(t, m, Keys(Key.Tab));
        Run(t, m, Keys(Key.Tab));
        Assert.Equal("m/B", t.Gui.FocusedId);
        Run(t, m, Keys(Key.Tab, Key.ShiftLeft));
        Assert.Equal("m/A", t.Gui.FocusedId);
        Run(t, m, Keys(Key.Up));
        Assert.Equal("m/T", t.Gui.FocusedId);
        Run(t, m, Keys(Key.Down));
        Assert.Equal("m/A", t.Gui.FocusedId);
    }

    [Fact]
    public void Enter_and_Space_press_a_focused_button()
    {
        using var t = Testing();
        var m = new Menu();
        Run(t, m, None);
        Run(t, m, Keys(Key.Tab));
        Assert.False(m.A);
        Run(t, m, Keys(Key.Enter));
        Assert.True(m.A);
        Assert.False(m.B);
        Run(t, m, Keys(Key.Space));
        Assert.True(m.A);
        Run(t, m, None);
        Assert.False(m.A);
    }

    [Fact]
    public void Space_toggles_a_focused_check_box()
    {
        using var t = Testing();
        var m = new Menu();
        Run(t, m, None);
        for (int i = 0; i < 3; i++)
            Run(t, m, Keys(Key.Tab));
        Assert.Equal("m/C", t.Gui.FocusedId);
        Assert.False(m.Check);
        Run(t, m, Keys(Key.Space));
        Assert.True(m.Check);
        Assert.True(m.CheckBoxChanged);
        Run(t, m, None);
        Assert.False(m.CheckBoxChanged);
        Assert.True(m.Check);
    }

    [Fact]
    public void Arrows_move_a_focused_slider_by_a_twentieth()
    {
        using var t = Testing();
        var m = new Menu();
        Run(t, m, None);
        for (int i = 0; i < 4; i++)
            Run(t, m, Keys(Key.Tab));
        Assert.Equal("m/S", t.Gui.FocusedId);
        Run(t, m, Keys(Key.Right));
        Assert.True(m.SliderChanged);
        Assert.Equal(0.55f, m.Value, 0.0001f);
        Run(t, m, Keys(Key.Left));
        Assert.True(m.SliderChanged);
        Run(t, m, Keys(Key.Left));
        Assert.True(m.SliderChanged);
        Assert.Equal(0.45f, m.Value, 0.0001f);
        Run(t, m, Pad(GamepadButton.DPadRight));
        Assert.True(m.SliderChanged);
        Assert.Equal(0.5f, m.Value, 0.0001f);
        Run(t, m, None);
        Assert.False(m.SliderChanged);
        // Focus stays on the slider: Left and Right do not move it.
        Assert.Equal("m/S", t.Gui.FocusedId);
    }

    [Fact]
    public void The_gamepad_navigates_and_B_is_Back()
    {
        using var t = Testing();
        var m = new Menu();
        Run(t, m, None);
        Run(t, m, Pad(GamepadButton.DPadDown));
        Assert.Equal("m/A", t.Gui.FocusedId);
        Run(t, m, Pad(GamepadButton.A));
        Assert.True(m.A);
        Assert.False(t.Gui.Back);
        Run(t, m, Pad(GamepadButton.B));
        Assert.True(t.Gui.Back);
        Assert.False(t.Gui.WantsKeys);   // Back is left to the game: one that acts on it knows
        Assert.False(m.A);
        Run(t, m, None);
        Assert.False(t.Gui.Back);
        Assert.False(t.Gui.WantsKeys);
        Run(t, m, Pad(GamepadButton.DPadUp));
        Assert.Equal("m/T", t.Gui.FocusedId);
    }

    [Fact]
    public void The_focus_ring_hides_after_the_pointer_moves()
    {
        using var t = Testing();
        var m = new Menu();
        Run(t, m, None);
        int before = t.Fake.Quads().Count;
        Run(t, m, None);
        Assert.DoesNotContain(t.Fake.Quads().Skip(before), q => q.color == Ring);

        before = t.Fake.Quads().Count;
        Run(t, m, Keys(Key.Tab));
        var ring = t.Fake.Quads().Skip(before).Where(q => q.color == Ring).ToList();
        Assert.NotEmpty(ring);
        // Two units wide, two units outside the control: its outer edge is four units out.
        float left = ring.Min(q => q.min.X), top = ring.Min(q => q.min.Y);
        float right = ring.Max(q => q.max.X), bottom = ring.Max(q => q.max.Y);
        Assert.Equal(new Rect(m.RectA.X - 4, m.RectA.Y - 4, m.RectA.Width + 8, m.RectA.Height + 8),
            new Rect(left, top, right - left, bottom - top));
        // Still drawn the next frame while the pointer is still.
        before = t.Fake.Quads().Count;
        Run(t, m, None);
        Assert.Contains(t.Fake.Quads().Skip(before), q => q.color == Ring);

        before = t.Fake.Quads().Count;
        Run(t, m, GuiTesting.Input(new Vector2(5, 5)));
        Assert.DoesNotContain(t.Fake.Quads().Skip(before), q => q.color == Ring);
        Assert.Equal("m/A", t.Gui.FocusedId);
        Run(t, m, GuiTesting.Input(new Vector2(5, 5), keysPressed: [Key.Enter], keysDown: [Key.Enter]));
        Assert.True(m.A);
    }

    [Fact]
    public void With_keys_off_nothing_navigates_but_a_clicked_text_field_types()
    {
        using var t = Testing();
        t.Gui.KeysEnabled = false;
        var m = new Menu();
        Run(t, m, None);
        Run(t, m, Keys(Key.Tab));
        Assert.Null(t.Gui.FocusedId);
        Assert.False(t.Gui.WantsKeys);
        Run(t, m, Pad(GamepadButton.B));
        Assert.False(t.Gui.Back);
        Run(t, m, Keys(Key.Escape));
        Assert.False(t.Gui.Back);

        // Click "T" in its box, near its right end.
        Rect field = default;
        t.Run(g =>
        {
            using (g.Panel("m", 100, 100, 400, 400))
            {
                g.Button("A");
                g.Button("B");
                g.CheckBox("C", ref m.Check);
                g.Slider("S", ref m.Value, 0, 1);
                g.TextField("T", ref m.Text);
                field = g.LastRect;
            }
        }, None);
        var at = new Vector2(field.Right - 4, field.Y + field.Height / 2);
        Run(t, m, GuiTesting.Input(at, down: true, pressed: true));
        Run(t, m, GuiTesting.Input(at, released: true));
        Run(t, m, GuiTesting.Input(at, typed: "x"));
        Assert.Equal("x", m.Text);
        Assert.True(m.FieldChanged);
        Assert.True(t.Gui.WantsKeys);
    }

    /// <summary>A key the GUI used counts in WantsKeys in the frame it used it: Enter or Escape that make a text field
    /// let the keys go. A game that reads its keys before Begin reads a key that arrived after that read a frame late;
    /// WantsKeys of the GUI's frame then tells it the key was the GUI's. Escape as Back is not counted: the game decides
    /// whether it takes Back or reads Escape itself.</summary>
    [Fact]
    public void WantsKeys_counts_a_field_let_go_by_a_key_but_not_Back()
    {
        using var t = Testing();
        var m = new Menu();
        Run(t, m, None);
        Run(t, m, Keys(Key.Escape));
        Assert.True(t.Gui.Back);
        Assert.False(t.Gui.WantsKeys);

        for (int i = 0; i < 5; i++)
            Run(t, m, Keys(Key.Tab));
        Assert.Equal("m/T", t.Gui.FocusedId);
        Run(t, m, Keys(Key.Enter));
        Run(t, m, None);
        Assert.True(t.Gui.WantsKeys);
        foreach (var key in new[] { Key.Escape, Key.Enter })
        {
            Run(t, m, Keys(key));
            Assert.False(t.Gui.Back);
            Assert.True(t.Gui.WantsKeys);
            Run(t, m, None);
            Assert.False(t.Gui.WantsKeys);
            Run(t, m, Keys(Key.Enter));   // the field takes the keys again
        }
    }

    [Fact]
    public void WantsKeys_reports_navigation_and_typing()
    {
        using var t = Testing();
        var m = new Menu();
        Run(t, m, None);
        Assert.False(t.Gui.WantsKeys);
        Run(t, m, Keys(Key.Tab));
        Assert.True(t.Gui.WantsKeys);
        Run(t, m, None);
        Assert.False(t.Gui.WantsKeys);

        // To "T", then Enter: it takes the keys for typing, every frame until it lets them go.
        for (int i = 0; i < 4; i++)
            Run(t, m, Keys(Key.Tab));
        Assert.Equal("m/T", t.Gui.FocusedId);
        Run(t, m, Keys(Key.Enter));
        Assert.True(t.Gui.WantsKeys);
        Run(t, m, None);
        Assert.True(t.Gui.WantsKeys);
        Run(t, m, GuiTesting.Input(typed: "hi"));
        Assert.Equal("hi", m.Text);
        Assert.True(t.Gui.WantsKeys);
        // Enter lets the keys go and keeps the focus.
        Run(t, m, Keys(Key.Enter));
        Run(t, m, None);
        Assert.False(t.Gui.WantsKeys);
        Assert.Equal("m/T", t.Gui.FocusedId);
        Run(t, m, GuiTesting.Input(typed: "x"));
        Assert.Equal("hi", m.Text);
        // The gamepad's A takes them again; Tab from a typing field moves on and lets them go.
        Run(t, m, Pad(GamepadButton.A));
        Run(t, m, None);
        Assert.True(t.Gui.WantsKeys);
        Run(t, m, Keys(Key.Tab));
        Assert.Equal("m/A", t.Gui.FocusedId);
        Run(t, m, GuiTesting.Input(typed: "x"));
        Assert.Equal("hi", m.Text);
        Assert.False(t.Gui.WantsKeys);
    }

    /// <summary>A text field given the keys by a key (Enter or the gamepad's A) has its caret at the end of its value,
    /// so typing adds to what is there, however the caret was left before.</summary>
    [Fact]
    public void A_field_taken_by_a_key_puts_the_caret_at_the_end()
    {
        using var t = Testing();
        var m = new Menu { Text = "Player" };
        Run(t, m, None);
        for (int i = 0; i < 5; i++)
            Run(t, m, Keys(Key.Tab));
        Assert.Equal("m/T", t.Gui.FocusedId);
        Run(t, m, Keys(Key.Enter));
        Run(t, m, GuiTesting.Input(typed: "x"));
        Assert.Equal("Playerx", m.Text);

        // Home, let go with Escape, then the gamepad's A: the caret is at the end again.
        Run(t, m, Keys(Key.Home));
        Run(t, m, Keys(Key.Escape));
        Run(t, m, Pad(GamepadButton.A));
        Run(t, m, GuiTesting.Input(typed: "y"));
        Assert.Equal("Playerxy", m.Text);
    }

    [Fact]
    public void A_key_held_while_a_field_takes_the_keys_does_not_repeat()
    {
        using var t = Testing();
        var m = new Menu { Text = "hello" };
        Run(t, m, None);
        for (int i = 0; i < 5; i++)
            Run(t, m, Keys(Key.Tab));
        // Backspace pressed in the same frame as Enter takes the keys, then held.
        Run(t, m, GuiTesting.Input(keysPressed: [Key.Enter, Key.Backspace], keysDown: [Key.Enter, Key.Backspace]));
        Assert.True(t.Gui.WantsKeys);
        foreach (double time in new[] { 0.6, 1.0, 2.0 })
            Run(t, m, GuiTesting.Input(keysDown: [Key.Backspace], time: time));
        Assert.Equal("hello", m.Text);
    }

    [Fact]
    public void Focus_moving_below_a_scroll_region_scrolls_it_into_view()
    {
        using var t = Testing();
        var buttons = new Dictionary<string, Rect>();
        Rect region = default;
        void Frame(GuiInput input) => t.Run(g =>
        {
            using (g.Panel("p", 100, 100, 400, 500))
            {
                using (g.Scroll("list", 100))
                    for (int i = 0; i < 20; i++)
                        if (i % 2 == 0)
                            g.Label($"Label {i}");
                        else
                        {
                            g.Button($"Button {i}");
                            buttons[$"p/Button {i}"] = g.LastRect;
                        }
                region = g.LastRect;
            }
        }, input);

        Frame(None);
        Frame(None);
        bool sawBelow = false;
        for (int n = 0; n < 8; n++)
        {
            Frame(Keys(Key.Tab));
            string focused = t.Gui.FocusedId!;
            if (buttons[focused].Bottom > region.Bottom)
                sawBelow = true;
            Frame(None);
            var rect = buttons[focused];
            Assert.True(rect.Y >= region.Y - 0.01f && rect.Bottom <= region.Bottom + 0.01f,
                $"{focused} at {rect} is outside {region}");
        }
        Assert.True(sawBelow);
        Assert.True(buttons["p/Button 1"].Y < region.Y);
    }

    [Fact]
    public void A_control_scrolled_into_view_stays_inside_the_region_s_padding()
    {
        using var t = new GuiTesting();
        t.Gui.FocusNewPanels = false;
        t.Gui.Theme = Theme.Parse("scroll.padding = 4\nscroll.ground-color = #101010\n");
        var buttons = new Dictionary<string, Rect>();
        Rect region = default;
        void Frame(GuiInput input) => t.Run(g =>
        {
            using (g.Panel("p", 100, 100, 400, 500))
            {
                using (g.Scroll("list", 100))
                    for (int i = 0; i < 12; i++)
                    {
                        g.Button($"Button {i}");
                        buttons[$"p/Button {i}"] = g.LastRect;
                    }
                region = g.LastRect;
            }
        }, input);
        void AssertInside(string focused)
        {
            var rect = buttons[focused];
            Assert.True(rect.Y >= region.Y + 4 - 0.01f && rect.Bottom <= region.Bottom - 4 + 0.01f,
                $"{focused} at {rect} is outside the padding of {region}");
        }

        Frame(None);
        Frame(None);
        for (int n = 0; n < 8; n++)
        {
            Frame(Keys(Key.Tab));
            Frame(None);
            AssertInside(t.Gui.FocusedId!);
        }
        Assert.True(buttons["p/Button 0"].Bottom < region.Y);
        for (int n = 0; n < 7; n++)
        {
            Frame(Keys(Key.Up));
            Frame(None);
            AssertInside(t.Gui.FocusedId!);
        }
        Assert.Equal("p/Button 0", t.Gui.FocusedId);
    }

    [Fact]
    public void Focus_in_nested_scroll_regions_scrolls_both()
    {
        using var t = Testing();
        Rect outer = default, inner = default, last = default;
        void Frame(GuiInput input) => t.Run(g =>
        {
            using (g.Panel("p", 100, 100, 400, 600))
            {
                using (g.Scroll("outer", 100))
                {
                    for (int i = 0; i < 10; i++)
                        g.Label($"Outer {i}");
                    using (g.Scroll("inner", 80))
                    {
                        for (int i = 0; i < 10; i++)
                            g.Label($"Inner {i}");
                        g.Button("Last");
                        last = g.LastRect;
                    }
                    inner = g.LastRect;
                }
                outer = g.LastRect;
            }
        }, input);

        Frame(None);
        Frame(None);
        Frame(Keys(Key.Tab));
        Assert.Equal("p/Last", t.Gui.FocusedId);
        Assert.True(last.Bottom > outer.Bottom);
        Frame(None);
        Frame(None);
        Assert.True(last.Y >= inner.Y - 0.01f && last.Bottom <= inner.Bottom + 0.01f, $"{last} outside {inner}");
        Assert.True(last.Y >= outer.Y - 0.01f && last.Bottom <= outer.Bottom + 0.01f, $"{last} outside {outer}");
    }

    [Fact]
    public void A_clicked_button_does_not_take_the_focus_so_Space_does_not_press_it_again()
    {
        using var t = Testing();
        var m = new Menu();
        Run(t, m, None);
        var at = new Vector2(m.RectA.X + m.RectA.Width / 2, m.RectA.Y + m.RectA.Height / 2);
        Run(t, m, GuiTesting.Input(at, down: true, pressed: true));
        Run(t, m, GuiTesting.Input(at, released: true));
        Assert.True(m.A);
        Assert.Null(t.Gui.FocusedId);
        Run(t, m, GuiTesting.Input(at, keysPressed: [Key.Space], keysDown: [Key.Space]));
        Assert.False(m.A);
        Assert.False(t.Gui.WantsKeys);

        // A click on a control that has the focus from a key clears it too.
        Run(t, m, Keys(Key.Tab));
        Assert.Equal("m/A", t.Gui.FocusedId);
        Run(t, m, GuiTesting.Input(at, down: true, pressed: true));
        Assert.Null(t.Gui.FocusedId);
        Run(t, m, GuiTesting.Input(at, released: true));
        Run(t, m, GuiTesting.Input(at, keysPressed: [Key.Enter], keysDown: [Key.Enter]));
        Assert.False(m.A);
    }

    [Fact]
    public void Navigation_keys_with_nothing_focusable_are_left_to_the_game()
    {
        using var t = Testing();
        void Hud(Gui g)
        {
            using (g.Panel("hud", 10, 10, 300, 100))
            {
                g.Label("Score 10");
                g.Progress(0.5f);
            }
        }
        t.Run(Hud);
        foreach (var input in new[] { Keys(Key.Down), Keys(Key.Tab), Keys(Key.Up), Pad(GamepadButton.DPadDown) })
        {
            int before = t.Fake.Quads().Count;
            t.Run(Hud, input);
            Assert.False(t.Gui.WantsKeys);
            Assert.Null(t.Gui.FocusedId);
            Assert.DoesNotContain(t.Fake.Quads().Skip(before), q => q.color == Ring);
        }
        // The very first frame, with no frame before it, too.
        using var first = Testing();
        first.Run(Hud, Keys(Key.Down));
        Assert.False(first.Gui.WantsKeys);
    }

    [Fact]
    public void A_panel_shown_for_the_first_time_focuses_its_first_control_without_a_ring()
    {
        using var t = NewPanels();
        var m = new Menu();
        int before = t.Fake.Quads().Count;
        Run(t, m, None);
        Assert.Equal("m/A", t.Gui.FocusedId);
        Assert.False(t.Gui.WantsKeys);   // no key was used
        before = t.Fake.Quads().Count;
        Run(t, m, None);
        Assert.DoesNotContain(t.Fake.Quads().Skip(before), q => q.color == Ring);   // no key used: no ring yet
        Run(t, m, Keys(Key.Enter));
        Assert.True(m.A);   // Enter alone takes the first choice
        before = t.Fake.Quads().Count;
        Run(t, m, Keys(Key.Down));
        Assert.Equal("m/B", t.Gui.FocusedId);   // the first Down goes to the second
        Assert.Contains(t.Fake.Quads().Skip(before), q => q.color == Ring);
    }

    [Fact]
    public void Only_a_panel_new_this_frame_takes_the_focus()
    {
        using var t = NewPanels();
        bool dialog = false;
        string? pressed = null;
        void Frame(GuiInput input) => t.Run(g =>
        {
            pressed = null;
            using (g.Panel("title", 0, 0, 300, 50))
                g.Label("Title");
            using (g.Panel("menu", 0, 100, 300, 300))
                foreach (var name in new[] { "Play", "Quit" })
                    if (g.Button(name))
                        pressed = name;
            if (dialog)
                using (g.Panel("confirm", 400, 100, 300, 200))
                    foreach (var name in new[] { "Yes", "No" })
                        if (g.Button(name))
                            pressed = name;
        }, input);

        Frame(None);
        Assert.Equal("menu/Play", t.Gui.FocusedId);   // the first new panel with a control: the title has none
        Frame(Keys(Key.Down));
        Assert.Equal("menu/Quit", t.Gui.FocusedId);
        Frame(None);
        Assert.Equal("menu/Quit", t.Gui.FocusedId);   // a panel already shown keeps its focus

        dialog = true;
        Frame(None);
        Assert.Equal("confirm/Yes", t.Gui.FocusedId);   // a dialog opened over the menu takes it
        Frame(Keys(Key.Enter));
        Assert.Equal("Yes", pressed);

        // Closed and opened again: new again.
        dialog = false;
        Frame(None);
        Assert.Null(t.Gui.FocusedId);
        dialog = true;
        Frame(None);
        Assert.Equal("confirm/Yes", t.Gui.FocusedId);
    }

    [Fact]
    public void A_new_panel_does_not_take_the_focus_a_key_moved_in_the_same_frame()
    {
        using var t = NewPanels();
        var m = new Menu();
        Run(t, m, Keys(Key.Up));
        Assert.Equal("m/T", t.Gui.FocusedId);
    }

    [Fact]
    public void With_keys_off_or_FocusNewPanels_off_a_new_panel_focuses_nothing()
    {
        using var t = NewPanels();
        t.Gui.KeysEnabled = false;
        var m = new Menu();
        Run(t, m, None);
        Assert.Null(t.Gui.FocusedId);

        using var off = NewPanels();
        off.Gui.FocusNewPanels = false;
        Run(off, m, None);
        Assert.Null(off.Gui.FocusedId);
    }

    [Fact]
    public void After_Hidden_every_panel_is_new_again()
    {
        using var t = NewPanels();
        var m = new Menu();
        Run(t, m, None);
        Run(t, m, Keys(Key.Down));
        Assert.Equal("m/B", t.Gui.FocusedId);
        Run(t, m, None);
        Assert.Equal("m/B", t.Gui.FocusedId);
        t.Gui.Hidden();
        Assert.Null(t.Gui.FocusedId);
        Run(t, m, None);
        Assert.Equal("m/A", t.Gui.FocusedId);
    }

    [Fact]
    public void Controls_outside_panels_take_the_focus_only_in_the_first_frame()
    {
        using var t = NewPanels();
        void Frame(GuiInput input) => t.Run(g =>
        {
            g.Button("A");
            g.Button("B");
        }, input);
        Frame(None);
        Assert.Equal("A", t.Gui.FocusedId);
        Frame(GuiTesting.Input(new Vector2(5000, 5000), down: true, pressed: true));   // a click elsewhere drops it
        Frame(None);
        Assert.Null(t.Gui.FocusedId);
    }

    [Fact]
    public void Focus_gives_the_focus_to_a_control_by_id_when_it_is_drawn()
    {
        using var t = Testing();
        var m = new Menu();
        Run(t, m, None);
        Assert.Null(t.Gui.FocusedId);

        // Asked between frames: the control takes it when drawn, and is focused in that very frame.
        t.Gui.Focus("m/C");
        bool checkFocused = false;
        t.Run(g =>
        {
            using (g.Panel("m", 100, 100, 400, 400))
            {
                g.Button("A");
                g.Button("B");
                g.CheckBox("C", ref m.Check);
                checkFocused = g.LastFocused;
            }
        });
        Assert.True(checkFocused);
        Assert.Equal("m/C", t.Gui.FocusedId);
        Run(t, m, Keys(Key.Space));
        Assert.True(m.Check);

        // Asked in a frame after the control was drawn: it takes it in the next.
        t.Run(g =>
        {
            using (g.Panel("m", 100, 100, 400, 400))
            {
                g.Button("A");
                g.CheckBox("C", ref m.Check);
                g.Focus("m/A");
            }
        });
        Assert.Equal("m/C", t.Gui.FocusedId);
        Run(t, m, None);
        Assert.Equal("m/A", t.Gui.FocusedId);
    }

    [Fact]
    public void Focus_of_an_unknown_id_is_dropped_and_an_empty_id_takes_the_focus_away()
    {
        using var t = Testing();
        var m = new Menu();
        Run(t, m, None);
        Run(t, m, Keys(Key.Tab));
        Assert.Equal("m/A", t.Gui.FocusedId);
        t.Gui.Focus("m/Nothing");
        Run(t, m, None);
        Run(t, m, None);
        Assert.Equal("m/A", t.Gui.FocusedId);
        // The request was dropped: a control of that id drawn later does not take the focus.
        t.Run(g =>
        {
            using (g.Panel("m", 100, 100, 400, 400))
            {
                g.Button("A");
                g.Button("Nothing");
            }
        });
        Assert.Equal("m/A", t.Gui.FocusedId);

        t.Gui.Focus("");
        Assert.Null(t.Gui.FocusedId);
        Run(t, m, None);
        Assert.Null(t.Gui.FocusedId);
    }

    [Fact]
    public void Focus_wins_over_a_new_panel()
    {
        using var t = NewPanels();
        var m = new Menu();
        t.Gui.Focus("m/S");
        Run(t, m, None);
        Assert.Equal("m/S", t.Gui.FocusedId);
        Run(t, m, Keys(Key.Right));
        Assert.Equal(0.55f, m.Value, 0.0001f);
    }
}
