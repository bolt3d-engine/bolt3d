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

public class HandlerErrorTests
{
    private sealed class Boom(string text) : Exception(text);

    [Fact]
    public void A_throwing_key_handler_does_not_unwind_into_the_platform_and_surfaces_when_asked()
    {
        var k = new Keyboard();
        var second = 0;
        k.KeyPressed += _ => throw new Boom("first");
        k.KeyPressed += _ => second++;       // later handlers still run
        k.Press(Key.A);
        Assert.Equal(1, second);
        Assert.True(k.IsDown(Key.A));
        var e = Assert.Throws<Boom>(k.Errors.ThrowIfAny);
        Assert.Equal("first", e.Message);
        k.Errors.ThrowIfAny();               // delivered once
    }

    [Fact]
    public void The_first_error_is_kept_and_the_later_ones_dropped()
    {
        var m = new Mouse();
        var n = 0;
        m.ButtonPressed += _ => throw new Boom("press " + ++n);
        m.Scrolled += _ => throw new Boom("scroll");
        m.Press(MouseButton.Left);
        m.AddWheel(1);
        Assert.Equal("press 1", Assert.Throws<Boom>(m.Errors.ThrowIfAny).Message);
        Assert.Equal(1f, m.Wheel);
    }

    [Fact]
    public void Typed_characters_and_releases_are_guarded_too()
    {
        var k = new Keyboard();
        k.CharTyped += _ => throw new Boom("char");
        k.Type('x');
        Assert.Throws<Boom>(k.Errors.ThrowIfAny);
        k.KeyReleased += _ => throw new Boom("release");
        k.Release(Key.A);
        Assert.Throws<Boom>(k.Errors.ThrowIfAny);
    }

    [Fact]
    public void Keyboard_and_mouse_can_share_one_error_slot()
    {
        var errors = new DeferredErrors();
        var k = new Keyboard { Errors = errors };
        var m = new Mouse { Errors = errors };
        k.KeyPressed += _ => throw new Boom("key");
        m.ButtonPressed += _ => throw new Boom("button");
        m.Press(MouseButton.Left);
        k.Press(Key.A);
        Assert.Equal("button", Assert.Throws<Boom>(errors.ThrowIfAny).Message);
    }
}
