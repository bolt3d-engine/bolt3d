using System.Numerics;

namespace Bolt;

/// <summary>Polled mouse state. Position is in physical pixels, origin top-left.</summary>
public sealed class Mouse
{
    private Vector2 _frameStart;
    private bool _hasPosition;

    internal ButtonState State { get; } = new(16);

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

    internal void AddWheel(float amount) => Wheel += amount;

    internal void Advance()
    {
        State.Advance();
        _frameStart = Position;
        Wheel = 0;
    }
}
