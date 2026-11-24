namespace Bolt.Blitz;

/// <summary>The 2D primitives and the drawing area of bbgraphics.cpp: Plot, Line, Rect, Oval, Origin, Viewport. Each shape
/// is rasterised on the CPU with gxCanvas's own arithmetic (<see cref="Raster"/>) into whole-pixel rectangles, which
/// <see cref="BlitzGraphics.Fill"/> draws in the current colour; pixel for pixel as Blitz3D 1.98 (Bolt.Blitz.SmokeTests
/// DrawTests).</summary>
[BlitzCommands]
public static class DrawCommands
{
    [BlitzCommand] public static void Plot(BlitzRuntime runtime, int x, int y)
    {
        var (graphics, canvas) = Current(runtime);
        Raster.Plot(x, y, canvas.Area, graphics.Runs);
        graphics.Fill(canvas, graphics.Runs, graphics.Color);
    }

    [BlitzCommand] public static void Line(BlitzRuntime runtime, int x1, int y1, int x2, int y2)
    {
        var (graphics, canvas) = Current(runtime);
        Raster.Line(x1, y1, x2, y2, canvas.Area, graphics.Runs);
        graphics.Fill(canvas, graphics.Runs, graphics.Color);
    }

    [BlitzCommand] public static void Rect(BlitzRuntime runtime, int x, int y, int width, int height, int solid = 1)
    {
        var (graphics, canvas) = Current(runtime);
        Raster.Rect(x, y, width, height, solid != 0, canvas.Area, graphics.Runs);
        graphics.Fill(canvas, graphics.Runs, graphics.Color);
    }

    [BlitzCommand] public static void Oval(BlitzRuntime runtime, int x, int y, int width, int height, int solid = 1)
    {
        var (graphics, canvas) = Current(runtime);
        Raster.Oval(x, y, width, height, solid != 0, canvas.Area, graphics.Runs);
        graphics.Fill(canvas, graphics.Runs, graphics.Color);
    }

    static (BlitzGraphics, BlitzCanvas) Current(BlitzRuntime runtime)
    {
        var graphics = runtime.Graphics;
        return (graphics, graphics.Current);
    }

    /// <summary>Origin: added to the coordinates of later drawing on the current buffer (not Cls, Viewport, the fast
    /// pixel commands); SetBuffer resets it.</summary>
    [BlitzCommand] public static void Origin(BlitzRuntime runtime, int x, int y)
    {
        var canvas = runtime.Graphics.Current;
        canvas.OriginX = x;
        canvas.OriginY = y;
    }

    /// <summary>Viewport: the clip rectangle of the current buffer in its own pixels (not moved by Origin), cut to the
    /// buffer; one wholly outside it leaves nothing drawable (gxCanvas::setViewport). SetBuffer resets it.</summary>
    [BlitzCommand] public static void Viewport(BlitzRuntime runtime, int x, int y, int width, int height)
    {
        var canvas = runtime.Graphics.Current;
        canvas.Viewport = Raster.Viewport(x, y, width, height, canvas.Width, canvas.Height);
    }
}
