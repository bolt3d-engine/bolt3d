using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;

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

    static readonly ConditionalWeakTable<Window, TypedText> typing = new();
    static readonly Key[] allKeys = Enum.GetValues<Key>().Where(k => k != Key.Unknown).ToArray();
    static readonly GamepadButton[] allPadButtons =
        Enum.GetValues<GamepadButton>().Where(b => b != GamepadButton.Unknown).ToArray();

    /// <summary>Reads a window's input. It only reads: nothing is consumed, so the game sees the same input. The
    /// characters typed are those since the last call for the same window (none at the first call).</summary>
    public static GuiInput From(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        var keyboard = window.Keyboard;
        var mouse = window.Mouse;
        var pressed = new HashSet<Key>();
        var down = new HashSet<Key>();
        foreach (var key in allKeys)
        {
            if (keyboard.WasPressed(key)) pressed.Add(key);
            if (keyboard.IsDown(key)) down.Add(key);
        }
        var pad = new HashSet<GamepadButton>();
        if (window.Gamepads.Count > 0 && window.Gamepads[0] is { IsConnected: true } gamepad)
            foreach (var button in allPadButtons)
                if (gamepad.WasPressed(button)) pad.Add(button);
        return new GuiInput
        {
            Pointer = mouse.Position,
            PointerDown = mouse.IsDown(MouseButton.Left),
            PointerPressed = mouse.WasPressed(MouseButton.Left),
            PointerReleased = mouse.WasReleased(MouseButton.Left),
            Wheel = mouse.Wheel,
            Typed = typing.GetValue(window, w => new TypedText(w)).Take(),
            KeysPressed = pressed,
            KeysDown = down,
            PadPressed = pad,
            Time = window.Time,
            ReadClipboard = () => window.Clipboard,
            WriteClipboard = text => window.Clipboard = text,
        };
    }

    // Collects a window's typed characters between two calls of From.
    sealed class TypedText
    {
        readonly StringBuilder text = new();

        public TypedText(Window window) => window.Keyboard.CharTyped += c => text.Append(c);

        public string Take()
        {
            string s = text.ToString();
            text.Clear();
            return s;
        }
    }
}
