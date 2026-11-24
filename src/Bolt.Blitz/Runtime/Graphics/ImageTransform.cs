namespace Bolt.Blitz;

/// <summary>The pixels a transform reads (a gxCanvas seen through getPixel): width x height pixels top row first, with the
/// canvas's origin and viewport applied, and the mask colour answered outside the viewport.</summary>
internal readonly record struct TransformSource(Color[] Pixels, int Width, int Height, int OriginX, int OriginY,
    ClipRect Viewport, int MaskRgb)
{
    /// <summary>A whole canvas with no origin.</summary>
    internal TransformSource(Color[] pixels, int width, int height, int maskRgb)
        : this(pixels, width, height, 0, 0, new ClipRect(0, 0, width, height), maskRgb)
    {
    }

    /// <summary>gxCanvas::getPixel: $RRGGBB at (x, y) plus the origin; the mask colour outside the viewport.</summary>
    internal int Get(int x, int y)
    {
        unchecked
        {
            x += OriginX;
            y += OriginY;
        }
        if (!Viewport.Contains(x, y))
            return MaskRgb & 0xFFFFFF;
        var p = Pixels[y * Width + x];
        return (p.R << 16) | (p.G << 8) | p.B;
    }
}

/// <summary>The result of a transform: a new canvas's pixels and the handle the source gives it.</summary>
internal readonly record struct TransformResult(Color[] Pixels, int Width, int Height, int HandleX, int HandleY);

/// <summary>bbgraphics.cpp tformCanvas and its bilinear getPixel, ported literally in single-precision floats: the new
/// canvas is the bounding box (floor/ceil) of the four corners transformed about the handle; its handle is (-minx, -miny);
/// every pixel centre is mapped back through the inverse matrix and sampled from the source, bilinear (four taps, pixels
/// outside the source give the mask colour, rounded by adding .5 and truncating) or nearest. A singular matrix divides by
/// zero into infinities and NaN as the C++ does; a NaN converted to int is 0, as Blitz3D 1.98 shows. Pure.</summary>
internal static class ImageTransform
{
    /// <summary>The size of the transformed bounding box and its handle, without sampling: (0, 0) sizes mean an empty box
    /// (Blitz3D then fails to make the canvas and crashes).</summary>
    internal static (long Width, long Height, int HandleX, int HandleY) Bounds(int width, int height, float a, float b,
        float c, float d, int handleX, int handleY)
    {
        Box(width, height, a, b, c, d, handleX, handleY, out var minx, out var miny, out var maxx, out var maxy);
        return (Size(maxx - minx), Size(maxy - miny), (int)-minx, (int)-miny);
    }

