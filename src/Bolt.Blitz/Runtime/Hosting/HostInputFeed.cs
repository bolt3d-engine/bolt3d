using System.Numerics;
using System.Text;
using Bolt.Ui;

namespace Bolt.Blitz;

/// <summary>The window host's input routing: the window's key, character, mouse button and wheel events and its mouse
/// position go to the run's Blitz input model (<see cref="Input"/>), or, for presses while the close prompt is up, to the
/// prompt's (<see cref="PromptInput"/>). Releases always reach the program so its down state stays right; mouse moves do
/// too. Nothing reaches a program between runs.</summary>
internal sealed class HostInputFeed
{
    const int EnterKey = 28, KeypadEnterKey = 156, LeftAltKey = 56, RightAltKey = 184;

    readonly Func<Window, DisplayFit> fit;
    BlitzRuntime? runtime;
    BlitzInput input = new();
    BlitzInput? promptInput;     // while the close prompt is up, key presses go here instead of to the program
    Vector2? lastMouse;          // the engine's mouse position last fed to the input model

    // The GUI's step (GuiInput): the edges of the window's input gathered across window pumps until the GUI takes them.
    // The window starts a new step at every pump, so most of a frame's edges would be gone by the time GuiBegin reads.
    static readonly GamepadButton[] padButtons = Enum.GetValues<GamepadButton>().Where(b => b != GamepadButton.Unknown).ToArray();
    readonly HashSet<Key> guiKeysPressed = [];
    readonly HashSet<GamepadButton> guiPadPressed = [];
    // A frame without GuiBegin drops what was gathered at its Flip (GuiFlipped), so a GUI shown again (a pause menu) gets
    // no stale clicks, keys or typing. The typed text is capped so that it cannot grow without bound.
    const int GuiTypedMax = 256;
    readonly StringBuilder guiTyped = new();
    float guiWheel;
    bool guiPointerPressed, guiPointerReleased;
    bool guiTakenSinceFlip;
    // While the tweaks overlay is open, presses go to its own step instead of the program and the program's GUI.
    readonly HashSet<Key> overlayKeysPressed = [];
    readonly HashSet<GamepadButton> overlayPadPressed = [];
    float overlayWheel;
    bool overlayOpen, overlayPointerPressed, overlayPointerReleased;
    // Whether each Alt key is down, whoever its presses went to: Alt+Enter works while the overlay has the keys.
    bool leftAltDown, rightAltDown;
    // The injected keys that are down (InjectKey), for the GUI's held keys: the window's keyboard does not know them.
    readonly HashSet<Key> injectedDown = [];

    /// <param name="fit">Where the display is drawn in the window now.</param>
    public HostInputFeed(Func<Window, DisplayFit> fit) => this.fit = fit;

    /// <summary>The running program's keyboard and mouse.</summary>
    public BlitzInput Input => input;

    /// <summary>Called for Alt+Enter, whose Enter the program then does not see; null: an ordinary key.</summary>
    public Action? AltEnter { get; set; }

    /// <summary>Where key presses go while the close prompt is up; null otherwise.</summary>
    public BlitzInput? PromptInput
    {
        get => promptInput;
        set => promptInput = value;
    }

    /// <summary>Asked for each key press, real or injected, before it goes anywhere: true when the tweaks overlay took
    /// it (F1, or Escape while it is open), and so it reaches neither the program nor a GUI.</summary>
    public Func<int, bool>? OverlayKey { get; set; }

    /// <summary>While true (the tweaks overlay is open), key, button and wheel presses and typed characters go to the
    /// overlay's step (<see cref="TakeOverlayStep"/>), not to the program or its GUI; releases still reach the program.
    /// Opening or closing starts the overlay's step afresh.</summary>
    public bool OverlayOpen
    {
        get => overlayOpen;
        set
        {
            overlayOpen = value;
            overlayKeysPressed.Clear();
            overlayPadPressed.Clear();
            overlayWheel = 0;
            overlayPointerPressed = overlayPointerReleased = false;
            OverlayPointerDown = false;
        }
    }

