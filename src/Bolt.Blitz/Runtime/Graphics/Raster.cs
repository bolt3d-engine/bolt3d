namespace Bolt.Blitz;

/// <summary>A rectangle of whole pixels to fill: what <see cref="Raster"/> produces. Lines and ovals give 1-pixel-high
/// runs (or 1-pixel-wide ones for the steep parts of a line), rectangles give their fills.</summary>
internal readonly record struct RasterRect(int X, int Y, int Width, int Height);

/// <summary>A clipping rectangle in canvas pixels, right and bottom exclusive (a Win32 RECT, as gxCanvas keeps its
/// viewport).</summary>
internal readonly record struct ClipRect(int Left, int Top, int Right, int Bottom)
{
    internal int Width => Right - Left;
    internal int Height => Bottom - Top;
    internal bool IsEmpty => Right <= Left || Bottom <= Top;
    internal bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;
}

/// <summary>A blit after clipping: where it lands on the destination and the rectangle of the source it copies (same
/// size).</summary>
internal readonly record struct BlitRects(RasterRect Dest, RasterRect Source);

/// <summary>Where a drawing command lands on a canvas: its origin and its viewport (gxCanvas origin_x/y and viewport).</summary>
internal readonly record struct DrawArea(int OriginX, int OriginY, ClipRect Viewport);

/// <summary>The pixel rules of Blitz's 2D primitives, ported literally from gxruntime/gxcanvas.cpp (plot, line, rect, oval,
/// setViewport and the static clip), with its 32-bit integer and single-precision float arithmetic. Every method takes
/// user coordinates, adds the origin, and appends to <c>output</c> the rectangles to fill, already clipped to the
/// viewport, so a caller draws them as they are (GPU quads or writes into a CPU copy) without a scissor. Pure: no window.
///
/// Arithmetic is unchecked like the C++ (x+w wraps, and a wrapped rectangle is empty). Where the C++ would fault or loop
/// for ever on wrapped values (int.MinValue / -1 in the line clip, a clip that never settles) this draws nothing.</summary>
internal static class Raster
{
    /// <summary>The line clip settles in at most four moves for real lines; wrapped coordinates can make it cycle.</summary>
    const int MaxClipSteps = 64;

    /// <summary>gxCanvas::setViewport: the rectangle clipped to the canvas; empty (0,0,0,0) when nothing of it is inside.</summary>
    internal static ClipRect Viewport(int x, int y, int width, int height, int canvasWidth, int canvasHeight)
    {
        var r = Make(x, y, width, height);
        return Clip(new ClipRect(0, 0, canvasWidth, canvasHeight), ref r) ? r : default;
    }

    /// <summary>gxCanvas::plot.</summary>
    internal static void Plot(int x, int y, in DrawArea area, List<RasterRect> output)
    {
        unchecked
        {
            x += area.OriginX;
            y += area.OriginY;
        }
        if (area.Viewport.Contains(x, y))
            output.Add(new RasterRect(x, y, 1, 1));
    }