    /// <summary>tformCanvas(source, m, handleX, handleY) with m[0][0] = a, m[1][0] = b, m[0][1] = c, m[1][1] = d (the
    /// arguments of TFormImage). The size must have been checked with <see cref="Bounds"/>.</summary>
    internal static TransformResult Apply(in TransformSource source, float a, float b, float c, float d, int handleX,
        int handleY, bool filter)
    {
        Box(source.Width, source.Height, a, b, c, d, handleX, handleY, out var minx, out var miny, out var maxx, out var maxy);
        int iw = (int)(maxx - minx), ih = (int)(maxy - miny);
        float dt = 1.0f / (a * d - b * c);
        float i00 = dt * d, i10 = -dt * b, i01 = -dt * c, i11 = dt * a;
        float ox = handleX, oy = handleY;
        var pixels = new Color[iw * ih];
        float vy = miny + .5f;
        for (var y = 0; y < ih; ++vy, ++y)
        {
            float vx = minx + .5f;
            for (var x = 0; x < iw; ++vx, ++x)
            {
                float qx = i00 * vx + i01 * vy;
                float qy = i10 * vx + i11 * vy;
                var rgb = filter
                    ? Bilinear(source, qx + ox, qy + oy)
                    : source.Get((int)MathF.Floor(qx + ox), (int)MathF.Floor(qy + oy));
                pixels[y * iw + x] = new Color((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            }
        }
        return new TransformResult(pixels, iw, ih, (int)-minx, (int)-miny);
    }

    /// <summary>RotateImage's matrix (bbRotateImage): the angle in degrees times -dtor in floats, then cos, -sin, sin, cos,
    /// each rounded to a float: clockwise on screen.</summary>
    internal static (float A, float B, float C, float D) Rotation(float degrees)
    {
        const float dtor = 0.0174532925199432957692369076848861f;
        var r = degrees * -dtor;
        float cos = (float)Math.Cos(r), sin = (float)Math.Sin(r);
        return (cos, -sin, sin, cos);
    }

    static void Box(int width, int height, float a, float b, float c, float d, int handleX, int handleY,
        out float minx, out float miny, out float maxx, out float maxy)
    {
        float ox = handleX, oy = handleY;
        float w = width, h = height;
        // corners tl, tr, br, bl about the handle, through vrot: x' = a x + c y, y' = b x + d y
        float x0 = a * -ox + c * -oy, y0 = b * -ox + d * -oy;
        float x1 = a * (w - ox) + c * -oy, y1 = b * (w - ox) + d * -oy;
        float x2 = a * (w - ox) + c * (h - oy), y2 = b * (w - ox) + d * (h - oy);
        float x3 = a * -ox + c * (h - oy), y3 = b * -ox + d * (h - oy);
        minx = MathF.Floor(Min(x0, x1, x2, x3));
        miny = MathF.Floor(Min(y0, y1, y2, y3));
        maxx = MathF.Ceiling(Max(x0, x1, x2, x3));
        maxy = MathF.Ceiling(Max(y0, y1, y2, y3));
    }

    /// <summary>A box side as the C++ int conversion gives it, kept wide so a caller can refuse a huge one; NaN is 0.</summary>
    static long Size(float side) => float.IsNaN(side) ? 0 : side >= 1e18f ? long.MaxValue : side <= -1e18f ? long.MinValue : (long)side;

    // vmin and vmax: comparisons in order, so a NaN corner is skipped the way the C++ skips it
    static float Min(float a, float b, float c, float d)
    {
        var t = a;
        if (b < t) t = b;
        if (c < t) t = c;
        if (d < t) t = d;
        return t;
    }

    static float Max(float a, float b, float c, float d)
    {
        var t = a;
        if (b > t) t = b;
        if (c > t) t = c;
        if (d > t) t = d;
        return t;
    }

    /// <summary>bbgraphics.cpp getPixel(canvas, float x, float y): the four pixels around (x - .5, y - .5) weighted.</summary>
    static int Bilinear(in TransformSource source, float x, float y)
    {
        x -= .5f;
        y -= .5f;
        float fx = MathF.Floor(x), fy = MathF.Floor(y);
        int ix = (int)fx, iy = (int)fy;
        fx = x - fx;
        fy = y - fy;
        int tl = source.Get(ix, iy);
        int tr = source.Get(unchecked(ix + 1), iy);
        int br = source.Get(unchecked(ix + 1), unchecked(iy + 1));
        int bl = source.Get(ix, unchecked(iy + 1));
        float w1 = (1 - fx) * (1 - fy), w2 = fx * (1 - fy), w3 = (1 - fx) * fy, w4 = fx * fy;
        float r = Red(tl) * w1 + Red(tr) * w2 + Red(bl) * w3 + Red(br) * w4;
        float g = Green(tl) * w1 + Green(tr) * w2 + Green(bl) * w3 + Green(br) * w4;
        float b = Blue(tl) * w1 + Blue(tr) * w2 + Blue(bl) * w3 + Blue(br) * w4;
        return unchecked(((int)(r + .5f) << 16) | ((int)(g + .5f) << 8) | (int)(b + .5f));
    }

    static int Red(int rgb) => (rgb >> 16) & 0xFF;
    static int Green(int rgb) => (rgb >> 8) & 0xFF;
    static int Blue(int rgb) => rgb & 0xFF;
}
