using Bolt.Scene.Geom;

namespace Bolt.Scene.Loading;

/// <summary>
/// The polygon geometry of the <c>.obj</c> loader (<see cref="LoaderObj"/>): a face's normal, and its cut into triangles.
/// </summary>
/// <remarks>
/// Faces are cut by ear clipping on their own plane, so a concave polygon (Blender exports them uncut by default) comes
/// out inside its outline. What ear clipping cannot finish, a fan from the first corner takes over; that bounds the work
/// on hostile files: a face of more than <see cref="MaxEarClipCorners"/> corners goes to the fan at once, and the point
/// tests of one face are limited to <c>4 * n * n</c>.
/// </remarks>
internal static class ObjPolygon
{
    /// <summary>The most corners a face may have to be ear clipped; a larger one is cut as a fan.</summary>
    public const int MaxEarClipCorners = 1024;

    /// <summary>The point tests ear clipping may make for a face of <paramref name="n"/> corners.</summary>
    static long Budget(int n) => 4L * n * n;

    /// <summary>Newell's normal of the polygon: not unit length (its length is twice the area), and for a triangle equal
    /// to <c>(v1 - v0) x (v2 - v0)</c>, so it points to Blitz3D's front side of a triangle wound the same way.</summary>
    public static BVector Normal(ReadOnlySpan<BVector> corners)
    {
        BVector sum = default;
        for (var k = 0; k < corners.Length; k++)
        {
            var (a, b) = (corners[k], corners[(k + 1) % corners.Length]);
            sum.X += (a.Y - b.Y) * (a.Z + b.Z);
            sum.Y += (a.Z - b.Z) * (a.X + b.X);
            sum.Z += (a.X - b.X) * (a.Y + b.Y);
        }
        return sum;
    }

    /// <summary>Cuts the polygon into triangles, added to <paramref name="into"/> as indices into
    /// <paramref name="corners"/>, each wound as the polygon is. Triangles of an area of
    /// <see cref="BGeom.Epsilon"/> or less are dropped.</summary>
    public static void Triangulate(ReadOnlySpan<BVector> corners, List<(int A, int B, int C)> into)
    {
        var n = corners.Length;
        if (n < 3) return;
        if (n == 3 || n > MaxEarClipCorners || !TryEarClip(corners, into))
            Fan(corners, into);
    }

    /// <summary>Whether a triangle has an area above <see cref="BGeom.Epsilon"/>.</summary>
    static bool HasArea(BVector a, BVector b, BVector c) => (b - a).Cross(c - a).Length() * 0.5f > BGeom.Epsilon;

    static void Fan(ReadOnlySpan<BVector> corners, List<(int A, int B, int C)> into)
    {
        for (var k = 1; k + 1 < corners.Length; k++)
            if (HasArea(corners[0], corners[k], corners[k + 1]))
                into.Add((0, k, k + 1));
    }

    /// <summary>Ear clipping; false (with <paramref name="into"/> as it was) when it cannot finish.</summary>
    static bool TryEarClip(ReadOnlySpan<BVector> corners, List<(int A, int B, int C)> into)
    {
        var n = corners.Length;
        var normal = Normal(corners);
        var length = normal.Length();
        if (!float.IsFinite(length) || length <= BGeom.Epsilon) return false;   // corners on a line, or a self-cancelling outline

        // the plane's own 2D: drop the axis the normal points along most, keeping the turning direction (u, v cyclic)
        var axis = MathF.Abs(normal.X) >= MathF.Abs(normal.Y) && MathF.Abs(normal.X) >= MathF.Abs(normal.Z) ? 0
            : MathF.Abs(normal.Y) >= MathF.Abs(normal.Z) ? 1 : 2;
        var side = normal[axis] > 0 ? 1f : -1f;   // the sign a convex corner's turn has in (u, v)
        var u = new float[n];
        var v = new float[n];
        for (var k = 0; k < n; k++)
        {
            u[k] = corners[k][(axis + 1) % 3];
            v[k] = corners[k][(axis + 2) % 3];
        }

        float Turn(int a, int b, int c) => side * ((u[b] - u[a]) * (v[c] - v[a]) - (v[b] - v[a]) * (u[c] - u[a]));

        // true when point p is inside or on the edge of triangle a, b, c (which turns the way side says)
        bool Inside(int p, int a, int b, int c) =>
            Turn(a, b, p) >= 0 && Turn(b, c, p) >= 0 && Turn(c, a, p) >= 0;

        bool SamePlace(int p, int q) => u[p] == u[q] && v[p] == v[q];

        var ring = new List<int>(n);
        for (var k = 0; k < n; k++) ring.Add(k);
        var made = new List<(int, int, int)>(n - 2);
        var budget = Budget(n);
        var at = 0;
        var tries = 0;   // corners looked at since the last clip
        while (ring.Count > 3)
        {
            if (tries >= ring.Count) return false;   // no ear anywhere: not a simple polygon
            var count = ring.Count;
            at %= count;
            int prev = ring[(at + count - 1) % count], cur = ring[at], next = ring[(at + 1) % count];
            var turn = Turn(prev, cur, next);
            var clip = false;
            if (turn <= 0)
            {
                // a reflex corner is never an ear; one on a straight line has no area and is simply dropped
                clip = turn == 0;
                if (clip) ring.RemoveAt(at);
            }
            else
            {
                var ear = true;
                foreach (var other in ring)
                {
                    if (other == prev || other == cur || other == next) continue;
                    if (SamePlace(other, prev) || SamePlace(other, cur) || SamePlace(other, next)) continue;
                    if (--budget < 0) return false;
                    if (Inside(other, prev, cur, next))
                    {
                        ear = false;
                        break;
                    }
                }
                if (ear)
                {
                    made.Add((prev, cur, next));
                    ring.RemoveAt(at);
                    clip = true;
                }
            }
            if (clip) tries = 0;
            else
            {
                tries++;
                at++;
            }
        }
        made.Add((ring[0], ring[1], ring[2]));
        foreach (var (a, b, c) in made)
            if (HasArea(corners[a], corners[b], corners[c]))
                into.Add((a, b, c));
        return true;
    }
}
