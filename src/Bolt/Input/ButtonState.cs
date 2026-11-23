using System.Collections;

namespace Bolt;

/// <summary>Polled state for a set of buttons identified by integer code.</summary>
internal sealed class ButtonState(int capacity)
{
    private readonly BitArray _down = new(capacity);
    private readonly BitArray _pressed = new(capacity);
    private readonly BitArray _released = new(capacity);

    public void Set(int code, bool down)
    {
        if ((uint)code >= (uint)capacity) return;
        _down[code] = down;
        if (down) _pressed[code] = true; else _released[code] = true;
    }

    /// <summary>Starts a new frame: clears the pressed and released flags, keeps the down state.</summary>
    public void Advance()
    {
        _pressed.SetAll(false);
        _released.SetAll(false);
    }

    public bool IsDown(int code) => (uint)code < (uint)capacity && _down[code];
    public bool WasPressed(int code) => (uint)code < (uint)capacity && _pressed[code];
    public bool WasReleased(int code) => (uint)code < (uint)capacity && _released[code];
}