    /// <summary>gxCanvas::line: Cohen-Sutherland clip against the viewport with integer division, then Bresenham with both
    /// ends drawn; a line that is (or is clipped to) one point goes through setPixel, which adds the origin again.</summary>
    internal static void Line(int x0, int y0, int x1, int y1, in DrawArea area, List<RasterRect> output)
    {
        unchecked
        {
            x0 += area.OriginX; y0 += area.OriginY;
            x1 += area.OriginX; y1 += area.OriginY;

            var vp = area.Viewport;
            int cx0 = vp.Left, cx1 = vp.Right - 1, cy0 = vp.Top, cy1 = vp.Bottom - 1;

            for (var step = 0; ; step++)
            {
                if (step == MaxClipSteps)
                    return;
                int clip0 = 0, clip1 = 0;
                if (y0 > cy1) clip0 |= 1; else if (y0 < cy0) clip0 |= 2;
                if (x0 > cx1) clip0 |= 4; else if (x0 < cx0) clip0 |= 8;
                if (y1 > cy1) clip1 |= 1; else if (y1 < cy0) clip1 |= 2;
                if (x1 > cx1) clip1 |= 4; else if (x1 < cx0) clip1 |= 8;

                if ((clip0 | clip1) == 0) break;      // draw the line
                if ((clip0 & clip1) != 0) return;     // outside

                if ((clip0 & 1) == 1) { x0 = x0 + Div((x1 - x0) * (cy1 - y0), y1 - y0); y0 = cy1; continue; }
                if ((clip0 & 2) == 2) { x0 = x0 + Div((x1 - x0) * (cy0 - y0), y1 - y0); y0 = cy0; continue; }
                if ((clip0 & 4) == 4) { y0 = y0 + Div((y1 - y0) * (cx1 - x0), x1 - x0); x0 = cx1; continue; }
                if ((clip0 & 8) == 8) { y0 = y0 + Div((y1 - y0) * (cx0 - x0), x1 - x0); x0 = cx0; continue; }

                if ((clip1 & 1) == 1) { x1 = x0 + Div((x1 - x0) * (cy1 - y0), y1 - y0); y1 = cy1; continue; }
                if ((clip1 & 2) == 2) { x1 = x0 + Div((x1 - x0) * (cy0 - y0), y1 - y0); y1 = cy0; continue; }
                if ((clip1 & 4) == 4) { y1 = y0 + Div((y1 - y0) * (cx1 - x0), x1 - x0); x1 = cx1; continue; }
                if ((clip1 & 8) == 8) { y1 = y0 + Div((y1 - y0) * (cx0 - x0), x1 - x0); x1 = cx0; continue; }
            }

            int dx = x1 - x0, dy = y1 - y0;
            if ((dx | dy) == 0)
            {
                Plot(x0, y0, area, output);   // setPixel: origin added a second time, viewport checked
                return;
            }

            int sx, sy, ax, ay;
            if (dx >= 0) { sx = 1; ax = dx; } else { sx = -1; ax = -dx; }
            if (dy >= 0) { sy = 1; ay = dy; } else { sy = -1; ay = -dy; }

            var runs = new RunBuilder(output, vp);
            if (ax > ay)
            {
                int ddf = -ax, sadj = ax + ax, padj = ay + ay;
                while (ax-- >= 0)
                {
                    runs.Add(x0, y0);
                    x0 += sx; ddf += padj; if (ddf >= 0) { y0 += sy; ddf -= sadj; }
                }
            }
            else
            {
                int ddf = -ay, sadj = ay + ay, padj = ax + ax;
                while (ay-- >= 0)
                {
                    runs.Add(x0, y0);
                    y0 += sy; ddf += padj; if (ddf >= 0) { x0 += sx; ddf -= sadj; }
                }
            }
            runs.End();
        }
    }

    /// <summary>gxCanvas::rect: solid fills [x,x+w) x [y,y+h); an outline is four 1-pixel fills inside that rectangle
    /// (top, left, right, bottom, each clipped). Nothing when the clipped rectangle is empty.</summary>
    internal static void Rect(int x, int y, int width, int height, bool solid, in DrawArea area, List<RasterRect> output)
    {
        unchecked
        {
            x += area.OriginX;
            y += area.OriginY;
            var vp = area.Viewport;
            var dest = Make(x, y, width, height);
            if (!Clip(vp, ref dest))
                return;
            if (solid)
            {
                Add(output, dest);
                return;
            }
            ClipAdd(output, vp, Make(x, y, width, 1));
            ClipAdd(output, vp, Make(x, y, 1, height));
            ClipAdd(output, vp, Make(x + width - 1, y, 1, height));
            ClipAdd(output, vp, Make(x, y + height - 1, width, 1));
        }
    }

