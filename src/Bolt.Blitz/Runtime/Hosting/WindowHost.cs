using System.Diagnostics;

namespace Bolt.Blitz;

/// <summary>The host that runs a Blitz program in a window (a <see cref="Bolt.Window"/>): it opens the 400x300 default
/// display when a run starts, presents the display surface, paces Flip and VWait, pumps window events and ends the program
/// when the window is closed.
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
/// Keyboard, mouse and on-screen Print and Input are not drawn or read yet: Write and WriteLine only go to
/// <see cref="Transcript"/>, input reads answer "nothing pressed", and WaitKey and WaitMouse wait until the window
/// closes. Every member pumps window events and ends the program (with <see cref="BlitzEndException"/>) once the window
/// is closed.</summary>
public sealed class WindowHost : IBlitzHost, IDisposable
{
    const int DefaultWidth = 400, DefaultHeight = 300;  // graphics_create: openGraphics(400,300,...)
    const int WaitSliceMs = 10;                         // how long the waiting members sleep between pumps

    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly PaceClock pace;
    readonly int refreshRate;
    Window? window;
    Frame? frame;
    RenderTarget? boundTarget;
    BlitzRuntime? runtime;
    bool closed, failed, disposed;
    volatile bool closeInjected;
    string? shownTitle;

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

