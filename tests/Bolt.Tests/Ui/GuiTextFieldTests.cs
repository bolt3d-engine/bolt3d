using System.Numerics;
using Bolt.Ui;

namespace Bolt.Tests.Ui;

/// <summary>The text field: focus, typing, keys, the clipboard and scrolling.</summary>
[Collection("GraphicsDevice")]
public sealed class GuiTextFieldTests
{
    static Color TextColor => Theme.Dark.GetColor("textfield", null, "text-color");

    // One frame of a field with no label (its whole rectangle is the field) in a panel whose column is `width` wide.
    // Returns what it returned.
    static bool RunField(GuiTesting t, ref string value, GuiInput input, out Rect rect, float width = 384)
    {
        bool changed = false;
        string v = value;
        Rect r = default;
        float padding = t.Gui.Theme.GetNumber("panel", null, "padding");
        t.Run(g =>
        {
            using (g.Panel("p", 100, 100, width + 2 * padding, 200))
            {
                changed = g.TextField("##v", ref v);
                r = g.LastRect;
            }
        }, input);
        value = v;
        rect = r;
        return changed;
    }

    static Vector2 RightEnd(Rect r) => new(r.Right - 2, r.Y + r.Height / 2);

    // Lays the field out, then clicks at the right end of it (pressed then released).
    static Rect Focus(GuiTesting t, ref string value)
    {
        RunField(t, ref value, GuiTesting.Input(), out var rect);
        RunField(t, ref value, GuiTesting.Input(RightEnd(rect), down: true, pressed: true), out _);
        RunField(t, ref value, GuiTesting.Input(RightEnd(rect), released: true), out _);
        return rect;
    }

    static GuiInput Keys(Key[] pressed, Key[]? down = null, string typed = "", double time = 0) =>
        GuiTesting.Input(new Vector2(-10, -10), keysPressed: pressed, keysDown: [.. down ?? [], .. pressed],
            typed: typed, time: time);

    [Fact]
    public void Typing_into_a_focused_field_inserts_at_the_caret()
    {
        using var t = new GuiTesting();
        string value = "";
        Focus(t, ref value);
        Assert.True(RunField(t, ref value, GuiTesting.Input(new Vector2(-10, -10), typed: "ab"), out _));
        Assert.Equal("ab", value);
        Assert.False(RunField(t, ref value, GuiTesting.Input(new Vector2(-10, -10)), out _));
        Assert.True(RunField(t, ref value, GuiTesting.Input(new Vector2(-10, -10), typed: "c"), out _));
        Assert.Equal("abc", value);
    }

    [Fact]
    public void Typing_into_an_unfocused_field_does_nothing()
    {
        using var t = new GuiTesting();
        string value = "x";
        RunField(t, ref value, GuiTesting.Input(), out _);
        Assert.False(RunField(t, ref value, GuiTesting.Input(typed: "ab", keysPressed: [Key.Backspace]), out _));
        Assert.Equal("x", value);
    }

    [Fact]
    public void Keys_move_select_and_delete()
    {
        using var t = new GuiTesting();
        string value = "hello";
        Focus(t, ref value);
        RunField(t, ref value, Keys([Key.Home]), out _);
        RunField(t, ref value, Keys([Key.Right], [Key.ShiftLeft]), out _);
        RunField(t, ref value, Keys([Key.Right], [Key.ShiftLeft]), out _);
        Assert.True(RunField(t, ref value, Keys([Key.Delete]), out _));
        Assert.Equal("llo", value);
        RunField(t, ref value, Keys([Key.End]), out _);
        Assert.True(RunField(t, ref value, Keys([Key.Backspace]), out _));
        Assert.Equal("ll", value);
        // Left then typing inserts before the last character.
        RunField(t, ref value, Keys([Key.Left]), out _);
        RunField(t, ref value, GuiTesting.Input(new Vector2(-10, -10), typed: "x"), out _);
        Assert.Equal("lxl", value);
    }

    [Fact]
    public void A_held_Backspace_repeats_after_a_delay()
    {
        using var t = new GuiTesting();
        string value = "hello";
        Focus(t, ref value);
        RunField(t, ref value, Keys([Key.End]), out _);
        RunField(t, ref value, Keys([Key.Backspace]), out _);
        Assert.Equal("hell", value);
        Assert.False(RunField(t, ref value, Keys([], [Key.Backspace], time: 0.3), out _));
        Assert.Equal("hell", value);
        // A slow frame: well past the delay, still only one more character.
        Assert.True(RunField(t, ref value, Keys([], [Key.Backspace], time: 0.6), out _));
        Assert.Equal("hel", value);
        // Released: no more repeats.
        RunField(t, ref value, Keys([], time: 0.7), out _);
        RunField(t, ref value, Keys([], [Key.Backspace], time: 2), out _);
        Assert.Equal("hel", value);
    }

