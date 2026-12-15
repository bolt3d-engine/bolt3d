using System.Numerics;

namespace Bolt.Ui;

/// <summary>What the GUI reads of the input for one frame. <see cref="From"/> takes it from a window; tests and other
/// sources can build one by hand. Null sets count as empty.</summary>
public readonly record struct GuiInput
{
    /// <summary>The pointer's position in pixels of the frame.</summary>
    public Vector2 Pointer { get; init; }

    /// <summary>True while the pointer's button (the left mouse button) is down.</summary>
    public bool PointerDown { get; init; }

    /// <summary>True when the pointer's button went down this frame.</summary>
    public bool PointerPressed { get; init; }

    /// <summary>True when the pointer's button went up this frame.</summary>
    public bool PointerReleased { get; init; }

    /// <summary>How far the wheel turned this frame, in notches; positive is away from the user.</summary>
    public float Wheel { get; init; }

    /// <summary>The characters typed since the last frame.</summary>
    public string Typed { get; init; }

    /// <summary>The keys that went down this frame.</summary>
    public IReadOnlySet<Key> KeysPressed { get; init; }

    /// <summary>The keys that are down.</summary>
    public IReadOnlySet<Key> KeysDown { get; init; }

    /// <summary>The buttons of the first gamepad that went down this frame.</summary>
    public IReadOnlySet<GamepadButton> PadPressed { get; init; }

    /// <summary>The time in seconds, for animation and the caret's blink.</summary>
    public double Time { get; init; }

    /// <summary>Reads the clipboard's text, or null when there is no clipboard.</summary>
    public Func<string?>? ReadClipboard { get; init; }

    /// <summary>Writes text to the clipboard, or null when there is no clipboard.</summary>
    public Action<string>? WriteClipboard { get; init; }

    static readonly Key[] allKeys = Enum.GetValues<Key>().Where(k => k != Key.Unknown).ToArray();
    static readonly GamepadButton[] allPadButtons =
        Enum.GetValues<GamepadButton>().Where(b => b != GamepadButton.Unknown).ToArray();

    /// <summary>Reads a window's input for this step (the step since the last frame ended or the last
    /// <see cref="Window.PumpEvents"/>). It only reads: nothing is consumed, so the game sees the same input. Like
    /// <see cref="Keyboard.WasPressed"/>, it gives the keys pressed and the characters typed in this step only, so
    /// nothing typed while the GUI was not run arrives later; and two calls in one step give the same text, so take one
    /// input per frame for each GUI, or a second GUI on the window sees the same typing.</summary>
    public static GuiInput From(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        return From(window.Keyboard, window.Mouse, window.Gamepads, window.Time, () => window.Clipboard,
            text => window.Clipboard = text);
    }

    /// <summary>Reads the input of a keyboard, a mouse and the first of the gamepads, as <see cref="From(Window)"/>
    /// does.</summary>
    internal static GuiInput From(Keyboard keyboard, Mouse mouse, IReadOnlyList<Gamepad> gamepads, double time,
        Func<string?>? readClipboard, Action<string>? writeClipboard)
    {
        var pressed = new HashSet<Key>();
        var down = new HashSet<Key>();
        foreach (var key in allKeys)
        {
            if (keyboard.WasPressed(key)) pressed.Add(key);
            if (keyboard.IsDown(key)) down.Add(key);
        }
        var pad = new HashSet<GamepadButton>();
        if (gamepads.Count > 0 && gamepads[0] is { IsConnected: true } gamepad)
            foreach (var button in allPadButtons)
                if (gamepad.WasPressed(button)) pad.Add(button);
        return new GuiInput
        {
            Pointer = mouse.Position,
            PointerDown = mouse.IsDown(MouseButton.Left),
            PointerPressed = mouse.WasPressed(MouseButton.Left),
            PointerReleased = mouse.WasReleased(MouseButton.Left),
            Wheel = mouse.Wheel,
            Typed = keyboard.TypedThisStep,
            KeysPressed = pressed,
            KeysDown = down,
            PadPressed = pad,
            Time = time,
            ReadClipboard = readClipboard,
            WriteClipboard = writeClipboard,
        };
    }
}
