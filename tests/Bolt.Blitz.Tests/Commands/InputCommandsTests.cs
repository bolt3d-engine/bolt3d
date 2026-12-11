namespace Bolt.Blitz.Tests.Commands;

// Keyboard and mouse commands delegate to the host (bbinput.cpp); joystick commands answer "no joystick" as a machine
// without one does. Out-of-range scancodes and buttons answer 0 instead of reaching the host.
public class InputCommandsTests
{
    static (BlitzRuntime Runtime, TestHost Host) Make()
    {
        var host = new TestHost();
        return (new BlitzRuntime(host, new BlitzRunOptions()), host);
    }

    [Fact] public void KeyHit_counts_a_press_once()
    {
        var (rt, host) = Make();
        host.Press(1);
        Assert.Equal(1, InputCommands.KeyHit(rt, 1));
        Assert.Equal(0, InputCommands.KeyHit(rt, 1));
    }

    [Fact] public void KeyDown_is_true_while_the_press_is_queued()
    {
        var (rt, host) = Make();
        host.Press(57, ' ');
        Assert.Equal(1, InputCommands.KeyDown(rt, 57));
        Assert.Equal(0, InputCommands.KeyDown(rt, 58));
        InputCommands.FlushKeys(rt);
        Assert.Equal(0, InputCommands.KeyDown(rt, 57));
    }

    [Fact] public void GetKey_and_WaitKey_return_ASCII()
    {
        var (rt, host) = Make();
        Assert.Equal(0, InputCommands.GetKey(rt));
        host.Press(30, 'a');
        host.Press(48, 'b');
        Assert.Equal('a', InputCommands.GetKey(rt));
        Assert.Equal('b', InputCommands.WaitKey(rt));
    }

    [Fact] public void Out_of_range_scancodes_and_buttons_are_zero()
    {
        var (rt, host) = Make();
        host.Press(1);
        host.Click(1);
        foreach (var k in new[] { -1, 256, int.MinValue, int.MaxValue })
        {
            Assert.Equal(0, InputCommands.KeyDown(rt, k));
            Assert.Equal(0, InputCommands.KeyHit(rt, k));
        }
        foreach (var b in new[] { -1, 0, 4, int.MinValue, int.MaxValue })
        {
            Assert.Equal(0, InputCommands.MouseDown(rt, b));
            Assert.Equal(0, InputCommands.MouseHit(rt, b));
            Assert.Equal(0, InputCommands.JoyDown(b));
            Assert.Equal(0, InputCommands.JoyHit(b, b));
        }
        Assert.Equal(1, InputCommands.KeyHit(rt, 1));
        Assert.Equal(1, InputCommands.MouseHit(rt, 1));
    }

    [Fact] public void The_first_and_last_scancodes_and_buttons_reach_the_host()
    {
        var (rt, host) = Make();
        foreach (var key in new[] { 0, 255 })
        {
            host.Press(key);
            Assert.Equal(1, InputCommands.KeyDown(rt, key));
            Assert.Equal(1, InputCommands.KeyHit(rt, key));
        }
        foreach (var button in new[] { 1, 3 })
        {
            host.Click(button);
            Assert.Equal(1, InputCommands.MouseDown(rt, button));
            Assert.Equal(1, InputCommands.MouseHit(rt, button));
        }
    }

    [Fact] public void Mouse_buttons()
    {
        var (rt, host) = Make();
        host.Click(1);
        Assert.Equal(1, InputCommands.MouseDown(rt, 1));
        Assert.Equal(1, InputCommands.MouseHit(rt, 1));
        Assert.Equal(0, InputCommands.MouseHit(rt, 1));
        host.Click(2);
        Assert.Equal(2, InputCommands.GetMouse(rt));
        Assert.Equal(0, InputCommands.GetMouse(rt));
        host.Click(3);
        Assert.Equal(3, InputCommands.WaitMouse(rt));
        host.Click(2);
        Assert.Equal(2, InputCommands.MouseWait(rt));
        host.Click(1);
        InputCommands.FlushMouse(rt);
        Assert.Equal(0, InputCommands.GetMouse(rt));
    }

    [Fact] public void Mouse_position_and_speed()
    {
        var (rt, _) = Make();
        InputCommands.MoveMouse(rt, 12, 34);
        Assert.Equal(12, InputCommands.MouseX(rt));
        Assert.Equal(34, InputCommands.MouseY(rt));
        Assert.Equal(0, InputCommands.MouseZ(rt));
        Assert.Equal(0, InputCommands.MouseXSpeed(rt));
        Assert.Equal(0, InputCommands.MouseYSpeed(rt));
        Assert.Equal(0, InputCommands.MouseZSpeed(rt));
    }

    [Fact] public void Joysticks_are_absent()
    {
        Assert.Equal(0, InputCommands.JoyType());
        Assert.Equal(0, InputCommands.JoyType(5));
        Assert.Equal(0, InputCommands.JoyDown(1));
        Assert.Equal(0, InputCommands.JoyHit(1, -3));
        Assert.Equal(0, InputCommands.GetJoy());
        InputCommands.FlushJoy();
        foreach (var v in new[] { InputCommands.JoyX(), InputCommands.JoyY(), InputCommands.JoyZ(), InputCommands.JoyU(),
                     InputCommands.JoyV(), InputCommands.JoyPitch(), InputCommands.JoyYaw(), InputCommands.JoyRoll(9) })
            Assert.Equal(0f, v);
        foreach (var v in new[] { InputCommands.JoyHat(), InputCommands.JoyXDir(), InputCommands.JoyYDir(), InputCommands.JoyZDir(),
                     InputCommands.JoyUDir(), InputCommands.JoyVDir() })
            Assert.Equal(0, v);
        Assert.Equal("No joystick", Assert.Throws<BlitzRuntimeException>(() => InputCommands.WaitJoy()).Message);
        Assert.Equal("No joystick", Assert.Throws<BlitzRuntimeException>(() => InputCommands.JoyWait(1)).Message);
    }

    [Fact] public void Pointer_visibility_is_recorded_for_the_host()
    {
        var (rt, _) = Make();
        Assert.True(rt.State<AppState>().PointerVisible);
        InputCommands.HidePointer(rt);
        Assert.False(rt.State<AppState>().PointerVisible);
        InputCommands.ShowPointer(rt);
        Assert.True(rt.State<AppState>().PointerVisible);
    }

    // gxruntime.cpp: the switch only matters in exclusive full screen, which Bolt never opens; it is remembered for
    // DirectInputEnabled (0 at start, as in a window) and, whatever its value, throws away pending keys and clicks.
    [Fact] public void EnableDirectInput_records_the_switch_and_flushes_pending_input()
    {
        var (rt, host) = Make();
        Assert.Equal(0, InputCommands.DirectInputEnabled(rt));
        host.Press(30, 'a');
        host.Click(1);
        InputCommands.EnableDirectInput(rt, 1);
        Assert.Equal(1, InputCommands.DirectInputEnabled(rt));
        Assert.Equal(0, InputCommands.GetKey(rt));
        Assert.Equal(0, InputCommands.GetMouse(rt));
        host.Press(30, 'a');
        InputCommands.EnableDirectInput(rt, 0);
        Assert.Equal(0, InputCommands.DirectInputEnabled(rt));
        Assert.Equal(0, InputCommands.GetKey(rt));
        InputCommands.EnableDirectInput(rt, -5);
        Assert.Equal(1, InputCommands.DirectInputEnabled(rt));
    }
}
