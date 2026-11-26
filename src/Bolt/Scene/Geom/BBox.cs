namespace Bolt.Scene.Geom;

/// <summary>Blitz3D's <c>Box</c> (blitz3d/geom.h): an axis-aligned box from <see cref="A"/> (minimum) to
/// <see cref="B"/> (maximum), ported line by line in single precision.</summary>
/// <remarks><c>new BBox()</c> is C++'s empty <c>Box()</c>: minimum +<see cref="BGeom.Infinity"/>, maximum
/// -<see cref="BGeom.Infinity"/>, so its width is -20000000.</remarks>
internal struct BBox
{
    public BVector A, B;

    public BBox()
    {
        A = new BVector(BGeom.Infinity, BGeom.Infinity, BGeom.Infinity);
        B = new BVector(-BGeom.Infinity, -BGeom.Infinity, -BGeom.Infinity);
    }

    public BBox(BVector q)
    {
        A = q; B = q;
    }

    public BBox(BVector a, BVector b)
    {
        A = a; B = b;
    }

    public readonly bool Empty => B.X < A.X || B.Y < A.Y || B.Z < A.Z;

    public readonly BVector Centre => new((A.X + B.X) * .5f, (A.Y + B.Y) * .5f, (A.Z + B.Z) * .5f);

    public readonly BVector Corner(int n) =>
        new(((n & 1) != 0 ? B : A).X, ((n & 2) != 0 ? B : A).Y, ((n & 4) != 0 ? B : A).Z);

    /// <summary>Grows the box to hold <paramref name="q"/>, with the x87 comparisons (<see cref="BGeom.LessX87"/>):
    /// a NaN coordinate is taken, so the box (and MeshWidth etc.) becomes NaN on that axis, as real Blitz3D
    /// prints.</summary>
    public void Update(BVector q)
    {
        if (BGeom.LessX87(q.X, A.X)) A.X = q.X;
        if (BGeom.LessX87(q.Y, A.Y)) A.Y = q.Y;
        if (BGeom.LessX87(q.Z, A.Z)) A.Z = q.Z;
        if (BGeom.LessX87(B.X, q.X)) B.X = q.X;
        if (BGeom.LessX87(B.Y, q.Y)) B.Y = q.Y;
        if (BGeom.LessX87(B.Z, q.Z)) B.Z = q.Z;
    }

    public readonly bool Overlaps(BBox q) =>
        (B.X < q.B.X ? B.X : q.B.X) >= (A.X > q.A.X ? A.X : q.A.X) &&
        (B.Y < q.B.Y ? B.Y : q.B.Y) >= (A.Y > q.A.Y ? A.Y : q.A.Y) &&
        (B.Z < q.B.Z ? B.Z : q.B.Z) >= (A.Z > q.A.Z ? A.Z : q.A.Z);

    public readonly float Width => B.X - A.X;

    public readonly float Height => B.Y - A.Y;

    public readonly float Depth => B.Z - A.Z;

    /// <summary>C++ <c>Transform * Box</c>: the box around the eight transformed corners.</summary>
    public static BBox operator *(BTransform t, BBox q)
    {
        var r = new BBox(t * q.Corner(0));
        for (var k = 1; k < 8; ++k) r.Update(t * q.Corner(k));
        return r;
    }
}

/// <summary>Blitz3D's <c>Line</c> (blitz3d/geom.h): origin <see cref="O"/> and direction <see cref="D"/>.</summary>
internal readonly struct BLine(BVector o, BVector d)
{
    public readonly BVector O = o, D = d;

    /// <summary>C++ <c>Line * float</c>: the point at parameter <paramref name="q"/>.</summary>
    public static BVector operator *(BLine l, float q) => l.O + l.D * q;
}

/// <summary>Blitz3D's <c>Plane</c> (blitz3d/geom.h): normal <see cref="N"/> and offset <see cref="D"/>.</summary>
internal readonly struct BPlane
{
    public readonly BVector N;
    public readonly float D;

    /// <summary>Normal/offset form (C++ <c>Plane(n,d)</c>).</summary>
    public BPlane(BVector n, float d)
    {
        N = n; D = d;
    }

    /// <summary>The plane of a triangle (C++ <c>Plane(v0,v1,v2)</c>).</summary>
    public BPlane(BVector v0, BVector v1, BVector v2)
    {
        N = (v1 - v0).Cross(v2 - v0).Normalized();
        D = -N.Dot(v0);
    }

    /// <summary>C++ unary <c>operator-</c>: the same plane facing the other way.</summary>
    public static BPlane operator -(BPlane p) => new(-p.N, -p.D);

    public float TIntersect(BLine q) => -Distance(q.O) / N.Dot(q.D);

    public float Distance(BVector q) => N.Dot(q) + D;
}
