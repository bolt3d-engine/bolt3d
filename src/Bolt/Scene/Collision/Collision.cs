using Bolt.Scene.Geom;

namespace Bolt.Scene.Collision;

/// <summary>
/// Blitz3D's <c>Collision</c> (blitz3d/collision.h, collision.cpp, the "NEW VERSION" that 1.98 compiles): the
/// nearest hit so far of a sphere swept along a line, and the sweep tests that replace it only with a nearer hit.
/// Named <c>HitResult</c> because <c>Bolt.Scene.Collision</c> is the namespace. Ported line by line in single
/// precision: same operations in the same order.
/// </summary>
/// <remarks>
/// <para>Time is the line's parameter of the sphere centre at contact (0 = the line's origin, 1 = its end) and can
/// be slightly negative: a sphere starting less than <see cref="Epsilon"/> inside a surface is pushed out.</para>
/// <para>The 1.98 binary evaluates comparisons on the x87, where a strict comparison with a NaN operand counts as
/// true (see <see cref="BGeom.LessX87"/>). The comparisons marked <c>// x87 (probe …)</c> were settled against real
/// Blitz3D with the programs of tests/Bolt.Tests/Scene/Collision/CollideLoopOracle.cs: a zero-area triangle, a NaN
/// move, a NaN radius and radius 0 against radius 0 all collide with nothing there. Those marked <c>// x87: consistent
/// with the measured rule</c> are the remaining "farther than the nearest hit so far" tests, switched to the same rule
/// although no probe reaches them with a NaN (an earlier check rejects it first). Those marked <c>// x87?</c> are
/// plain IEEE comparisons whose NaN case no probe could reach on its own (the settled ones reject NaN first).</para>
/// </remarks>
internal struct HitResult
{
    /// <summary>collision.cpp <c>COLLISION_EPSILON</c>: how far a sphere may start inside a surface and still
    /// collide with it.</summary>
    public const float Epsilon = .001f;

    /// <summary>The line parameter of the hit; 1 when nothing was hit.</summary>
    public float Time;

    /// <summary>The normal at the hit (unit length, in the space of the line).</summary>
    public BVector Normal;

    /// <summary>The surface hit (set by the mesh walk), or null.</summary>
    public Surface? Surface;

    /// <summary>The index of the triangle hit in <see cref="Surface"/> (set by the mesh walk). C++
    /// <c>unsigned short</c>: 65535 (<c>~0</c>) when not set, and a larger triangle index wraps.</summary>
    public ushort Index;

    /// <summary>collision.h <c>Collision()</c>: time 1, no surface, index 65535.</summary>
    public HitResult()
    {
        Time = 1;
        Index = ushort.MaxValue;
    }

    /// <summary>No hit yet (<c>Collision()</c>).</summary>
    public static HitResult None => new();

    /// <summary>collision.cpp <c>update</c>: takes the hit at <paramref name="t"/> with normal
    /// <paramref name="n"/> unless it is farther than <see cref="Time"/>, its normal does not face the motion, or
    /// the line starts more than <see cref="Epsilon"/> behind the plane through the contact.</summary>
    public bool Update(in BLine line, float t, BVector n)
    {
        //	if( t<0 || t>time ) return false;

        if (BGeom.LessX87(Time, t)) return false;   // x87: consistent with the measured rule; not isolated by a probe
        var p = new BPlane(line * t, n);
        if (p.N.Dot(line.D) >= 0) return false;   // x87?
        if (BGeom.LessX87(p.Distance(line.O), -Epsilon)) return false;   // x87 (probe x2 r0S0: radius 0 against radius 0, NaN normal)

        Time = t;
        Normal = n;
        return true;
    }