    [Fact]
    public void A_held_Backspace_does_not_catch_up_after_a_stall()
    {
        using var t = new GuiTesting();
        string value = "abcdefgh";
        Focus(t, ref value);
        RunField(t, ref value, Keys([Key.End]), out _);
        RunField(t, ref value, Keys([Key.Backspace]), out _);
        RunField(t, ref value, Keys([], [Key.Backspace], time: 0.6), out _);
        Assert.Equal("abcdef", value);
        // A stall from 0.6 to 3.0: one more character, then nothing until 1/30 s has passed.
        RunField(t, ref value, Keys([], [Key.Backspace], time: 3.0), out _);
        Assert.Equal("abcde", value);
        Assert.False(RunField(t, ref value, Keys([], [Key.Backspace], time: 3.0 + 1.0 / 144), out _));
        Assert.False(RunField(t, ref value, Keys([], [Key.Backspace], time: 3.0 + 2.0 / 144), out _));
        Assert.Equal("abcde", value);
        Assert.True(RunField(t, ref value, Keys([], [Key.Backspace], time: 3.0 + 1.0 / 30 + 0.001), out _));
        Assert.Equal("abcd", value);
    }

    [Fact]
    public void A_key_held_through_losing_focus_waits_for_a_new_press()
    {
        using var t = new GuiTesting();
        string value = "hello";
        var rect = Focus(t, ref value);
        RunField(t, ref value, Keys([Key.End]), out _);
        RunField(t, ref value, Keys([Key.Backspace]), out _);
        Assert.Equal("hell", value);
        // A click elsewhere with Backspace held, then a click back on the field, still held.
        RunField(t, ref value, GuiTesting.Input(new Vector2(5, 5), down: true, pressed: true,
            keysDown: [Key.Backspace], time: 0.1), out _);
        Assert.False(t.Gui.WantsKeys);
        RunField(t, ref value, GuiTesting.Input(new Vector2(5, 5), released: true, keysDown: [Key.Backspace],
            time: 0.2), out _);
        RunField(t, ref value, GuiTesting.Input(RightEnd(rect), down: true, pressed: true, keysDown: [Key.Backspace],
            time: 1.0), out _);
        Assert.True(t.Gui.WantsKeys);
        foreach (double time in new[] { 1.1, 1.6, 2.0, 3.0 })
            RunField(t, ref value, GuiTesting.Input(RightEnd(rect), keysDown: [Key.Backspace], time: time), out _);
        Assert.Equal("hell", value);
        // A new press acts.
        RunField(t, ref value, Keys([Key.Backspace], time: 3.1), out _);
        Assert.Equal("hel", value);
    }

    [Fact]
    public void A_held_Right_moves_the_caret_after_a_delay()
    {
        using var t = new GuiTesting();
        string value = "hello";
        Focus(t, ref value);
        RunField(t, ref value, Keys([Key.Home]), out _);
        RunField(t, ref value, Keys([Key.Right]), out _);
        RunField(t, ref value, Keys([], [Key.Right], time: 0.3), out _);
        RunField(t, ref value, Keys([], [Key.Right], time: 0.6), out _);
        RunField(t, ref value, Keys([], typed: "x", time: 0.7), out _);
        Assert.Equal("hexllo", value);
    }

    [Fact]
    public void Ctrl_A_C_V_copy_and_paste()
    {
        using var t = new GuiTesting();
        string value = "hello";
        Focus(t, ref value);
        string? written = null;
        RunField(t, ref value, Keys([Key.A], [Key.ControlLeft]), out _);
        RunField(t, ref value, Keys([Key.C], [Key.ControlLeft]) with { WriteClipboard = s => written = s }, out _);
        Assert.Equal("hello", written);
        Assert.Equal("hello", value);
        Assert.True(RunField(t, ref value, Keys([Key.V], [Key.ControlRight]) with { ReadClipboard = () => "X" },
            out _));
        Assert.Equal("X", value);
    }

    [Fact]
    public void Ctrl_X_cuts_the_selection()
    {
        using var t = new GuiTesting();
        string value = "hello";
        Focus(t, ref value);
        string? written = null;
        // Shift+Left twice selects "lo"; Ctrl+X copies it and erases it.
        RunField(t, ref value, Keys([Key.Left], [Key.ShiftLeft]), out _);
        RunField(t, ref value, Keys([Key.Left], [Key.ShiftLeft]), out _);
        Assert.True(RunField(t, ref value, Keys([Key.X], [Key.ControlLeft]) with { WriteClipboard = s => written = s },
            out _));
        Assert.Equal("lo", written);
        Assert.Equal("hel", value);
        // With nothing selected it does nothing.
        written = null;
        Assert.False(RunField(t, ref value, Keys([Key.X], [Key.ControlLeft]) with { WriteClipboard = s => written = s },
            out _));
        Assert.Null(written);
        Assert.Equal("hel", value);
    }