    /// <summary>gxCanvas::oval, in single-precision floats as the C++: centre (x + w/2 + 0.5, y + h/2 - 0.5), row half-width
    /// sqrt(rsq - dy*dy) * w/h. Solid: each clipped row from floor(cx - hw) to floor(cx + hw), right exclusive. Outline: from
    /// the middle row outwards, each row joins the previous row's ends to its own, at least one pixel each side.</summary>
    internal static void Oval(int x1, int y1, int width, int height, bool solid, in DrawArea area, List<RasterRect> output)
    {
        unchecked
        {
            x1 += area.OriginX;
            y1 += area.OriginY;
            var vp = area.Viewport;
            var dest = Make(x1, y1, width, height);
            if (!Clip(vp, ref dest))
                return;

            float xr = width * .5f, yr = height * .5f, ar = (float)width / height;
            float cx = x1 + xr + .5f, cy = y1 + yr - .5f, rsq = yr * yr, y;

            if (solid)
            {
                y = dest.Top - cy;
                for (int t = dest.Top; t < dest.Bottom; ++y, ++t)
                {
                    float x = MathF.Sqrt(rsq - y * y) * ar;
                    int xa = (int)MathF.Floor(cx - x), xb = (int)MathF.Floor(cx + x);
                    if (xb <= xa || xa >= vp.Right || xb <= vp.Left)
                        continue;
                    int left = xa < vp.Left ? vp.Left : xa, right = xb > vp.Right ? vp.Right : xb;
                    output.Add(new RasterRect(left, t, right - left, 1));
                }
                return;
            }

            int hh = (int)MathF.Floor(cy);

            // Top half, downwards from the top row (one row above when the top was clipped, so the joins stay right).
            int pXa = (int)cx, pXb = pXa;
            int row = dest.Top;
            y = row - cy;
            if (dest.Top > y1) { --row; --y; }
            for (; row <= hh && row < vp.Bottom; ++y, ++row)   // rows below the viewport cannot show
                OutlineRow(row, y, ref pXa, ref pXb);

            // Bottom half, upwards from the bottom row.
            pXa = pXb = (int)cx;
            row = dest.Bottom - 1;
            y = row - cy;
            if (dest.Bottom < y1 + height) { ++row; ++y; }
            for (; row > hh && row >= vp.Top; --y, --row)      // rows above the viewport cannot show
                OutlineRow(row, y, ref pXa, ref pXb);

            void OutlineRow(int t, float dy, ref int prevXa, ref int prevXb)
            {
                float x = MathF.Sqrt(rsq - dy * dy) * ar;
                int xa = (int)MathF.Floor(cx - x), xb = (int)MathF.Floor(cx + x);
                var r1 = new ClipRect(xa, t, prevXa, t + 1);
                if (r1.Right <= r1.Left) r1 = r1 with { Right = r1.Left + 1 };
                ClipAdd(output, vp, r1);
                var r2 = new ClipRect(prevXb, t, xb, t + 1);
                if (r2.Left >= r2.Right) r2 = r2 with { Left = r2.Right - 1 };
                ClipAdd(output, vp, r2);
                prevXa = xa;
                prevXb = xb;
            }
        }
    }

    /// <summary>gxCanvas::blit's rectangles: the source rectangle (srcX, srcY, width, height) of a canvas with handle
    /// (srcHandleX, srcHandleY) and size srcWidth x srcHeight, drawn at (x, y) of a destination with <paramref name="dest"/>'s
    /// origin and viewport. The top-left lands at x + origin - handle; the destination is cut to the viewport (moving the
    /// source with it), then the source to the source's size (moving the destination with it). False when nothing is left,
    /// and also when wrapped 32-bit arithmetic left a rectangle that is not inside the viewport or the source (where the
    /// C++ would blit out of bounds): nothing else clips the result, so this guard keeps every blit in bounds.</summary>
    internal static bool Blit(int x, int y, int srcX, int srcY, int width, int height, in DrawArea dest,
        int srcHandleX, int srcHandleY, int srcWidth, int srcHeight, out BlitRects rects)
    {
        rects = default;
        unchecked
        {
            x += dest.OriginX - srcHandleX;
            y += dest.OriginY - srcHandleY;
        }
        var d = Make(x, y, width, height);
        var s = Make(srcX, srcY, width, height);
        if (!Clip(dest.Viewport, ref d, ref s) || !Clip(new ClipRect(0, 0, srcWidth, srcHeight), ref s, ref d))
            return false;
        if (!Inside(d, dest.Viewport) || !Inside(s, new ClipRect(0, 0, srcWidth, srcHeight)) || d.Width != s.Width ||
            d.Height != s.Height)
            return false;
        rects = new BlitRects(new RasterRect(d.Left, d.Top, d.Width, d.Height), new RasterRect(s.Left, s.Top, s.Width, s.Height));
        return true;
    }

    /// <summary>bbgraphics.cpp tile(): the positions, in the coordinates <see cref="Blit"/> takes, at which a
    /// <paramref name="width"/> x <paramref name="height"/> frame with handle (handleX, handleY) is drawn to cover the
    /// viewport of <paramref name="dest"/>, the pattern shifted by (x, y) with a positive modulo (so negative offsets
    /// scroll the same way). Row by row, top to bottom, left to right.</summary>
    internal static void Tile(int x, int y, in DrawArea dest, int handleX, int handleY, int width, int height,
        List<(int X, int Y)> output)
    {
        if (width <= 0 || height <= 0 || dest.Viewport.IsEmpty)
            return;
        unchecked
        {
            var dx = dest.Viewport.Left - dest.OriginX + handleX;
            var dy = dest.Viewport.Top - dest.OriginY + handleY;
            x -= dx;
            y -= dy;
            dx += x >= 0 ? x % width : width - (-x % width);
            dy += y >= 0 ? y % height : height - (-y % height);
            int vpWidth = dest.Viewport.Width, vpHeight = dest.Viewport.Height;
            for (long ty = -height; ty < vpHeight; ty += height)
                for (long tx = -width; tx < vpWidth; tx += width)
                    output.Add(((int)tx + dx, (int)ty + dy));
        }
    }

