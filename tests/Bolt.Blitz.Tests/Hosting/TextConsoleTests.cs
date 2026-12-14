namespace Bolt.Blitz.Tests.Hosting;

/// <summary>Print's cursor and scroll arithmetic and Input's line editor and key repeat, with no window. Source:
/// bbgraphics.cpp startPrinting, bbPrint, bbLocate, bbInput; the scroll amounts were confirmed on Blitz3D 1.98 by the
/// pixel tests in Bolt.Blitz.SmokeTests TextTests.</summary>
public class TextConsoleTests
{
    // The error screen's wrapping: 8 pixels a character, as the default font.
    static string[] Wrap(string text, int width) => TextConsole.Wrap(text, width, t => t.Length * 8).ToArray();

    [Fact] public void Wrap_breaks_at_spaces_and_inside_only_too_long_words()
    {
        Assert.Equal(["Integer divide", "by zero"], Wrap("Integer divide by zero", 16 * 8));
        Assert.Equal(["short"], Wrap("short  ", 16 * 8));
        Assert.Equal([""], Wrap("", 16 * 8));
        Assert.Equal(["abcdefgh", "ijk lm"], Wrap("abcdefghijk lm", 8 * 8));
        Assert.Equal(["abcdefgh", "ijk", "lmnop"], Wrap("abcdefghijk lmnop", 8 * 8));
        Assert.Equal(["word", "next"], Wrap("word    next", 6 * 8));
        Assert.Equal(["a", "b", "c"], Wrap("abc", 0));   // at least one character a line
    }

    [Fact]
    public void Thirty_prints_of_a_13_pixel_font_on_a_300_pixel_display_scroll_12_then_13()
    {
        var y = 0;
        var scrolls = new List<int>();
        for (var i = 0; i < 30; i++)
        {
            var dy = TextConsole.ScrollAmount(y, 13, 300);
            scrolls.Add(dy);
            y -= dy;           // startPrinting: curs_y = height - fontHeight
            y += 13;           // bbPrint
        }
        Assert.All(scrolls.Take(23), s => Assert.Equal(0, s));
        Assert.Equal(12, scrolls[23]);
        Assert.All(scrolls.Skip(24), s => Assert.Equal(13, s));
        Assert.Equal(300, y);
    }

    [Theory]
    [InlineData(0, 13, 300, 0)]
    [InlineData(287, 13, 300, 0)]
    [InlineData(288, 13, 300, 1)]
    [InlineData(300, 13, 300, 13)]
    [InlineData(0, 400, 300, 100)]              // a font taller than the display
    [InlineData(int.MaxValue, 13, 300, int.MaxValue - 287)]   // no overflow
    [InlineData(int.MaxValue, int.MaxValue, 0, int.MaxValue)]
    public void The_scroll_is_the_overflow_of_the_cell(int cursorY, int fontHeight, int height, int expected) =>
        Assert.Equal(expected, TextConsole.ScrollAmount(cursorY, fontHeight, height));

    [Theory]
    [InlineData(100, 50, 100, 50)]
    [InlineData(-5, -7, 0, 0)]
    [InlineData(1000, 1000, 400, 300)]
    [InlineData(400, 300, 400, 300)]
    public void Locate_clamps_to_the_display(int x, int y, int ex, int ey) =>
        Assert.Equal((ex, ey), TextConsole.Locate(x, y, 400, 300));

    [Theory]
    [InlineData(0, true)]
    [InlineData(319, true)]
    [InlineData(320, false)]
    [InlineData(639, false)]
    [InlineData(640, true)]
    public void The_cursor_blinks_every_320_ms(long ms, bool on) => Assert.Equal(on, TextConsole.CursorOn(ms));

    // ----- the line editor -----

    const int Bs = 8, Enter = 13, Esc = 27, Del = 4, Home = 1, End = 2, Left = 31, Right = 30, Up = 28, Down = 29;

    static LineEditor Type(params object[] keys)
    {
        var editor = new LineEditor(code => code is >= 32 and <= 255);
        foreach (var k in keys)
        {
            if (k is string s)
                foreach (var c in s) editor.Key(c);
            else
                editor.Key((int)k);
        }
        return editor;
    }

    [Fact]
    public void Typing_ab_left_c_enter_gives_acb()
    {
        var e = Type("ab", Left, "c", Enter);
        Assert.Equal("acb", e.Text);
        Assert.True(e.Done);
    }

    [Fact]
    public void Esc_clears_the_line_and_does_not_end_it()
    {
        var e = Type("hello", Esc);
        Assert.Equal("", e.Text);
        Assert.Equal(0, e.Cursor);
        Assert.False(e.Done);
        e.Key('x');
        e.Key(Enter);
        Assert.Equal("x", e.Text);
    }

    [Fact]
    public void Backspace_deletes_before_the_cursor_and_does_nothing_at_the_start()
    {
        Assert.Equal("ac", Type("abc", Left, Bs).Text);
        Assert.Equal("abc", Type("abc", Home, Bs).Text);
    }

    [Fact]
    public void Delete_removes_the_character_under_the_cursor()
    {
        Assert.Equal("bc", Type("abc", Home, Del).Text);
        Assert.Equal("abc", Type("abc", Del).Text);   // at the end: nothing
    }

    [Fact]
    public void Home_end_left_right_move_within_the_line()
    {
        var e = Type("abc", Home, Right, "X", End, "Y", Right, Left, Left, Left, Left, Left, Left, Left, "Z");
        Assert.Equal("ZaXbcY", e.Text);
        Assert.Equal(1, e.Cursor);
    }

    [Fact]
    public void Up_down_and_other_control_codes_are_ignored()
    {
        var e = Type("ab", Up, Down, 3, 5, 6, 9, 0, "c");
        Assert.Equal("abc", e.Text);
    }

    [Fact]
    public void Characters_above_127_type_when_the_font_has_them()
    {
        Assert.Equal("é", Type(233).Text);
        var narrow = new LineEditor(code => code is >= 32 and < 127);
        narrow.Key(233);
        Assert.Equal("", narrow.Text);
    }

    // ----- key repeat -----

    [Fact]
    public void A_held_key_repeats_after_280_ms_then_every_40_ms()
    {
        var r = new KeyRepeat();
        var held = true;
        r.Pressed(30, 'a', 1000);
        Assert.Equal(0, r.Poll(1280, _ => held));
        Assert.Equal('a', r.Poll(1281, _ => held));
        Assert.Equal(0, r.Poll(1320, _ => held));
        Assert.Equal('a', r.Poll(1321, _ => held));
        // A late poll catches up one repeat at a time.
        Assert.Equal('a', r.Poll(1500, _ => held));
        Assert.Equal('a', r.Poll(1500, _ => held));
        held = false;
        Assert.Equal(0, r.Poll(2000, _ => held));
        held = true;
        Assert.Equal(0, r.Poll(2000, _ => held));   // released once: forgotten until the next press
    }

    [Fact]
    public void Nothing_repeats_before_a_press() => Assert.Equal(0, new KeyRepeat().Poll(10_000, _ => true));
}
