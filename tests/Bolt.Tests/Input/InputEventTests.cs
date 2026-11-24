namespace Bolt.Tests.Input;

public class InputEventTests
{
    [Fact]
    public void Key_events_arrive_in_order_and_auto_repeat_is_not_a_new_press()
    {
        var k = new Keyboard();
        var seen = new List<string>();
        k.KeyPressed += key => seen.Add($"+{key}");
        k.KeyReleased += key => seen.Add($"-{key}");
        k.CharTyped += c => seen.Add($"'{c}'");
        k.Press(Key.A); k.Type('a');
        k.Press(Key.A); k.Type('a');        // the platform's auto-repeat
        k.Press(Key.B);
        k.Release(Key.A); k.Release(Key.B);
        k.Press(Key.A);
        Assert.Equal(["+A", "'a'", "'a'", "+B", "-A", "-B", "+A"], seen);
    }

    [Fact]
    public void Presses_between_two_steps_are_all_reported_though_the_polled_state_merges_them()
    {
        var k = new Keyboard();
        var presses = 0;
        k.KeyPressed += _ => presses++;
        k.Press(Key.Space); k.Release(Key.Space);
        k.Press(Key.Space); k.Release(Key.Space);
        Assert.Equal(2, presses);
        Assert.True(k.WasPressed(Key.Space));
        Assert.False(k.IsDown(Key.Space));
    }

    [Fact]
    public void Key_events_update_the_polled_state_as_before()
    {
        var k = new Keyboard();
        k.Press(Key.Q);
        Assert.True(k.IsDown(Key.Q)); Assert.True(k.WasPressed(Key.Q));
        k.Release(Key.Q);
        Assert.False(k.IsDown(Key.Q)); Assert.True(k.WasReleased(Key.Q));
    }

    [Fact]
    public void Mouse_button_and_wheel_events_arrive_in_order()
    {
        var m = new Mouse();
        var seen = new List<string>();
        m.ButtonPressed += b => seen.Add($"+{b}");
        m.ButtonReleased += b => seen.Add($"-{b}");
        m.Scrolled += amount => seen.Add($"~{amount}");
        m.Press(MouseButton.Left); m.Release(MouseButton.Left);
        m.AddWheel(-1);
        m.Press(MouseButton.Right);
        Assert.Equal(["+Left", "-Left", "~-1", "+Right"], seen);
        Assert.True(m.IsDown(MouseButton.Right));
        Assert.Equal(-1f, m.Wheel);
    }
}
