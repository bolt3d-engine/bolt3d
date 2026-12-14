using System.Numerics;
using Silk.NET.Input;
using SilkKey = Silk.NET.Input.Key;
using SilkMouseButton = Silk.NET.Input.MouseButton;

namespace Bolt;

/// <summary>
/// The only place that touches Silk.NET.Input: forwards key, mouse and gamepad events into Bolt's polled state.
/// Bolt's input enums share Silk's numeric values, so events are cast straight across.
/// </summary>
internal sealed class SilkInput : IDisposable
{
    private readonly IInputContext _context;
    private readonly Keyboard _keyboard;
    private readonly Mouse _mouse;
    private readonly Gamepad[] _gamepads;
    private readonly IGamepad[] _silkGamepads;
    private readonly Func<Vector2> _pixelScale;

    /// <param name="pixelScale">Framebuffer pixels per window unit, so mouse positions come out in physical pixels.</param>
    public SilkInput(IInputContext context, Keyboard keyboard, Mouse mouse, Func<Vector2> pixelScale)
    {
        _context = context;
        _keyboard = keyboard;
        _mouse = mouse;
        _pixelScale = pixelScale;

        foreach (var k in context.Keyboards)
        {
            k.KeyDown += OnKeyDown;
            k.KeyUp += OnKeyUp;
            k.KeyChar += OnKeyChar;
        }
        foreach (var m in context.Mice)
        {
            m.MouseDown += OnMouseDown;
            m.MouseUp += OnMouseUp;
            m.MouseMove += OnMouseMove;
            m.Scroll += OnScroll;
            OnMouseMove(m, m.Position);
        }

        // Silk has a gamepad for every joystick slot whether or not a pad is plugged in; each slot is one Gamepad object.
        // Index rather than enumerate: Silk's enumerator skips slots that are not connected.
        var silkPads = context.Gamepads;
        _silkGamepads = new IGamepad[silkPads.Count];
        for (int i = 0; i < _silkGamepads.Length; i++) _silkGamepads[i] = silkPads[i];
        _gamepads = new Gamepad[_silkGamepads.Length];
        for (int i = 0; i < _silkGamepads.Length; i++)
        {
            _gamepads[i] = new Gamepad();
            var pad = _silkGamepads[i];
            pad.ButtonDown += OnButtonDown;
            pad.ButtonUp += OnButtonUp;
            pad.ThumbstickMoved += OnThumbstick;
            pad.TriggerMoved += OnTrigger;
        }
        UpdateConnections();
    }

    public IReadOnlyList<Gamepad> Gamepads => _gamepads;

    /// <summary>Starts a new frame of input: clears pressed/released flags and the wheel.</summary>
    public void Advance()
    {
        _keyboard.State.Advance();
        _mouse.Advance();
        foreach (var g in _gamepads) g.Advance();
    }

    /// <summary>Shows or hides the pointer while it is over the window.</summary>
    public void SetCursorVisible(bool visible)
    {
        foreach (var m in _context.Mice) m.Cursor.CursorMode = visible ? CursorMode.Normal : CursorMode.Hidden;
    }

    /// <summary>Moves the pointer to a position in physical pixels of the window and reports it as the mouse position.</summary>
    public void SetCursorPosition(Vector2 position)
    {
        var scale = _pixelScale();
        foreach (var m in _context.Mice) m.Position = position / scale;
        _mouse.SetPosition(position);
    }

    /// <summary>The system clipboard's text through the first keyboard, or null when there is no keyboard or no
    /// text.</summary>
    public string? ClipboardText
    {
        get => _context.Keyboards.Count > 0 ? _context.Keyboards[0].ClipboardText : null;
        set
        {
            if (_context.Keyboards.Count > 0) _context.Keyboards[0].ClipboardText = value ?? "";
        }
    }

    /// <summary>Call after the window has processed events: refreshes which gamepad slots are connected.</summary>
    public void UpdateConnections()
    {
        for (int i = 0; i < _silkGamepads.Length; i++)
        {
            var pad = _gamepads[i];
            bool connected = _silkGamepads[i].IsConnected;
            if (connected == pad.IsConnected) continue;
            pad.SetConnected(connected);
            if (connected)
            {
                pad.SetName(_silkGamepads[i].Name);
                continue;
            }
            // A disconnected gamepad reads as all buttons up and all axes zero.
            pad.SetName("");
            foreach (var b in Enum.GetValues<GamepadButton>())
                if (pad.IsDown(b)) pad.SetButton(b, false);
            foreach (var a in Enum.GetValues<GamepadAxis>()) pad.SetAxis(a, 0);
        }
    }

    private void OnKeyDown(IKeyboard _, SilkKey key, int scancode) => _keyboard.Press((Key)(int)key);

    private void OnKeyUp(IKeyboard _, SilkKey key, int scancode) => _keyboard.Release((Key)(int)key);

    private void OnKeyChar(IKeyboard _, char c) => _keyboard.Type(c);

    private void OnMouseDown(IMouse _, SilkMouseButton button) => _mouse.Press((MouseButton)(int)button);

    private void OnMouseUp(IMouse _, SilkMouseButton button) => _mouse.Release((MouseButton)(int)button);

    private void OnMouseMove(IMouse _, Vector2 position) => _mouse.SetPosition(position * _pixelScale());

    private void OnScroll(IMouse _, ScrollWheel wheel) => _mouse.AddWheel(wheel.Y);

    private Gamepad? Slot(IGamepad pad) =>
        (uint)pad.Index < (uint)_gamepads.Length ? _gamepads[pad.Index] : null;

    private void OnButtonDown(IGamepad pad, Button button) => Slot(pad)?.SetButton((GamepadButton)(int)button.Name, true);

    private void OnButtonUp(IGamepad pad, Button button) => Slot(pad)?.SetButton((GamepadButton)(int)button.Name, false);

    private void OnThumbstick(IGamepad pad, Thumbstick stick)
    {
        var g = Slot(pad);
        if (g == null) return;
        if (stick.Index == 0)
        {
            g.SetAxis(GamepadAxis.LeftX, stick.X);
            g.SetAxis(GamepadAxis.LeftY, stick.Y);
        }
        else if (stick.Index == 1)
        {
            g.SetAxis(GamepadAxis.RightX, stick.X);
            g.SetAxis(GamepadAxis.RightY, stick.Y);
        }
    }

    private void OnTrigger(IGamepad pad, Trigger trigger)
    {
        var g = Slot(pad);
        if (g == null) return;
        if (trigger.Index == 0) g.SetAxis(GamepadAxis.LeftTrigger, trigger.Position);
        else if (trigger.Index == 1) g.SetAxis(GamepadAxis.RightTrigger, trigger.Position);
    }

    public void Dispose() => _context.Dispose();
}
