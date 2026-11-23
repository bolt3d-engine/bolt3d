namespace Bolt.Blitz.Tests.Runtime;

public class TestHostTests
{
    static void NothingLeft(Action a) =>
        Assert.Equal("TestHost: nothing left in the script", Assert.Throws<BlitzRuntimeException>(a).BlitzMessage);

    [Fact] public void Write_and_WriteLine_use_newline_line_ends()
    {
        var h = new TestHost();
        h.Write("a"); h.WriteLine("b");
        Assert.Equal("ab\n", h.Output.ToString());
    }

    [Fact] public void ReadLine_echoes_prompt_and_answer_and_runs_out()
    {
        var h = new TestHost("one\ntwo");
        Assert.Equal("one", h.ReadLine("? "));
        Assert.Equal("two", h.ReadLine("> "));
        Assert.Equal("? one\n> two\n", h.Output.ToString());
        NothingLeft(() => h.ReadLine("x"));
    }

    [Fact] public void ReadLine_with_no_input_throws()
    {
        NothingLeft(() => new TestHost().ReadLine(""));
    }

    [Fact] public void Clock_is_MilliSecs_and_Delay_advances_it()
    {
        var h = new TestHost { Clock = 100 };
        h.Delay(50);
        Assert.Equal(150, h.MilliSecs);
    }

    [Fact] public void KeyDown_looks_at_the_head_and_KeyHit_consumes_it()
    {
        var h = new TestHost();
        h.Press(30); h.Press(31);
        Assert.True(h.KeyDown(30));
        Assert.True(h.KeyDown(30));
        Assert.False(h.KeyDown(31));
        Assert.Equal(0, h.KeyHit(31));
        Assert.Equal(1, h.KeyHit(30));
        Assert.False(h.KeyDown(30));
        Assert.True(h.KeyDown(31));
        Assert.Equal(1, h.KeyHit(31));
    }

    [Fact] public void GetKey_returns_ascii_or_zero_and_WaitKey_throws_when_empty()
    {
        var h = new TestHost();
        Assert.Equal(0, h.GetKey());
        h.Press(30, 'a'); h.Press(31, 'b');
        Assert.Equal('a', h.GetKey());
        Assert.Equal('b', h.WaitKey());
        NothingLeft(() => h.WaitKey());
    }

    [Fact] public void FlushKeys_empties_the_queue()
    {
        var h = new TestHost();
        h.Press(1); h.FlushKeys();
        Assert.False(h.KeyDown(1));
    }

    [Fact] public void Mouse_queue_works_like_the_key_queue()
    {
        var h = new TestHost();
        h.Click(1); h.Click(2);
        Assert.True(h.MouseDown(1));
        Assert.Equal(0, h.MouseHit(2));
        Assert.Equal(1, h.MouseHit(1));
        Assert.Equal(2, h.GetMouse());
        Assert.Equal(0, h.GetMouse());
        h.Click(3);
        Assert.Equal(3, h.WaitMouse());
        NothingLeft(() => h.WaitMouse());
        h.Click(1); h.FlushMouse();
        Assert.False(h.MouseDown(1));
    }

    [Fact] public void MoveMouse_sets_the_position_and_speeds_are_zero()
    {
        var h = new TestHost();
        h.MoveMouse(10, 20);
        Assert.Equal((10, 20, 0), (h.MouseX, h.MouseY, h.MouseZ));
        Assert.Equal((0, 0, 0), (h.MouseXSpeed(), h.MouseYSpeed(), h.MouseZSpeed()));
    }

    [Fact] public void A_hundred_thousand_empty_polls_in_a_row_throw()
    {
        var h = new TestHost();
        for (var i = 0; i < 99_999; i++) h.KeyDown(1);
        NothingLeft(() => h.KeyDown(1));
        var m = new TestHost();
        NothingLeft(() => { for (var i = 0; i < 100_001; i++) m.MouseHit(1); });
    }

    [Fact] public void A_non_empty_poll_resets_the_count()
    {
        var h = new TestHost();
        for (var i = 0; i < 99_999; i++) h.KeyDown(1);
        h.Press(1);
        Assert.True(h.KeyDown(1));
        h.KeyHit(1);
        for (var i = 0; i < 99_999; i++) h.KeyDown(1);
    }

    [Fact] public void DebugLog_and_ProgramEnded_are_recorded()
    {
        var h = new TestHost();
        Assert.False(h.Ended);
        h.DebugLog("x");
        h.ProgramEnded(true);
        Assert.Equal(["x"], h.DebugLines);
        Assert.True(h.Ended);
        Assert.True(h.EndedByEnd);
        var f = new TestHost();
        f.ProgramEnded(false);
        Assert.True(f.Ended);
        Assert.False(f.EndedByEnd);
    }

    [Fact] public void ConsoleHost_window_members_throw()
    {
        var h = new ConsoleHost();
        Assert.Equal("This command needs a window", Assert.Throws<BlitzRuntimeException>(() => h.KeyDown(1)).BlitzMessage);
        Assert.Throws<BlitzRuntimeException>(() => h.MouseX);
        Assert.Throws<BlitzRuntimeException>(() => h.MoveMouse(1, 2));
        Assert.True(h.MilliSecs >= 0);
    }
}
