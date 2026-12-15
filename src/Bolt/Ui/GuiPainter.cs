using System.Numerics;

namespace Bolt.Ui;

/// <summary>Records what the GUI draws during a frame and draws it at <see cref="Gui.End"/>. Positions come in GUI
/// units and are kept in pixels. The items of each clip (a panel) are drawn in layers, boxes and 9-slices first, then
/// images, then text font by font, not in the order they came: controls in one panel do not overlap, and so a panel
/// costs about three draw calls, and one more for each further font, whatever its number of controls.</summary>
internal sealed class GuiPainter
{
    enum Layer : byte { Box, Image, Text }

    readonly record struct Item(Layer Layer, Texture? Texture, Font? Font, string? Text, Rect Source, Rect Dest,
        Color Color);

    readonly Gui gui;
    readonly List<Item> items = [];
    readonly List<(int Start, Rect? Clip)> segments = [];
    readonly List<Rect?> clips = [];
    readonly List<Font> fonts = [];
    bool newSegment = true;
    float scale = 1;
    long frame;
    Exception? failure;

    public GuiPainter(Gui gui) => this.gui = gui;

    /// <summary>Starts a frame's recording at a scale (pixels per GUI unit).</summary>
    internal void Begin(float scale, long frame)
    {
        Clear();
        this.scale = scale;
        this.frame = frame;
    }

    /// <summary>Forgets everything recorded.</summary>
    internal void Clear()
    {
        items.Clear();
        segments.Clear();
        clips.Clear();
        newSegment = true;
        failure = null;
    }

    Rect? CurrentClip => clips.Count > 0 ? clips[^1] : null;

    /// <summary>Clips what follows to a rectangle in GUI units, within the clip already set.</summary>
    internal void PushClip(Rect r)
    {
        var pixels = Snap(r);
        Rect clip = CurrentClip is { } outer
            ? outer.Intersect(pixels) ?? new Rect(pixels.X, pixels.Y, 0, 0)
            : pixels;
        clips.Add(clip);
        newSegment = true;
    }

    /// <summary>Goes back to the clip before the last <see cref="PushClip"/>.</summary>
    internal void PopClip()
    {
        if (clips.Count == 0)
            throw new InvalidOperationException("GuiPainter.PopClip without a PushClip.");
        clips.RemoveAt(clips.Count - 1);
        newSegment = true;
    }

    /// <summary>A control's font, baked at its size times the scale.</summary>
    internal Font FontFor(FontSpec spec) => GuiFonts.Get(gui.Theme, spec, scale, frame);

    /// <summary>The largest radius and border, in pixels, a box texture is made with.</summary>
    const int MaxCornerPixels = 64;

    /// <summary>A rounded box in GUI units: filled, with a border ring over it. Drawn from a generated texture per
    /// radius and border as up to nine quads each, so boxes of one look batch together, small ones inside a control
    /// with it. The texture's radius and border are capped at 64 pixels, so a huge one (a "pill" button) makes a small
    /// texture; the corners drawn shrink to fit each box. A clear colour is not drawn.</summary>
    internal void Box(Rect r, Color fill, Color border, float radius, float borderWidth)
    {
        var dest = Snap(r);
        if (dest.Width <= 0 || dest.Height <= 0)
            return;
        int radiusPx = (int)MathF.Min(MathF.Round(MathF.Max(0, radius) * scale), MaxCornerPixels);
        int borderPx = borderWidth > 0
            ? (int)MathF.Min(MathF.Max(1, MathF.Round(borderWidth * scale)), MaxCornerPixels)
            : 0;
        bool hasFill = fill.A > 0, hasRing = borderPx > 0 && border.A > 0;
        if (!hasFill && !hasRing)
            return;
        var texture = GuiTextures.Box(radiusPx, borderPx, frame);
        int c = GuiTextures.CornerOf(radiusPx, borderPx);
        int side = 2 * c + 1;
        if (hasFill)
            NineSlice(Layer.Box, texture, new Rect(0, 0, side, side), c, dest, c, fill, centre: true);
        if (hasRing)
            NineSlice(Layer.Box, texture, new Rect(side + 1, 0, side, side), c, dest, c, border, centre: false);
    }

    /// <summary>A picture: part of a texture stretched over a rectangle in GUI units. With a border (pixels of the
    /// texture) it is drawn as a 9-slice whose corners keep their size times the scale.</summary>
    internal void Image(Texture t, Rect source, Rect dest, int nineSliceBorder) =>
        NineSlice(Layer.Image, t, source, nineSliceBorder, Snap(dest), nineSliceBorder * scale, Color.White,
            centre: true);

    /// <summary>A theme image in place of a box: a 9-slice of the whole texture, drawn with the boxes.</summary>
    internal void Skin(Texture t, int border, Rect dest) =>
        NineSlice(Layer.Box, t, new Rect(0, 0, t.Width, t.Height), border, Snap(dest), border * scale, Color.White,
            centre: true);

