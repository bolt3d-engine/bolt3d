using System.Numerics;

namespace Bolt.Tests.Input;

public class MouseTests
{
    [Fact]
    public void Mouse_delta_and_wheel_reset_each_frame()
    {
        var m = new Mouse(); m.SetPosition(new(10, 10)); m.Advance();
        m.SetPosition(new(13, 8)); m.AddWheel(1); m.AddWheel(1);
        Assert.Equal(new Vector2(3, -2), m.Delta); Assert.Equal(2f, m.Wheel);
        m.Advance();
        Assert.Equal(Vector2.Zero, m.Delta); Assert.Equal(0f, m.Wheel);
    }

    [Fact]
    public void First_position_sample_has_no_delta()
    {
        var m = new Mouse(); m.SetPosition(new(50, 60));
        Assert.Equal(Vector2.Zero, m.Delta);
        Assert.Equal(new Vector2(50, 60), m.Position);
    }

    [Fact]
    public void Mouse_buttons_follow_button_state()
    {
        var m = new Mouse();
        m.State.Set((int)MouseButton.Left, true);
        Assert.True(m.IsDown(MouseButton.Left)); Assert.True(m.WasPressed(MouseButton.Left));
        m.Advance();
        Assert.True(m.IsDown(MouseButton.Left)); Assert.False(m.WasPressed(MouseButton.Left));
        m.State.Set((int)MouseButton.Left, false);
        Assert.True(m.WasReleased(MouseButton.Left));
    }
}