    /// <summary>collision.cpp <c>sphereCollide</c>: a sphere of <paramref name="radius"/> along
    /// <paramref name="line"/> against a sphere of <paramref name="destRadius"/> at <paramref name="dest"/>.</summary>
    public bool SphereCollide(in BLine line, float radius, BVector dest, float destRadius)
    {
        radius += destRadius;
        var l = new BLine(line.O - dest, line.D);

        var a = l.D.Dot(l.D);
        if (a == 0) return false;   // x87? (C++ !a)
        var b = l.O.Dot(l.D) * 2;
        var c = l.O.Dot(l.O) - radius * radius;
        var d = b * b - 4 * a * c;
        if (BGeom.LessX87(d, 0)) return false;   // x87 (probes x2 nanS, x3 rS and toNan: NaN in the line or the radius)

        var t1 = (-b + MathF.Sqrt(d)) / (2 * a);
        var t2 = (-b - MathF.Sqrt(d)) / (2 * a);

        var t = t1 < t2 ? t1 : t2;   // x87?

        if (BGeom.LessX87(Time, t)) return false;   // x87: consistent with the measured rule; not isolated by a probe

        return Update(line, t, (l * t).Normalized());
    }

    /// <summary>collision.cpp <c>edgeTest</c>: the sphere against the edge <paramref name="v0"/>-<paramref name="v1"/>
    /// as a cylinder of <paramref name="radius"/>, and against <paramref name="v0"/> as a sphere when the contact
    /// falls below the cylinder's bottom. <paramref name="pn"/> is the polygon normal, <paramref name="en"/> the
    /// edge plane's normal.</summary>
    static bool EdgeTest(BVector v0, BVector v1, BVector pn, BVector en, in BLine line, float radius, ref HitResult currColl)
    {
        var tm = new BMatrix(en, (v1 - v0).Normalized(), pn).Transposed();
        BVector sv = tm * (line.O - v0), dv = tm * (line.O + line.D - v0);
        var l = new BLine(sv, dv - sv);
        // do cylinder test...
        float a, b, c, d, t1, t2, t;
        a = (l.D.X * l.D.X + l.D.Z * l.D.Z);
        if (a == 0) return false;   // x87? (C++ !a) ray parallel to cylinder
        b = (l.O.X * l.D.X + l.O.Z * l.D.Z) * 2;
        c = (l.O.X * l.O.X + l.O.Z * l.O.Z) - radius * radius;
        d = b * b - 4 * a * c;
        if (d < 0) return false;   // x87? ray misses cylinder
        t1 = (-b + MathF.Sqrt(d)) / (2 * a);
        t2 = (-b - MathF.Sqrt(d)) / (2 * a);
        t = t1 < t2 ? t1 : t2;   // x87?
        if (BGeom.LessX87(currColl.Time, t)) return false;   // x87: consistent with the measured rule; not isolated by a probe (intersects too far away)
        BVector i = l * t, p = default;
        if (i.Y > v0.Distance(v1)) return false;   // x87? intersection above cylinder
        if (i.Y >= 0)   // x87?
        {
            p.Y = i.Y;
        }
        else
        {
            // below bottom of cylinder...do sphere test...
            a = l.D.Dot(l.D);
            if (a == 0) return false;   // x87? (C++ !a) ray parallel to sphere
            b = l.O.Dot(l.D) * 2;
            c = l.O.Dot(l.O) - radius * radius;
            d = b * b - 4 * a * c;
            if (d < 0) return false;   // x87? ray misses sphere
            t1 = (-b + MathF.Sqrt(d)) / (2 * a);
            t2 = (-b - MathF.Sqrt(d)) / (2 * a);
            t = t1 < t2 ? t1 : t2;   // x87?
            if (BGeom.LessX87(currColl.Time, t)) return false;   // x87: consistent with the measured rule; not isolated by a probe
            i = l * t;
        }

        return currColl.Update(line, t, (tm.Transposed() * (i - p)).Normalized());
    }

