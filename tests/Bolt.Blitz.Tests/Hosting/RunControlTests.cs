namespace Bolt.Blitz.Tests.Hosting;

/// <summary>The parts of the run control that need no window: frame lists, input scripts, the PNG writer.</summary>
public class RunControlTests
{
    [Fact]
    public void Frame_lists_take_numbers_ranges_and_steps()
    {
        Assert.Equal([60, 300, 900], RunControl.ParseFrames("60,300,900"));
        Assert.Equal([10, 11, 12], RunControl.ParseFrames("10-12"));
        Assert.Equal([1, 61, 121], RunControl.ParseFrames("1-150/60"));
        Assert.Equal([5, 7, 8], RunControl.ParseFrames(" 5 , 7-8 "));
        Assert.Equal([60, 120, 180], RunControl.ParseFrames("0-180/60"));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData("x")]
    [InlineData("9-3")]
    [InlineData("1-10/0")]
    public void Bad_frame_lists_are_refused(string text) =>
        Assert.Throws<FormatException>(() => RunControl.ParseFrames(text).ToList());

    [Fact]
    public void An_input_script_reads_keys_mouse_wheel_typing_and_close_by_frame()
    {
        var script = InputScript.Parse("""
            # a comment
            0 key space press
            120 key 200 down      # up arrow
            +10 key up up
            300 mouse 320,240 click 2
            310 mouse down
            320 wheel -2
            400 type Hi there
            500 close
            """);
        Assert.Equal(
        [
            (0, InputEventKind.KeyDown, 57), (1, InputEventKind.KeyUp, 57),
            (120, InputEventKind.KeyDown, 200), (130, InputEventKind.KeyUp, 200),
            (300, InputEventKind.MouseMove, 0), (300, InputEventKind.MouseDown, 2), (301, InputEventKind.MouseUp, 2),
            (310, InputEventKind.MouseDown, 1), (320, InputEventKind.Wheel, -2), (400, InputEventKind.Type, 0),
            (500, InputEventKind.Close, 0),
        ], script.Events.Select(e => (e.Frame, e.Kind, e.Code)));
        Assert.Equal((320, 240), (script.Events[4].X, script.Events[4].Y));
        Assert.Equal("Hi there", script.Events[9].Text);
    }

    [Fact]
    public void A_press_releases_after_events_of_the_same_frame_that_come_later()
    {
        var script = InputScript.Parse("5 key a press\n6 key b down");
        Assert.Equal([(5, 30, InputEventKind.KeyDown), (6, 30, InputEventKind.KeyUp), (6, 48, InputEventKind.KeyDown)],
            script.Events.Select(e => (e.Frame, e.Code, e.Kind)));
    }

    [Theory]
    [InlineData("key space press", "starts with a frame number")]
    [InlineData("10 key nosuchkey press", "unknown key 'nosuchkey'")]
    [InlineData("10 key space hold", "down, up or press")]
    [InlineData("10 mouse 3;4", "click, down or up")]
    [InlineData("10 mouse 1,2 click 9", "bad mouse button")]
    [InlineData("10 jump", "unknown event 'jump'")]
    [InlineData("20 close\n10 close", "comes before")]
    public void Bad_scripts_name_the_line_and_the_problem(string text, string message)
    {
        var e = Assert.Throws<FormatException>(() => InputScript.Parse(text, "in.txt"));
        Assert.StartsWith("in.txt(", e.Message);
        Assert.Contains(message, e.Message);
    }

    [Fact]
    public void Keys_are_named_or_numbered()
    {
        Assert.Equal(1, InputScript.KeyCode("Esc"));
        Assert.Equal(28, InputScript.KeyCode("enter"));
        Assert.Equal(205, InputScript.KeyCode("right"));
        Assert.Equal(44, InputScript.KeyCode("z"));
        Assert.Equal(11, InputScript.KeyCode("key0"));
        Assert.Equal(59, InputScript.KeyCode("F1"));
        Assert.Equal(17, InputScript.KeyCode("17"));
        Assert.Null(InputScript.KeyCode("256"));
    }

    [Fact]
    public void Typed_characters_map_to_their_us_keys()
    {
        Assert.Equal((30, false), BlitzInput.ScancodeTyping('a'));
        Assert.Equal((30, true), BlitzInput.ScancodeTyping('A'));
        Assert.Equal((2, true), BlitzInput.ScancodeTyping('!'));
        Assert.Equal((57, false), BlitzInput.ScancodeTyping(' '));
    }

    [Fact]
    public void The_png_writer_writes_a_file_any_decoder_reads_back()
    {
        var pixels = new Color[6];
        for (var i = 0; i < pixels.Length; i++) pixels[i] = new Color((byte)(i * 40), (byte)(255 - i * 40), (byte)i);
        var path = Path.Combine(Path.GetTempPath(), $"bolt-png-{Guid.NewGuid():N}.png");
        try
        {
            File.WriteAllBytes(path, PngFile.Encode(pixels, 3, 2));
            var back = Texture.LoadPixels(path, out var width, out var height);
            Assert.Equal((3, 2), (width, height));
            Assert.Equal(pixels, back);
        }
        finally { File.Delete(path); }
    }
}
