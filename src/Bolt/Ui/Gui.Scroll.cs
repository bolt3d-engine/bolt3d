using System.Numerics;

namespace Bolt.Ui;

public sealed partial class Gui
{
    /// <summary>The width of a scroll region's bar, in GUI units.</summary>
    const float ScrollBarWidth = 8;

    /// <summary>The least height of a scroll bar's thumb, in GUI units.</summary>
    const float ScrollThumbMin = 16;

    /// <summary>How far one notch of the wheel scrolls, in GUI units.</summary>
    const float WheelStep = 40;

    // The frame in which a scroll region took the wheel, so a region around it does not take it too.
    int wheelFrame;

    /// <summary>What a scroll region keeps between frames.</summary>
    internal sealed class ScrollState
    {
        /// <summary>How far the content is moved up, in GUI units.</summary>
        public float Offset;

        /// <summary>The content's height as measured at the end of the last frame's block.</summary>
        public float Content;

        /// <summary>Where on the thumb the pointer took it, from the thumb's top.</summary>
        public float Grab;
    }

    /// <summary>Opens a scroll region: a block as wide as its container and <paramref name="height"/> high. Behind its
    /// contents it draws a box in the <c>ground-color</c> (with its <c>radius</c>, <c>border</c> and
    /// <c>border-color</c>; a clear ground draws nothing, its border neither). Its contents are laid out as a column
    /// inside the <c>padding</c>, moved up by the scroll offset and clipped to the region. When they are taller than
    /// the region a bar is drawn at the right (in the <c>color</c>, its thumb in the <c>hover-color</c>) and the
    /// contents are narrower by it. The wheel over the region scrolls it, and so does pressing, dragging or tapping
    /// the bar. The contents' height is measured when the block closes and used from the next frame.</summary>
    public IDisposable Scroll(string id, float height, string? cls = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        if (frame == null)
            throw NotBegun();
        height = height > 0 ? height : 0;
        var (x, y, width) = Top.Slot();
        string path = PanelPath();
        string name = path.Length == 0 ? id : path + "/" + id;
        string key = IdOf("##scroll:" + id);
        var state = StateOf<ScrollState>(key);
        var region = new Rect(x, y, width, height);
        if (region.Contains(Pointer) && InOpenRegions() && OnTop())
            pointerOver = true;
        float max = MathF.Max(0, state.Content - height);
        state.Offset = Math.Clamp(state.Offset, 0, max);
        var ground = ColorOf("scroll", cls, "ground-color");
        if (ground.A > 0)
            painter.Box(region, ground, ColorOf("scroll", cls, "border-color"), NumberOf("scroll", cls, "radius"),
                NumberOf("scroll", cls, "border"));
        float padding = NumberOf("scroll", cls, "padding");
        float contentWidth = width;
        if (max > 0)
        {
            contentWidth = width - ScrollBarWidth;
            var track = new Rect(region.Right - ScrollBarWidth, y, MathF.Min(ScrollBarWidth, width), height);
            float thumbHeight = MathF.Min(height, MathF.Max(ScrollThumbMin, height * height / state.Content));
            float travel = height - thumbHeight;
            var press = Interact(key, track);
            // Held down on it, or tapped (pressed and released in one step), as a slider is.
            if ((press.Held && input.PointerDown) || (press.Clicked && input.PointerPressed))
            {
                // A press on the thumb keeps the point it took; a press beside it brings the thumb's middle there.
                float thumbTop = y + state.Offset / max * travel;
                if (input.PointerPressed)
                    state.Grab = Pointer.Y >= thumbTop && Pointer.Y < thumbTop + thumbHeight
                        ? Pointer.Y - thumbTop
                        : thumbHeight / 2;
                float t = travel > 0 ? Math.Clamp((Pointer.Y - state.Grab - y) / travel, 0, 1) : 0;
                state.Offset = t * max;
            }
            float thumbY = y + state.Offset / max * travel;
            DrawBox("scroll", cls, track, ColorOf("scroll", cls, "color"));
            painter.Box(new Rect(track.X, thumbY, track.Width, thumbHeight), ColorOf("scroll", cls, "hover-color"),
                default, NumberOf("scroll", cls, "radius"), NumberOf("scroll", cls, "border"));
        }
        var block = Rent();
        block.StartScroll(name, region, padding, MathF.Max(0, contentWidth - 2 * padding),
            NumberOf("scroll", cls, "spacing"), state);
        painter.PushClip(region);
        return block;
    }

    // Closes a scroll region: measures its content, takes the wheel when the pointer is over it, and places the region
    // in its container.
    void EndScroll(GuiLayout block)
    {
        var state = block.Scroll!;
        var region = block.Panel;
        // The content's height counts the padding above and below it; an empty region has none.
        float used = block.Used().Height;
        state.Content = used > 0 ? used + 2 * block.Padding : 0;
        float max = MathF.Max(0, state.Content - region.Height);
        // The innermost region under the pointer that can scroll takes the wheel; it closes first.
        if (input.Wheel != 0 && float.IsFinite(input.Wheel) && max > 0 && wheelFrame != frameCount
            && region.Contains(Pointer) && InOpenRegions() && OnTop())
        {
            wheelFrame = frameCount;
            state.Offset -= input.Wheel * WheelStep;
        }
        state.Offset = Math.Clamp(state.Offset, 0, max);
        LastRect = Top.Place(new Vector2(region.Width, region.Height));
    }

    /// <summary>True when the pointer is inside every panel and scroll region open now, so a control clipped out of
    /// one of them takes nothing.</summary>
    bool InOpenRegions()
    {
        var pointer = Pointer;
        foreach (var block in open)
            if ((block.IsPanel || block.IsScroll) && !block.Panel.Contains(pointer))
                return false;
        return true;
    }

    /// <summary>Scrolls the open scroll regions so that a rectangle laid out in the innermost (in GUI units, as placed
    /// this frame) is in sight, inside the region's padding, from the next frame: its top when it is above a region or
    /// taller than it, else its bottom. The innermost region scrolls first; each region around it then shows the part
    /// of the rectangle in sight in the region inside it. Does nothing outside a scroll region.</summary>
    internal void ScrollIntoView(Rect rect)
    {
        for (int i = open.Count - 1; i >= 0; i--)
        {
            if (!open[i].IsScroll)
                continue;
            var state = open[i].Scroll!;
            var region = open[i].Panel;
            float before = state.Offset;
            // The rectangle is kept inside the region's padding, as its first and last controls are.
            float pad = MathF.Min(open[i].Padding, region.Height / 2);
            float inTop = region.Y + pad, inBottom = region.Bottom - pad;
            if (rect.Y < inTop)
                state.Offset -= inTop - rect.Y;
            else if (rect.Bottom > inBottom)
                state.Offset += MathF.Min(rect.Bottom - inBottom, rect.Y - inTop);
            // Kept within the content as last measured (and again when the region closes).
            state.Offset = Math.Clamp(state.Offset, 0, MathF.Max(0, state.Content - region.Height));
            // Where the rectangle will be next frame, cut to this region, is what the region around it must show.
            float top = MathF.Max(rect.Y - (state.Offset - before), region.Y);
            float bottom = MathF.Min(rect.Bottom - (state.Offset - before), region.Bottom);
            rect = new Rect(rect.X, top, rect.Width, MathF.Max(0, bottom - top));
        }
    }
}
