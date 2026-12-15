using System.Numerics;

namespace Bolt.Ui;

public sealed partial class Gui
{
    /// <summary>The width of a text field's caret, in GUI units.</summary>
    const float CaretWidth = 2;

    /// <summary>How long Left, Right, Backspace or Delete is held before it repeats, in seconds.</summary>
    const double RepeatDelay = 0.5;

    /// <summary>The time between repeats of a held key, in seconds.</summary>
    const double RepeatInterval = 1.0 / 30;

    static readonly Key[] repeatKeys = [Key.Left, Key.Right, Key.Backspace, Key.Delete];

    // The text field that has the keys, and whether it was drawn this frame.
    string? keysId;
    bool keysSeen;
    // True when Enter or Escape made a text field let the keys go this frame (a key the GUI used: WantsKeys).
    bool fieldLetGo;

    /// <summary>A one-line text field: the text, then after the <c>spacing</c> a box in the <c>color</c> with the
    /// value inside its <c>padding</c>. Clicking it, or Enter or the gamepad's A while it has the focus, gives it the
    /// keys (its border turns the <c>focus-color</c>; by a key, with the caret at the end of the value); clicking elsewhere, Enter, Escape or moving the focus away takes
    /// them away (Enter and Escape keep the focus on it). While it has the keys, typing inserts at the caret, Left,
    /// Right, Home and End move it (with Shift they select), Backspace and Delete erase, and Ctrl+A, Ctrl+C, Ctrl+X and
    /// Ctrl+V select all, copy, cut and paste (Command on macOS). A line break in the value is shown as a space and
    /// kept; pasted text keeps only its first line. The text scrolls sideways to keep the caret in view. Returns true
    /// on a frame the value changed.</summary>
    public bool TextField(string text, ref string value, string? cls = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (frame == null)
            throw NotBegun();
        value ??= "";
        string id = IdOf(text);
        string label = TextOf(text);
        var font = FontOf("textfield", cls);
        var labelSize = label.Length > 0 ? font.MeasureText(label) / Scale : Vector2.Zero;
        float gap = label.Length > 0 ? NumberOf("textfield", cls, "spacing") : 0;
        float padding = NumberOf("textfield", cls, "padding");
        float lineHeight = font.LineHeight / Scale;
        var rect = Place(new Vector2(labelSize.X + gap + BarWidth, MathF.Max(labelSize.Y, lineHeight + 2 * padding)));
        float left = rect.X + labelSize.X + gap;
        var box = new Rect(left, rect.Y, MathF.Max(0, rect.Right - left), rect.Height);
        var inner = new Rect(box.X + padding, box.Y + (box.Height - lineHeight) / 2,
            MathF.Max(0, box.Width - 2 * padding), lineHeight);

        var state = StateOf<TextEditState>(id);
        state.Clamp(value.Length);
        string shown = Shown(value);
        float[] offsets = Offsets(font, shown);
        string before = value;

        var press = Interact(id, box);
        if (input.PointerPressed)
        {
            // A press on the field gives it the keys, and so does a tap (pressed and released in one step).
            if (press.Held || press.Clicked)
            {
                TakeKeys(id, state);
                focusClaimed = true;
                state.MoveTo(Nearest(offsets, Pointer.X - inner.X + state.Scroll), false);
            }
            else if (keysId == id)
                keysId = null;
        }
        bool hasFocus = Focusable(id, rect, press);
        // Enter or the gamepad's A on the focused field gives it the keys, with the caret at the end of the value (as
        // after a click past the text); that frame's keys are not typed into it.
        bool took = keysId != id && Activated(hasFocus, space: false);
        if (took)
        {
            TakeKeys(id, state);
            state.MoveTo(value.Length, false);
        }
        bool focused = keysId == id;
        if (!focused)
            state.RepeatKey = null;
        if (focused && took)
            keysSeen = true;
        else if (focused)
        {
            keysSeen = true;
            Edit(state, ref value);
            if (!ReferenceEquals(value, before))
            {
                shown = Shown(value);
                offsets = Offsets(font, shown);
            }
            if (input.KeysPressed.Contains(Key.Enter) || input.KeysPressed.Contains(Key.KeypadEnter)
                || input.KeysPressed.Contains(Key.Escape))
            {
                keysId = null;
                focused = false;
                fieldLetGo = true;
            }
        }

        // Scroll to keep the caret in view, and no further than the text's end allows.
        float caretX = offsets[state.Caret];
        float room = MathF.Max(0, inner.Width - CaretWidth);
        if (caretX - state.Scroll > room)
            state.Scroll = caretX - room;
        if (caretX < state.Scroll)
            state.Scroll = caretX;
        state.Scroll = Math.Clamp(state.Scroll, 0, MathF.Max(0, offsets[^1] - room));

        var textColor = ColorOf("textfield", cls, "text-color");
        var ground = ColorOf("textfield", cls, "color");
        if (focused && ImageOf("textfield", cls) == null)
            painter.Box(box, ground, ColorOf("textfield", cls, "focus-color"), NumberOf("textfield", cls, "radius"),
                NumberOf("textfield", cls, "border"));
        else
            DrawBox("textfield", cls, box, ground);

        // Only the characters wholly inside the box are drawn, so nothing spills out and no clip is needed.
        int first = 0;
        while (first < shown.Length && offsets[first] < state.Scroll)
            first++;
        int last = first;
        while (last < shown.Length && offsets[last + 1] - state.Scroll <= inner.Width)
            last++;
        // The selection and the caret use the box's radius and border (with no ring), so they share its texture and
        // batch with it.
        float radius = NumberOf("textfield", cls, "radius"), border = NumberOf("textfield", cls, "border");
        if (focused && state.HasSelection)
        {
            float from = Math.Clamp(offsets[state.SelectionStart] - state.Scroll, 0, inner.Width);
            float to = Math.Clamp(offsets[state.SelectionEnd] - state.Scroll, 0, inner.Width);
            painter.Box(new Rect(inner.X + from, inner.Y, to - from, inner.Height), SelectionColor(cls), default,
                radius, border);
        }
        if (focused && Math.Floor((input.Time - state.BlinkFrom) * 2) % 2 == 0)
            painter.Box(new Rect(inner.X + caretX - state.Scroll, inner.Y, CaretWidth, inner.Height), textColor,
                default, radius, border);
        if (last > first)
            painter.Text(font, shown[first..last], new Vector2(inner.X + offsets[first] - state.Scroll, inner.Y),
                textColor);
        painter.Text(font, label, new Vector2(rect.X, rect.Y + (rect.Height - labelSize.Y) / 2), textColor);
        DrawRing(hasFocus, "textfield", cls, rect);
        return !string.Equals(value, before, StringComparison.Ordinal);
    }

