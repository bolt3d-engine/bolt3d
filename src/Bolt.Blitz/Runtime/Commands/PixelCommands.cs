namespace Bolt.Blitz;

/// <summary>Pixel access of bbgraphics.cpp: ReadPixel, WritePixel, GetColor through the buffer's origin and viewport
/// (gxCanvas::getPixel, setPixel); LockBuffer, UnlockBuffer and the fast commands, which ignore origin and viewport;
/// CopyPixel, CopyPixelFast, CopyRect; SaveBuffer and LoadBuffer. Pixels are 0xAARRGGBB ints with alpha always $FF on
/// reading, except in the buffer of a texture with an alpha channel (<see cref="BlitzCanvas.KeepsAlpha"/>), where
/// WritePixel and WritePixelFast keep the alpha given and the reads return it (Blitz3D 1.98's texture formats).
///
/// Reads come from the canvas's CPU copy (read back from the GPU once after GPU drawing); writes go through
/// <see cref="BlitzGraphics.Fill"/>, so they land in that copy while it is valid. LockBuffer and UnlockBuffer are hints:
/// a lock makes the CPU copy valid once, and the fast commands then index it directly; they work the same outside a lock
/// (where Blitz3D reads garbage or crashes). Fast coordinates outside the buffer raise "Pixel out of range" (Blitz3D's
/// manual requires valid ones; real Blitz3D reads or writes whatever memory they land on, see docs/blitz-differences.md).
/// Values confirmed on Blitz3D 1.98 (Bolt.Blitz.SmokeTests DrawTests and PixelTests).</summary>
[BlitzCommands]
public static class PixelCommands
{
    const int Opaque = unchecked((int)0xFF000000);

    /// <summary>The canvas of a buffer argument: 0 is the current buffer.</summary>
    static BlitzCanvas Buffer(BlitzGraphics graphics, int buffer) => buffer == 0 ? graphics.Current : graphics.Canvas(buffer);

    /// <summary>gxCanvas::getPixel: the pixel at (x,y) plus the origin, $FF alpha; the mask colour outside the viewport.</summary>
    static int GetPixel(BlitzCanvas canvas, int x, int y)
    {
        unchecked
        {
            x += canvas.OriginX;
            y += canvas.OriginY;
        }
        if (!canvas.Viewport.Contains(x, y))
            return canvas.MaskColor | Opaque;
        return Argb(canvas, canvas.Pixels[y * canvas.Width + x]);
    }

    static int Argb(Color p) => Opaque | (p.R << 16) | (p.G << 8) | p.B;

    /// <summary>A pixel as ReadPixel returns it from <paramref name="canvas"/>: its alpha only where the canvas keeps alpha.</summary>
    static int Argb(BlitzCanvas canvas, Color p) => canvas.KeepsAlpha ? (p.A << 24) | (p.R << 16) | (p.G << 8) | p.B : Argb(p);