    /// <summary>The start of a run: opens the default 400x300 display.</summary>
    internal void RunStarting(BlitzRuntime run)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        runtime = run;
        closed = failed = closeInjected = false;
        shownTitle = null;
        run.Graphics.Open(DefaultWidth, DefaultHeight);
        Pump();
    }

    /// <summary>Called by Run before <see cref="ProgramEnded"/>: whether the run failed with an error.</summary>
    internal void RunFinishing(bool runFailed) => failed = runFailed;

    public void ProgramEnded(bool byEnd)
    {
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
            .DrawText(Font.Default, "Program has ended", new System.Numerics.Vector2(graphics.CursorX, graphics.CursorY), Bolt.Color.White);
        graphics.Present(force: true);
        var keys = Enum.GetValues<Key>();
        while (window is { IsOpen: true } && !closeInjected)
        {
            Thread.Sleep(WaitSliceMs);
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
            window = new Window(width, height, runtime?.State<AppState>().Title ?? "", vsync: refreshRate <= 0);
            shownTitle = window.Title;
        }
        var scale = window.ContentScale;
        window.SetClientSize(Math.Max(1, (int)MathF.Round(width * scale)), Math.Max(1, (int)MathF.Round(height * scale)));
        window.Center();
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
    }

    /// <summary>Draws the display surface to the whole window (nearest filtering; stretched when the desktop is scaled),
    /// shows it, and ends the frame.</summary>
    internal void PresentDisplay(RenderTarget display)
    {
        var f = FrameFor(null);
        f.Blend = BlendMode.None;
        f.Clear(Bolt.Color.Black);
        f.DrawTexture(display.Texture, new Rect(0, 0, display.Width, display.Height), new Rect(0, 0, f.Width, f.Height));
        if (CapturePresents && f.Width > 0 && f.Height > 0)
        {
            var pixels = new Color[f.Width * f.Height];
            f.ReadPixels(0, 0, f.Width, f.Height, pixels);
            LastPresented = (f.Width, f.Height, pixels);
        }
        frame = null;
        boundTarget = null;
        f.Dispose();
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

    /// <summary>A pump point: applies the title, presents by the present rule, handles window events, and ends the
    /// program when the window was closed.</summary>
    internal void Pump()
    {
        ThrowIfClosed();
        var w = Window;
        ApplyTitle(w);
        runtime?.Graphics.Present(force: false);
        w.PumpEvents();
        ThrowIfClosed();
    }

    /// <summary>Waits for the next tick of the pace clock (Flip, VWait).</summary>
    internal void WaitForTick() => pace.WaitForNextTick();

    /// <summary>With RefreshRate 0 the window waits for the monitor when it presents, so Flip need not wait on the clock.</summary>
    internal bool FlipFollowsMonitor => refreshRate <= 0;

    void ThrowIfClosed()
    {
        if (!closed && (closeInjected || window is null || !window.IsOpen))
            closed = true;
        if (closed)
            throw new BlitzEndException("The window was closed.");
    }

    void ApplyTitle(Window w)
    {
        var title = runtime?.State<AppState>().Title ?? "";
        if (title == shownTitle)
            return;
        w.Title = title;
        shownTitle = title;
    }

    /// <summary>Pumps until the window closes, which ends the program (WaitKey and WaitMouse until input arrives in Task D2).</summary>
    int WaitForever()
    {
        while (true)
        {
            Pump();
            Thread.Sleep(WaitSliceMs);
        }
    }

    // ----- test hooks -----

    /// <summary>Closes the window as its close button would: the program ends at the next host call. Thread-safe.</summary>
    internal void InjectClose() => closeInjected = true;

    /// <summary>When set, every present also reads the window back into <see cref="LastPresented"/>.</summary>
    internal bool CapturePresents { get; set; }

    /// <summary>The window's pixels at the last present (with <see cref="CapturePresents"/>), top row first.</summary>
    internal (int Width, int Height, Color[] Pixels)? LastPresented { get; private set; }

    /// <summary>How many times the display was presented.</summary>
    internal int Presents { get; private set; }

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

    /// <summary>Input: not read from the keyboard until Task D4; answers an empty line.</summary>
    public string ReadLine(string prompt)
    {
        Transcript?.Write(prompt);
        Pump();
        Transcript?.WriteLine();
        return "";
    }

    public void DebugLog(string text) => Console.Error.WriteLine(text);

    public int MilliSecs => (int)clock.ElapsedMilliseconds;

    public void Delay(int milliseconds)
    {
        var due = clock.ElapsedMilliseconds + Math.Max(0, milliseconds);
        while (true)
        {
            Pump();
            var left = due - clock.ElapsedMilliseconds;
            if (left <= 0)
                return;
            Thread.Sleep((int)Math.Min(left, WaitSliceMs));
        }
    }

    public bool KeyDown(int scancode) { Pump(); return false; }
    public int KeyHit(int scancode) { Pump(); return 0; }
    public int GetKey() { Pump(); return 0; }
    public int WaitKey() => WaitForever();
    public void FlushKeys() => Pump();
    public bool MouseDown(int button) { Pump(); return false; }
    public int MouseHit(int button) { Pump(); return 0; }
    public int GetMouse() { Pump(); return 0; }
    public int WaitMouse() => WaitForever();
    public void FlushMouse() => Pump();
    public int MouseX { get { Pump(); return 0; } }
    public int MouseY { get { Pump(); return 0; } }
    public int MouseZ { get { Pump(); return 0; } }
    public int MouseXSpeed() { Pump(); return 0; }
    public int MouseYSpeed() { Pump(); return 0; }
    public int MouseZSpeed() { Pump(); return 0; }
    public void MoveMouse(int x, int y) => Pump();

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
    static double sleepGranularity;   // seconds the longest recent Thread.Sleep(1) took

    readonly Stopwatch watch = Stopwatch.StartNew();
    readonly double period = 1.0 / Math.Max(1, hertz);

    /// <summary>The seconds of the next tick strictly after <paramref name="now"/>.</summary>
    internal double NextTick(double now) => (Math.Floor(now / period) + 1) * period;

    /// <summary>Waits until the next tick: sleeps while more than the longest recent sleep remains, then yields and spins
    /// (Thread.Sleep(1) can last a whole 15.6 ms timer tick).</summary>
    internal void WaitForNextTick()
    {
        var due = NextTick(watch.Elapsed.TotalSeconds);
        sleepGranularity *= 0.999;
        while (true)
        {
            var now = watch.Elapsed.TotalSeconds;
            var remaining = due - now;
            if (remaining <= 0)
                return;
            if (remaining > sleepGranularity + 0.0005)
            {
                Thread.Sleep(1);
                var took = watch.Elapsed.TotalSeconds - now;
                sleepGranularity = Math.Max(Math.Min(took, 0.020), sleepGranularity * 0.99);
            }
            else if (remaining > 0.0002)
                Thread.Yield();
            else
                Thread.SpinWait(64);
        }
    }
}
