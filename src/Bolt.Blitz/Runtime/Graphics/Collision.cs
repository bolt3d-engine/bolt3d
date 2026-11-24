namespace Bolt.Blitz;

/// <summary>A frame's collision bit mask (gxCanvas cm_mask): one bit per pixel, set where the pixel's RGB differs from the
/// mask colour. Rows of 32-bit words, the leftmost pixel in the most significant bit, <see cref="Pitch"/> words a row (one
/// more than the pixels need, as the C++ allocates). Bits past the width are 0 (the C++ reads whatever lies past the
/// row; no result depends on them).</summary>
internal sealed class CollisionMask
{
    CollisionMask(int width, int height, int pitch, uint[] bits)
    {
        Width = width;
        Height = height;
        Pitch = pitch;
        Bits = bits;
    }

    internal int Width { get; }
    internal int Height { get; }
    internal int Pitch { get; }
    internal uint[] Bits { get; }

    /// <summary>The mask of <paramref name="width"/> x <paramref name="height"/> pixels (top row first) against the mask
    /// colour <paramref name="maskRgb"/> ($RRGGBB; alpha never counts).</summary>
    internal static CollisionMask Build(ReadOnlySpan<Color> pixels, int width, int height, int maskRgb)
    {
        var pitch = (width + 31) / 32 + 1;
        var bits = new uint[pitch * height];
        maskRgb &= 0xFFFFFF;
        for (var y = 0; y < height; y++)
        {
            var row = pixels.Slice(y * width, width);
            var line = y * pitch;
            for (var x = 0; x < width; x++)
            {
                var p = row[x];
                if (((p.R << 16) | (p.G << 8) | p.B) != maskRgb)
                    bits[line + (x >> 5)] |= 0x80000000u >> (x & 31);
            }
        }
        return new CollisionMask(width, height, pitch, bits);
    }

    /// <summary>The word at <paramref name="index"/>, or 0 outside the array (where the C++ reads past its buffer).</summary>
    internal uint Word(long index) => (ulong)index < (ulong)Bits.Length ? Bits[index] : 0;
}

/// <summary>The pixel-exact collision tests of gxruntime/gxcanvas.cpp (collide, rect_collide with solid = false), ported
/// word for word with their 32-bit unchecked arithmetic: the bounding boxes (handles subtracted, half-open) first, then the
/// bit masks over the overlap. Pure.</summary>
internal static class Collision
{
    static readonly uint[] Fwms = Masks(first: true);
    static readonly uint[] Lwms = Masks(first: false);

    /// <summary>FWMS[n]: the bits of pixels n..31 of a word; LWMS[n]: the bits of pixels 0..n.</summary>
    static uint[] Masks(bool first)
    {
        var m = new uint[32];
        for (var n = 0; n < 32; n++)
            m[n] = first ? 0xFFFFFFFFu >> n : ~(0x7FFFFFFFu >> n);
        return m;
    }

