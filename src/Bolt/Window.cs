using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using Bolt.Graphics.Gpu.OpenGl;
using Silk.NET.Input;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using SilkWindow = Silk.NET.Windowing.Window;

namespace Bolt;

/// <summary>
/// A window with an OpenGL context, a frame loop and polled input. The first window also creates the process-wide
/// graphics device; resources outlive any one window.
/// </summary>
public sealed class Window : IDisposable
{
    private static readonly GraphicsAPI Api =
        new(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.ForwardCompatible, new APIVersion(3, 3));

    // The device and its hidden context live until process exit.
    private static IWindow? s_hidden;
    private static GlDevice? s_device;
    private static Window? s_current;   // the window whose context is current, if any
    private static double s_sleepGranularity;   // seconds the longest recent Thread.Sleep(1) took (see HoldTargetFps)

    // Test hook, not API: with BOLT_CLOSE_AFTER_FRAMES=N set to a positive integer, every window closes itself after N
    // presented frames, so samples can be run unattended. Unset or anything else: no effect.
    private static readonly int s_closeAfterFrames =
        ParseCloseAfterFrames(Environment.GetEnvironmentVariable("BOLT_CLOSE_AFTER_FRAMES"));

    private readonly IWindow _window;
    private readonly SilkInput _input;
    private readonly Batcher _batcher;
    private readonly Frame _frame;
    private readonly FrameClock _clock = new();
    private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
    private bool _vsync;
    private int _targetFps;
    private double _lastFrameEnd;
    private bool _frameOpen, _closeRequested, _disposed;
    private bool _cursorVisible = true;
    private int _presentedFrames;

    public Window(int width, int height, string title, bool vsync = true, bool resizable = false)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentNullException.ThrowIfNull(title);
        var device = EnsureDevice();

