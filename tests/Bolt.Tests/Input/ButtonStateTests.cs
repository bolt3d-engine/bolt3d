namespace Bolt.Tests.Input;

public class ButtonStateTests
{
    [Fact]
    public void Press_is_reported_for_one_frame()
    {
        var s = new ButtonState(16);
        s.Set(3, true);
        Assert.True(s.IsDown(3)); Assert.True(s.WasPressed(3));
        s.Advance();
        Assert.True(s.IsDown(3)); Assert.False(s.WasPressed(3));
    }

    [Fact]
    public void Release_is_reported_for_one_frame()
    {
        var s = new ButtonState(16);
        s.Set(3, true); s.Advance();
        s.Set(3, false);
        Assert.False(s.IsDown(3)); Assert.True(s.WasReleased(3));
        s.Advance();
        Assert.False(s.IsDown(3)); Assert.False(s.WasReleased(3));
    }

    [Fact]
    public void Tap_within_one_poll_is_still_a_press_and_a_release()
    {
        var s = new ButtonState(16);
        s.Set(3, true); s.Set(3, false);
        Assert.False(s.IsDown(3)); Assert.True(s.WasPressed(3)); Assert.True(s.WasReleased(3));
        s.Advance();
        Assert.False(s.WasPressed(3)); Assert.False(s.WasReleased(3));
    }

    [Fact]
    public void Out_of_range_codes_are_ignored()
    {
        var s = new ButtonState(4); s.Set(99, true); s.Set(-1, true);
        Assert.False(s.IsDown(99)); Assert.False(s.IsDown(-1));
        Assert.False(s.WasPressed(99)); Assert.False(s.WasReleased(-1));
    }
}