    /// <summary>collision.cpp <c>triangleCollide</c>: a sphere of <paramref name="radius"/> along
    /// <paramref name="line"/> against the triangle's face (front side only: <c>(v1-v0) x (v2-v0)</c> facing the
    /// motion), then, for a radius above 0, its three edges and vertices.</summary>
    public bool TriangleCollide(in BLine line, float radius, BVector v0, BVector v1, BVector v2)
    {
        // triangle plane
        var p = new BPlane(v0, v1, v2);
        if (p.N.Dot(line.D) >= 0) return false;   // x87?

        // move plane out
        p.D -= radius;
        var t = p.TIntersect(line);
        if (BGeom.LessX87(Time, t)) return false;   // x87 (probes x1: zero-area triangles; x2 nanW, x3 rW: NaN line, NaN radius)

        // edge planes
        BPlane p0 = new(v0 + p.N, v1, v0), p1 = new(v1 + p.N, v2, v1), p2 = new(v2 + p.N, v0, v2);

        // intersects triangle?
        var i = line * t;
        if (p0.Distance(i) >= 0 && p1.Distance(i) >= 0 && p2.Distance(i) >= 0)   // x87? (each)
        {
            return Update(line, t, p.N);
        }

        if (radius <= 0) return false;   // x87?

        // | not ||: all three edges are tested, in order
        return
            EdgeTest(v0, v1, p.N, p0.N, line, radius, ref this) |
            EdgeTest(v1, v2, p.N, p1.N, line, radius, ref this) |
            EdgeTest(v2, v0, p.N, p2.N, line, radius, ref this);
    }

    /// <summary>The corners of each face of a box, in collision.cpp's <c>quads</c> order (by
    /// <see cref="BBox.Corner"/> index): -z, +x, +z, -x, +y, -y.</summary>
    static ReadOnlySpan<byte> Quads =>
    [
        2, 3, 1, 0,
        3, 7, 5, 1,
        7, 6, 4, 5,
        6, 2, 0, 4,
        6, 7, 3, 2,
        0, 1, 5, 4
    ];

    /// <summary>collision.cpp <c>boxCollide</c>: a sphere of <paramref name="radius"/> along
    /// <paramref name="line"/> against the faces (and, for a radius above 0, the edges and corners) of an
    /// axis-aligned box, in the box's own space.</summary>
    /// <remarks>As the C++: a face facing the motion whose plane is crossed later than <see cref="Time"/> ends the
    /// test with false, even after an earlier face hit (the hit stays recorded in <see cref="Time"/> and
    /// <see cref="Normal"/>).</remarks>
    public bool BoxCollide(in BLine line, float radius, in BBox box)
    {
        var hit = false;

        for (var n = 0; n < 24; n += 4)
        {
            BVector
                v0 = box.Corner(Quads[n]),
                v1 = box.Corner(Quads[n + 1]),
                v2 = box.Corner(Quads[n + 2]),
                v3 = box.Corner(Quads[n + 3]);

            // quad plane
            var p = new BPlane(v0, v1, v2);
            if (p.N.Dot(line.D) >= 0) continue;   // x87?

            // move plane out
            p.D -= radius;
            var t = p.TIntersect(line);
            if (BGeom.LessX87(Time, t)) return false;   // x87 (probes x2 nanB, x3 rB); return, not continue, as the C++

            // edge planes
            BPlane
                p0 = new(v0 + p.N, v1, v0),
                p1 = new(v1 + p.N, v2, v1),
                p2 = new(v2 + p.N, v3, v2),
                p3 = new(v3 + p.N, v0, v3);

            // intersects triangle?
            var i = line * t;
            if (p0.Distance(i) >= 0 && p1.Distance(i) >= 0 && p2.Distance(i) >= 0 && p3.Distance(i) >= 0)   // x87? (each)
            {
                hit |= Update(line, t, p.N);
                continue;
            }

            if (radius <= 0) continue;   // x87?

            hit |=
                EdgeTest(v0, v1, p.N, p0.N, line, radius, ref this) |
                EdgeTest(v1, v2, p.N, p1.N, line, radius, ref this) |
                EdgeTest(v2, v3, p.N, p2.N, line, radius, ref this) |
                EdgeTest(v3, v0, p.N, p3.N, line, radius, ref this);
        }
        return hit;
    }
}
