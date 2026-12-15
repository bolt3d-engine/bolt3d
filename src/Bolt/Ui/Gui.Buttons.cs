using System.Numerics;

namespace Bolt.Ui;

public sealed partial class Gui
{
    /// <summary>How the pointer is on a control this frame.</summary>
    internal readonly record struct Press(bool Hover, bool Held, bool Clicked);

    /// <summary>A button. Its natural size is its text's size plus the <c>padding</c> on each side. Returns true on
    /// the frame the player clicks it (a press and a release over it, with the pointer held on it between), or presses
    /// Enter, Space or the gamepad's A while it has the focus.</summary>
    public bool Button(string text, string? cls = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (frame == null)
            throw NotBegun();
        string id = IdOf(text);
        string shown = TextOf(text);
        var font = FontOf("button", cls);
        var size = font.MeasureText(shown) / Scale;
        float padding = NumberOf("button", cls, "padding");
        var rect = Place(size + new Vector2(2 * padding));
        var press = Interact(id, rect);
        bool focused = Focusable(id, rect, press);
        bool clicked = press.Clicked || Activated(focused);
        DrawBox("button", cls, rect, FillOf("button", cls, press));
        var at = new Vector2(MathF.Max(rect.X + padding, rect.X + (rect.Width - size.X) / 2),
            rect.Y + (rect.Height - size.Y) / 2);
        painter.Text(font, shown, at, ColorOf("button", cls, "text-color"));
        DrawRing(focused, "button", cls, rect);
        if (clicked)
            RequestSound("button", cls);
        return clicked;
    }

    /// <summary>A check box: a square as high as the text, then the text after the <c>spacing</c>. A click, or Enter,
    /// Space or the gamepad's A while it has the focus, turns the value over and returns true on that frame. Ticked, the
    /// square (its border too) is drawn in the <c>fill-color</c>; a square skinned with an <c>image</c> keeps its image
    /// and shows a smaller square in the <c>fill-color</c> inside.</summary>
    public bool CheckBox(string text, ref bool value, string? cls = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (frame == null)
            throw NotBegun();
        string id = IdOf(text);
        string shown = TextOf(text);
        var font = FontOf("checkbox", cls);
        var size = font.MeasureText(shown) / Scale;
        float side = font.LineHeight / Scale;
        float spacing = NumberOf("checkbox", cls, "spacing");
        var rect = Place(new Vector2(side + spacing + size.X, MathF.Max(side, size.Y)));
        var press = Interact(id, rect);
        bool focused = Focusable(id, rect, press);
        bool clicked = press.Clicked || Activated(focused);
        if (clicked)
        {
            value = !value;
            RequestSound("checkbox", cls);
        }
        var box = new Rect(rect.X, rect.Y + (rect.Height - side) / 2, side, side);
        if (value && ImageOf("checkbox", cls) == null)
        {
            // Ticked: the whole box, border too, in the fill colour (the accent), from the same box texture so it
            // batches with the rest.
            var fill = ColorOf("checkbox", cls, "fill-color");
            painter.Box(box, fill, fill, NumberOf("checkbox", cls, "radius"), NumberOf("checkbox", cls, "border"));
        }
        else
        {
            DrawBox("checkbox", cls, box, FillOf("checkbox", cls, press));
            if (value)
            {
                // A skinned box keeps its image; the tick is a smaller box in the fill colour inside it.
                float inset = side / 4;
                painter.Box(new Rect(box.X + inset, box.Y + inset, side - 2 * inset, side - 2 * inset),
                    ColorOf("checkbox", cls, "fill-color"),
                    default, NumberOf("checkbox", cls, "radius"), NumberOf("checkbox", cls, "border"));
            }
        }
        var textColor = ColorOf("checkbox", cls, "text-color");
        painter.Text(font, shown, new Vector2(box.Right + spacing, rect.Y + (rect.Height - size.Y) / 2), textColor);
        DrawRing(focused, "checkbox", cls, rect);
        return clicked;
    }

    // The fill of a control: pressed-color while pressed with the pointer on it, hover-color under the pointer, else
    // color.
    Color FillOf(string control, string? cls, Press press) =>
        ColorOf(control, cls, press.Held && press.Hover ? "pressed-color" : press.Hover ? "hover-color" : "color");

    /// <summary>Hover, press and click of a control at a rectangle. A press starts on the control under the pointer
    /// (and within the panels and scroll regions it is in, so a control clipped or scrolled out of sight takes
    /// nothing) and is kept while the control is drawn every frame and the pointer stays down; a release over the
    /// control is a click. A press and a release in one step (a tap) is a click at once.</summary>
    internal Press Interact(string id, Rect rect)
    {
        bool over = rect.Contains(Pointer) && InOpenRegions() && OnTop();
        if (over)
            pointerOver = true;
        if (input.PointerPressed && over)
            pressedId = id;
        bool held = pressedId == id;
        bool clicked = false;
        if (held)
        {
            pressedSeen = true;
            if (input.PointerReleased)
            {
                clicked = over;
                held = false;
                pressedId = null;
            }
        }
        // While another control is pressed, nothing else lights up under the pointer.
        bool hover = over && (pressedId == null || pressedId == id);
        return new Press(hover, held, clicked);
    }

    // True when no panel of the last frame other than the current panel (or one it is inside) is the topmost under
    // the pointer.
    bool OnTop()
    {
        string? current = null;
        for (int i = open.Count - 1; i >= 0; i--)
            if (open[i].IsPanel)
            {
                current = open[i].Name;
                break;
            }
        var pointer = Pointer;
        for (int i = lastPanels.Count - 1; i >= 0; i--)
        {
            if (!lastPanels[i].Contains(pointer))
                continue;
            string top = lastPanelIds[i];
            return current != null
                   && current.StartsWith(top, StringComparison.Ordinal)
                   && (current.Length == top.Length || current[top.Length] == '/');
        }
        return true;
    }
}