    /// <summary>The overlay's pointer in window pixels while it is open: where the real pointer or an injected move put
    /// it. The program's mouse position does not move meanwhile.</summary>
    public Vector2 OverlayPointer { get; set; }

    /// <summary>Whether the left button went down while the overlay was open and is still down.</summary>
    public bool OverlayPointerDown { get; private set; }

    /// <summary>When set, the real mouse does not reach the program: not its position, its buttons or its wheel. Only
    /// injected mouse input does (for tests, whose results must not depend on a hand on the mouse).</summary>
    public bool RealMouseIgnored { get; set; }

    /// <summary>The scancode of the program's most recent key press (Input repeats it while it is held), 0 for none.</summary>
    public int LastPressed { get; private set; }

    /// <summary>A run starts: fresh keyboard and mouse state, and events reach it.</summary>
    public void StartRun(BlitzRuntime run)
    {
        runtime = run;
        LastPressed = 0;
        input = new BlitzInput();
        promptInput = null;
        injectedDown.Clear();
        leftAltDown = rightAltDown = false;
        OverlayOpen = false;
        ClearGuiStep();
        guiTakenSinceFlip = false;
    }

    /// <summary>The run ended: events no longer reach anything.</summary>
    public void EndRun() => runtime = null;

    /// <summary>Listens to a new window's input events.</summary>
    public void Attach(Window window)
    {
        window.Keyboard.KeyPressed += key =>
        {
            var scancode = BlitzInput.ScancodeOf(key);
            if (runtime is not null && OverlayKey?.Invoke(scancode) == true) return;
            if (ForGui) guiKeysPressed.Add(key);
            else if (ForOverlay && !IsAltEnter(scancode)) overlayKeysPressed.Add(key);
            OnKey(scancode, true);
        };
        window.Keyboard.KeyReleased += key => OnKey(BlitzInput.ScancodeOf(key), false);
        window.Keyboard.CharTyped += OnChar;
        window.Mouse.ButtonPressed += button =>
        {
            if (RealMouseIgnored) return;
            if (button == MouseButton.Left && ForGui) guiPointerPressed = true;
            OnButton(BlitzButton(button), true);
        };
        window.Mouse.ButtonReleased += button =>
        {
            if (RealMouseIgnored) return;
            if (button == MouseButton.Left && runtime is not null) guiPointerReleased = true;
            OnButton(BlitzButton(button), false);
        };
        window.Mouse.Scrolled += notches =>
        {
            if (RealMouseIgnored) return;
            if (ForGui) guiWheel += notches;
            else if (ForOverlay) overlayWheel += notches;
            OnWheel(notches);
        };
        lastMouse = null;
    }

    /// <summary>After the window processed its events: printable keys that typed no character take the US layout, and
    /// the mouse position is read.</summary>
    public void AfterWindowEvents(Window? window)
    {
        input.EndOfEvents();
        promptInput?.EndOfEvents();
        if (window is { Gamepads: [{ IsConnected: true } pad, ..] } && (ForGui || ForOverlay))
            foreach (var button in padButtons)
                if (pad.WasPressed(button))
                    (ForGui ? guiPadPressed : overlayPadPressed).Add(button);
        if (window is not { } w || RealMouseIgnored)
            return;
        var position = w.Mouse.Position;
        if (lastMouse is null && (position.X < 0 || position.Y < 0 || position.X >= w.Width || position.Y >= w.Height))
            return;   // the pointer was never over the window: Blitz has seen no move yet
        if (lastMouse == position)
            return;
        lastMouse = position;
        if (overlayOpen)
        {
            OverlayPointer = position;   // the overlay's pointer: the program's mouse stays where it was
            return;
        }
        if (w.Width > 0 && w.Height > 0)   // the position is state: kept during the prompt too
        {
            var place = fit(w);
            var (x, y) = place.ToDisplay(position);
            input.MoveTo(x, y, place.DisplayWidth, place.DisplayHeight);
        }
    }

