namespace Bolt.Blitz;

/// <summary>The window host's test hooks: the script played at pump points, injected input and closes, and counters and
/// captures to look at what the host did.</summary>
public sealed partial class WindowHost
{
    /// <summary>Actions played at pump points while a program runs (see <see cref="HostScript"/>).</summary>
    internal HostScript Script { get; } = new();

    /// <summary>A key with this DirectInput scancode goes down or up, as if pressed on the keyboard; a non-zero
    /// <paramref name="ascii"/> is the character it typed (else the US layout gives it). The GUI sees it too: the press,
    /// the character when one is given, and the key as held until it goes up.</summary>
    internal void InjectKey(int scancode, bool down, int ascii = 0) =>
        feed.OnInjectedKey(scancode is >= 1 and <= 255 ? scancode : 0, down, ascii > 0 ? ascii : -1);

    /// <summary>Whether the window shows the mouse pointer.</summary>
    internal bool CursorShownForTests => Window.CursorVisible;

    /// <summary>Blitz mouse button 1, 2 or 3 goes down or up.</summary>
    internal void InjectMouseButton(int button, bool down) => feed.OnButton(button is >= 1 and <= 3 ? button : 0, down);

    /// <summary>The mouse moves to (x, y) pixels of the display surface. Where the real pointer rests is then ignored until it moves.</summary>
    internal void InjectMouseMove(int x, int y) => feed.InjectMouseMove(x, y, window);

    /// <summary>When set, the real mouse does not reach the program (its position, buttons and wheel are ignored; only
    /// the Inject members move and press it), and MoveMouse does not move the real pointer. For tests: while the real
    /// pointer counts, a move of it over the window at any moment (a hand on the mouse, or Windows reporting a resting
    /// pointer some frames after the window opened or changed size) replaces an injected position.</summary>
    internal bool IgnoreRealMouse
    {
        get => feed.RealMouseIgnored;
        set => feed.RealMouseIgnored = value;
    }

    /// <summary>When set, what the GUI reads at each GuiBegin: given the input <see cref="ReadGuiInput"/> read (the pointer
    /// in program pixels), it returns the input the GUI gets, so a test can script the pointer, keys, typing or the
    /// gamepad.</summary>
    internal Func<Bolt.Ui.GuiInput, Bolt.Ui.GuiInput>? GuiInputForTests { get; set; }

    /// <summary>The wheel turns by whole notches (positive away from the user).</summary>
    internal void InjectWheel(int notches) => feed.InjectWheel(notches);

    /// <summary>When set before a run, "fullscreen" is a window of this many physical pixels standing in for the screen,
    /// so that a test can look at what fullscreen does without covering the desktop.</summary>
    internal (int Width, int Height)? ScreenForTests { get; set; }

    bool standInFullscreen;

    /// <summary>The program's mouse position after the pointer moved to a position in the window (physical pixels).</summary>
    internal (int X, int Y) DisplayPositionForTests(float x, float y) => FitIn(Window).ToDisplay(new(x, y));

    /// <summary>Closes the window as its close button would: the program ends at the next host call (after the close
    /// prompt, if one is set). Thread-safe.</summary>
    internal void InjectClose() => closeInjected = true;

    /// <summary>Closes the window without asking: the program ends at the next host call and the AppTitle close prompt is
    /// not shown (one already up counts as answered yes). Used by the bolt tool for Ctrl+C. Thread-safe.</summary>
    internal void InjectForcedClose()
    {
        forceClose = true;
        closeInjected = true;
    }

    /// <summary>When set before a run, the run's graphics never take the CPU-copy shortcut for small shapes, pixel writes,
    /// image draws and copies (<see cref="BlitzGraphics.CpuShortcuts"/>), so tests exercise the GPU paths.</summary>
    internal bool GpuDrawingOnly { get; set; }

    /// <summary>When set, every present also reads the window back into <see cref="LastPresented"/>.</summary>
    internal bool CapturePresents { get; set; }

    /// <summary>The window's pixels at the last present (with <see cref="CapturePresents"/>), top row first.</summary>
    internal (int Width, int Height, Color[] Pixels)? LastPresented { get; private set; }

    /// <summary>The window's pixels the last time the close prompt was drawn (with <see cref="CapturePresents"/>).</summary>
    internal (int Width, int Height, Color[] Pixels)? PromptCapture { get; private set; }

    /// <summary>The display surface's pixels now (top row first, at the size the program set), its pending drawing sent
    /// first. Only while a program runs (from a script action, say).</summary>
    internal (int Width, int Height, Color[] Pixels) ReadDisplayForTests()
    {
        var display = (runtime ?? throw new InvalidOperationException("No program is running.")).Graphics.Display;
        display.SyncGpu();
        return (display.Width, display.Height, display.Target.ReadPixels());
    }

    /// <summary>When set, the display surface is read into <see cref="DisplayAtEnd"/> as the program ends (before the
    /// end message), unless it failed.</summary>
    internal bool CaptureDisplayAtEnd { get; set; }

    /// <summary>The display surface as the last run ended (with <see cref="CaptureDisplayAtEnd"/>).</summary>
    internal (int Width, int Height, Color[] Pixels)? DisplayAtEnd { get; private set; }

    /// <summary>When set, every present records the draw calls of the frame it ends (its own copy of the display to the
    /// window included) into <see cref="MostDrawCallsInAPresent"/>.</summary>
    internal bool CountDrawCalls { get; set; }

    /// <summary>The most draw calls one presented frame took (with <see cref="CountDrawCalls"/>).</summary>
    internal int MostDrawCallsInAPresent { get; private set; }

    /// <summary>The draw calls of the last presented frame (with <see cref="CountDrawCalls"/>).</summary>
    internal int DrawCallsInLastPresent { get; private set; }

    /// <summary>When set, the world's clock in milliseconds: RenderWorld, RenderCamera and RenderCubeMap read it for the
    /// world's time (what moves by itself in the picture: wobble, sway, an effect file's uTime) instead of
    /// <see cref="MilliSecs"/>, so a test can draw a moving effect at a fixed time. Null (the default): the real clock.
    /// The program's own MilliSecs is not changed.</summary>
    internal Func<int>? WorldClockForTests { get; set; }

    /// <summary>How many times the display was presented.</summary>
    internal int Presents { get; private set; }

    /// <summary>How many times the close prompt was shown.</summary>
    internal int PromptsShown { get; private set; }

    /// <summary>How many times a pump point asked the window for events (presents not counted).</summary>
    internal int WindowPumps { get; private set; }

    /// <summary>What the last run's <see cref="ProgramEnded"/> was told: true when End stopped it; null while running.</summary>
    internal bool? EndedByEnd { get; private set; }

    /// <summary>The running program's runtime (null between runs), for tests and measurements.</summary>
    internal BlitzRuntime? RuntimeForTests => runtime;

    /// <summary>The window, for tests.</summary>
    internal Window? OpenWindowForTests => window;

    /// <summary>The frame open between two presents (null when none is), for counting its draw calls in tests.</summary>
    internal Frame? OpenFrameForTests => frame;
}
