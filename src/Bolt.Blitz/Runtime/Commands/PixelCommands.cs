namespace Bolt.Blitz;

/// <summary>Pixel access of bbgraphics.cpp through the buffer's origin and viewport (gxCanvas::getPixel, setPixel):
/// ReadPixel, WritePixel, GetColor. Pixels are 0xAARRGGBB ints with alpha always $FF on reading. Reads come from the
/// canvas's CPU copy (read back from the GPU once after GPU drawing); writes go through <see cref="BlitzGraphics.Fill"/>,
/// so they land in that copy while it is valid. Values confirmed on Blitz3D 1.98 (Bolt.Blitz.SmokeTests DrawTests).</summary>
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
        var p = canvas.Pixels[y * canvas.Width + x];
        return Opaque | (p.R << 16) | (p.G << 8) | p.B;
    }

    [BlitzCommand] public static int ReadPixel(BlitzRuntime runtime, int x, int y, int buffer = 0)
    {
        var graphics = runtime.Graphics;
        return GetPixel(Buffer(graphics, buffer), x, y);
    }

    /// <summary>WritePixel: like Plot in the colour <paramref name="argb"/> (its alpha byte is dropped), on any buffer.</summary>
    [BlitzCommand] public static void WritePixel(BlitzRuntime runtime, int x, int y, int argb, int buffer = 0)
    {
        var graphics = runtime.Graphics;
        var canvas = Buffer(graphics, buffer);
        Raster.Plot(x, y, canvas.Area, graphics.Runs);
        graphics.Fill(canvas, graphics.Runs, argb);
    }

    /// <summary>GetColor: the drawing colour becomes the pixel at (x,y) of the current buffer (black outside the viewport).</summary>
    [BlitzCommand] public static void GetColor(BlitzRuntime runtime, int x, int y)
    {
        var graphics = runtime.Graphics;
        graphics.Color = GetPixel(graphics.Current, x, y);
    }
}
