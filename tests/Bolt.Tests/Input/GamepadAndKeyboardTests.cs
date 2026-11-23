namespace Bolt.Tests.Input;

public class GamepadAndKeyboardTests
{
    [Fact]
    public void Keyboard_reports_press_and_release()
    {
        var k = new Keyboard();
        k.State.Set((int)Key.Space, true);
        Assert.True(k.IsDown(Key.Space)); Assert.True(k.WasPressed(Key.Space));
        k.State.Advance();
        k.State.Set((int)Key.Space, false);
        Assert.False(k.IsDown(Key.Space)); Assert.True(k.WasReleased(Key.Space));
        Assert.False(k.IsDown(Key.Unknown));
    }

    [Fact]
    public void Gamepad_defaults_to_disconnected_and_neutral()
    {
        var g = new Gamepad();
        Assert.False(g.IsConnected); Assert.Equal("", g.Name);
        Assert.False(g.IsDown(GamepadButton.A)); Assert.Equal(0f, g.Axis(GamepadAxis.LeftX));
    }

    [Fact]
    public void Gamepad_reports_fed_state()
    {
        var g = new Gamepad();
        g.SetConnected(true); g.SetName("Pad"); g.SetAxis(GamepadAxis.RightTrigger, 0.5f);
        g.SetButton(GamepadButton.A, true);
        Assert.True(g.IsConnected); Assert.Equal("Pad", g.Name);
        Assert.Equal(0.5f, g.Axis(GamepadAxis.RightTrigger));
        Assert.True(g.IsDown(GamepadButton.A)); Assert.True(g.WasPressed(GamepadButton.A));
        g.Advance();
        Assert.True(g.IsDown(GamepadButton.A)); Assert.False(g.WasPressed(GamepadButton.A));
        g.SetButton(GamepadButton.A, false);
        Assert.True(g.WasReleased(GamepadButton.A));
    }

    [Fact]
    public void Gamepad_name_set_to_null_reads_as_empty()
    {
        var g = new Gamepad();
        g.SetName("Pad");
        g.SetName(null);
        Assert.Equal("", g.Name);
    }
}