    // The colour of a text field's selection: its fill-color. When that comes from the theme's global fill-color (a
    // theme restyling the accent with one key) it is drawn at half its alpha, so the selected text stays readable; a
    // textfield.fill-color or textfield.<class>.fill-color, the theme's or the built-in's, is drawn as it is. Cached
    // with the theme's colours.
    Color SelectionColor(string? cls)
    {
        CheckCache();
        var key = ("textfield", string.IsNullOrEmpty(cls) ? null : cls, "selection");
        if (!colors.TryGetValue(key, out var color))
        {
            color = theme.GetColor("textfield", cls, "fill-color");
            if (theme.KeyOf("textfield", cls, "fill-color") == "fill-color")
                color = color.WithAlpha((byte)((color.A + 1) / 2));
            colors[key] = color;
        }
        return color;
    }

    // Gives a field the keys for typing (and the focus). A key held as it gets them does not repeat: it needs a new
    // press.
    void TakeKeys(string id, TextEditState state)
    {
        if (keysId != id)
            state.RepeatKey = null;
        keysId = id;
        focusId = id;
        state.BlinkFrom = input.Time;
    }

    // The keys of this frame applied to a focused field's value.
    void Edit(TextEditState state, ref string value)
    {
        var pressed = input.KeysPressed;
        var down = input.KeysDown;
        bool shift = down.Contains(Key.ShiftLeft) || down.Contains(Key.ShiftRight);
        bool ctrl = down.Contains(Key.ControlLeft) || down.Contains(Key.ControlRight)
                    || (OperatingSystem.IsMacOS() && (down.Contains(Key.SuperLeft) || down.Contains(Key.SuperRight)));
        int caret = state.Caret, anchor = state.Anchor;

        // Left, Right, Backspace and Delete act when pressed and, held, again after a delay: at most once a frame,
        // so a slow frame never acts in a burst.
        Key? repeat = null;
        foreach (var key in repeatKeys)
            if (pressed.Contains(key))
            {
                state.RepeatKey = key;
                state.RepeatAt = input.Time + RepeatDelay;
            }
        if (state.RepeatKey is { } held && !pressed.Contains(held))
        {
            if (!down.Contains(held))
                state.RepeatKey = null;
            else if (input.Time >= state.RepeatAt)
            {
                repeat = held;
                state.RepeatAt += RepeatInterval;
                // After a stall, start again from now instead of acting every frame to catch up.
                if (state.RepeatAt <= input.Time)
                    state.RepeatAt = input.Time + RepeatInterval;
            }
        }
        bool Acts(Key key) => pressed.Contains(key) || repeat == key;

        if (ctrl && pressed.Contains(Key.A))
            state.SelectAll(value.Length);
        if (ctrl && pressed.Contains(Key.C) && state.HasSelection)
            input.WriteClipboard?.Invoke(state.Selected(value));
        // Cut: copied, then erased; with no clipboard to copy to, nothing is erased.
        if (ctrl && pressed.Contains(Key.X) && state.HasSelection && input.WriteClipboard is { } write)
        {
            write(state.Selected(value));
            state.Erase(ref value, forward: false);
        }
        if (ctrl && pressed.Contains(Key.V) && input.ReadClipboard?.Invoke() is { } pasted)
            state.Insert(ref value, FirstLine(pasted));
        if (Acts(Key.Left))
            state.Step(-1, value.Length, shift);
        if (Acts(Key.Right))
            state.Step(1, value.Length, shift);
        if (pressed.Contains(Key.Home))
            state.MoveTo(0, shift);
        if (pressed.Contains(Key.End))
            state.MoveTo(value.Length, shift);
        if (Acts(Key.Backspace))
            state.Erase(ref value, forward: false);
        if (Acts(Key.Delete))
            state.Erase(ref value, forward: true);

        string typed = input.Typed;
        if (typed.Length > 0 && !ctrl)
        {
            if (typed.Any(char.IsControl))
                typed = string.Concat(typed.Where(c => !char.IsControl(c)));
            if (typed.Length > 0)
                state.Insert(ref value, typed);
        }
        if (state.Caret != caret || state.Anchor != anchor)
            state.BlinkFrom = input.Time;
    }

    // The value as drawn: a line break shows as a space.
    static string Shown(string value) =>
        value.AsSpan().IndexOfAny('\n', '\r') < 0 ? value : value.Replace('\n', ' ').Replace('\r', ' ');

    // Text up to its first line break.
    static string FirstLine(string text)
    {
        int end = text.AsSpan().IndexOfAny('\n', '\r');
        return end < 0 ? text : text[..end];
    }

    // The x of each place the caret can be in a text, from the text's start, in GUI units: one more than the
    // characters.
    float[] Offsets(Font font, string shown)
    {
        var offsets = new float[shown.Length + 1];
        float x = 0;
        for (int i = 0; i < shown.Length; i++)
        {
            if (font.TryGetGlyphOrFallback(shown[i], out var glyph))
                x += glyph.Advance;
            offsets[i + 1] = x / Scale;
        }
        return offsets;
    }

    // The index of the caret place nearest to an x.
    static int Nearest(float[] offsets, float x)
    {
        int best = 0;
        for (int i = 1; i < offsets.Length; i++)
            if (MathF.Abs(offsets[i] - x) < MathF.Abs(offsets[best] - x))
                best = i;
        return best;
    }
}
