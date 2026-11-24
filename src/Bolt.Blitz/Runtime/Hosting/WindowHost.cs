using System.Diagnostics;
using System.Numerics;

namespace Bolt.Blitz;

/// <summary>The host that runs a Blitz program in a window (a <see cref="Bolt.Window"/>): it opens the 400x300 default
/// display when a run starts, presents the display surface, paces Flip and VWait, feeds the window's keyboard and mouse
/// to Blitz's input model (<see cref="BlitzInput"/>), and ends the program when the window is closed (after the AppTitle
/// close prompt, when one is set).
///
/// Threading: the engine needs a window, its events and OpenGL on one thread, and <see cref="BlitzProgram.Run"/> runs the
/// program on the thread that calls it, so a WindowHost belongs to the thread that calls Run (the first thread that ever
/// opened a <see cref="Bolt.Window"/> in the process). Do not touch it from another thread; to pause a program from
/// elsewhere use <see cref="BlitzProgram.RequestPause"/>.
///
/// Frames: the host keeps one engine <see cref="Frame"/> open between presents. Drawing commands get it through
/// <see cref="BlitzGraphics.DrawInto"/>, aimed at the canvas they draw on; a present draws the display surface to the
/// window (stretched with nearest filtering when the desktop is scaled), ends that frame and leaves the next one to begin
/// at the next drawing.
///
/// Pump points: every member is one. A pump point presents by the present rule, lets the window process its events
/// (whose key and mouse events go to the input model as they arrive) and ends the program (with
/// <see cref="BlitzEndException"/>) once the window is closed. Input reads in a tight loop ask the window for events at
/// most once a millisecond and answer from the input model in between. Write and WriteLine only go to
/// <see cref="Transcript"/> until on-screen text arrives; Input reads a line from the keyboard without drawing it.</summary>
public sealed class WindowHost : IBlitzHost, IDisplayHost, IDisposable
{
    const int DefaultWidth = 400, DefaultHeight = 300;  // graphics_create: openGraphics(400,300,...)
    const int WaitSliceMs = 10;                         // how long the waiting members sleep between pumps (at most 20)
    static readonly long InputPumpTicks = Stopwatch.Frequency / 1000;   // input reads ask the window at most this often

    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly PaceClock pace;
    readonly int refreshRate;
    Window? window;
    Frame? frame;
    RenderTarget? boundTarget;
    BlitzRuntime? runtime;
    BlitzInput input = new();
    BlitzInput? promptInput;     // while the close prompt is up, key presses go here instead of to the program
    HostActivity activity = HostActivity.Running;
    bool waitStarting;           // the next pump point is the first of a wait (for the test script)
    long lastWindowPump = long.MinValue / 2;
    bool eventsPumpedByPresent;  // a present (which ends a frame, and so pumps) happened since the last pump point
    Vector2? lastMouse;          // the engine's mouse position last fed to the input model
    bool closed, failed, disposed;
    volatile bool closeInjected;
    string? shownTitle;
    bool? shownPointer;

    public WindowHost(BlitzRunOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        refreshRate = options.RefreshRate;
        pace = new PaceClock(refreshRate > 0 ? refreshRate : 60);
        WaitAtEnd = options.Debug;
    }

    /// <summary>Receives a copy of the text of Print, Write and Input.</summary>
    public TextWriter? Transcript { get; set; }

    /// <summary>When a program runs to its end without End, show "Program has ended" and wait for a key or the window to
    /// close before closing it. Defaults to the options' Debug.</summary>
    public bool WaitAtEnd { get; set; }

    // ----- run lifetime (called by BlitzProgram.Run) -----

