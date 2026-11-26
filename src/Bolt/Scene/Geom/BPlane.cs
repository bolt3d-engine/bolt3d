namespace Bolt.Scene.Geom;

/// <summary>Blitz3D's <c>Plane</c> (blitz3d/geom.h): normal <see cref="N"/> and offset <see cref="D"/>, so the
/// signed distance of a point q is <c>N.q + D</c>; ported line by line in single precision.</summary>
internal struct BPlane
{
    public BVector N;
    public float D;

    /// <summary>Normal/offset form (C++ <c>Plane(n,d)</c>).</summary>
    public BPlane(BVector n, float d)
    {
        N = n; D = d;
    }

    /// <summary>Point/normal form (C++ <c>Plane(p,n)</c>): through <paramref name="p"/> with normal
    /// <paramref name="n"/>, <c>d = -n.p</c>.</summary>
    public BPlane(BVector p, BVector n)
    {
        N = n; D = -n.Dot(p);
    }

    /// <summary>The plane of a triangle (C++ <c>Plane(v0,v1,v2)</c>): normal <c>(v1-v0) x (v2-v0)</c>
    /// normalized (NaN for a degenerate triangle).</summary>
    public BPlane(BVector v0, BVector v1, BVector v2)
    {
        N = (v1 - v0).Cross(v2 - v0).Normalized();
        D = -N.Dot(v0);
    }

    /// <summary>C++ unary <c>operator-</c>: the same plane facing the other way.</summary>
    public static BPlane operator -(BPlane p) => new(-p.N, -p.D);

    /// <summary>Where <paramref name="q"/> crosses the plane, as its parameter t.</summary>
    public readonly float TIntersect(BLine q) => -Distance(q.O) / N.Dot(q.D);

    /// <summary>Where <paramref name="q"/> crosses the plane.</summary>
    public readonly BVector Intersect(BLine q) => q * TIntersect(q);

    /// <summary>The line where this plane meets <paramref name="q"/>.</summary>
    public readonly BLine Intersect(BPlane q)
    {
        var lv = N.Cross(q.N).Normalized();
        return new BLine(q.Intersect(new BLine(Nearest(N * -D), N.Cross(lv))), lv);
    }

    /// <summary>The point of the plane nearest to <paramref name="q"/>.</summary>
    public readonly BVector Nearest(BVector q) => q - N * Distance(q);

    public void Negate()
    {
        N = -N; D = -D;
    }

    public readonly float Distance(BVector q) => N.Dot(q) + D;

    public override readonly string ToString() => $"[{N}, {D}]";
}