    [Fact]
    public void A_tap_pressed_and_released_in_one_step_gives_the_field_the_keys()
    {
        using var t = new GuiTesting();
        string value = "";
        RunField(t, ref value, GuiTesting.Input(), out var rect);
        RunField(t, ref value, GuiTesting.Input(RightEnd(rect), pressed: true, released: true), out _);
        Assert.True(t.Gui.WantsKeys);
        Assert.True(RunField(t, ref value, GuiTesting.Input(new Vector2(-10, -10), typed: "ab"), out _));
        Assert.Equal("ab", value);
    }

    [Fact]
    public void Pasting_several_lines_keeps_the_first()
    {
        using var t = new GuiTesting();
        string value = "";
        Focus(t, ref value);
        RunField(t, ref value, Keys([Key.V], [Key.ControlLeft]) with { ReadClipboard = () => "one\ntwo" }, out _);
        Assert.Equal("one", value);
        RunField(t, ref value, Keys([Key.V], [Key.ControlLeft]) with { ReadClipboard = () => "!\r\nthree" }, out _);
        Assert.Equal("one!", value);
        // No clipboard: nothing happens.
        Assert.False(RunField(t, ref value, Keys([Key.V], [Key.ControlLeft]), out _));
        Assert.Equal("one!", value);
    }

    [Fact]
    public void A_line_break_in_the_value_shows_as_a_space()
    {
        using var t = new GuiTesting();
        List<(Vector2 min, Vector2 max, Color color)> Drawn(string text)
        {
            int before = t.Fake.Quads().Count;
            string v = text;
            Assert.False(RunField(t, ref v, GuiTesting.Input(), out _));
            Assert.Equal(text, v);
            return t.Fake.Quads().Skip(before).Where(q => q.color == TextColor).ToList();
        }
        var spaced = Drawn("a b");
        var broken = Drawn("a\nb");
        Assert.Equal(2, spaced.Count);
        Assert.Equal(spaced, broken);
    }

    [Fact]
    public void Clicking_elsewhere_or_Enter_unfocuses()
    {
        using var t = new GuiTesting();
        string value = "abc";
        Focus(t, ref value);
        Assert.True(t.Gui.WantsKeys);
        // The Enter that lets the keys go is still the GUI's in its frame (WantsKeys); the next frame is the game's.
        RunField(t, ref value, Keys([Key.Enter]), out _);
        Assert.True(t.Gui.WantsKeys);
        RunField(t, ref value, GuiTesting.Input(), out _);
        Assert.False(t.Gui.WantsKeys);
        RunField(t, ref value, GuiTesting.Input(typed: "x"), out _);
        Assert.Equal("abc", value);

        Focus(t, ref value);
        Assert.True(t.Gui.WantsKeys);
        RunField(t, ref value, GuiTesting.Input(new Vector2(5, 5), down: true, pressed: true), out _);
        Assert.False(t.Gui.WantsKeys);

        // Escape leaves the field, and is not the GUI's Back while a field has the keys.
        Focus(t, ref value);
        RunField(t, ref value, Keys([Key.Escape]), out _);
        Assert.False(t.Gui.Back);
        Assert.True(t.Gui.WantsKeys);
        RunField(t, ref value, GuiTesting.Input(), out _);
        Assert.False(t.Gui.WantsKeys);

        // A field that is not drawn loses the focus.
        Focus(t, ref value);
        t.Run(_ => { });
        Assert.False(t.Gui.WantsKeys);
    }

    [Fact]
    public void The_caret_stays_visible_in_a_long_value()
    {
        using var t = new GuiTesting();
        string value = new('a', 200);
        RunField(t, ref value, GuiTesting.Input(), out var rect, width: 150);
        Assert.Equal(150, rect.Width);
        RunField(t, ref value, GuiTesting.Input(new Vector2(rect.X + 20, rect.Y + 5), down: true, pressed: true),
            out _, width: 150);
        RunField(t, ref value, Keys([Key.End]), out _, width: 150);

        // Every text-coloured quad (the glyphs shown and the caret) lies inside the field.
        List<(Vector2 min, Vector2 max, Color color)> Drawn(double time)
        {
            int before = t.Fake.Quads().Count;
            RunField(t, ref value, GuiTesting.Input(new Vector2(-10, -10), time: time), out _, width: 150);
            return t.Fake.Quads().Skip(before).Where(q => q.color == TextColor).ToList();
        }
        var shown = Drawn(0);
        Assert.NotEmpty(shown);
        Assert.All(shown, q =>
        {
            Assert.InRange(q.min.X, rect.X, rect.Right);
            Assert.InRange(q.max.X, rect.X, rect.Right);
        });
        // The caret blinks: half a second later the same text is drawn without it. It is the rightmost thing drawn.
        var blinkedOff = Drawn(0.75);
        Assert.True(blinkedOff.Count < shown.Count);
        float caretRight = shown.Max(q => q.max.X);
        Assert.True(caretRight > blinkedOff.Max(q => q.max.X));
        Assert.InRange(caretRight, rect.Right - 16, rect.Right);
        Assert.Equal(new string('a', 200), value);
    }
}
