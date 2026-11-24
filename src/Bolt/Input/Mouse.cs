using System.Numerics;

namespace Bolt;

/// <summary>
/// Mouse state, polled per step, and its buttons and wheel as events. Position is in physical pixels, origin top-left.
/// Events are raised in the order they happened, on the window's thread while the window processes events
/// (<see cref="Window.PumpEvents"/> or the end of a frame); handlers must not throw.
/// </summary>
public sealed class Mouse
{
    private Vector2 _frameStart;
    private bool _hasPosition;

    internal ButtonState State { get; } = new(16);

    /// <summary>Raised when a button goes down.</summary>
    public event Action<MouseButton>? ButtonPressed;

    /// <summary>Raised when a button goes up.</summary>
    public event Action<MouseButton>? ButtonReleased;

    /// <summary>Raised when the wheel turns, with the amount (in notches; positive away from the user).</summary>
    public event Action<float>? Scrolled;

    public Vector2 Position { get; private set; }

    /// <summary>Movement since the start of this frame.</summary>
    public Vector2 Delta => Position - _frameStart;

    /// <summary>Scroll amount received this frame.</summary>
    public float Wheel { get; private set; }

    public bool IsDown(MouseButton button) => State.IsDown((int)button);
    public bool WasPressed(MouseButton button) => State.WasPressed((int)button);
    public bool WasReleased(MouseButton button) => State.WasReleased((int)button);

    internal void SetPosition(Vector2 position)
    {
        if (!_hasPosition)
        {
            // First sample: no previous position to measure movement from.
            _frameStart = position;
            _hasPosition = true;
        }
        Position = position;
    }

    internal void AddWheel(float amount)
    {
        Wheel += amount;
        Scrolled?.Invoke(amount);
    }

    internal void Press(MouseButton button)
    {
        State.Set((int)button, true);
        ButtonPressed?.Invoke(button);
    }

    internal void Release(MouseButton button)
    {
        State.Set((int)button, false);
        ButtonReleased?.Invoke(button);
    }

    internal void Advance()
    {
        State.Advance();
        _frameStart = Position;
        Wheel = 0;
    }
}
