// SPIKE: throwaway. The first finger is the left mouse button; Android's Back key is Esc. No other input.
using System.Numerics;
using Silk.NET.Input;
using Silk.NET.Windowing;

namespace BoltAndroid;

internal sealed class AndroidInputPlatform : IInputPlatform
{
    public static readonly AndroidInputPlatform Instance = new();
    public bool IsApplicable(IView view) => view is AndroidWindow;
    public IInputContext CreateInput(IView view) => new AndroidInput();
}

internal sealed class AndroidInput : IInputContext
{
    static AndroidInput s_current;
    readonly TouchMouse _mouse = new();
    readonly BackKeyboard _keyboard = new();

    public AndroidInput() => s_current = this;

    /// <summary>Raises the events queued by the UI thread, on the game thread.</summary>
    public static void Pump(AndroidWindow window)
    {
        var input = s_current;
        while (Screen.Touches.TryDequeue(out var t))
        {
            if (input is null) continue;
            input._mouse.Apply(t);
        }
        while (Screen.Keys.TryDequeue(out var key))
            input?._keyboard.Tap(key);
    }

    public nint Handle => 0;
    public IReadOnlyList<IGamepad> Gamepads => [];
    public IReadOnlyList<IJoystick> Joysticks => [];
    public IReadOnlyList<IKeyboard> Keyboards => [_keyboard];
    public IReadOnlyList<IMouse> Mice => [_mouse];
    public IReadOnlyList<IInputDevice> OtherDevices => [];
    public event Action<IInputDevice, bool> ConnectionChanged { add { } remove { } }
    public void Dispose() { if (s_current == this) s_current = null; }
}

internal sealed class TouchMouse : IMouse
{
    int _finger = -1;
    bool _down;
    public Vector2 Position { get; set; }

    public void Apply(Touch t)
    {
        switch (t.Kind)
        {
            case TouchKind.Down when _finger < 0:
                _finger = t.Id;
                Position = new(t.X, t.Y);
                MouseMove?.Invoke(this, Position);
                _down = true;
                MouseDown?.Invoke(this, MouseButton.Left);
                break;
            case TouchKind.Move when t.Id == _finger:
                Position = new(t.X, t.Y);
                MouseMove?.Invoke(this, Position);
                break;
            case TouchKind.Up when t.Id == _finger:
                Position = new(t.X, t.Y);
                MouseMove?.Invoke(this, Position);
                _down = false;
                _finger = -1;
                MouseUp?.Invoke(this, MouseButton.Left);
                break;
        }
    }

    public string Name => "Touch";
    public int Index => 0;
    public bool IsConnected => true;
    public IReadOnlyList<MouseButton> SupportedButtons => [MouseButton.Left];
    public IReadOnlyList<ScrollWheel> ScrollWheels => [];
    public ICursor Cursor { get; } = new NoCursor();
    public int DoubleClickTime { get; set; } = 500;
    public int DoubleClickRange { get; set; } = 10;
    public bool IsButtonPressed(MouseButton btn) => btn == MouseButton.Left && _down;
    public event Action<IMouse, MouseButton> MouseDown;
    public event Action<IMouse, MouseButton> MouseUp;
    public event Action<IMouse, MouseButton, Vector2> Click { add { } remove { } }
    public event Action<IMouse, MouseButton, Vector2> DoubleClick { add { } remove { } }
    public event Action<IMouse, Vector2> MouseMove;
    public event Action<IMouse, ScrollWheel> Scroll { add { } remove { } }
}

internal sealed class NoCursor : ICursor
{
    public CursorType Type { get; set; }
    public StandardCursor StandardCursor { get; set; }
    public CursorMode CursorMode { get; set; }
    public bool IsConfined { get; set; }
    public void ResetToDefault() { }
    public int HotspotX { get; set; }
    public int HotspotY { get; set; }
    public Silk.NET.Core.RawImage Image { get; set; }
    public bool IsSupported(CursorMode mode) => true;
    public bool IsSupported(StandardCursor standardCursor) => true;
}

internal sealed class BackKeyboard : IKeyboard
{
    readonly HashSet<Key> _down = [];
    public const int AndroidBack = 4;

    /// <summary>Presses a key now; it is let go at the next pump (a tap).</summary>
    public void Tap(int androidKey)
    {
        if (androidKey != AndroidBack) return;
        KeyDown?.Invoke(this, Key.Escape, 0);
        KeyUp?.Invoke(this, Key.Escape, 0);
    }

    public string Name => "Keys";
    public int Index => 0;
    public bool IsConnected => true;
    public IReadOnlyList<Key> SupportedKeys => [Key.Escape];
    public string ClipboardText { get; set; } = "";
    public bool IsKeyPressed(Key key) => _down.Contains(key);
    public bool IsScancodePressed(int scancode) => false;
    public void BeginInput() { }
    public void EndInput() { }
    public event Action<IKeyboard, Key, int> KeyDown;
    public event Action<IKeyboard, Key, int> KeyUp;
    public event Action<IKeyboard, char> KeyChar { add { } remove { } }
}
