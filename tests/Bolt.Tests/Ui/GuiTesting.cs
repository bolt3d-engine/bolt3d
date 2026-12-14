using System.Numerics;
using Bolt.Ui;

namespace Bolt.Tests.Ui;

/// <summary>A <see cref="Gui"/> over a <see cref="TestFrame"/> on the fake device, with scripted input. Each
/// <see cref="Run"/> is one frame of the GUI.</summary>
internal sealed class GuiTesting : IDisposable
{
    readonly DeviceScope scope;
    readonly TestFrame frame;

    public GuiTesting(int width = 1280, int height = 720)
    {
        scope = new DeviceScope(out FakeGpuDevice fake);
        Fake = fake;
        frame = new TestFrame(fake, begin: false);
        Width = width;
        Height = height;
        Gui = new Gui();
    }

    public FakeGpuDevice Fake { get; }

    public Gui Gui { get; }

    /// <summary>The frame's size in pixels for the next <see cref="Run"/>.</summary>
    public int Width { get; set; }

    /// <summary>The frame's size in pixels for the next <see cref="Run"/>.</summary>
    public int Height { get; set; }

    public Frame Frame => frame.Frame;

    /// <summary>Runs one frame: begins the frame and the GUI, calls the body, ends the GUI and the frame.</summary>
    public void Run(Action<Gui> body, GuiInput? input = null)
    {
        Frame.Begin(Width, Height, null);
        try
        {
            Gui.Begin(Frame, input ?? Input());
            body(Gui);
            Gui.End();
        }
        finally
        {
            Frame.Dispose();
        }
    }

    /// <summary>Scripted input: the pointer in pixels, its button, and the keys and pad buttons pressed this
    /// frame.</summary>
    public static GuiInput Input(Vector2 pointer = default, bool down = false, bool pressed = false,
        bool released = false, float wheel = 0, string typed = "", Key[]? keysPressed = null, Key[]? keysDown = null,
        GamepadButton[]? padPressed = null, double time = 0) =>
        new()
        {
            Pointer = pointer,
            PointerDown = down,
            PointerPressed = pressed,
            PointerReleased = released,
            Wheel = wheel,
            Typed = typed,
            KeysPressed = new HashSet<Key>(keysPressed ?? []),
            KeysDown = new HashSet<Key>(keysDown ?? []),
            PadPressed = new HashSet<GamepadButton>(padPressed ?? []),
            Time = time,
        };

    public void Dispose()
    {
        frame.Dispose();
        scope.Dispose();
    }
}
