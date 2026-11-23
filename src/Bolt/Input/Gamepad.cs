namespace Bolt;

/// <summary>Polled state of one gamepad. A disconnected gamepad reads as all buttons up and all axes zero.</summary>
public sealed class Gamepad
{
    private readonly float[] _axes = new float[6];

    internal ButtonState State { get; } = new(16);

    public bool IsConnected { get; private set; }
    public string Name { get; private set; } = "";

    public bool IsDown(GamepadButton button) => State.IsDown((int)button);
    public bool WasPressed(GamepadButton button) => State.WasPressed((int)button);
    public bool WasReleased(GamepadButton button) => State.WasReleased((int)button);

    public float Axis(GamepadAxis axis) => (uint)axis < (uint)_axes.Length ? _axes[(int)axis] : 0f;

    internal void SetConnected(bool connected) => IsConnected = connected;
    internal void SetName(string? name) => Name = name ?? "";
    internal void SetButton(GamepadButton button, bool down) => State.Set((int)button, down);
    internal void SetAxis(GamepadAxis axis, float value)
    {
        if ((uint)axis < (uint)_axes.Length) _axes[(int)axis] = value;
    }
    internal void Advance() => State.Advance();
}