    /// <summary>The pointer was moved by the program (MoveMouse): its new place is not a move of the user's.</summary>
    public void PointerWarped(Window window) => lastMouse = window.Mouse.Position;

    // ----- events from the window (and the test hooks) -----

    /// <summary>A key went down or up. Presses go to the close prompt while it is up; releases always reach the program
    /// so its down state stays right. Nothing reaches a program between runs.</summary>
    public void OnKey(int scancode, bool down, int ascii = -1)
    {
        if (runtime is null || scancode == 0)
            return;
        if (scancode == LeftAltKey) leftAltDown = down;
        if (scancode == RightAltKey) rightAltDown = down;
        if (!down)
        {
            input.KeyUp(scancode);
            promptInput?.KeyUp(scancode);
        }
        else if (IsAltEnter(scancode))
            AltEnter!();
        else if (promptInput is not null)
            promptInput.KeyDown(scancode, ascii);
        else if (!overlayOpen)
        {
            input.KeyDown(scancode, ascii);
            LastPressed = scancode;
        }
    }

    /// <summary>An injected key (the test hooks, <c>bolt run --input</c>): what <see cref="OnKey"/> does for the program,
    /// and what the window keyboard's events do for the GUI: a press joins the GUI's step, a non-zero
    /// <paramref name="ascii"/> is typed, and the key counts as held (<see cref="InjectedKeysDown"/>) until it goes up.
    /// A printable key pressed with no <paramref name="ascii"/> (a <c>key</c> line of <c>--input</c>) types its US layout
    /// character, with Shift as held, as the program's GetKey reads it; not with Ctrl or Alt held.</summary>
    public void OnInjectedKey(int scancode, bool down, int ascii = -1)
    {
        if (down && runtime is not null && OverlayKey?.Invoke(scancode) == true)
            return;
        var key = BlitzInput.KeyOf(scancode);
        if (key != Key.Unknown)
        {
            if (!down)
                injectedDown.Remove(key);
            else if (runtime is not null)
            {
                injectedDown.Add(key);
                if (ForGui) guiKeysPressed.Add(key);
                else if (ForOverlay && !IsAltEnter(scancode)) overlayKeysPressed.Add(key);
            }
        }
        int typed = ascii > 0 || !down || !BlitzInput.IsPrintable(scancode) || input.IsKeyDown(29) || input.IsKeyDown(157)
            || input.IsKeyDown(56) || input.IsKeyDown(184)
            ? ascii
            : BlitzInput.UsAscii(scancode, input.IsKeyDown(42) || input.IsKeyDown(54), ctrl: false);
        if (down && typed > 0 && ForGui && guiTyped.Length < GuiTypedMax)
            guiTyped.Append((char)typed);
        OnKey(scancode, down, ascii);
    }

    /// <summary>The injected keys that are down, which the GUI counts as held with the window's own.</summary>
    public IReadOnlySet<Key> InjectedKeysDown => injectedDown;

    void OnChar(char c)
    {
        if (ForGui && guiTyped.Length < GuiTypedMax)
            guiTyped.Append(c);
        if (runtime is not null && promptInput is not null)
            promptInput.Typed(c);
        else if (runtime is not null && !overlayOpen)
            input.Typed(c);
    }

    /// <summary>Whether a press reaches the GUI's step: while a program runs and the close prompt is not up (releases
    /// always count, as for the program).</summary>
    bool ForGui => runtime is not null && promptInput is null && !overlayOpen;

    /// <summary>Whether a press of this key is Alt+Enter, which switches the screen (and reaches nothing else).</summary>
    bool IsAltEnter(int scancode) =>
        scancode is EnterKey or KeypadEnterKey && AltEnter is not null && promptInput is null && (leftAltDown || rightAltDown);

    /// <summary>Whether a press reaches the tweaks overlay's step: while it is open and the close prompt is not up.</summary>
    bool ForOverlay => runtime is not null && promptInput is null && overlayOpen;