    /// <summary>The static clip(viewport, d, s) of gxcanvas.cpp: like <see cref="Clip(in ClipRect, ref ClipRect)"/>, and
    /// every edge moved on d moves the same edge of s by the same amount.</summary>
    static bool Clip(in ClipRect viewport, ref ClipRect d, ref ClipRect s)
    {
        if (d.Right <= d.Left || d.Bottom <= d.Top || d.Left >= viewport.Right || d.Right <= viewport.Left ||
            d.Top >= viewport.Bottom || d.Bottom <= viewport.Top)
            return false;
        unchecked
        {
            int dl = d.Left, dt = d.Top, dr = d.Right, db = d.Bottom;
            int sl = s.Left, st = s.Top, sr = s.Right, sb = s.Bottom;
            int delta;
            if ((delta = viewport.Left - dl) > 0) { dl += delta; sl += delta; }
            if ((delta = viewport.Right - dr) < 0) { dr += delta; sr += delta; }
            if ((delta = viewport.Top - dt) > 0) { dt += delta; st += delta; }
            if ((delta = viewport.Bottom - db) < 0) { db += delta; sb += delta; }
            d = new ClipRect(dl, dt, dr, db);
            s = new ClipRect(sl, st, sr, sb);
        }
        return true;
    }

    static bool Inside(in ClipRect r, in ClipRect bounds) =>
        !r.IsEmpty && r.Left >= bounds.Left && r.Top >= bounds.Top && r.Right <= bounds.Right && r.Bottom <= bounds.Bottom;

    /// <summary>The C++ Rect(x,y,w,h) constructor: right = x+w, bottom = y+h, wrapping.</summary>
    static ClipRect Make(int x, int y, int width, int height) => unchecked(new(x, y, x + width, y + height));

    /// <summary>The static clip(viewport, d) of gxcanvas.cpp: false when d is empty or wholly outside, else d is cut to it.</summary>
    static bool Clip(in ClipRect viewport, ref ClipRect d)
    {
        if (d.Right <= d.Left || d.Bottom <= d.Top || d.Left >= viewport.Right || d.Right <= viewport.Left ||
            d.Top >= viewport.Bottom || d.Bottom <= viewport.Top)
            return false;
        d = new ClipRect(Math.Max(d.Left, viewport.Left), Math.Max(d.Top, viewport.Top),
            Math.Min(d.Right, viewport.Right), Math.Min(d.Bottom, viewport.Bottom));
        return true;
    }

    static void ClipAdd(List<RasterRect> output, in ClipRect viewport, ClipRect r)
    {
        if (Clip(viewport, ref r))
            Add(output, r);
    }

    static void Add(List<RasterRect> output, in ClipRect r) => output.Add(new RasterRect(r.Left, r.Top, r.Width, r.Height));

    /// <summary>C++ integer division, except that int.MinValue / -1 (a fault there) wraps instead of throwing.</summary>
    static int Div(int a, int b) => b == -1 ? unchecked(-a) : a / b;

    /// <summary>Merges the pixels of a line, given in drawing order, into horizontal or vertical runs.</summary>
    struct RunBuilder(List<RasterRect> output, ClipRect viewport)
    {
        int x, y, width, height;   // the open run; width 0 = none

        internal void Add(int px, int py)
        {
            if (!viewport.Contains(px, py))
                return;   // cannot happen after the clip; kept so the output is always inside
            if (width > 0)
            {
                if (height == 1 && py == y && (px == x - 1 || px == x + width))
                {
                    if (px < x) x = px;
                    width++;
                    return;
                }
                if (width == 1 && px == x && (py == y - 1 || py == y + height))
                {
                    if (py < y) y = py;
                    height++;
                    return;
                }
                End();
            }
            (x, y, width, height) = (px, py, 1, 1);
        }

        internal void End()
        {
            if (width > 0)
                output.Add(new RasterRect(x, y, width, height));
            width = 0;
        }
    }
}