    /// <summary>Text with its top-left at a point in GUI units.</summary>
    internal void Text(Font f, string text, Vector2 at, Color c)
    {
        if (string.IsNullOrEmpty(text) || c.A == 0)
            return;
        Add(new Item(Layer.Text, null, f, text, default, new Rect(at.X * scale, at.Y * scale, 0, 0), c));
    }

    /// <summary>Keeps an error to throw at <see cref="Emit"/> in place of drawing (the first one is kept).</summary>
    internal void Fail(Exception e) => failure ??= e;

    // Up to nine quads: four corners that keep their size, four edges that stretch one way, and a centre that stretches
    // both ways. Corners shrink when the destination is smaller than two of them.
    void NineSlice(Layer layer, Texture t, Rect source, float sourceBorder, Rect dest, float destBorder, Color tint,
        bool centre)
    {
        if (dest.Width <= 0 || dest.Height <= 0)
            return;
        float sb = MathF.Max(0, MathF.Min(sourceBorder, MathF.Min(source.Width, source.Height) / 2));
        float db = sb <= 0 ? 0 : MathF.Max(0, MathF.Min(destBorder, MathF.Min(dest.Width, dest.Height) / 2));
        if (sb <= 0 || db <= 0)
        {
            Add(new Item(layer, t, null, null, source, dest, tint));
            return;
        }
        Span<float> sx = [source.X, source.X + sb, source.Right - sb, source.Right];
        Span<float> sy = [source.Y, source.Y + sb, source.Bottom - sb, source.Bottom];
        Span<float> dx = [dest.X, dest.X + db, dest.Right - db, dest.Right];
        Span<float> dy = [dest.Y, dest.Y + db, dest.Bottom - db, dest.Bottom];
        for (int j = 0; j < 3; j++)
        for (int i = 0; i < 3; i++)
        {
            if (!centre && i == 1 && j == 1)
                continue;
            float w = dx[i + 1] - dx[i], h = dy[j + 1] - dy[j];
            if (w <= 0 || h <= 0)
                continue;
            Add(new Item(layer, t, null, null, new Rect(sx[i], sy[j], sx[i + 1] - sx[i], sy[j + 1] - sy[j]),
                new Rect(dx[i], dy[j], w, h), tint));
        }
    }

    void Add(in Item item)
    {
        if (newSegment)
        {
            segments.Add((items.Count, CurrentClip));
            newSegment = false;
        }
        items.Add(item);
    }

    // A rectangle in GUI units as whole pixels.
    Rect Snap(Rect r)
    {
        float left = MathF.Round(r.X * scale), top = MathF.Round(r.Y * scale);
        float right = MathF.Round(r.Right * scale), bottom = MathF.Round(r.Bottom * scale);
        return new Rect(left, top, MathF.Max(0, right - left), MathF.Max(0, bottom - top));
    }

    /// <summary>Draws what was recorded on a frame, clip by clip and layer by layer, within the frame's own scissor,
    /// which it leaves as it was; then forgets it. A kept error is thrown instead.</summary>
    internal void Emit(Frame target)
    {
        var outer = target.Scissor;
        try
        {
            if (failure != null)
                throw failure;
            for (int s = 0; s < segments.Count; s++)
            {
                int start = segments[s].Start;
                int end = s + 1 < segments.Count ? segments[s + 1].Start : items.Count;
                Rect? clip = segments[s].Clip;
                if (clip is { } inner && outer is { } game)
                    clip = game.Intersect(inner) ?? new Rect(inner.X, inner.Y, 0, 0);
                else
                    clip ??= outer;
                if (clip is { Width: <= 0 } or { Height: <= 0 })
                    continue;
                target.Scissor = clip;
                for (var layer = Layer.Box; layer < Layer.Text; layer++)
                    for (int i = start; i < end; i++)
                    {
                        var item = items[i];
                        if (item.Layer == layer)
                            target.DrawTexture(item.Texture!, item.Source, item.Dest, 0, default, item.Color);
                    }
                EmitText(target, start, end);
            }
        }
        finally
        {
            target.Scissor = outer;
            Clear();
        }
    }

    // Draws a clip's text font by font, each font's in the order it came: text in one panel does not overlap, and so
    // labels in one font and buttons in another cost a draw call each, not one per change of font.
    void EmitText(Frame target, int start, int end)
    {
        fonts.Clear();
        for (int i = start; i < end; i++)
            if (items[i].Font is { } font && !fonts.Contains(font))
                fonts.Add(font);
        foreach (var font in fonts)
            for (int i = start; i < end; i++)
            {
                var item = items[i];
                if (ReferenceEquals(item.Font, font))
                    target.DrawText(font, item.Text!, new Vector2(item.Dest.X, item.Dest.Y), item.Color);
            }
    }
}
