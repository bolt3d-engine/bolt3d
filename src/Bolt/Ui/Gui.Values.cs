using System.Numerics;

namespace Bolt.Ui;

public sealed partial class Gui
{
    /// <summary>The natural width of a slider's track and of a progress bar, in GUI units.</summary>
    const float BarWidth = 200;

    /// <summary>A horizontal slider: the text, then a track after the <c>spacing</c>, filled in the <c>fill-color</c>
    /// up to the thumb, which is in the <c>text-color</c>. Pressing (or tapping) on the track sets the value at the
    /// pointer, and dragging follows the pointer while the button stays down, even off the control. While it has the
    /// focus, Left and Right (or the gamepad's pad) move it by a twentieth of the range. The value is kept within
    /// <paramref name="min"/> and <paramref name="max"/> (swapped when min is the larger); a value outside them is
    /// drawn at the nearer end and left as it is until the player moves it. Returns true on a frame the value
    /// changed.</summary>
    public bool Slider(string text, ref float value, float min, float max, string? cls = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (frame == null)
            throw NotBegun();
        if (min > max)
            (min, max) = (max, min);
        string id = IdOf(text);
        string shown = TextOf(text);
        var font = FontOf("slider", cls);
        var size = shown.Length > 0 ? font.MeasureText(shown) / Scale : Vector2.Zero;
        float gap = shown.Length > 0 ? NumberOf("slider", cls, "spacing") : 0;
        float height = MathF.Max(font.LineHeight / Scale, size.Y);
        var rect = Place(new Vector2(size.X + gap + BarWidth, height));
        float left = rect.X + size.X + gap;
        var track = new Rect(left, rect.Y, MathF.Max(0, rect.Right - left), rect.Height);

        // The thumb's centre travels between half a thumb in from each end of the track.
        float thumbWidth = MathF.Min(track.Height / 2, track.Width);
        float travel = track.Width - thumbWidth;
        var press = Interact(id, track);
        bool changed = false;
        // Held down on it, or tapped (pressed and released in one step): the value goes to the pointer.
        if ((press.Held && input.PointerDown) || (press.Clicked && input.PointerPressed))
        {
            float t = travel > 0 ? Math.Clamp((Pointer.X - track.X - thumbWidth / 2) / travel, 0, 1) : 0;
            float next = min + t * (max - min);
            changed = next != value;
            value = next;
        }
        bool focused = Focusable(id, rect, press);
        if (focused && slideStep != 0)
        {
            // Left and Right move a twentieth of the range from where the value is drawn.
            Used();
            float from = float.IsNaN(value) ? min : Math.Clamp(value, min, max);
            float next = Math.Clamp(from + slideStep * (max - min) / 20, min, max);
            changed |= next != value;
            value = next;
        }

        float shownValue = float.IsNaN(value) ? min : Math.Clamp(value, min, max);
        float at = max > min ? (shownValue - min) / (max - min) : 0;
        float barHeight = track.Height / 3;
        var bar = new Rect(track.X, track.Y + (track.Height - barHeight) / 2, track.Width, barHeight);
        DrawBox("slider", cls, bar, FillOf("slider", cls, press));
        float radius = NumberOf("slider", cls, "radius"), border = NumberOf("slider", cls, "border");
        // The fill and the thumb use the bar's own radius and border (with no ring), so they share its texture and
        // batch with it. The fill reaches the thumb's centre.
        float thumbX = track.X + at * travel;
        painter.Box(bar with { Width = thumbX + thumbWidth / 2 - track.X }, ColorOf("slider", cls, "fill-color"),
            default, radius, border);
        var textColor = ColorOf("slider", cls, "text-color");
        painter.Box(new Rect(thumbX, track.Y, thumbWidth, track.Height), textColor, default, radius, border);
        painter.Text(font, shown, new Vector2(rect.X, rect.Y + (rect.Height - size.Y) / 2), textColor);
        DrawRing(focused, "slider", cls, rect);
        return changed;
    }

    /// <summary>A progress bar: a box in the <c>color</c> filled from the left in the <c>fill-color</c> to the value,
    /// which is kept within 0 and 1. Its natural height is a line of its font.</summary>
    public void Progress(float value, string? cls = null)
    {
        if (frame == null)
            throw NotBegun();
        var rect = Place(new Vector2(BarWidth, FontOf("progress", cls).LineHeight / Scale));
        float at = float.IsNaN(value) ? 0 : Math.Clamp(value, 0, 1);
        DrawBox("progress", cls, rect, ColorOf("progress", cls, "color"));
        painter.Box(new Rect(rect.X, rect.Y, rect.Width * at, rect.Height), ColorOf("progress", cls, "fill-color"),
            default, NumberOf("progress", cls, "radius"), NumberOf("progress", cls, "border"));
    }

    /// <summary>The loading indicator: a ring of eight dots as high as a line of its font. One dot is bright (the
    /// <c>text-color</c>), the others are the <c>color</c>; the bright one moves on clockwise eight times a second,
    /// from the top.</summary>
    public void Spinner(string? cls = null)
    {
        if (frame == null)
            throw NotBegun();
        float side = FontOf("spinner", cls).LineHeight / Scale;
        var rect = Place(new Vector2(side, side));
        int bright = FrameAt(input.Time, 8, 8);
        float dot = side / 4;
        float ring = (side - dot) / 2;
        var centre = new Vector2(rect.X + side / 2, rect.Y + rect.Height / 2);
        var color = ColorOf("spinner", cls, "color");
        var brightColor = ColorOf("spinner", cls, "text-color");
        for (int i = 0; i < 8; i++)
        {
            float angle = i * MathF.PI / 4;
            var at = centre + new Vector2(MathF.Sin(angle), -MathF.Cos(angle)) * ring;
            painter.Box(new Rect(at.X - dot / 2, at.Y - dot / 2, dot, dot), i == bright ? brightColor : color,
                default, dot / 2, 0);
        }
    }

    // The frame of an animation at a time: floor(time * fps) mod count, and 0 for a time or rate that gives no
    // number.
    static int FrameAt(double time, double fps, int count)
    {
        double n = Math.Floor(time * fps);
        if (double.IsNaN(n) || double.IsInfinity(n))
            return 0;
        double m = n % count;
        return (int)(m < 0 ? m + count : m);
    }
}
