using System.Numerics;

namespace Bolt;

/// <summary>Axis-aligned rectangle in pixels; origin top-left, Y down.</summary>
public readonly record struct Rect(float X, float Y, float Width, float Height)
{
    public float Left => X;
    public float Top => Y;
    public float Right => X + Width;
    public float Bottom => Y + Height;

    /// <summary>True when the point lies inside; the right and bottom edges are exclusive.</summary>
    public bool Contains(Vector2 p) => p.X >= Left && p.X < Right && p.Y >= Top && p.Y < Bottom;

    /// <summary>The overlapping area, or null when the rectangles do not overlap (touching edges do not count).</summary>
    public Rect? Intersect(Rect other)
    {
        float l = MathF.Max(Left, other.Left), t = MathF.Max(Top, other.Top);
        float r = MathF.Min(Right, other.Right), b = MathF.Min(Bottom, other.Bottom);
        if (r <= l || b <= t) return null;
        return new Rect(l, t, r - l, b - t);
    }
}
