using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Bolt.Graphics.Gpu.OpenGl;
using Silk.NET.GLFW;
using Silk.NET.Input;
using Silk.NET.Input.Glfw;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;
using Silk.NET.Windowing.Glfw;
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

    // Test hook, not API: with BOLT_CLOSE_AFTER_FRAMES=N set to a positive integer, every window closes itself after N
    // presented frames, so samples can be run unattended. Unset or anything else: no effect.
    private static readonly int s_closeAfterFrames =
        ParseCloseAfterFrames(Environment.GetEnvironmentVariable("BOLT_CLOSE_AFTER_FRAMES"));

    private readonly IWindow _window;
    private readonly SilkInput _input;
    private readonly Batcher _batcher;
    private readonly Frame _frame;
    private readonly FrameClock _clock = new();
    private readonly DeferredErrors _errors = new();
    private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
    private bool _vsync;

    /// <summary>True when the desktop is Wayland, which differs in three ways the window allows for.
    /// <para>The swap never waits for the monitor there; with <see cref="VSync"/> the end of a frame waits on the clock
    /// instead (<see cref="HoldTargetFps"/>). A waiting swap waits for the compositor to ask for a frame, and the
    /// compositor does not ask while the window cannot be seen (another workspace, minimised, a locked screen): the
    /// program would stand still inside the swap, with no way to end the wait. The compositor shows whole frames only,
    /// so nothing tears.</para>
    /// <para>The compositor tells a window how it is scaled only once the window is shown, so a size set in pixels is
    /// set again then (<see cref="SettleShown"/>).</para>
    /// <para>The compositor alone places windows and does not say where: <see cref="Center"/> changes nothing and
    /// <see cref="Placement"/> reports the position 0,0. A minimised window keeps its size and goes on drawing.</para></summary>
    private readonly bool _wayland;

    /// <summary>True where the desktop lets a program place its windows and tells it where they are (not on Wayland).</summary>
    internal bool CanBePlaced => !_wayland;

    /// <summary>True where a minimised window reports the size 0x0 and discards drawing: Windows. On Wayland and macOS it
    /// keeps its size and draws on unseen.</summary>
    internal bool MinimisedIsEmpty => OperatingSystem.IsWindows();

    private (int Width, int Height)? _clientPixels;   // the last size set in pixels (SetClientSize)
    private ((int X, int Y) Position, (int Width, int Height) Size) _windowed;   // in screen units, while Fullscreen: what to go back to
    private int _targetFps;
    private double _lastFrameEnd;
    private bool _frameOpen, _closeRequested, _disposed, _fullscreen;
    private bool _cursorVisible = true;
    private int _presentedFrames;

    /// <param name="visible">False creates the window hidden (size and place it, then set <see cref="IsVisible"/>), so it
    /// never shows at an intermediate size or position.</param>
    public Window(int width, int height, string title, bool vsync = true, bool resizable = false, bool visible = true)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentNullException.ThrowIfNull(title);
        CheckMacMainThread();
        var device = EnsureDevice();
        device.ContextLeaving();   // the new window's context becomes current below
        _wayland = IsWayland();

        var options = WindowOptions.Default with
        {
            Size = new Vector2D<int>(width, height),
            Title = title,
            API = Api,
            VSync = vsync && !_wayland,
            WindowBorder = resizable ? WindowBorder.Resizable : WindowBorder.Fixed,
            IsVisible = visible,
            SharedContext = s_hidden!.GLContext,
            PreferredDepthBufferBits = 24,
            PreferredStencilBufferBits = 8,
            ShouldSwapAutomatically = false,
            IsEventDriven = false,
        };
        Keyboard.Errors = _errors;
        Mouse.Errors = _errors;
        _window = SilkWindow.Create(options);
        _window.Initialize();   // creates the context and makes it current
        s_current = this;
        Batcher? batcher = null;
        SilkInput? input = null;
        try
        {
            device.ContextChanged(_window);
            _vsync = vsync;
            _window.GLContext!.SwapInterval(vsync && !_wayland ? 1 : 0);

            _batcher = batcher = new Batcher(device);
            _frame = new Frame(device, _batcher, EndFrame);
            _input = input = new SilkInput(_window.CreateInput(), Keyboard, Mouse, PixelScale);
            Gamepads = _input.Gamepads;
            _window.FocusChanged += OnFocusChanged;
            _window.FramebufferResize += size => _errors.Raise(Resized, size.X, size.Y);

            // Input and size are valid before the first frame.
            _window.DoEvents();
            if (visible) SettleShown();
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

    [System.Runtime.InteropServices.DllImport("libSystem.dylib")]
    private static extern int pthread_main_np();

    /// <summary>macOS lets only the process's first thread make windows and read their events; on any other thread the
    /// system stops the process or never answers. Refused here with a message instead.</summary>
    private static void CheckMacMainThread()
    {
        if (OperatingSystem.IsMacOS() && pthread_main_np() == 0)
            throw new PlatformNotSupportedException(
                "On macOS a window can be made only on the main thread of the process (the thread that runs Main).");
    }

    /// <summary>Names GLFW as the platform for windows and input. Silk.NET would otherwise find it by scanning the loaded
    /// assemblies by name, which a trimmed or native (AOT) build cannot see. Once per process.</summary>
    private static void RegisterGlfw()
    {
        if (s_glfwRegistered) return;
        BundledGlfw.PreferOnLinux();
        GlfwWindowing.RegisterPlatform();
        GlfwInput.RegisterPlatform();
        s_glfwRegistered = true;
    }

    private static bool s_glfwRegistered;

    private static GlDevice EnsureDevice()
    {
        if (s_device != null)
        {
            GraphicsDevice.CheckThread();
            return s_device;
        }
        MacRestoration.TurnOff();   // before GLFW starts AppKit
        RegisterGlfw();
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

    /// <summary>The Win32 window handle, 0 elsewhere (for tests that post window messages).</summary>
    internal nint Win32Handle => _window.Native?.Win32 is { } win32 ? win32.Hwnd : 0;

    /// <summary>The NSWindow, 0 elsewhere (for tests that ask AppKit about the window).</summary>
    internal nint CocoaHandle => _window.Native?.Cocoa ?? 0;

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

    /// <summary>The system clipboard's text, or null when there is none. Setting it replaces the clipboard's
    /// text.</summary>
    internal string? Clipboard
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _input.ClipboardText;
        }
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _input.ClipboardText = value;
        }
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
    /// laid out in logical pixels sets its client size to the logical size times this. Read from the platform when asked
    /// (GLFW's window content scale, the horizontal one), so it follows the window to another monitor; 1 when the
    /// platform reports none.
    /// </summary>
    public unsafe float ContentScale
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            GraphicsDevice.CheckThread();
            if (_window.Native?.Glfw is not { } handle) return 1f;
            // Silk.NET's GLFW binding has glfwGetMonitorContentScale but not the window one, so call it by address.
            nint function = Glfw.GetApi().Context.GetProcAddress("glfwGetWindowContentScale");
            if (function == 0) return 1f;
            float x = 0, y = 0;
            ((delegate* unmanaged[Cdecl]<nint, float*, float*, void>)function)(handle, &x, &y);
            return x > 0 ? x : 1f;
        }
    }

    /// <summary>
    /// Resizes the client area (the part inside the borders) to this many physical pixels, on every platform (where the
    /// platform counts window sizes in logical units, they are converted). <see cref="Width"/> and
    /// <see cref="Height"/> report the new size when this returns. Works whether or not the window is resizable by the user.
    /// Call it between frames: an open frame keeps the size it began with. It processes window events, so input events
    /// can be raised inside it; an exception from a handler surfaces from the next <see cref="PumpEvents"/> or frame end.
    /// While the window covers the screen (<see cref="Fullscreen"/>) the size is kept for when it no longer does.
    /// </summary>
    public void SetClientSize(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ObjectDisposedException.ThrowIf(_disposed, this);
        GraphicsDevice.CheckThread();
        _clientPixels = (width, height);
        var (w, h) = ScreenUnits(width, height, PixelScale());
        if (Fullscreen) _windowed.Size = (w, h);   // the platform would change the monitor's resolution instead
        else _window.Size = new Vector2D<int>(w, h);
        _window.DoEvents();
    }

    /// <summary>
    /// Whether the window covers its whole monitor, at the resolution the desktop has (the monitor's mode is never
    /// changed). False at first. Setting it true does nothing while no monitor is awake, so read it back; setting it
    /// false puts the window back where it was, at the size it had or was given since. <see cref="Width"/> and
    /// <see cref="Height"/> follow. When it loses the focus while it covers the screen the window is minimised; on macOS it
    /// stays, and other windows can come in front of it. Set it between frames; it processes window events as
    /// <see cref="SetClientSize"/> does.
    /// </summary>
    public unsafe bool Fullscreen
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _fullscreen;
        }
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            GraphicsDevice.CheckThread();
            if (_fullscreen == value || _window.Native?.Glfw is not { } handle) return;
            var glfw = Glfw.GetApi();
            if (value)
            {
                if (MonitorArea() is not var (x, y, width, height, refreshRate, monitor)) return;
                _windowed = ((_window.Position.X, _window.Position.Y), (_window.Size.X, _window.Size.Y));
                _fullscreen = true;
                if (_window.Native?.Cocoa is { } cocoa)
                {
                    // Not glfwSetWindowMonitor: a Mac's scaled desktop sizes are not among the modes GLFW knows, and it
                    // would change the monitor to the nearest one. A bare window of the screen's size, in front of the menu bar.
                    glfw.SetWindowAttrib((WindowHandle*)handle, WindowAttributeSetter.Decorated, false);
                    _window.Size = new Vector2D<int>(width, height);
                    _window.Position = new Vector2D<int>(x, y);
                    glfw.FocusWindow((WindowHandle*)handle);
                    MacScreen.SetInFront(cocoa, glfw.GetWindowAttrib((WindowHandle*)handle, WindowAttributeGetter.Focused));
                }
                else
                    glfw.SetWindowMonitor((WindowHandle*)handle, (Silk.NET.GLFW.Monitor*)monitor, 0, 0, width, height, refreshRate);
            }
            else
            {
                var ((x, y), (width, height)) = _windowed;
                _fullscreen = false;
                if (_window.Native?.Cocoa is { } cocoa)
                {
                    MacScreen.SetInFront(cocoa, false);
                    glfw.SetWindowAttrib((WindowHandle*)handle, WindowAttributeSetter.Decorated, true);
                    _window.Size = new Vector2D<int>(width, height);
                    _window.Position = new Vector2D<int>(x, y);
                }
                else
                    glfw.SetWindowMonitor((WindowHandle*)handle, null, x, y, width, height, 0);
            }
            _window.DoEvents();
        }
    }

    /// <summary>macOS: the window that covers the screen is in front of the menu bar only while it has the focus, so that
    /// switching to another application shows that one.</summary>
    private void OnFocusChanged(bool focused)
    {
        if (_fullscreen && _window.Native?.Cocoa is { } cocoa) MacScreen.SetInFront(cocoa, focused);
    }

    /// <summary>The part of the client area, in physical pixels, that the machine itself leaves visible: all of it, except
    /// while the window covers the screen of a Mac with a camera housing, where the strip beside the housing is left out.</summary>
    public Rect VisibleArea
    {
        get
        {
            int width = Width, height = Height;
            if (!_disposed && _fullscreen && _window.Native?.Cocoa is { } cocoa)
            {
                int top = Math.Min(height, (int)Math.Ceiling(MacScreen.CameraHousing(cocoa) * PixelScale().Y));
                return new Rect(0, top, width, height - top);
            }
            return new Rect(0, 0, width, height);
        }
    }

    /// <summary>The whole area of the window's monitor in screen units (Silk's bounds leave out the menu bar or taskbar), its
    /// refresh rate and GLFW's handle of it; null while no monitor is awake.</summary>
    internal unsafe (int X, int Y, int Width, int Height, int RefreshRate, nint Monitor)? MonitorArea()
    {
        var glfw = Glfw.GetApi();
        var monitors = glfw.GetMonitors(out int count);
        if (count == 0) return null;
        int index = _window.Monitor?.Index ?? 0;
        var monitor = monitors[index >= 0 && index < count ? index : 0];
        var mode = glfw.GetVideoMode(monitor);
        if (mode == null) return null;
        glfw.GetMonitorPos(monitor, out int x, out int y);
        return (x, y, mode->Width, mode->Height, mode->RefreshRate, (nint)monitor);
    }

    /// <summary>Wayland, when the window has just been shown (see <see cref="_wayland"/>): sets the size asked for in
    /// pixels again now that the scale is known, and presents once. The context's first buffer was made before the
    /// compositor said how the window is scaled and keeps the old size until a frame has been presented; a first frame
    /// drawn into it would be cut off and read back empty.</summary>
    private void SettleShown()
    {
        if (!_wayland) return;
        if (_clientPixels is var (width, height) && (_window.FramebufferSize.X != width || _window.FramebufferSize.Y != height))
        {
            var (w, h) = ScreenUnits(width, height, PixelScale());
            _window.Size = new Vector2D<int>(w, h);
            _window.DoEvents();
        }
        MakeCurrent();
        _window.GLContext!.SwapBuffers();
        _window.DoEvents();
    }

    /// <summary>The window size, in the platform's screen units, that holds this many physical pixels: the same number
    /// where a unit is a pixel (Windows), fewer where the desktop counts logical units (macOS, Wayland).</summary>
    internal static (int Width, int Height) ScreenUnits(int pixelWidth, int pixelHeight, Vector2 pixelsPerUnit) =>
        (Math.Max(1, (int)MathF.Round(pixelWidth / pixelsPerUnit.X)), Math.Max(1, (int)MathF.Round(pixelHeight / pixelsPerUnit.Y)));

    /// <summary>Whether the window is shown on the desktop. A window created with <c>visible: false</c> stays hidden until
    /// this is set; hidden windows still draw, present and process events. Setting it processes window events, so input
    /// events can be raised inside it (an exception from a handler surfaces from the next <see cref="PumpEvents"/> or frame end).</summary>
    public bool IsVisible
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _window.IsVisible;
        }
        set
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            GraphicsDevice.CheckThread();
            bool shown = value && !_window.IsVisible;
            _window.IsVisible = value;
            _window.DoEvents();
            if (shown) SettleShown();
        }
    }

    /// <summary>Moves the window so that it sits in the middle of its monitor; does nothing while no monitor is awake, or while the window covers it (<see cref="Fullscreen"/>). It processes window events, so input events
    /// can be raised inside it (an exception from a handler surfaces from the next <see cref="PumpEvents"/> or frame end).</summary>
    public void Center()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        GraphicsDevice.CheckThread();
        if (_window.Monitor is null || Fullscreen) return;   // no monitor awake (macOS lists none then): there is no middle to go to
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
            _window.GLContext!.SwapInterval(value && !_wayland ? 1 : 0);
            _window.VSync = value && !_wayland;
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

    /// <summary>Raised with the new framebuffer width and height in physical pixels, while the window processes events.
    /// Like the input events, a handler may throw: the exception surfaces from <see cref="PumpEvents"/> or the end of the frame.</summary>
    public event Action<int, int>? Resized;

    /// <summary>
    /// Processes pending window and input events and advances "pressed this step" input state, without presenting
    /// anything. Allowed whether or not a frame is open. Pressed and released edges are relative to the previous call
    /// or the end of the previous frame, whichever was later. Does nothing on a disposed window.
    /// Input and <see cref="Resized"/> handlers run inside this call; if one threw, the first exception is rethrown from
    /// here after all pending events were processed (the same holds at the end of a frame).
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
        _errors.ThrowIfAny();
    }

    /// <summary>Waits until the next frame is due (see <see cref="Timing.WaitUntil"/>: it sleeps, it does not spin).</summary>
    private void HoldTargetFps()
    {
        int fps = _targetFps;
        if (_vsync && _wayland)
        {
            // The swap did not wait for the monitor (see _wayland): wait out the monitor's period here instead.
            int monitor = _window.Monitor?.VideoMode.RefreshRate is { } hz && hz > 0 ? hz : 60;
            fps = fps > 0 ? Math.Min(fps, monitor) : monitor;
        }
        if (fps <= 0) return;
        double remaining = _lastFrameEnd + 1.0 / fps - _stopwatch.Elapsed.TotalSeconds;
        if (remaining > 0) Timing.Wait(TimeSpan.FromSeconds(remaining));
    }

    /// <summary>The BOLT_CLOSE_AFTER_FRAMES value: a positive integer, or 0 (off) for anything else.</summary>
    internal static int ParseCloseAfterFrames(string? value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n > 0 ? n : 0;

    /// <summary>Makes this window's context current if another one is.</summary>
    private void MakeCurrent()
    {
        if (ReferenceEquals(s_current, this)) return;
        s_device!.ContextLeaving();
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

    /// <summary>Whether GLFW runs on Wayland (GLFW 3.4's glfwGetPlatform, called by address: the binding lacks it).
    /// GLFW is initialised by then: the device's hidden window exists.</summary>
    private static unsafe bool IsWayland()
    {
        if (!OperatingSystem.IsLinux()) return false;
        const int GlfwPlatformWayland = 0x00060003;
        nint function = Glfw.GetApi().Context.GetProcAddress("glfwGetPlatform");
        return function != 0 && ((delegate* unmanaged[Cdecl]<int>)function)() == GlfwPlatformWayland;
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
        try
        {
            // Ends (and presents) the open frame so disposing it later is a no-op. Ending it pumps events and may rethrow a
            // handler's exception: the cleanup below runs regardless.
            if (_frameOpen) _frame.Dispose();
        }
        finally
        {
            MakeCurrent();
            _disposed = true;
            _batcher.Dispose();
            s_device!.ContextClosed(_window);
            s_device.ContextLeaving();
            _input.Dispose();
            _window.Dispose();
            MakeHiddenCurrent();
        }
        _errors.ThrowIfAny();   // an error still pending (no frame was open) surfaces once the window is gone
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