        var options = WindowOptions.Default with
        {
            Size = new Vector2D<int>(width, height),
            Title = title,
            API = Api,
            VSync = vsync,
            WindowBorder = resizable ? WindowBorder.Resizable : WindowBorder.Fixed,
            SharedContext = s_hidden!.GLContext,
            PreferredDepthBufferBits = 24,
            PreferredStencilBufferBits = 8,
            ShouldSwapAutomatically = false,
            IsEventDriven = false,
        };
        _window = SilkWindow.Create(options);
        _window.Initialize();   // creates the context and makes it current
        s_current = this;
        Batcher? batcher = null;
        SilkInput? input = null;
        try
        {
            device.ContextChanged(_window);
            _vsync = vsync;
            _window.GLContext!.SwapInterval(vsync ? 1 : 0);

            _batcher = batcher = new Batcher(device);
            _frame = new Frame(device, _batcher, EndFrame);
            _input = input = new SilkInput(_window.CreateInput(), Keyboard, Mouse, PixelScale);
            Gamepads = _input.Gamepads;
            _window.FramebufferResize += size => Resized?.Invoke(size.X, size.Y);

            // Input and size are valid before the first frame.
            _window.DoEvents();
            _input.UpdateConnections();
        }
        catch
        {
            // Leave nothing half-built behind: free what was made and go back to the device's own context.
            input?.Dispose();
            batcher?.Dispose();
            device.ContextClosed(_window);
            _window.Dispose();
            MakeHiddenCurrent();
            throw;
        }
    }

    private static GlDevice EnsureDevice()
    {
        if (s_device != null)
        {
            GraphicsDevice.CheckThread();
            return s_device;
        }
        var hidden = SilkWindow.Create(WindowOptions.Default with
        {
            Size = new Vector2D<int>(16, 16),
            Title = "Bolt device",
            API = Api,
            IsVisible = false,
            VSync = false,
            ShouldSwapAutomatically = false,
        });
        hidden.Initialize();
        var device = new GlDevice(GL.GetApi(hidden));
        device.ContextChanged(hidden);
        s_hidden = hidden;
        s_device = device;
        GraphicsDevice.Set(device);
        return device;
    }

    /// <summary>False after the close button, <see cref="Close"/> or <see cref="Dispose"/>.</summary>
    public bool IsOpen => !_disposed && !_closeRequested && !_window.IsClosing;

    /// <summary>Asks the window to close: <see cref="IsOpen"/> becomes false. Dispose it to destroy it.</summary>
    public void Close()
    {
        if (_disposed) return;
        _closeRequested = true;
        _window.IsClosing = true;
    }

    /// <summary>
    /// Keeps the window open after the user asked to close it (its close button, Alt+F4), so an application can ask
    /// first: <see cref="IsOpen"/> is true again. Does nothing after <see cref="Close"/> or <see cref="Dispose"/>.
    /// </summary>
    public void CancelClose()
    {
        if (_disposed || _closeRequested) return;
        _window.IsClosing = false;
    }

    /// <summary>Acts as the user clicking the close button (for tests).</summary>
    internal void SimulateCloseButton() => _window.IsClosing = true;

    /// <summary>Whether the mouse pointer shows while it is over the window. True at first.</summary>
    public bool CursorVisible
    {
        get => _cursorVisible;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            GraphicsDevice.CheckThread();
            if (_cursorVisible == value) return;
            _input.SetCursorVisible(value);
            _cursorVisible = value;
        }
    }

    /// <summary>
    /// Moves the mouse pointer to <paramref name="position"/>, in physical pixels of the window (origin top-left, like
    /// <see cref="Mouse.Position"/>), which reports the new position at once.
    /// </summary>
    public void SetMousePosition(Vector2 position)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        GraphicsDevice.CheckThread();
        _input.SetCursorPosition(position);
    }

    public string Title
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _window.Title;
        }
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            ObjectDisposedException.ThrowIf(_disposed, this);
            _window.Title = value;
        }
    }

    /// <summary>Framebuffer width in physical pixels; 0 while minimised.</summary>
    public int Width => _disposed ? 0 : _window.FramebufferSize.X;

    /// <summary>Framebuffer height in physical pixels; 0 while minimised.</summary>
    public int Height => _disposed ? 0 : _window.FramebufferSize.Y;

    /// <summary>
    /// How much the desktop scales content on the window's monitor: 1 at 100 %, 1.5 at 150 %. A window whose content is
    /// laid out in logical pixels sets its client size to the logical size times this. Read when asked, so it follows
    /// the window to another monitor.
    /// </summary>
    public float ContentScale
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!OperatingSystem.IsWindows() || _window.Native?.Win32 is not { } win32) return 1f;
            uint dpi = Win32.GetDpiForWindow(win32.Hwnd);
            return dpi > 0 ? dpi / 96f : 1f;
        }
    }

    /// <summary>
    /// Resizes the client area (the part inside the borders) to this many physical pixels. <see cref="Width"/> and
    /// <see cref="Height"/> report the new size when this returns. Works whether or not the window is resizable by the user.
    /// Call it between frames: an open frame keeps the size it began with.
    /// </summary>
    public void SetClientSize(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ObjectDisposedException.ThrowIf(_disposed, this);
        GraphicsDevice.CheckThread();
        _window.Size = new Vector2D<int>(width, height);
        _window.DoEvents();
    }

    /// <summary>Moves the window so that it sits in the middle of its monitor.</summary>
    public void Center()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        GraphicsDevice.CheckThread();
        _window.Center();
        _window.DoEvents();
    }

    /// <summary>Where the window is: its top-left and client size in screen pixels, and its monitor's bounds (for tests).</summary>
    internal ((int X, int Y) Position, (int X, int Y) Size, (int X, int Y, int Width, int Height) Monitor) Placement()
    {
        var bounds = _window.Monitor?.Bounds ?? default;
        return ((_window.Position.X, _window.Position.Y), (_window.Size.X, _window.Size.Y),
            (bounds.Origin.X, bounds.Origin.Y, bounds.Size.X, bounds.Size.Y));
    }

    public bool VSync
    {
        get => _vsync;
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_vsync == value) return;
            MakeCurrent();
            _window.GLContext!.SwapInterval(value ? 1 : 0);
            _window.VSync = value;
            _vsync = value;
        }
    }

    /// <summary>0 means no limit; otherwise ending a frame waits so frames are no more frequent than this.</summary>
    public int TargetFps
    {
        get => _targetFps;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _targetFps = value;
        }
    }

    /// <summary>Seconds the last frame took, at most 0.25; 0 in the first frame.</summary>
    public float DeltaTime => _clock.DeltaTime;

    /// <summary>Seconds since the first frame ended.</summary>
    public double Time => _clock.Time;

    /// <summary>Frames presented in the last whole second.</summary>
    public int Fps => _clock.Fps;

    public Keyboard Keyboard { get; } = new();

    public Mouse Mouse { get; } = new();

    /// <summary>One entry per platform gamepad slot; check <see cref="Gamepad.IsConnected"/>.</summary>
    public IReadOnlyList<Gamepad> Gamepads { get; }

    /// <summary>Raised with the new framebuffer width and height in physical pixels.</summary>
    public event Action<int, int>? Resized;

    /// <summary>
    /// Processes pending window and input events and advances "pressed this step" input state, without presenting
    /// anything. Allowed whether or not a frame is open. Pressed and released edges are relative to the previous call
    /// or the end of the previous frame, whichever was later. Does nothing on a disposed window.
    /// </summary>
    public void PumpEvents()
    {
        if (_disposed) return;
        GraphicsDevice.CheckThread();
        PumpInputAndEvents();
    }

    /// <summary>Begins a frame without clearing. Dispose the frame to present it.</summary>
    public Frame BeginFrame() => Begin(null);

    /// <summary>Begins a frame cleared to <paramref name="clear"/>. Dispose the frame to present it.</summary>
    public Frame BeginFrame(Color clear) => Begin(clear);

    private Frame Begin(Color? clear)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_frameOpen)
            throw new InvalidOperationException("The previous frame is still open. Dispose it before beginning another.");
        MakeCurrent();
        var size = _window.FramebufferSize;
        _frameOpen = true;
        try
        {
            _frame.Begin(size.X, size.Y, clear);
        }
        catch
        {
            _frameOpen = false;
            throw;
        }
        return _frame;
    }

    private void EndFrame()
    {
        if (_disposed) return;
        _frameOpen = false;
        if (_frame.Width > 0 && _frame.Height > 0)
        {
            _window.GLContext!.SwapBuffers();
            if (s_closeAfterFrames > 0 && ++_presentedFrames >= s_closeAfterFrames) Close();
        }
        else if (_targetFps <= 0) Thread.Sleep(1);   // minimised: no swap waits for vsync, so do not spin flat out
        GraphicsDevice.DrainLeaks();
        HoldTargetFps();
        _lastFrameEnd = _stopwatch.Elapsed.TotalSeconds;
        _clock.Tick(_lastFrameEnd);
        PumpInputAndEvents();
    }

    /// <summary>What the end of a frame and <see cref="PumpEvents"/> share: input edges, window events, device connections.</summary>
    private void PumpInputAndEvents()
    {
        _input.Advance();
        _window.DoEvents();
        _input.UpdateConnections();
    }

    /// <summary>
    /// Waits until the next frame is due. Thread.Sleep(1) lasts until the next system timer tick, which can be about
    /// 15.6 ms, so it only sleeps while more than the longest recent sleep remains, and yields or spins for the rest.
    /// </summary>
    private void HoldTargetFps()
    {
        if (_targetFps <= 0) return;
        double due = _lastFrameEnd + 1.0 / _targetFps;
        // Forgotten a little every frame, not only after a sleep: once the estimate exceeds a frame nothing sleeps, so
        // nothing else could lower it and every later frame would yield and spin.
        s_sleepGranularity *= 0.999;
        while (true)
        {
            double now = _stopwatch.Elapsed.TotalSeconds;
            double remaining = due - now;
            if (remaining <= 0) return;
            if (remaining > s_sleepGranularity + 0.0005)
            {
                Thread.Sleep(1);
                double took = _stopwatch.Elapsed.TotalSeconds - now;
                // The longest recent sleep, slowly forgotten in case the timer resolution is raised later.
                s_sleepGranularity = NextSleepGranularity(s_sleepGranularity, took);
            }
            else if (remaining > 0.0002) Thread.Yield();
            else Thread.SpinWait(64);
        }
    }

    /// <summary>The sleep estimate after a sleep that took <paramref name="took"/> seconds. One sleep stretched by the
    /// scheduler is capped at 20 ms (above the 15.6 ms default timer tick) so it cannot stand in for the timer.</summary>
    internal static double NextSleepGranularity(double current, double took) =>
        Math.Max(Math.Min(took, 0.020), current * 0.99);

    /// <summary>The BOLT_CLOSE_AFTER_FRAMES value: a positive integer, or 0 (off) for anything else.</summary>
    internal static int ParseCloseAfterFrames(string? value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n > 0 ? n : 0;

    /// <summary>Makes this window's context current if another one is.</summary>
    private void MakeCurrent()
    {
        if (ReferenceEquals(s_current, this)) return;
        _window.MakeCurrent();
        s_current = this;
        s_device!.ContextChanged(_window);
    }

    private Vector2 PixelScale()
    {
        var size = _window.Size;
        var framebuffer = _window.FramebufferSize;
        if (size.X <= 0 || size.Y <= 0 || framebuffer.X <= 0 || framebuffer.Y <= 0) return Vector2.One;
        return new Vector2((float)framebuffer.X / size.X, (float)framebuffer.Y / size.Y);
    }

    /// <summary>Minimises the window (for tests).</summary>
    internal void Minimize()
    {
        _window.WindowState = WindowState.Minimized;
        _window.DoEvents();
    }

    /// <summary>Destroys the window and its context. The graphics device and every resource stay alive.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        if (_frameOpen) _frame.Dispose();   // ends (and presents) the open frame so disposing it later is a no-op
        MakeCurrent();
        _disposed = true;
        _batcher.Dispose();
        s_device!.ContextClosed(_window);
        _input.Dispose();
        _window.Dispose();
        MakeHiddenCurrent();
    }

    /// <summary>Makes the device's own context current, so resources can still be created and freed with no window open.</summary>
    private static void MakeHiddenCurrent()
    {
        var hidden = s_hidden!;
        hidden.MakeCurrent();
        s_device!.ContextChanged(hidden);
        s_current = null;
    }
}

/// <summary>The few Win32 calls the window needs that Silk.NET does not expose.</summary>
internal static partial class Win32
{
    /// <summary>The DPI of the monitor the window is on (96 = 100 %); 0 for an invalid window.</summary>
    [LibraryImport("user32.dll")]
    internal static partial uint GetDpiForWindow(nint hwnd);
}
