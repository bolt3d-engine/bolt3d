namespace Bolt;

/// <summary>
/// Keyboard state, polled per step, and the same input as events. The polled state answers "is it down, did it go down
/// this step"; the events report every press, release and typed character in the order they happened, so nothing is
/// merged when a key is pressed twice between two steps. Events are raised on the window's thread while the window
/// processes events (<see cref="Window.PumpEvents"/> or the end of a frame); handlers must not throw.
/// </summary>
public sealed class Keyboard
{
    // Highest Key value is 348; leave headroom.
    internal ButtonState State { get; } = new(512);

    /// <summary>Raised when a key goes down. The platform's auto-repeat while a key is held raises nothing.</summary>
    public event Action<Key>? KeyPressed;

    /// <summary>Raised when a key goes up.</summary>
    public event Action<Key>? KeyReleased;

    /// <summary>
    /// Raised for each character the keyboard types, with the user's keyboard layout and modifiers applied; after the
    /// <see cref="KeyPressed"/> of the key that typed it, and again for each auto-repeat. Control characters (Enter,
    /// Backspace, Tab, Escape, Ctrl+letter) are not reported.
    /// </summary>
    public event Action<char>? CharTyped;

    public bool IsDown(Key key) => State.IsDown((int)key);
    public bool WasPressed(Key key) => State.WasPressed((int)key);
    public bool WasReleased(Key key) => State.WasReleased((int)key);

    internal void Press(Key key)
    {
        bool repeat = State.IsDown((int)key);
        State.Set((int)key, true);
        if (!repeat) KeyPressed?.Invoke(key);
    }

    internal void Release(Key key)
    {
        State.Set((int)key, false);
        KeyReleased?.Invoke(key);
    }

    internal void Type(char c) => CharTyped?.Invoke(c);
}
