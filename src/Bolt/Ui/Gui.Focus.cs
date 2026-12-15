using System.Numerics;

namespace Bolt.Ui;

public sealed partial class Gui
{
    /// <summary>The gap between a control and its focus ring, in GUI units.</summary>
    const float RingGap = 2;

    /// <summary>The width of the focus ring, in GUI units.</summary>
    const float RingWidth = 2;

    // The control that has the focus, by id. A text field with the focus may also have the keys (keysId).
    string? focusId;
    // The focusable controls in drawing order, this frame and the last.
    List<string> focusables = [], lastFocusables = [];
    // A move of the focus asked for in a frame that followed no focusable controls: made at End.
    int pendingMove;
    // True when the focus moved and the focused control is still to scroll into view.
    bool scrollToFocus;
    // True after a key or the gamepad was used, until the pointer moves.
    bool showRing;
    // True when this frame used a key or gamepad button to move the focus or act on a control.
    bool navigated;
    // True when a press of the pointer this frame gave a text field the keys (and so the focus).
    bool focusClaimed;
    // This frame's keys for the focused control: Enter or gamepad A, Space, and the step of Left/Right.
    bool enterPressed, spacePressed;
    int slideStep;
    Vector2 lastPointer;
    bool pointerKnown;

    /// <summary>The id of the control with the focus, or null.</summary>
    internal string? FocusedId => focusId;

    // At Begin: hides the ring when the pointer moved, reads this frame's navigation keys and moves the focus.
    void BeginFocus()
    {
        focusables.Clear();
        navigated = false;
        focusClaimed = false;
        pendingMove = 0;
        if (pointerKnown && input.Pointer != lastPointer)
            showRing = false;
        lastPointer = input.Pointer;
        pointerKnown = true;
        enterPressed = spacePressed = false;
        slideStep = 0;
        if (!KeysEnabled)
            return;

        var keys = input.KeysPressed;
        var pad = input.PadPressed;
        // While a text field has the keys, Enter, Space, Left and Right are its own.
        if (keysId == null)
        {
            enterPressed = keys.Contains(Key.Enter) || keys.Contains(Key.KeypadEnter) || pad.Contains(GamepadButton.A);
            spacePressed = keys.Contains(Key.Space);
            slideStep = (keys.Contains(Key.Right) || pad.Contains(GamepadButton.DPadRight) ? 1 : 0)
                        - (keys.Contains(Key.Left) || pad.Contains(GamepadButton.DPadLeft) ? 1 : 0);
        }
        bool shift = input.KeysDown.Contains(Key.ShiftLeft) || input.KeysDown.Contains(Key.ShiftRight);
        int move = 0;
        if (keys.Contains(Key.Tab))
            move = shift ? -1 : 1;
        else if (keys.Contains(Key.Down) || pad.Contains(GamepadButton.DPadDown))
            move = 1;
        else if (keys.Contains(Key.Up) || pad.Contains(GamepadButton.DPadUp))
            move = -1;
        if (move == 0)
            return;
        // A move is made (and counts as using the keys) only when there is a control to move to.
        if (lastFocusables.Count == 0)
            pendingMove = move;
        else
            MoveFocus(lastFocusables, move);
    }

    // At End: makes a move asked for before any focusable was seen, and drops the focus of a control not drawn this
    // frame, or when a press of the pointer gave no text field the keys.
    void EndFocus()
    {
        if (input.PointerPressed && !focusClaimed)
            focusId = null;
        if (pendingMove != 0 && focusables.Count > 0)
            MoveFocus(focusables, pendingMove);
        else
        {
            scrollToFocus = false;
            if (focusId != null && !focusables.Contains(focusId))
                focusId = null;
        }
        (lastFocusables, focusables) = (focusables, lastFocusables);
    }

    // Moves the focus by a step through a non-empty order of controls, wrapping; from no focus, to the first or the
    // last.
    void MoveFocus(List<string> order, int move)
    {
        int at = focusId == null ? -1 : order.IndexOf(focusId);
        focusId = at < 0
            ? move > 0 ? order[0] : order[^1]
            : order[((at + move) % order.Count + order.Count) % order.Count];
        scrollToFocus = true;
        Used();
        // A text field moved away from lets the keys go.
        if (keysId != null && keysId != focusId)
            keysId = null;
    }

    // Notes that a key or gamepad button was used on the GUI: the ring shows and the GUI wants the keys this frame.
    void Used()
    {
        navigated = true;
        showRing = true;
    }

    /// <summary>Registers a focusable control at a rectangle, in drawing order. Only keys and the gamepad give it the
    /// focus: a press of the pointer on it clears the focus (unless it is a text field that took the keys for
    /// typing), so a clicked button is not pressed again by the player's Space. Returns true when it has the focus; a
    /// control that just got it by a key scrolls into view.</summary>
    internal bool Focusable(string id, Rect rect, Press press)
    {
        focusables.Add(id);
        if (input.PointerPressed && (press.Held || press.Clicked) && focusId == id && keysId != id)
            focusId = null;
        if (focusId != id)
            return false;
        if (scrollToFocus)
        {
            ScrollIntoView(rect);
            scrollToFocus = false;
        }
        LastFocused = true;
        return true;
    }

    /// <summary>True when the focused control is pressed by a key this frame: Enter or gamepad A, and Space when
    /// <paramref name="space"/> is true.</summary>
    bool Activated(bool focused, bool space = true)
    {
        if (!focused || !(enterPressed || (space && spacePressed)))
            return false;
        Used();
        return true;
    }

    /// <summary>Draws the focus ring around a focused control, in its <c>focus-color</c>, 2 units wide and 2 units
    /// outside it, when a key or the gamepad was used since the pointer last moved.</summary>
    void DrawRing(bool focused, string control, string? cls, Rect rect)
    {
        if (!focused || !showRing)
            return;
        // The ring's inner edge is RingGap outside the control; its corners follow the control's, grown by as much.
        float grow = RingGap + RingWidth;
        float radius = NumberOf(control, cls, "radius");
        painter.Box(new Rect(rect.X - grow, rect.Y - grow, rect.Width + 2 * grow, rect.Height + 2 * grow), default,
            ColorOf(control, cls, "focus-color"), radius > 0 ? radius + grow : 0, RingWidth);
    }
}
