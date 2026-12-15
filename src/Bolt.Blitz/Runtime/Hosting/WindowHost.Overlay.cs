using Bolt.Ui;

namespace Bolt.Blitz;

/// <summary>The tweaks overlay (<see cref="TweakOverlay"/>): F1 opens and closes it in debug runs that have used a
/// tweak or Watch, Escape closes it. While it is open, the program's presses go to it (<see cref="HostInputFeed.OverlayOpen"/>)
/// and it is drawn over the window at each present, never into the display.</summary>
public sealed partial class WindowHost
{
    const int F1Key = 59, EscapeKey = 1;

    /// <summary>Whether the tweaks overlay is open.</summary>
    internal bool TweakOverlayOpen => overlay is { IsOpen: true };

    /// <summary>The overlay's pointer in display pixels.</summary>
    internal (int X, int Y) OverlayPointerInDisplay => FitIn(Window).ToDisplay(feed.OverlayPointer);

    /// <summary>A key press, before it goes anywhere: true when the overlay took it.</summary>
    bool OverlayKey(int scancode)
    {
        if (runtime is null || feed.PromptInput is not null)
            return false;
        if (scancode == EscapeKey && TweakOverlayOpen)
        {
            CloseOverlay();
            return true;
        }
        if (scancode != F1Key || !runtime.Options.Debug || !TweakCommands.InUse(runtime))
            return false;
        if (TweakOverlayOpen)
            CloseOverlay();
        else if (activity is HostActivity.Running or HostActivity.Delay)
        {
            var run = runtime;
            overlay ??= new TweakOverlay(run.Options.Tweaks, () => run.Options.WorkingDirectory ?? Directory.GetCurrentDirectory());
            overlay.Open();
            feed.OverlayOpen = true;
            feed.OverlayPointer = feed.RealMouseIgnored || window is null
                ? FitIn(Window).ToWindow(input.MouseX, input.MouseY)
                : window.Mouse.Position;
        }
        return true;
    }

    /// <summary>Closes the overlay if it is open; the program's input and pointer are its own again.</summary>
    void CloseOverlay()
    {
        if (!TweakOverlayOpen)
            return;
        overlay!.Close();
        feed.OverlayOpen = false;
        // A program that hid the pointer steers with the mouse: put the pointer back where it left it, so that closing
        // is not a jump of the camera.
        if (runtime is not null && !runtime.State<AppState>().PointerVisible && window is { Width: > 0, Height: > 0 } w
            && !feed.RealMouseIgnored)
        {
            w.SetMousePosition(FitIn(w).ToWindow(input.MouseX, input.MouseY));
            feed.PointerWarped(w);
        }
    }

    /// <summary>Draws the overlay over the window's frame, with its own input: the presses gathered since the last
    /// present, the window's held keys (and the injected ones), and the pointer in the frame's pixels.</summary>
    void DrawOverlay(Frame f)
    {
        var w = Window;
        var fit = FitIn(w);
        var step = feed.TakeOverlayStep();
        var fromWindow = GuiInput.From(w);
        var held = fromWindow.KeysDown ?? new HashSet<Key>();
        if (feed.InjectedKeysDown.Count > 0)
            held = held.Union(feed.InjectedKeysDown).ToHashSet();
        var pointer = feed.OverlayPointer;
        var read = fromWindow with
        {
            Pointer = pointer,
            PointerDown = feed.OverlayPointerDown,
            PointerPressed = step.PointerPressed,
            PointerReleased = step.PointerReleased,
            Wheel = step.Wheel,
            Typed = "",
            KeysPressed = step.KeysPressed,
            KeysDown = held,
            PadPressed = step.PadPressed,
        };
        overlay!.Draw(f, read, fit.Area);
    }
}