    /// <summary>gxCanvas::collide: true when a set pixel of <paramref name="a"/> drawn at (x1, y1) with handle (hx1, hy1)
    /// lies on a set pixel of <paramref name="b"/> drawn at (x2, y2) with handle (hx2, hy2).</summary>
    internal static bool Images(CollisionMask a, int x1, int y1, int hx1, int hy1, CollisionMask b, int x2, int y2, int hx2, int hy2)
    {
        unchecked
        {
            x1 -= hx1;
            x2 -= hx2;
            if (x1 + a.Width <= x2 || x1 >= x2 + b.Width)
                return false;
            y1 -= hy1;
            y2 -= hy2;
            if (y1 + a.Height <= y2 || y1 >= y2 + b.Height)
                return false;

            var i1 = a;
            var i2 = b;
            if (x1 > x2)   // "to keep me sane!"
            {
                (x1, x2) = (x2, x1);
                (y1, y2) = (y2, y1);
                (i1, i2) = (i2, i1);
            }
            int r1Left = x1, r1Top = y1, r1Right = x1 + i1.Width, r1Bottom = y1 + i1.Height;
            int r2Left = x2, r2Top = y2, r2Right = x2 + i2.Width, r2Bottom = y2 + i2.Height;
            var irLeft = r1Left > r2Left ? r1Left : r2Left;
            var irRight = r1Right < r2Right ? r1Right : r2Right;
            var irTop = r1Top > r2Top ? r1Top : r2Top;
            var irBottom = r1Bottom < r2Bottom ? r1Bottom : r2Bottom;

            long s1 = (long)(irTop - r1Top) * i1.Pitch;
            long s2 = (long)(irTop - r2Top) * i2.Pitch;
            var startx = irLeft - r1Left;
            var stopx = irRight - r1Left - 1;
            var shr = startx & 31;
            var shl = 32 - shr;
            var cnt = stopx / 32 - startx / 32;
            var lwm = Lwms[stopx & 31];
            if (Wrapped(irLeft, irTop, irRight, irBottom, i1, i2.Height, cnt))
                return false;

            s1 += startx / 32;
            for (var y = irTop; y < irBottom; ++y)
            {
                uint p = 0;
                long row1 = s1, row2 = s2;
                for (var x = 0; x < cnt; ++x)
                {
                    var n = i2.Word(row2++);
                    if ((((n >> shr) | p) & i1.Word(row1++)) != 0)
                        return true;
                    p = shl < 32 ? n << shl : 0;
                }
                if ((((i2.Word(row2) >> shr) | p) & i1.Word(row1) & lwm) != 0)
                    return true;
                s1 += i1.Pitch;
                s2 += i2.Pitch;
            }
            return false;
        }
    }

    /// <summary>True when 32-bit wrap-around (positions near int.MinValue or int.MaxValue) made an overlap larger than the
    /// masks, where the C++ would read far outside them: no collision, and no loop over billions of rows.</summary>
    static bool Wrapped(int left, int top, int right, int bottom, CollisionMask a, int otherHeight, int cnt) =>
        (long)bottom - top > Math.Min(a.Height, otherHeight) || (long)right - left > a.Width || cnt > a.Pitch;

    /// <summary>gxCanvas::rect_collide: true when a set pixel of <paramref name="mask"/> drawn at (x, y) with handle
    /// (hx, hy) lies in the rectangle (rx, ry, rw, rh). Degenerate rectangles behave as in the C++ (its word masks decide).</summary>
    internal static bool Rect(CollisionMask mask, int x, int y, int hx, int hy, int rx, int ry, int rw, int rh)
    {
        unchecked
        {
            x -= hx;
            if (x + mask.Width <= rx || x >= rx + rw)
                return false;
            y -= hy;
            if (y + mask.Height <= ry || y >= ry + rh)
                return false;

            int r1Left = x, r1Top = y, r1Right = x + mask.Width, r1Bottom = y + mask.Height;
            int r2Left = rx, r2Top = ry, r2Right = rx + rw, r2Bottom = ry + rh;
            var irLeft = r1Left > r2Left ? r1Left : r2Left;
            var irRight = r1Right < r2Right ? r1Right : r2Right;
            var irTop = r1Top > r2Top ? r1Top : r2Top;
            var irBottom = r1Bottom < r2Bottom ? r1Bottom : r2Bottom;

            long s1 = (long)(irTop - r1Top) * mask.Pitch;
            var startx = irLeft - r1Left;
            var stopx = irRight - r1Left - 1;
            var cnt = stopx / 32 - startx / 32;
            var fwm = Fwms[startx & 31];
            var lwm = Lwms[stopx & 31];
            if (Wrapped(irLeft, irTop, irRight, irBottom, mask, mask.Height, cnt))
                return false;
            if (cnt == 0)
            {
                fwm &= lwm;
                lwm = 0;
            }

            s1 += startx / 32;
            for (var h = irTop; h < irBottom; ++h)
            {
                var row = s1;
                if ((mask.Word(row) & fwm) != 0)
                    return true;
                for (var k = 1; k < cnt; ++k)
                    if (mask.Word(++row) != 0)
                        return true;
                if (lwm != 0 && (mask.Word(++row) & lwm) != 0)
                    return true;
                s1 += mask.Pitch;
            }
            return false;
        }
    }
}
