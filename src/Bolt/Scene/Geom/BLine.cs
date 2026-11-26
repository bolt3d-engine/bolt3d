namespace Bolt.Scene.Geom;

/// <summary>Blitz3D's <c>Line</c> (blitz3d/geom.h): origin <see cref="O"/> and direction <see cref="D"/>, ported
/// line by line in single precision. The points of the line are <c>O + D * t</c>; for a swept sphere, t runs from 0
/// (start) to 1 (end).</summary>
internal readonly struct BLine(BVector o, BVector d)
{
    public readonly BVector O = o, D = d;

    /// <summary>C++ <c>Line + Vector</c>: the line moved by <paramref name="q"/>.</summary>
    public static BLine operator +(BLine l, BVector q) => new(l.O + q, l.D);

    /// <summary>C++ <c>Line - Vector</c>: the line moved by -<paramref name="q"/>.</summary>
    public static BLine operator -(BLine l, BVector q) => new(l.O - q, l.D);

    /// <summary>C++ <c>Line * float</c>: the point at parameter <paramref name="q"/>.</summary>
    public static BVector operator *(BLine l, float q) => l.O + l.D * q;

    /// <summary>C++ <c>Transform * Line</c>: the origin transformed, and the direction from it to the transformed
    /// end (<c>t*(o+d) - t*o</c>, not <c>t.m*d</c>).</summary>
    public static BLine operator *(BTransform t, BLine q)
    {
        var o = t * q.O;
        return new BLine(o, t * (q.O + q.D) - o);
    }

    /// <summary>The point of the line nearest to <paramref name="q"/>.</summary>
    public BVector Nearest(BVector q) => O + D * (D.Dot(q - O) / D.Dot(D));

    public override string ToString() => $"{O} + {D}t";
}