    /// <summary>Hands over the overlay's step: the presses, wheel and left button edges since the last call (the real
    /// mouse's only while it is not ignored), and starts a new one.</summary>
    public (IReadOnlySet<Key> KeysPressed, IReadOnlySet<GamepadButton> PadPressed, float Wheel, bool PointerPressed,
        bool PointerReleased) TakeOverlayStep()
    {
        var step = (new HashSet<Key>(overlayKeysPressed), new HashSet<GamepadButton>(overlayPadPressed), overlayWheel,
            overlayPointerPressed, overlayPointerReleased);
        overlayKeysPressed.Clear();
        overlayPadPressed.Clear();
        overlayWheel = 0;
        overlayPointerPressed = overlayPointerReleased = false;
        return step;
    }

    /// <summary>Hands over the GUI's step: the window's key and gamepad presses, typed characters, wheel and left button
    /// edges since the last call (the real mouse's only while it is not ignored), and starts a new one.</summary>
    public (IReadOnlySet<Key> KeysPressed, IReadOnlySet<GamepadButton> PadPressed, string Typed, float Wheel,
        bool PointerPressed, bool PointerReleased) TakeGuiStep()
    {
        var step = (new HashSet<Key>(guiKeysPressed), new HashSet<GamepadButton>(guiPadPressed), guiTyped.ToString(),
            guiWheel, guiPointerPressed, guiPointerReleased);
        ClearGuiStep();
        guiTakenSinceFlip = true;
        return step;
    }

    // Drops what the GUI's step gathered, without handing it over.
    void ClearGuiStep()
    {
        guiKeysPressed.Clear();
        guiPadPressed.Clear();
        guiTyped.Clear();
        guiWheel = 0;
        guiPointerPressed = guiPointerReleased = false;
    }

    /// <summary>At the start of Flip: when the GUI took no step since the last Flip (a frame without GuiBegin), what was
    /// gathered is dropped; input arriving from here on goes to the next GuiBegin.</summary>
    public void GuiFlipped()
    {
        if (!guiTakenSinceFlip)
            ClearGuiStep();
        guiTakenSinceFlip = false;
    }

    public void OnButton(int button, bool down)
    {
        if (runtime is null || button == 0)
            return;
        if (!down)
        {
            input.ButtonUp(button);
            if (button == 1 && OverlayPointerDown)
            {
                OverlayPointerDown = false;
                overlayPointerReleased = true;
            }
        }
        else if (ForOverlay)
        {
            if (button == 1)
            {
                OverlayPointerDown = true;
                overlayPointerPressed = true;
            }
        }
        else if (promptInput is null)
            input.ButtonDown(button);
    }

    void OnWheel(float notches)
    {
        if (runtime is not null && promptInput is null && !overlayOpen)
            input.Wheel((int)MathF.Round(notches * 120));
    }

    static int BlitzButton(MouseButton button) => button switch
    {
        MouseButton.Left => 1,
        MouseButton.Right => 2,
        MouseButton.Middle => 3,
        _ => 0,
    };

    // ----- for the test hooks -----

    /// <summary>The mouse moves to (x, y) pixels of the display surface. Where the real pointer rests is then ignored until it moves.</summary>
    public void InjectMouseMove(int x, int y, Window? window)
    {
        if (runtime is null || window is null)
            return;
        var place = fit(window);
        if (overlayOpen)
            OverlayPointer = place.ToWindow(x, y);   // the program's mouse stays where it was
        else
            input.MoveTo(x, y, place.DisplayWidth, place.DisplayHeight);
        lastMouse = window.Mouse.Position;   // the real pointer counts again only once it moves
    }

    /// <summary>The wheel turns by whole notches (positive away from the user), for the program and the GUI.</summary>
    public void InjectWheel(int notches)
    {
        if (ForOverlay)
            overlayWheel += notches;
        if (!ForGui)
            return;
        input.Wheel(notches * 120);
        guiWheel += notches;
    }
}
