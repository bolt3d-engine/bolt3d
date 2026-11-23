namespace Bolt;

/// <summary>Polled keyboard state.</summary>
public sealed class Keyboard
{
    // Highest Key value is 348; leave headroom.
    internal ButtonState State { get; } = new(512);

    public bool IsDown(Key key) => State.IsDown((int)key);
    public bool WasPressed(Key key) => State.WasPressed((int)key);
    public bool WasReleased(Key key) => State.WasReleased((int)key);
}
