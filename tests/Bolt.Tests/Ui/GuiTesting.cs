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

    /// <summary>The draw calls of the last <see cref="Run"/>, after the GUI's End.</summary>
    public int DrawCalls { get; private set; }

    /// <summary>The quads drawn in the last <see cref="Run"/>.</summary>
    public int QuadsDrawn { get; private set; }

    /// <summary>Runs one frame: begins the frame and the GUI, calls the body, ends the GUI and the frame.</summary>
    public void Run(Action<Gui> body, GuiInput? input = null)
    {
        Frame.Begin(Width, Height, null);
        try
        {
            Gui.Begin(Frame, input ?? Input());
            body(Gui);
            Gui.End();
            Frame.Flush();
            DrawCalls = Frame.DrawCalls;
            QuadsDrawn = Frame.QuadsDrawn;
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

    /// <summary>Writes an RGBA PNG of a size, every pixel of one colour.</summary>
    public static void WritePng(string path, int width, int height, Color color)
    {
        static byte[] Chunk(string type, byte[] data)
        {
            byte[] t = System.Text.Encoding.ASCII.GetBytes(type);
            return [.. BigEndian((uint)data.Length), .. t, .. data, .. BigEndian(Crc32([.. t, .. data]))];
        }
        static uint Crc32(byte[] bytes)
        {
            uint c = 0xFFFFFFFFu;
            foreach (byte b in bytes)
            {
                c ^= b;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }
            return ~c;
        }
        static byte[] BigEndian(uint v) => [(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v];
        var raw = new List<byte>();
        for (int y = 0; y < height; y++)
        {
            raw.Add(0);
            for (int x = 0; x < width; x++) raw.AddRange([color.R, color.G, color.B, color.A]);
        }
        var z = new MemoryStream();
        using (var zs = new System.IO.Compression.ZLibStream(z, System.IO.Compression.CompressionLevel.Optimal, true))
            zs.Write(raw.ToArray());
        byte[] ihdr = [.. BigEndian((uint)width), .. BigEndian((uint)height), 8, 6, 0, 0, 0];
        File.WriteAllBytes(path, [0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10, .. Chunk("IHDR", ihdr),
            .. Chunk("IDAT", z.ToArray()), .. Chunk("IEND", [])]);
    }

    public void Dispose()
    {
        frame.Dispose();
        scope.Dispose();
    }
}