    /// <summary>The start of a run: opens the default 400x300 display, with fresh keyboard and mouse state.</summary>
    internal void RunStarting(BlitzRuntime run)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        runtime = run;
        closed = failed = closeInjected = false;
        EndedByEnd = null;
        input = new BlitzInput();
        promptInput = null;
        activity = HostActivity.Running;
        shownTitle = null;
        shownPointer = null;
        run.Graphics.Open(DefaultWidth, DefaultHeight);
        Pump();
    }

    /// <summary>Called by Run before <see cref="ProgramEnded"/>: whether the run failed with an error.</summary>
    internal void RunFinishing(bool runFailed) => failed = runFailed;

    public void ProgramEnded(bool byEnd)
    {
        EndedByEnd = byEnd;
        try
        {
            if (!byEnd && !failed && WaitAtEnd && window is { IsOpen: true } && !closed && !closeInjected && runtime is not null)
                ShowEndAndWait(runtime.Graphics);
        }
        finally
        {
            Transcript?.Flush();
            CloseWindow();
            runtime = null;
        }
    }

    /// <summary>"Program has ended" at the text cursor, presented, then a wait for a key or the window to close.</summary>
    void ShowEndAndWait(BlitzGraphics graphics)
    {
        graphics.DrawInto(graphics.Display)
            .DrawText(Font.Default, "Program has ended", new Vector2(graphics.CursorX, graphics.CursorY), Bolt.Color.White);
        graphics.Present(force: true);
        var keys = Enum.GetValues<Key>();
        while (window is { IsOpen: true } && !closeInjected)
        {
            Timing.Wait(TimeSpan.FromMilliseconds(WaitSliceMs));
            window.PumpEvents();
            if (keys.Any(window.Keyboard.WasPressed))
                break;
        }
    }

    // ----- the window and its frame -----

    Window Window => window ?? throw new InvalidOperationException("The WindowHost has no window: it is used only while a program runs on it.");

    /// <summary>Opens the window, or resizes the open one, to a client area of <paramref name="width"/> x
    /// <paramref name="height"/> logical pixels, centred and not resizable.</summary>
    internal void OpenWindow(int width, int height)
    {
        EndFrame();
        if (window is null)
        {
            window = new Window(width, height, runtime?.State<AppState>().Title ?? " ", vsync: refreshRate <= 0, visible: false);
            shownTitle = window.Title;
            window.Keyboard.KeyPressed += key => OnKey(BlitzInput.ScancodeOf(key), true);
            window.Keyboard.KeyReleased += key => OnKey(BlitzInput.ScancodeOf(key), false);
            window.Keyboard.CharTyped += OnChar;
            window.Mouse.ButtonPressed += button => OnButton(BlitzButton(button), true);
            window.Mouse.ButtonReleased += button => OnButton(BlitzButton(button), false);
            window.Mouse.Scrolled += OnWheel;
            lastMouse = null;
        }
        var scale = window.ContentScale;
        window.SetClientSize(Math.Max(1, (int)MathF.Round(width * scale)), Math.Max(1, (int)MathF.Round(height * scale)));
        window.Center();
        if (!window.IsVisible)
            window.IsVisible = true;   // created hidden: shown only at its final size and place
    }

    /// <summary>The open frame (begun if none is), drawing into <paramref name="target"/> (null: the window), with no
    /// scissor and alpha blending.</summary>
    internal Frame FrameFor(RenderTarget? target)
    {
        if (frame is null)
        {
            frame = Window.BeginFrame();
            boundTarget = null;
        }
        if (!ReferenceEquals(boundTarget, target))
        {
            frame.SetTarget(target);
            boundTarget = target;
        }
        frame.Scissor = null;
        frame.Blend = BlendMode.Alpha;
        return frame;
    }

    /// <summary>Ends the open frame, if any, leaving the window black: before the window changes size, or a surface the
    /// frame draws into is freed.</summary>
    internal void EndFrame()
    {
        if (frame is null)
            return;
        var ending = frame;
        frame = null;
        boundTarget = null;
        ending.SetTarget(null);
        ending.Clear(Bolt.Color.Black);
        ending.Dispose();
        eventsPumpedByPresent = true;
    }

    /// <summary>Before a texture or render target is freed while the frame stays open: sends the frame's pending drawing
    /// to the GPU and aims the frame at the window, so nothing uses or draws into the freed resource.</summary>
    internal void PrepareToFree()
    {
        if (frame is null)
            return;
        frame.Flush();
        if (boundTarget is not null)
        {
            frame.SetTarget(null);
            boundTarget = null;
        }
    }

    /// <summary>Draws the display surface to the whole window (nearest filtering; stretched when the desktop is scaled),
    /// shows it, and ends the frame.</summary>
    internal void PresentDisplay(RenderTarget display) => PresentDisplay(display, null);

    void PresentDisplay(RenderTarget display, Action<Frame>? overlay)
    {
        var f = FrameFor(null);
        f.Blend = BlendMode.None;
        f.Clear(Bolt.Color.Black);
        f.DrawTexture(display.Texture, new Rect(0, 0, display.Width, display.Height), new Rect(0, 0, f.Width, f.Height));
        if (overlay is not null)
        {
            f.Blend = BlendMode.Alpha;
            overlay(f);
        }
        if (CapturePresents && f.Width > 0 && f.Height > 0)
        {
            var pixels = new Color[f.Width * f.Height];
            f.ReadPixels(0, 0, f.Width, f.Height, pixels);
            LastPresented = (f.Width, f.Height, pixels);
        }
        frame = null;
        boundTarget = null;
        f.Dispose();            // ends the frame: swaps and lets the window process its events
        eventsPumpedByPresent = true;
        Presents++;
    }

    void CloseWindow()
    {
        frame = null;
        boundTarget = null;
        window?.Dispose();   // ends an open frame itself
        window = null;
    }

    // ----- pumping, pacing, closing -----

    /// <summary>A pump point: plays the test script, applies the title and pointer, presents by the present rule, lets the
    /// window process its events (once: a present already did), and ends the program when the window was closed.</summary>
    internal void Pump()
    {
        CheckClose();
        PlayScript();
        CheckClose();
        var w = Window;
        ApplyAppState(w);
        runtime?.Graphics.Present(force: false);
        if (!eventsPumpedByPresent)
        {
            w.PumpEvents();
            WindowPumps++;
        }
        AfterWindowEvents();
        CheckClose();
    }

    /// <summary>The pump point of an input read: a full <see cref="Pump"/> at most once a millisecond; in between only the
    /// script and the close check, so a tight polling loop stays cheap.</summary>
    void PumpForInput()
    {
        if (clock.ElapsedTicks - lastWindowPump >= InputPumpTicks || eventsPumpedByPresent)
        {
            Pump();
            return;
        }
        CheckClose();
        PlayScript();
        CheckClose();
    }

    void PlayScript()
    {
        var starting = waitStarting;
        waitStarting = false;
        Script.Play(this, activity, starting);
    }

    /// <summary>After the window processed its events: printable keys that typed no character take the US layout, and
    /// the mouse position is read.</summary>
    void AfterWindowEvents()
    {
        eventsPumpedByPresent = false;
        lastWindowPump = clock.ElapsedTicks;
        input.EndOfEvents();
        promptInput?.EndOfEvents();
        if (window is not { } w)
            return;
        var position = w.Mouse.Position;
        if (lastMouse is null && (position.X < 0 || position.Y < 0 || position.X >= w.Width || position.Y >= w.Height))
            return;   // the pointer was never over the window: Blitz has seen no move yet
        if (lastMouse == position)
            return;
        lastMouse = position;
        if (SurfaceSize() is var (sw, sh) && w.Width > 0 && w.Height > 0)   // the position is state: kept during the prompt too
            input.MoveTo((int)MathF.Floor(position.X * sw / w.Width), (int)MathF.Floor(position.Y * sh / w.Height), sw, sh);
    }

    (int Width, int Height) SurfaceSize() =>
        runtime?.Graphics.Display is { } display ? (display.Width, display.Height) : (DefaultWidth, DefaultHeight);

    /// <summary>Waits for the next tick of the pace clock (Flip, VWait).</summary>
    internal void WaitForTick() => pace.WaitForNextTick();

    /// <summary>With RefreshRate 0 the window waits for the monitor when it presents, so Flip need not wait on the clock.</summary>
    internal bool FlipFollowsMonitor => refreshRate <= 0;

    /// <summary>Ends the program (throws <see cref="BlitzEndException"/>) when the window was closed or a close was
    /// injected; with an AppTitle close prompt, asks first, and "no" keeps the window open.</summary>
    void CheckClose()
    {
        if (!closed && (window is null || closeInjected || !window.IsOpen))
        {
            closeInjected = false;
            var prompt = runtime?.State<AppState>().ClosePrompt ?? "";
            if (window is not null && prompt.Length > 0 && !AskToQuit(prompt))
            {
                window.CancelClose();
                if (!window.IsOpen)
                    closed = true;   // closed by something the user cannot take back
            }
            else
                closed = true;
        }
        if (closed)
            throw new BlitzEndException("The window was closed.");
    }

    /// <summary>The close prompt: the question and "Y / N" drawn over the display until Y or Enter (quit) or N or Esc
    /// (keep running). Key presses meanwhile do not reach the program, but releases do: a key held when the prompt opens
    /// and let go during it (to answer, say) reads as up afterwards, with no new hit; one still held reads as down. Mouse
    /// moves reach the program; mouse presses and the wheel do not. Closing the window again, or an injected close,
    /// counts as yes, and nothing more is presented on the closed window.</summary>
    bool AskToQuit(string prompt)
    {
        var w = Window;
        var graphics = runtime!.Graphics;
        var saved = activity;
        promptInput = new BlitzInput();
        activity = HostActivity.ClosePrompt;
        var savedStarting = waitStarting;
        waitStarting = true;
        PromptsShown++;
        var keepRunning = false;
        try
        {
            w.CancelClose();
            while (true)
            {
                if (closeInjected || !w.IsOpen)
                    return true;
                PresentDisplay(graphics.Display.Target, f => DrawPrompt(f, prompt));
                if (CapturePresents)
                    PromptCapture = LastPresented;
                AfterWindowEvents();
                PlayScript();
                if (closeInjected || !w.IsOpen)
                    return true;
                while (promptInput.HasKey)
                {
                    switch (promptInput.GetKey())
                    {
                        case 'y' or 'Y' or 13: return true;
                        case 'n' or 'N' or 27: keepRunning = true; return false;
                    }
                }
                Timing.Wait(TimeSpan.FromMilliseconds(WaitSliceMs));
            }
        }
        finally
        {
            promptInput = null;
            activity = saved;
            waitStarting = savedStarting;
            closeInjected = false;
            if (keepRunning)
                graphics.Present(force: true);   // the display again, without the prompt
        }
    }

    static void DrawPrompt(Frame f, string prompt)
    {
        var font = Font.Default;
        const string answer = "Y / N";
        var size = font.MeasureText(prompt);
        var answerSize = font.MeasureText(answer);
        var width = MathF.Max(size.X, answerSize.X) + 24;
        var height = font.LineHeight * 2 + 24;
        var x = MathF.Floor((f.Width - width) / 2);
        var y = MathF.Floor((f.Height - height) / 2);
        f.DrawRectangle(new Rect(x, y, width, height), new Color(32, 32, 32, 230));
        f.DrawText(font, prompt, new Vector2(MathF.Floor((f.Width - size.X) / 2), y + 12), Bolt.Color.White);
        f.DrawText(font, answer, new Vector2(MathF.Floor((f.Width - answerSize.X) / 2), y + 12 + font.LineHeight), Bolt.Color.White);
    }

    void ApplyAppState(Window w)
    {
        if (runtime is null)
            return;
        var app = runtime.State<AppState>();
        if (app.Title != shownTitle)
        {
            w.Title = app.Title;
            shownTitle = app.Title;
        }
        if (app.PointerVisible != shownPointer)
        {
            w.CursorVisible = app.PointerVisible;
            shownPointer = app.PointerVisible;
        }
    }

    // ----- events from the window (and the test hooks) -----

    /// <summary>A key went down or up. Presses go to the close prompt while it is up; releases always reach the program
    /// so its down state stays right. Nothing reaches a program between runs.</summary>
    void OnKey(int scancode, bool down, int ascii = -1)
    {
        if (runtime is null || scancode == 0)
            return;
        if (!down)
        {
            input.KeyUp(scancode);
            promptInput?.KeyUp(scancode);
        }
        else
            (promptInput ?? input).KeyDown(scancode, ascii);
    }

    void OnChar(char c)
    {
        if (runtime is not null)
            (promptInput ?? input).Typed(c);
    }

    void OnButton(int button, bool down)
    {
        if (runtime is null || button == 0)
            return;
        if (!down)
            input.ButtonUp(button);
        else if (promptInput is null)
            input.ButtonDown(button);
    }

    void OnWheel(float notches)
    {
        if (runtime is not null && promptInput is null)
            input.Wheel((int)MathF.Round(notches * 120));
    }

    static int BlitzButton(MouseButton button) => button switch
    {
        MouseButton.Left => 1,
        MouseButton.Right => 2,
        MouseButton.Middle => 3,
        _ => 0,
    };

    // ----- IDisplayHost -----

    void IDisplayHost.RunStarting(BlitzRuntime run) => RunStarting(run);
    void IDisplayHost.RunFinishing(bool runFailed) => RunFinishing(runFailed);
    void IDisplayHost.OpenWindow(int width, int height) => OpenWindow(width, height);
    Frame IDisplayHost.FrameFor(RenderTarget? target) => FrameFor(target);
    void IDisplayHost.EndFrame() => EndFrame();
    void IDisplayHost.PrepareToFree() => PrepareToFree();
    void IDisplayHost.PresentDisplay(RenderTarget display) => PresentDisplay(display);
    void IDisplayHost.Pump() => Pump();
    void IDisplayHost.WaitForTick() => WaitForTick();
    bool IDisplayHost.FlipFollowsMonitor => FlipFollowsMonitor;

    // ----- test hooks -----

    /// <summary>Actions played at pump points while a program runs (see <see cref="HostScript"/>).</summary>
    internal HostScript Script { get; } = new();

    /// <summary>A key with this DirectInput scancode goes down or up, as if pressed on the keyboard; a non-zero
    /// <paramref name="ascii"/> is the character it typed (else the US layout gives it).</summary>
    internal void InjectKey(int scancode, bool down, int ascii = 0) =>
        OnKey(scancode is >= 1 and <= 255 ? scancode : 0, down, ascii > 0 ? ascii : -1);

    /// <summary>Blitz mouse button 1, 2 or 3 goes down or up.</summary>
    internal void InjectMouseButton(int button, bool down) => OnButton(button is >= 1 and <= 3 ? button : 0, down);

    /// <summary>The mouse moves to (x, y) pixels of the display surface. Where the real pointer rests is then ignored until it moves.</summary>
    internal void InjectMouseMove(int x, int y)
    {
        if (runtime is null)
            return;
        var (sw, sh) = SurfaceSize();
        input.MoveTo(x, y, sw, sh);
        if (window is not null)
            lastMouse = window.Mouse.Position;   // the real pointer counts again only once it moves
    }

    /// <summary>The wheel turns by whole notches (positive away from the user).</summary>
    internal void InjectWheel(int notches)
    {
        if (runtime is not null && promptInput is null)
            input.Wheel(notches * 120);
    }

    /// <summary>Closes the window as its close button would: the program ends at the next host call (after the close
    /// prompt, if one is set). Thread-safe.</summary>
    internal void InjectClose() => closeInjected = true;

    /// <summary>When set, every present also reads the window back into <see cref="LastPresented"/>.</summary>
    internal bool CapturePresents { get; set; }

    /// <summary>The window's pixels at the last present (with <see cref="CapturePresents"/>), top row first.</summary>
    internal (int Width, int Height, Color[] Pixels)? LastPresented { get; private set; }

    /// <summary>The window's pixels the last time the close prompt was drawn (with <see cref="CapturePresents"/>).</summary>
    internal (int Width, int Height, Color[] Pixels)? PromptCapture { get; private set; }

    /// <summary>How many times the display was presented.</summary>
    internal int Presents { get; private set; }

    /// <summary>How many times the close prompt was shown.</summary>
    internal int PromptsShown { get; private set; }

    /// <summary>How many times a pump point asked the window for events (presents not counted).</summary>
    internal int WindowPumps { get; private set; }

    /// <summary>What the last run's <see cref="ProgramEnded"/> was told: true when End stopped it; null while running.</summary>
    internal bool? EndedByEnd { get; private set; }

    /// <summary>The window, for tests.</summary>
    internal Window? OpenWindowForTests => window;

    // ----- IBlitzHost -----

    public void Write(string text)
    {
        Transcript?.Write(text);
        Pump();
    }

    public void WriteLine(string text)
    {
        Transcript?.WriteLine(text);
        Pump();
    }

    /// <summary>Input: reads keys until Enter (Backspace deletes); the line is not drawn yet (Task D4), only teed to
    /// <see cref="Transcript"/>.</summary>
    public string ReadLine(string prompt)
    {
        Transcript?.Write(prompt);
        var line = new System.Text.StringBuilder();
        Wait(HostActivity.Input, () =>
        {
            while (input.HasKey)
            {
                var key = input.GetKey();
                if (key == 13)
                    return true;
                if (key == 8)
                {
                    if (line.Length > 0)
                        line.Length--;
                }
                else if (key >= 32 && key != 127)
                    line.Append((char)key);
            }
            return false;
        });
        Transcript?.WriteLine(line.ToString());
        return line.ToString();
    }

    public void DebugLog(string text) => Console.Error.WriteLine(text);

    public int MilliSecs => (int)clock.ElapsedMilliseconds;

    public void Delay(int milliseconds)
    {
        var due = clock.ElapsedMilliseconds + Math.Max(0, milliseconds);
        Wait(HostActivity.Delay, () => clock.ElapsedMilliseconds >= due, () => due - clock.ElapsedMilliseconds);
    }

    /// <summary>Pumps, checks <paramref name="done"/>, sleeps a slice (at most <see cref="WaitSliceMs"/>, or what
    /// <paramref name="left"/> says remains), until done.</summary>
    void Wait(HostActivity doing, Func<bool> done, Func<long>? left = null)
    {
        var saved = activity;
        activity = doing;
        waitStarting = true;
        try
        {
            while (true)
            {
                Pump();
                if (done())
                    return;
                Timing.Wait(TimeSpan.FromMilliseconds(Math.Clamp(left?.Invoke() ?? WaitSliceMs, 1, WaitSliceMs)));
            }
        }
        finally
        {
            activity = saved;
        }
    }

    public bool KeyDown(int scancode) { PumpForInput(); return input.IsKeyDown(scancode); }
    public int KeyHit(int scancode) { PumpForInput(); return input.KeyHit(scancode); }
    public int GetKey() { PumpForInput(); return input.GetKey(); }

    /// <summary>WaitKey (bbWaitKey): the next queued key with an ASCII code; keys without one are skipped.</summary>
    public int WaitKey()
    {
        var key = 0;
        Wait(HostActivity.WaitKey, () =>
        {
            while (input.HasKey)
                if ((key = input.GetKey()) != 0)
                    return true;
            return false;
        });
        return key;
    }

    public void FlushKeys() { PumpForInput(); input.FlushKeys(); }
    public bool MouseDown(int button) { PumpForInput(); return input.IsButtonDown(button); }
    public int MouseHit(int button) { PumpForInput(); return input.MouseHit(button); }
    public int GetMouse() { PumpForInput(); return input.GetMouse(); }

    public int WaitMouse()
    {
        var button = 0;
        Wait(HostActivity.WaitMouse, () => (button = input.GetMouse()) != 0);
        return button;
    }

    public void FlushMouse() { PumpForInput(); input.FlushMouse(); }
    public int MouseX { get { PumpForInput(); return input.MouseX; } }
    public int MouseY { get { PumpForInput(); return input.MouseY; } }
    public int MouseZ { get { PumpForInput(); return input.MouseZ; } }
    public int MouseXSpeed() { PumpForInput(); return input.MouseXSpeed(); }
    public int MouseYSpeed() { PumpForInput(); return input.MouseYSpeed(); }
    public int MouseZSpeed() { PumpForInput(); return input.MouseZSpeed(); }

    /// <summary>MoveMouse: the position the program reads, and the pointer moved there on screen.</summary>
    public void MoveMouse(int x, int y)
    {
        Pump();
        input.MoveMouse(x, y);
        var w = Window;
        var (sw, sh) = SurfaceSize();
        if (w.Width <= 0 || w.Height <= 0)
            return;
        // The centre of the surface pixel, so the position read back maps to (x, y) whatever the desktop scale.
        w.SetMousePosition(new Vector2((x + 0.5f) * w.Width / sw, (y + 0.5f) * w.Height / sh));
        lastMouse = w.Mouse.Position;
    }

    /// <summary>Closes the window if a run left it open. Call on the thread that ran the program.</summary>
    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        CloseWindow();
    }
}

/// <summary>A monotonic clock of fixed ticks, independent of the monitor: Flip and VWait wait for its next tick.</summary>
internal sealed class PaceClock(int hertz)
{
    readonly long start = Stopwatch.GetTimestamp();
    readonly double period = 1.0 / Math.Max(1, hertz);

    /// <summary>The seconds of the next tick strictly after <paramref name="now"/>.</summary>
    internal double NextTick(double now) => (Math.Floor(now / period) + 1) * period;

    /// <summary>Waits (sleeping, see <see cref="Timing"/>) until the next tick.</summary>
    internal void WaitForNextTick()
    {
        var now = (Stopwatch.GetTimestamp() - start) / (double)Stopwatch.Frequency;
        Timing.WaitUntil(start + (long)(NextTick(now) * Stopwatch.Frequency));
    }
}