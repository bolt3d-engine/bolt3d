using System.Numerics;

namespace Bolt.Blitz;

/// <summary>Where a program's display of <paramref name="DisplayWidth"/> x <paramref name="DisplayHeight"/> pixels is drawn
/// in the window (<paramref name="Area"/>, in the window's physical pixels), and the mouse's way between the two.</summary>
internal readonly record struct DisplayFit(Rect Area, int DisplayWidth, int DisplayHeight)
{
    /// <summary>The display stretched over the whole window: a window is made the display's size, so only the desktop's
    /// scale stretches it.</summary>
    public static DisplayFit Stretched(Rect window, int displayWidth, int displayHeight) => new(window, displayWidth, displayHeight);

    /// <summary>The display as large as it fits with its shape kept, in the middle, on whole pixels: what is left of a
    /// screen of another shape stays black.</summary>
    public static DisplayFit Letterboxed(Rect screen, int displayWidth, int displayHeight)
    {
        var scale = Math.Min((double)screen.Width / displayWidth, (double)screen.Height / displayHeight);
        var width = Math.Max(1, (int)Math.Round(displayWidth * scale));
        var height = Math.Max(1, (int)Math.Round(displayHeight * scale));
        return new DisplayFit(new Rect(
            screen.X + MathF.Floor((screen.Width - width) / 2), screen.Y + MathF.Floor((screen.Height - height) / 2), width, height), displayWidth, displayHeight);
    }

    /// <summary>The display pixel under a position in the window; outside the display's area it is beyond its edges.</summary>
    public (int X, int Y) ToDisplay(Vector2 position) => (
        (int)MathF.Floor((position.X - Area.X) * DisplayWidth / Area.Width),
        (int)MathF.Floor((position.Y - Area.Y) * DisplayHeight / Area.Height));

    /// <summary>The position in the window of the middle of a display pixel, so that <see cref="ToDisplay"/> gives the
    /// same pixel back whatever the scale.</summary>
    public Vector2 ToWindow(int x, int y) => new(
        Area.X + (x + 0.5f) * Area.Width / DisplayWidth,
        Area.Y + (y + 0.5f) * Area.Height / DisplayHeight);
}