    static Color ToColor(int argb) => new((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb, 255);

    [BlitzCommand] public static int ReadPixel(BlitzRuntime runtime, int x, int y, int buffer = 0)
    {
        var graphics = runtime.Graphics;
        return GetPixel(Buffer(graphics, buffer), x, y);
    }

    /// <summary>WritePixel: like Plot in the colour <paramref name="argb"/> (its alpha byte is dropped unless the buffer keeps
    /// alpha), on any buffer.</summary>
    [BlitzCommand] public static void WritePixel(BlitzRuntime runtime, int x, int y, int argb, int buffer = 0)
    {
        var graphics = runtime.Graphics;
        var canvas = Buffer(graphics, buffer);
        Raster.Plot(x, y, canvas.Area, graphics.Runs);
        graphics.Fill(canvas, graphics.Runs, argb, keepAlpha: canvas.KeepsAlpha);
    }

    /// <summary>GetColor: the drawing colour becomes the pixel at (x,y) of the current buffer (black outside the viewport).</summary>
    [BlitzCommand] public static void GetColor(BlitzRuntime runtime, int x, int y)
    {
        var graphics = runtime.Graphics;
        graphics.Color = GetPixel(graphics.Current, x, y);
    }

    // ----- locks and fast pixels -----

    [BlitzCommand] public static void LockBuffer(BlitzRuntime runtime, int buffer = 0) =>
        Buffer(runtime.Graphics, buffer).Surface.Lock();

    [BlitzCommand] public static void UnlockBuffer(BlitzRuntime runtime, int buffer = 0) =>
        Buffer(runtime.Graphics, buffer).Surface.Unlock();

    /// <summary>The index of (x, y) in the canvas's pixels: no origin, no viewport, "Pixel out of range" outside.</summary>
    static int FastIndex(BlitzCanvas canvas, int x, int y)
    {
        if ((uint)x >= (uint)canvas.Width || (uint)y >= (uint)canvas.Height)
            throw new BlitzRuntimeException("Pixel out of range");
        return y * canvas.Width + x;
    }

    [BlitzCommand] public static int ReadPixelFast(BlitzRuntime runtime, int x, int y, int buffer = 0)
    {
        var canvas = Buffer(runtime.Graphics, buffer);
        return Argb(canvas, canvas.Pixels[FastIndex(canvas, x, y)]);
    }

    [BlitzCommand] public static void WritePixelFast(BlitzRuntime runtime, int x, int y, int argb, int buffer = 0)
    {
        var canvas = Buffer(runtime.Graphics, buffer);
        var index = FastIndex(canvas, x, y);
        canvas.WritePixels(y, y + 1)[index] = canvas.KeepsAlpha ? ToColor(argb) with { A = (byte)(argb >>> 24) } : ToColor(argb);
    }

    // ----- copies -----

    /// <summary>CopyPixel (gxCanvas::copyPixel): both points take their buffer's origin and must lie in its viewport,
    /// otherwise nothing happens. Source buffer 0 is the current buffer. The alpha is kept between two buffers that keep
    /// alpha, else the pixel lands opaque (confirmed on Blitz3D 1.98).</summary>
    [BlitzCommand] public static void CopyPixel(BlitzRuntime runtime, int src_x, int src_y, int src_buffer, int dest_x,
        int dest_y, int dest_buffer = 0)
    {
        var graphics = runtime.Graphics;
        var source = Buffer(graphics, src_buffer);
        var dest = Buffer(graphics, dest_buffer);
        unchecked
        {
            dest_x += dest.OriginX;
            dest_y += dest.OriginY;
            src_x += source.OriginX;
            src_y += source.OriginY;
        }
        if (!dest.Viewport.Contains(dest_x, dest_y) || !source.Viewport.Contains(src_x, src_y))
            return;
        var keepAlpha = source.KeepsAlpha && dest.KeepsAlpha;
        var pixel = source.Pixels[src_y * source.Width + src_x];
        var argb = keepAlpha ? Argb(source, pixel) : Argb(pixel);
        graphics.Runs.Add(new RasterRect(dest_x, dest_y, 1, 1));
        graphics.Fill(dest, graphics.Runs, argb, keepAlpha);
    }

    /// <summary>CopyPixelFast: raw positions in both buffers, "Pixel out of range" outside either; alpha as CopyPixel.</summary>
    [BlitzCommand] public static void CopyPixelFast(BlitzRuntime runtime, int src_x, int src_y, int src_buffer, int dest_x,
        int dest_y, int dest_buffer = 0)
    {
        var graphics = runtime.Graphics;
        var source = Buffer(graphics, src_buffer);
        var dest = Buffer(graphics, dest_buffer);
        var from = FastIndex(source, src_x, src_y);
        var to = FastIndex(dest, dest_x, dest_y);
        var pixel = source.KeepsAlpha && dest.KeepsAlpha ? source.Pixels[from] : source.Pixels[from] with { A = 255 };
        dest.WritePixels(dest_y, dest_y + 1)[to] = pixel;
    }

    /// <summary>CopyRect (bbCopyRect, gxCanvas::blit solid): the source rectangle lands at (dest_x, dest_y) plus the
    /// destination's origin minus the SOURCE canvas's handle (non-zero for an image buffer); the source is not moved by
    /// its origin; clipped by the destination's viewport and the source's size. Overlaps within one buffer copy as if
    /// through a temporary. Buffers 0 are the current buffer.</summary>
    [BlitzCommand] public static void CopyRect(BlitzRuntime runtime, int source_x, int source_y, int width, int height,
        int dest_x, int dest_y, int src_buffer = 0, int dest_buffer = 0)
    {
        var graphics = runtime.Graphics;
        var source = Buffer(graphics, src_buffer);
        var dest = Buffer(graphics, dest_buffer);
        if (Raster.Blit(dest_x, dest_y, source_x, source_y, width, height, dest.Area, source.HandleX, source.HandleY,
                source.Width, source.Height, out var rects))
            graphics.CopyPixels(source, dest, rects);
    }

    // ----- files -----

    /// <summary>SaveBuffer (saveCanvas): the whole buffer as an uncompressed 24-bit BMP whatever the extension; 1, or 0 when
    /// the file cannot be written.</summary>
    [BlitzCommand] public static int SaveBuffer(BlitzRuntime runtime, int buffer, string bmpfile)
    {
        var canvas = runtime.Graphics.Canvas(buffer);
        return Save(runtime, canvas.Pixels, canvas.Width, canvas.Height, bmpfile);
    }

    /// <summary>Writes pixels as a BMP file (BlitzPath rules); 1, or 0 for a name that cannot be written.</summary>
    internal static int Save(BlitzRuntime runtime, ReadOnlySpan<Color> pixels, int width, int height, string file)
    {
        if (file.Length == 0)
            return 0;
        var bytes = BmpWriter.Encode(pixels, width, height);
        try
        {
            File.WriteAllBytes(BlitzPath.Resolve(runtime, file), bytes);
            return 1;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException
                                       or System.Security.SecurityException)
        {
            return 0;
        }
    }

    /// <summary>LoadBuffer (bbLoadBuffer): an image file (as LoadImage reads it) scaled to the buffer's size with the
    /// current TFormFilter setting, then copied solid at (0,0) through the viewport; the buffer's origin is left at (0,0).
    /// 1, or 0 when the file cannot be loaded.</summary>
    [BlitzCommand] public static int LoadBuffer(BlitzRuntime runtime, int buffer, string bmpfile)
    {
        var graphics = runtime.Graphics;
        var canvas = graphics.Canvas(buffer);
        var pixels = ImageCommands.Load(runtime, bmpfile, out var width, out var height);
        if (pixels is null)
            return 0;
        float a = canvas.Width / (float)width, d = canvas.Height / (float)height;
        var (w, h, _, _) = ImageTransform.Bounds(width, height, a, 0, 0, d, 0, 0);
        if (w < 1 || h < 1 || w * h > BlitzImage.MaxPixels)
            return 0;
        var scaled = ImageTransform.Apply(new TransformSource(pixels, width, height, 0), a, 0, 0, d, 0, 0, graphics.TFormFilter);
        canvas.OriginX = canvas.OriginY = 0;
        if (Raster.Blit(0, 0, 0, 0, scaled.Width, scaled.Height, canvas.Area, scaled.HandleX, scaled.HandleY, scaled.Width,
                scaled.Height, out var r))
        {
            var to = canvas.WritePixels(r.Dest.Y, r.Dest.Y + r.Dest.Height);
            for (var row = 0; row < r.Dest.Height; row++)
                scaled.Pixels.AsSpan((r.Source.Y + row) * scaled.Width + r.Source.X, r.Dest.Width)
                    .CopyTo(to.Slice((r.Dest.Y + row) * canvas.Width + r.Dest.X, r.Dest.Width));
        }
        return 1;
    }
}
