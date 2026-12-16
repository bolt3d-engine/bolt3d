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
    // The id path of the innermost panel of each of this frame's focusables ("" outside panels), in the same order.
    readonly List<string> focusablePanels = [];
    // True until the end of the first frame, and again after Hidden: every panel of the next frame is newly shown.
    bool fresh = true;
    // True when this frame's keys moved the focus, or Focus gave it to a control.
    bool focusChosen;
    // The control Focus asked for, given the focus when it is next drawn; dropped at the End of frame requestUntil.
    string? requestedFocus;
    int requestUntil;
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

    /// <summary>The id of the control with the focus, or null: its text within the panel's id path
    /// (<c>"options/Volume"</c>), as the controls' ids are made (see <see cref="IdOf"/>). Keys move it in
    /// <see cref="Begin(Frame, in GuiInput)"/>; <see cref="Focus"/> and a newly shown panel set it when its control is
    /// drawn or at <see cref="End"/>, so it is read best after End.</summary>
    public string? FocusedId => focusId;

    /// <summary>When true (the default), a panel shown for the first time (not drawn in the GUI's last frame, or
    /// after <see cref="Hidden"/>) gives the focus to its first focusable control at <see cref="End"/>, while
    /// <see cref="KeysEnabled"/> is true: a menu opens with its first choice focused, so Enter alone takes it. Only the
    /// first such panel with a focusable control does, in drawing order, and not in a frame where a key moved the focus
    /// or <see cref="Focus"/> chose it. The focus ring still shows only after a key was used.</summary>
    public bool FocusNewPanels { get; set; } = true;

    /// <summary>Gives the focus to the control with this id (as <see cref="FocusedId"/> gives it) when that control is
    /// next drawn: later in this frame, or in the next. A request no control answers by the End of the next frame is
    /// dropped, so an unknown id does nothing. Null or "" takes the focus away now (and the keys from a text
    /// field).</summary>
    public void Focus(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            requestedFocus = null;
            focusId = null;
            keysId = null;
            return;
        }
        requestedFocus = id;
        requestUntil = frameCount + 1;
    }

    /// <summary>Tells the GUI it was not drawn for a while: its next frame treats every panel as newly shown
    /// (<see cref="FocusNewPanels"/>), and the focus it had is dropped.</summary>
    public void Hidden()
    {
        fresh = true;
        focusId = null;
        keysId = null;
        lastFocusables.Clear();
    }

    // At Begin: hides the ring when the pointer moved, reads this frame's navigation keys and moves the focus.
    void BeginFocus()
    {
        focusables.Clear();
        focusablePanels.Clear();
        focusChosen = false;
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
        if (requestedFocus != null && frameCount >= requestUntil)
            requestedFocus = null;
        if (FocusNewPanels && KeysEnabled && !focusChosen && requestedFocus == null)
            FocusNewPanel();
        fresh = false;
        (lastFocusables, focusables) = (focusables, lastFocusables);
    }

    // Gives the focus to the first focusable control of the first panel shown this frame that was not shown in the
    // last (outside any panel: only in the first frame, or after Hidden).
    void FocusNewPanel()
    {
        string? checkedPanel = null;
        for (int i = 0; i < focusables.Count; i++)
        {
            string panel = focusablePanels[i];
            if (panel == checkedPanel)
                continue;
            checkedPanel = panel;
            if (fresh || (panel.Length > 0 && !lastPanelIds.Contains(panel)))
            {
                focusId = focusables[i];
                if (keysId != null && keysId != focusId)
                    keysId = null;
                return;
            }
        }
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
        focusChosen = true;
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
        focusablePanels.Add(PanelPath());
        if (requestedFocus == id)
        {
            requestedFocus = null;
            focusId = id;
            focusChosen = true;
            scrollToFocus = true;
            if (keysId != null && keysId != id)
                keysId = null;
        }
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
