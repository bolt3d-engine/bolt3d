using System.Diagnostics;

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
/// most once a millisecond and answer from the input model in between. Print, Write and Input draw on the display
/// at the text cursor (scrolling it when full) and copy their text to <see cref="Transcript"/>. The host's own messages
/// are printed the same way, into the display, in the default font: "Program has ended" at the text cursor, and the
/// AppTitle close prompt's question and "Y / N", for which a copy of the display is kept and put back when the answer
/// is no (Blitz3D shows a message box instead).
///
/// Parts: <see cref="HostInputFeed"/> routes the window's input, <see cref="ClosePrompt"/> is the AppTitle close
/// prompt, WindowHost.Input.cs is Input's line editor on screen, WindowHost.TestHooks.cs holds the test hooks.</summary>
public sealed partial class WindowHost : IBlitzHost, IDisplayHost, IDisposable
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
    readonly FullscreenChoice fullscreenChoice;
    readonly HostInputFeed feed;
    (int Width, int Height) windowSize = (DefaultWidth, DefaultHeight);   // logical pixels, when not fullscreen
    bool switchScreen;           // Alt+Enter was pressed: the next pump point switches
    HostActivity activity = HostActivity.Running;
    bool waitStarting;           // the next pump point is the first of a wait (for the test script)
    long lastWindowPump = long.MinValue / 2;
    bool eventsPumpedByPresent;  // a present (which ends a frame, and so pumps) happened since the last pump point
    bool closed, failed, disposed;
    BlitzRuntimeException? error;   // the Blitz error the run failed with (RunFinishing)
    volatile bool closeInjected;
    volatile bool forceClose;    // the injected close skips the close prompt (InjectForcedClose)
    string? shownTitle;
    bool? shownPointer;
    TweakOverlay? overlay;       // the tweaks overlay of this run, made at its first F1

    public WindowHost(BlitzRunOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        refreshRate = options.RefreshRate;
        pace = new PaceClock(refreshRate > 0 ? refreshRate : 60);
        WaitAtEnd = options.Debug;
        control = options.Control;
        fullscreenChoice = control.Headless ? FullscreenChoice.Never : options.Fullscreen;
        feed = new HostInputFeed(FitIn) { OverlayKey = OverlayKey };
        if (fullscreenChoice != FullscreenChoice.Never)
            feed.AltEnter = () => switchScreen = true;
    }

    /// <summary>Receives a copy of the text of Print, Write and Input.</summary>
    public TextWriter? Transcript { get; set; }

    /// <summary>When a program runs to its end without End, show "Program has ended" and wait for a key or the window to
    /// close before closing it. Defaults to the options' Debug.</summary>
    public bool WaitAtEnd { get; set; }

    /// <summary>When set, a run that fails with a Blitz error shows the lines this gives for the error on the display,
    /// cleared, and waits for a key or the window to close before closing it (an exported game's "The game stopped").
    /// Null (the default, <c>bolt run</c> and the IDE): the window closes at once and the caller reports the error.</summary>
    internal Func<BlitzRuntimeException, IReadOnlyList<string>>? ErrorScreen { get; set; }

    // ----- run lifetime (called by BlitzProgram.Run) -----

    /// <summary>The start of a run: opens the default 400x300 display, with fresh keyboard and mouse state.</summary>
    internal void RunStarting(BlitzRuntime run)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        runtime = run;
        closed = failed = closeInjected = forceClose = switchScreen = guiPointerDown = false;
        error = null;
        EndedByEnd = null;
        feed.StartRun(run);
        activity = HostActivity.Running;
        shownTitle = null;
        shownPointer = null;
        overlay = null;
        run.Graphics.CpuShortcuts = !GpuDrawingOnly;
        run.Graphics.Open(DefaultWidth, DefaultHeight, FullscreenChoices.WindowMode);
        StartRunControl();
        Pump();
    }

    /// <summary>Called by Run before <see cref="ProgramEnded"/>: whether the run failed with an error, and which Blitz error.</summary>
    internal void RunFinishing(bool runFailed, BlitzRuntimeException? runError)
    {
        failed = runFailed;
        error = runFailed ? runError : null;
    }

    public void ProgramEnded(bool byEnd)
    {
        EndedByEnd = byEnd;
        try
        {
            if (CaptureDisplayAtEnd && runtime is not null && !failed)
                DisplayAtEnd = ReadDisplayForTests();
            if (!byEnd && !failed && WaitAtEnd && !control.FrameLimitReached && window is { IsOpen: true } && !closed && !closeInjected && runtime is not null)
                ShowEndAndWait(runtime.Graphics);
            if (failed && error is not null && ErrorScreen is { } screen && window is { IsOpen: true } && !closed && !closeInjected && runtime is not null)
                ShowErrorAndWait(runtime.Graphics, screen(error));
        }
        finally
        {
            Transcript?.Flush();
            CloseWindow();
            runtime = null;
            feed.EndRun();
        }
    }

    /// <summary>"Program has ended" printed at the text cursor (a new line first if the cursor is not at the start of
    /// one) in the default font, white, presented, then a wait for a key (any key of the window, or one the test script
    /// injects) or the window to close. Keys pressed before the message do not end the wait.</summary>
    void ShowEndAndWait(BlitzGraphics graphics)
    {
        if (graphics.CursorX != 0)
            graphics.Print("", newLine: true, graphics.DefaultFont);
        graphics.Print("Program has ended", newLine: true, graphics.DefaultFont, 0xFFFFFF);
        graphics.Present(force: true);
        WaitForKeyAtEnd(HostActivity.Ended);
    }

    /// <summary>The error screen (<see cref="ErrorScreen"/>): the display cleared to black, the first line in red and the
    /// others in white, in the default font, each wrapped to the display's width, presented; then a wait for a key or the
    /// window to close, as at "Program has ended". The program has failed already, so a failure here only ends the wait.</summary>
    void ShowErrorAndWait(BlitzGraphics graphics, IReadOnlyList<string> lines)
    {
        try
        {
            var font = graphics.DefaultFont;
            var display = graphics.Display;
            const int margin = 8;
            graphics.FillDisplay(0, 0, display.Width, display.Height, 0x000000);
            var y = margin;
            for (var i = 0; i < lines.Count; i++)
                foreach (var part in TextConsole.Wrap(lines[i], display.Width - 2 * margin, font.StringWidth))
                {
                    graphics.DrawText(display, margin, y, part, graphics.WholeDisplay, i == 0 ? ErrorTitleColor : 0xFFFFFF, font);
                    y += font.Height;
                }
            graphics.Present(force: true);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return;
        }
        WaitForKeyAtEnd(HostActivity.Stopped);
    }

    /// <summary>The colour of the error screen's first line.</summary>
    internal const int ErrorTitleColor = 0xFF5050;

    /// <summary>Waits, after the program, for a key pressed from now on (any key of the window, or one the test script
    /// injects) or the window to close.</summary>
    void WaitForKeyAtEnd(HostActivity waiting)
    {
        CloseOverlay();
        input.FlushKeys();
        activity = waiting;
        waitStarting = true;
        var keys = Enum.GetValues<Key>();
        while (window is { IsOpen: true } && !closeInjected)
        {
            PlayScript();
            if (input.HasKey)
                break;
            Timing.Wait(TimeSpan.FromMilliseconds(WaitSliceMs));
            window.PumpEvents();
            if (keys.Any(window.Keyboard.WasPressed))
                break;
        }
    }

    // ----- the window and its frame -----

    Window Window => window ?? throw new InvalidOperationException("The WindowHost has no window: it is used only while a program runs on it.");

    /// <summary>Opens the window, or resizes the open one, to a client area of <paramref name="width"/> x
    /// <paramref name="height"/> logical pixels, centred and not resizable; or covers the screen, when
    /// <paramref name="mode"/> (the mode of Graphics) and the run's options say so and a monitor is awake.</summary>
    internal void OpenWindow(int width, int height, int mode)
    {
        EndFrame();
        if (window is null)
        {
            window = new Window(width, height, runtime?.State<AppState>().Title ?? " ", vsync: refreshRate <= 0, visible: false);
            shownTitle = window.Title;
            feed.Attach(window);
        }
        windowSize = (width, height);
        switchScreen = false;   // an Alt+Enter just before: the program's own choice is the later one
        var covers = fullscreenChoice.Wants(mode);
        if (!InFullscreen)
            SizeWindow(window);
        if (covers != InFullscreen)
            SetFullscreen(window, covers);
    }

    /// <summary>Gives the window, when it is not fullscreen, the size of the display, centred, and shows it.</summary>
    void SizeWindow(Window w)
    {
        var (width, height) = windowSize;
        var scale = w.ContentScale;
        w.SetClientSize(Math.Max(1, (int)MathF.Round(width * scale)), Math.Max(1, (int)MathF.Round(height * scale)));
        w.Center();
        if (!w.IsVisible && !Headless)
            w.IsVisible = true;   // created hidden: shown only at its final size and place
        // Wayland tells a window how the desktop is scaled only once it is shown: size it for the scale it has now.
        if (w.ContentScale is var shown && shown != scale)
            w.SetClientSize(Math.Max(1, (int)MathF.Round(width * shown)), Math.Max(1, (int)MathF.Round(height * shown)));
    }

    // ----- fullscreen: the window covers the screen at the desktop's resolution, the display enlarged in its middle -----

    /// <summary>Whether the program covers the screen now.</summary>
    internal bool InFullscreen => ScreenForTests is null ? window is { Fullscreen: true } : standInFullscreen;

    /// <summary>Covers the screen (nothing happens while no monitor is awake), or goes back to a window. No frame may be open.</summary>
    void SetFullscreen(Window w, bool on)
    {
        if (ScreenForTests is var (width, height))
        {
            standInFullscreen = on;
            if (on) w.SetClientSize(width, height);
        }
        else
            w.Fullscreen = on;
        if (!on)
            SizeWindow(w);
    }

    /// <summary>Switches between the window and the screen while a program runs, and shows the display again.</summary>
    void SwitchScreen(bool on)
    {
        EndFrame();
        SetFullscreen(Window, on);
        runtime?.Graphics.Present(force: true);
    }

    /// <summary>Before the debugger takes over: a program that covers the screen goes back to its window, so that the
    /// debugger can be seen, and stays there when it goes on.</summary>
    internal void Pausing()
    {
        CloseOverlay();
        if (InFullscreen)
            SwitchScreen(false);
    }

    /// <summary>Where the display is in the window: all of it, or on the screen as large as it fits.</summary>
    DisplayFit FitIn(Window w)
    {
        var (width, height) = SurfaceSize();
        return InFullscreen ? DisplayFit.Letterboxed(w.VisibleArea, width, height) : DisplayFit.Stretched(w.VisibleArea, width, height);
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

    /// <summary>Draws the display surface to the window (nearest filtering; stretched when the desktop is scaled, with
    /// black around it when fullscreen on a screen of another shape), shows it, and ends the frame.</summary>
    internal void PresentDisplay(RenderTarget display) =>
        PresentDisplay(display, overlay is { IsOpen: true } ? DrawOverlay : null);

    void PresentDisplay(RenderTarget display, Action<Frame>? overlay)
    {
        var f = FrameFor(null);
        f.Blend = BlendMode.None;
        f.Clear(Bolt.Color.Black);
        f.DrawTexture(display.Texture, new Rect(0, 0, display.Width, display.Height), FitIn(Window).Area);
        if (overlay is not null)
        {
            f.Blend = BlendMode.Alpha;
            overlay(f);
        }
        if (CountDrawCalls)
        {
            f.Flush();
            DrawCallsInLastPresent = f.DrawCalls;
            MostDrawCallsInAPresent = Math.Max(MostDrawCallsInAPresent, f.DrawCalls);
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
        standInFullscreen = false;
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
        if (switchScreen)
        {
            switchScreen = false;
            SwitchScreen(!InFullscreen);
        }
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

    /// <summary>After the window processed its events (see <see cref="HostInputFeed.AfterWindowEvents"/>).</summary>
    void AfterWindowEvents()
    {
        eventsPumpedByPresent = false;
        lastWindowPump = clock.ElapsedTicks;
        feed.AfterWindowEvents(window);
    }

    /// <summary>The running program's keyboard and mouse (kept under this name so the IBlitzHost members read as before).</summary>
    BlitzInput input => feed.Input;

    (int Width, int Height) SurfaceSize() =>
        runtime?.Graphics.Display is { } display ? (display.Width, display.Height) : (DefaultWidth, DefaultHeight);

    /// <summary>Waits for the next tick of the pace clock (Flip, VWait).</summary>
    internal void WaitForTick()
    {
        if (FixedTime) VirtualTick();
        else pace.WaitForNextTick();
    }

    /// <summary>With RefreshRate 0 the window waits for the monitor when it presents, so Flip need not wait on the clock.</summary>
    internal bool FlipFollowsMonitor => refreshRate <= 0 && !FixedTime;

    /// <summary>Ends the program (throws <see cref="BlitzEndException"/>) when the window was closed or a close was
    /// injected; with an AppTitle close prompt, asks first, and "no" keeps the window open. A forced close
    /// (<see cref="InjectForcedClose"/>) does not ask.</summary>
    void CheckClose()
    {
        if (!closed && (window is null || closeInjected || !window.IsOpen))
        {
            closeInjected = false;
            var prompt = runtime?.State<AppState>().ClosePrompt ?? "";
            if (window is not null && prompt.Length > 0 && !forceClose && !AskToQuit(prompt))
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

    /// <summary>The close prompt: the question and "Y / N" printed on the display at the text cursor (a copy of the display
    /// is put back afterwards) until Y or Enter (quit) or N or Esc (keep running). Key presses meanwhile do not reach the program, but releases do: a key held when the prompt opens
    /// and let go during it (to answer, say) reads as up afterwards, with no new hit; one still held reads as down. Mouse
    /// moves reach the program; mouse presses and the wheel do not. Closing the window again, or an injected close,
    /// counts as yes, and nothing more is presented on the closed window.</summary>
    bool AskToQuit(string prompt)
    {
        CloseOverlay();
        var w = Window;
        var graphics = runtime!.Graphics;
        var saved = activity;
        var question = new ClosePrompt(prompt);
        feed.PromptInput = question.Keys;
        activity = HostActivity.ClosePrompt;
        var savedStarting = waitStarting;
        waitStarting = true;
        PromptsShown++;
        var keepRunning = false;
        RenderTarget? snapshot = null;
        try
        {
            w.CancelClose();
            snapshot = graphics.CopyDisplay();
            question.Draw(graphics);
            graphics.Display.SyncGpu();
            while (true)
            {
                if (closeInjected || !w.IsOpen)
                    return true;
                PresentDisplay(graphics.Display.Target, null);
                if (CapturePresents)
                    PromptCapture = LastPresented;
                AfterWindowEvents();
                PlayScript();
                if (closeInjected || !w.IsOpen)
                    return true;
                switch (question.Answer())
                {
                    case true: return true;
                    case false: keepRunning = true; return false;
                }
                Timing.Wait(TimeSpan.FromMilliseconds(WaitSliceMs));
            }
        }
        finally
        {
            feed.PromptInput = null;
            activity = saved;
            waitStarting = savedStarting;
            closeInjected = false;
            if (snapshot is not null)
            {
                if (keepRunning)
                    graphics.RestoreDisplay(snapshot);
                graphics.FreeCopy(snapshot);
            }
            if (keepRunning)
                graphics.Present(force: true);   // the display again, without the prompt
        }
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
        var pointer = app.PointerVisible || overlay is { IsOpen: true };   // the overlay needs the pointer
        if (pointer != shownPointer)
        {
            w.CursorVisible = pointer;
            shownPointer = pointer;
        }
    }

    // ----- IDisplayHost -----

    void IDisplayHost.FlipStarting() => feed.GuiFlipped();

    void IDisplayHost.RunStarting(BlitzRuntime run) => RunStarting(run);
    void IDisplayHost.RunFinishing(bool runFailed, BlitzRuntimeException? runError) => RunFinishing(runFailed, runError);
    void IDisplayHost.OpenWindow(int width, int height, int mode) => OpenWindow(width, height, mode);
    void IDisplayHost.Pausing() => Pausing();
    Frame IDisplayHost.FrameFor(RenderTarget? target) => FrameFor(target);
    void IDisplayHost.EndFrame() => EndFrame();
    void IDisplayHost.PrepareToFree() => PrepareToFree();
    void IDisplayHost.FlushFrame() => frame?.Flush();
    void IDisplayHost.PresentDisplay(RenderTarget display) => PresentDisplay(display);
    void IDisplayHost.Pump() => Pump();
    void IDisplayHost.WaitForTick() => WaitForTick();
    void IDisplayHost.Flipped() => Flipped();
    bool IDisplayHost.FlipFollowsMonitor => FlipFollowsMonitor;

    // ----- IBlitzHost -----

    /// <summary>Write: the text at the cursor on the display (bbWrite), and to <see cref="Transcript"/>.</summary>
    public void Write(string text)
    {
        Transcript?.Write(text);
        runtime?.Graphics.Print(text, newLine: false);
        Pump();
    }

    /// <summary>Print: the text at the cursor on the display, then a new line (bbPrint), and to <see cref="Transcript"/>.</summary>
    public void WriteLine(string text)
    {
        Transcript?.Write(text + "\n");
        runtime?.Graphics.Print(text, newLine: true);
        Pump();
    }

    public void DebugLog(string text) => Console.Error.WriteLine(text);

    public int MilliSecs => FixedTime ? VirtualMilliSecs() : (int)clock.ElapsedMilliseconds;

    public void Delay(int milliseconds)
    {
        if (FixedTime)
        {
            VirtualDelay(milliseconds);
            return;
        }
        var due = clock.ElapsedMilliseconds + Math.Max(0, milliseconds);
        Wait(HostActivity.Delay, () => clock.ElapsedMilliseconds >= due, () => due - clock.ElapsedMilliseconds);
    }

    /// <summary>Pumps, checks <paramref name="done"/>, sleeps a slice (at most <see cref="WaitSliceMs"/>, or what
    /// <paramref name="left"/> says remains), until done.</summary>
    void Wait(HostActivity doing, Func<bool> done, Func<long>? left = null)
    {
        if (doing != HostActivity.Delay)
            CloseOverlay();   // the program waits for the player: its keys must reach it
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
                if (DeliverWhileWaiting(doing))
                    continue;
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

    /// <summary>The GUI's input for this frame, read from the window without consuming anything (the program's keys,
    /// characters and clicks stay where they were), with the pointer where MouseX and MouseY put it, in program pixels.
    /// What is held (keys, the left button) is read now, injected keys (<see cref="InjectKey"/>) included; what happens
    /// once (presses, releases, typed characters, the wheel, gamepad presses) is everything since the last call, gathered
    /// across the window's pumps (<see cref="HostInputFeed.TakeGuiStep"/>): the window starts a new input step at each
    /// pump, and a frame has many. Injected keys, characters and wheel notches count as the window's. While the real
    /// mouse is ignored (<see cref="IgnoreRealMouse"/>), the left button is the injected one and the wheel turns only by
    /// injected notches. <see cref="GuiInputForTests"/>, when set, has the last word.</summary>
    public Bolt.Ui.GuiInput ReadGuiInput()
    {
        PumpForInput();
        var step = feed.TakeGuiStep();
        var fromWindow = Bolt.Ui.GuiInput.From(Window);
        if (overlay is { IsOpen: true })   // the overlay has the keys and the mouse: the program's GUI sees nothing
            return new Bolt.Ui.GuiInput { Pointer = new System.Numerics.Vector2(-1, -1), Time = fromWindow.Time };
        var held = fromWindow.KeysDown;
        if (feed.InjectedKeysDown.Count > 0)
            held = (held ?? new HashSet<Key>()).Union(feed.InjectedKeysDown).ToHashSet();
        var read = fromWindow with
        {
            KeysDown = held,
            Pointer = new System.Numerics.Vector2(input.MouseX, input.MouseY),
            PointerPressed = step.PointerPressed,
            PointerReleased = step.PointerReleased,
            Wheel = step.Wheel,
            Typed = step.Typed,
            KeysPressed = step.KeysPressed,
            PadPressed = step.PadPressed,
        };
        if (feed.RealMouseIgnored)
        {
            var down = input.IsButtonDown(1);
            read = read with
            {
                PointerDown = down,
                PointerPressed = down && !guiPointerDown,
                PointerReleased = !down && guiPointerDown,
            };
            guiPointerDown = down;
        }
        return GuiInputForTests is { } script ? script(read) : read;
    }

    bool guiPointerDown;   // the injected left button at the last ReadGuiInput, while the real mouse is ignored

    /// <summary>MoveMouse: the position the program reads, and the pointer moved there on screen.</summary>
    public void MoveMouse(int x, int y)
    {
        Pump();
        input.MoveMouse(x, y);
        var w = Window;
        if (w.Width <= 0 || w.Height <= 0 || feed.RealMouseIgnored || TweakOverlayOpen)
            return;   // while the overlay is open the pointer is its own: CloseOverlay puts it back
        w.SetMousePosition(FitIn(w).ToWindow(x, y));
        feed.PointerWarped(w);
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
